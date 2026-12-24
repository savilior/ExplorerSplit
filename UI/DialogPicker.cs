using System.Runtime.InteropServices;
using Explorer2.Configuration;
using Explorer2.Core;
using Explorer2.Interop;

namespace Explorer2.UI;

/// <summary>
/// Explorer2 for other apps' Open / Save / Select-folder dialogs. When an app shows one, the
/// front Explorer2 window comes forward with a bar ("Choose a folder to save to — Notepad", OK,
/// Cancel) and keeps its folder; OK hands the dialog the folder (or, for Open, the selected file)
/// and brings the dialog back. Ctrl+E in a dialog does the same on demand, also for apps on the
/// "always use the normal dialog" list or with the automatic mode off.
/// </summary>
/// <remarks>
/// Watches foreground changes with an out-of-context WinEvent hook (nothing is injected into other
/// apps) and talks to the dialog through <see cref="FileDialogTarget"/>. Each dialog window comes
/// forward once; dialogs of apps running as administrator are left alone (Windows blocks the
/// messages).
/// </remarks>
internal sealed class DialogPicker : IDisposable
{
    private const int HotkeyId = 0x0D1A;
    private const uint VK_E = 0x45;

    private readonly AppSettings _settings;
    private readonly Func<IReadOnlyList<DualPaneExplorerForm>> _windows;
    private readonly Func<DualPaneExplorerForm?> _openWindow;
    private readonly bool _forceAutomatic;
    private readonly NativeMethods.WinEventDelegate _winEventDelegate;
    private readonly IntPtr _hook;
    private readonly IntPtr _showHook;
    private readonly HotkeyWindow _hotkeyWindow;
    private readonly System.Windows.Forms.Timer _watchTimer;
    private readonly HashSet<IntPtr> _seen = [];
    private readonly HashSet<IntPtr> _waiting = [];
    private readonly uint _ownProcessId = (uint)Environment.ProcessId;

    private bool _hotkeyRegistered;
    private Session? _session;
    private bool _disposed;

    private sealed record Session(FileDialogTarget Dialog, DualPaneExplorerForm Form, string AppName);

    /// <param name="windows">Explorer2's open windows.</param>
    /// <param name="openWindow">Opens a window when none is open (may return null).</param>
    /// <param name="forceAutomatic">Come forward automatically whatever the setting says (tests).</param>
    public DialogPicker(
        AppSettings settings,
        Func<IReadOnlyList<DualPaneExplorerForm>> windows,
        Func<DualPaneExplorerForm?> openWindow,
        bool forceAutomatic = false)
    {
        _settings = settings;
        _windows = windows;
        _openWindow = openWindow;
        _forceAutomatic = forceAutomatic;
        _hotkeyWindow = new HotkeyWindow(OnHotkey);

        _watchTimer = new System.Windows.Forms.Timer { Interval = 400 };
        _watchTimer.Tick += (_, _) => WatchSession();

        // Own-process events too: Explorer2 coming forward must drop the dialog's Ctrl+E
        _winEventDelegate = OnWinEvent;
        _hook = NativeMethods.SetWinEventHook(
            NativeMethods.EVENT_SYSTEM_FOREGROUND,
            NativeMethods.EVENT_SYSTEM_FOREGROUND,
            IntPtr.Zero,
            _winEventDelegate,
            0,
            0,
            NativeMethods.WINEVENT_OUTOFCONTEXT);

        // A dialog can also appear without a foreground change of its own (a browser shows its
        // dialogs from a helper process, and its main window may keep the foreground)
        _showHook = NativeMethods.SetWinEventHook(
            NativeMethods.EVENT_OBJECT_SHOW,
            NativeMethods.EVENT_OBJECT_SHOW,
            IntPtr.Zero,
            _winEventDelegate,
            0,
            0,
            NativeMethods.WINEVENT_OUTOFCONTEXT | NativeMethods.WINEVENT_SKIPOWNPROCESS);
    }

    private bool Automatic => _forceAutomatic || _settings.UseForFileDialogs;

    private void OnWinEvent(IntPtr hWinEventHook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint dwEventThread, uint dwmsEventTime)
    {
        if (_disposed || hwnd == IntPtr.Zero)
        {
            return;
        }

        try
        {
            if (eventType == NativeMethods.EVENT_SYSTEM_FOREGROUND)
            {
                OnForeground(hwnd);
            }
            else if (eventType == NativeMethods.EVENT_OBJECT_SHOW &&
                     idObject == NativeMethods.OBJID_WINDOW && idChild == NativeMethods.CHILDID_SELF &&
                     FileDialogTarget.GetClass(hwnd) == "#32770")
            {
                Log($"show {hwnd:X}");
                ConsiderDialog(hwnd);
            }
        }
        catch
        {
            // Never let a foreign window's oddity break the hook callback
        }
    }

    private static readonly string? LogFile = Environment.GetEnvironmentVariable("EXPLORER2_DIALOG_PICKER_LOG");

    private static void Log(string text)
    {
        if (LogFile is not null)
        {
            File.AppendAllText(LogFile, $"{DateTime.Now:HH:mm:ss.fff} {text}{Environment.NewLine}");
        }
    }

    private void OnForeground(IntPtr hwnd)
    {
        Log($"foreground {hwnd:X} {FileDialogTarget.GetClass(hwnd)} session={_session is not null}");
        Native.GetWindowThreadProcessId(hwnd, out uint pid);
        if (pid == _ownProcessId || FileDialogTarget.GetClass(hwnd) != "#32770")
        {
            UpdateHotkey(registered: false);
            return;
        }

        FileDialogTarget? dialog = FileDialogTarget.TryInspect(hwnd);
        UpdateHotkey(registered: dialog is not null && !dialog.IsElevatedAboveUs());
        ConsiderDialog(hwnd);
    }

    /// <summary>
    /// Starts picking for a new dialog once it is ready. A slow dialog (a browser's, a busy PC, a
    /// network folder) exists for seconds before it is shown and has its controls, so it is watched
    /// until then. One that isn't in front is left for when it comes forward.
    /// </summary>
    private async void ConsiderDialog(IntPtr hwnd)
    {
        if (_seen.Contains(hwnd) || !_waiting.Add(hwnd))
        {
            return;
        }

        try
        {
            FileDialogTarget? dialog = await WaitUntilReadyAsync(hwnd);
            if (dialog is null || _disposed || !IsInFront(hwnd))
            {
                Log($"skip {hwnd:X} fileDialog={dialog is not null}");
                return;
            }

            bool reachable = !dialog.IsElevatedAboveUs();
            if (NativeMethods.GetForegroundWindow() == hwnd)
            {
                UpdateHotkey(registered: reachable);
            }

            if (!reachable || _session is not null)
            {
                return;
            }

            _seen.RemoveWhere(h => !NativeMethods.IsWindow(h));
            if (!_seen.Add(hwnd) || !Automatic)
            {
                return;
            }

            (string exe, string display) = dialog.GetOwnerApp();
            if (_settings.FileDialogExcludedApps.Contains(exe, StringComparer.OrdinalIgnoreCase))
            {
                return;
            }

            // Let the dialog finish opening (it activates itself once more as it settles)
            await Task.Delay(250);
            if (!_disposed && _session is null && dialog.IsAlive)
            {
                Log($"start {hwnd:X} {exe}");
                Start(dialog, display, exe);
            }
        }
        catch (Exception ex)
        {
            // Never let a foreign window's oddity take Explorer2 down
            Log($"consider {hwnd:X}: {ex.Message}");
        }
        finally
        {
            _waiting.Remove(hwnd);
        }
    }

    /// <summary>The file dialog once it is shown with its controls made; null if it isn't one after 5 s.</summary>
    private async Task<FileDialogTarget?> WaitUntilReadyAsync(IntPtr hwnd)
    {
        for (int waited = 0; waited <= 5000 && !_disposed && NativeMethods.IsWindow(hwnd); waited += 125)
        {
            if (FileDialogTarget.TryInspect(hwnd) is { IsAlive: true } dialog)
            {
                return dialog;
            }

            await Task.Delay(125);
        }

        return null;
    }

    /// <summary>
    /// The dialog, or the window it belongs to, is the one the user is in. Windows reports no
    /// foreground window for a moment while it changes: then no other window is in front either.
    /// </summary>
    private static bool IsInFront(IntPtr hwnd)
    {
        IntPtr foreground = NativeMethods.GetForegroundWindow();
        return foreground == IntPtr.Zero || foreground == hwnd ||
               Native.GetAncestor(foreground, Native.GA_ROOTOWNER) == Native.GetAncestor(hwnd, Native.GA_ROOTOWNER);
    }

    /// <summary>Ctrl+E is Explorer2's only while a file dialog is in front.</summary>
    private void UpdateHotkey(bool registered)
    {
        if (registered == _hotkeyRegistered || _disposed)
        {
            return;
        }

        if (registered)
        {
            _hotkeyRegistered = NativeMethods.RegisterHotKey(
                _hotkeyWindow.Handle, HotkeyId, NativeMethods.MOD_CONTROL | NativeMethods.MOD_NOREPEAT, VK_E);
        }
        else
        {
            NativeMethods.UnregisterHotKey(_hotkeyWindow.Handle, HotkeyId);
            _hotkeyRegistered = false;
        }
    }

    private void OnHotkey()
    {
        IntPtr foreground = NativeMethods.GetForegroundWindow();
        FileDialogTarget? dialog = FileDialogTarget.TryInspect(foreground);
        if (dialog is null || dialog.IsElevatedAboveUs())
        {
            return;
        }

        _seen.Add(foreground);
        if (_session is { } session && session.Dialog.Handle == foreground && !session.Form.IsDisposed)
        {
            BringToFront(session.Form.Handle);
            return;
        }

        (string exe, string display) = dialog.GetOwnerApp();
        Start(dialog, display, exe);
    }

    private void Start(FileDialogTarget dialog, string appName, string exeName)
    {
        End();

        DualPaneExplorerForm? form = FrontWindow() ?? _openWindow();
        if (form is null || form.IsDisposed)
        {
            return;
        }

        string message = dialog.Kind switch
        {
            FileDialogKind.Save => $"Choose a folder to save to — {appName}",
            FileDialogKind.Folder => $"Choose a folder — {appName}",
            _ => $"Choose a file to open, or a folder to look in — {appName}"
        };

        Session session = new(dialog, form, appName);
        _session = session;

        // Only the modern dialog shows its folder (read on the click: it may not be shown yet now)
        Action? goToDialogFolder = !dialog.IsModern ? null : () =>
        {
            if (dialog.ReadFolder() is { } folder)
            {
                form.NavigateActiveTabTo(folder);
            }
            else
            {
                form.FlashDialogPickMessage("The dialog isn't showing a folder on a drive");
            }
        };

        form.ShowDialogPickBar(
            message,
            appName,
            onOk: () => _ = OkAsync(session, fromDoubleClick: false),
            onCancel: () => Cancel(session),
            onGoToDialogFolder: goToDialogFolder,
            onExclude: () => Exclude(session, exeName));

        ExplorerTabInstance.DialogPickInterceptor = tab =>
            _session == session && session.Form.OwnsTab(tab) && dialog.Kind != FileDialogKind.Folder &&
            OkFromDoubleClick(session);

        if (NativeMethods.IsIconic(form.Handle))
        {
            NativeMethods.ShowWindow(form.Handle, NativeMethods.SW_RESTORE);
        }

        BringToFront(form.Handle);
        form.FocusActiveFileList();
        _watchTimer.Start();
        KeepInFrontAsync(session);
    }

    /// <summary>
    /// A dialog still opening may take the foreground back. For a moment after picking starts,
    /// Explorer2 comes forward again if that happens without the user touching mouse or keys
    /// (a click on the dialog is the user's choice and is left alone).
    /// </summary>
    private async void KeepInFrontAsync(Session session)
    {
        uint startInput = Native.LastInputTick();
        foreach (int delay in new[] { 200, 400, 600 })
        {
            await Task.Delay(delay);
            if (_session != session || session.Form.IsDisposed || Native.LastInputTick() != startInput)
            {
                return;
            }

            if (NativeMethods.GetForegroundWindow() == session.Dialog.Handle)
            {
                BringToFront(session.Form.Handle);
                session.Form.FocusActiveFileList();
                startInput = Native.LastInputTick();
            }
        }
    }

    /// <summary>A double-click / Enter on files: handled when files are selected.</summary>
    private bool OkFromDoubleClick(Session session)
    {
        (_, List<string> selected, _) = session.Form.GetPickSelection();
        if (!selected.Any(File.Exists))
        {
            return false;
        }

        _ = OkAsync(session, fromDoubleClick: true);
        return true;
    }

    private async Task OkAsync(Session session, bool fromDoubleClick)
    {
        if (_session != session)
        {
            return;
        }

        FileDialogTarget dialog = session.Dialog;
        if (!dialog.IsAlive)
        {
            End();
            return;
        }

        (string? folder, List<string> selected, int selectedCount) = session.Form.GetPickSelection();
        string? selectedFolder = selectedCount == 1 && selected.Count == 1 && Directory.Exists(selected[0]) ? selected[0] : null;
        string? selectedFile = selected.FirstOrDefault(File.Exists);

        string? path;
        string? nameAfter = null;
        switch (dialog.Kind)
        {
            case FileDialogKind.Open:
                path = selectedFile ?? selectedFolder ?? folder;
                nameAfter = string.Empty;
                break;

            case FileDialogKind.Save:
                // A selected file: its folder, with its name in the box (as a click on it in the
                // dialog does); otherwise the name the user typed stays
                path = selectedFile is not null ? Path.GetDirectoryName(selectedFile) : selectedFolder ?? folder;
                nameAfter = selectedFile is not null ? Path.GetFileName(selectedFile) : dialog.ReadName();
                break;

            default:
                path = selectedFolder ?? folder;
                break;
        }

        if (path is null)
        {
            session.Form.FlashDialogPickMessage("Choose a folder on a drive — this place has no folder path the dialog can use");
            return;
        }

        await EndThenReturnToDialogAsync(dialog);
        try
        {
            await dialog.SendAsync(path, nameAfter);
        }
        catch
        {
            // The dialog went away meanwhile
        }

        if (!fromDoubleClick && dialog.IsAlive)
        {
            BringToFront(dialog.Handle);
        }
    }

    private void Cancel(Session session)
    {
        if (_session == session)
        {
            _ = EndThenReturnToDialogAsync(session.Dialog);
        }
    }

    /// <summary>
    /// Ends picking, lets the window finish taking the bar away (its focus moves would otherwise
    /// take the window back to the front), then brings the dialog forward.
    /// </summary>
    private async Task EndThenReturnToDialogAsync(FileDialogTarget dialog)
    {
        End();
        await Task.Delay(80);
        if (dialog.IsAlive)
        {
            BringToFront(dialog.Handle);
        }
    }

    private void Exclude(Session session, string exeName)
    {
        if (!string.IsNullOrEmpty(exeName) &&
            !_settings.FileDialogExcludedApps.Contains(exeName, StringComparer.OrdinalIgnoreCase))
        {
            _settings.FileDialogExcludedApps.Add(exeName);
            _settings.Save();
        }

        Cancel(session);
    }

    /// <summary>The dialog closed, or the window did: picking ends.</summary>
    private void WatchSession()
    {
        if (_session is not { } session)
        {
            _watchTimer.Stop();
            return;
        }

        if (!session.Dialog.IsAlive || session.Form.IsDisposed)
        {
            End();
        }
    }

    private void End()
    {
        _watchTimer.Stop();
        ExplorerTabInstance.DialogPickInterceptor = null;
        if (_session is { } session)
        {
            _session = null;
            if (!session.Form.IsDisposed)
            {
                session.Form.HideDialogPickBar();
            }
        }
    }

    /// <summary>The Explorer2 window highest in the z-order (the one the user used last).</summary>
    private DualPaneExplorerForm? FrontWindow()
    {
        List<DualPaneExplorerForm> forms = _windows().Where(f => !f.IsDisposed && f.IsHandleCreated && f.Visible).ToList();
        if (forms.Count == 0)
        {
            return null;
        }

        DualPaneExplorerForm? front = null;
        Native.EnumWindows((hwnd, _) =>
        {
            front = forms.FirstOrDefault(f => f.Handle == hwnd);
            return front is null;
        }, IntPtr.Zero);
        return front ?? forms[^1];
    }

    /// <summary>
    /// Brings a window to the front from the background: Windows only lets the foreground thread do
    /// that, so this thread joins its input for the moment (AttachThreadInput).
    /// </summary>
    internal static void BringToFront(IntPtr hwnd)
    {
        if (!NativeMethods.IsWindow(hwnd))
        {
            return;
        }

        IntPtr foreground = NativeMethods.GetForegroundWindow();
        uint foregroundThread = Native.GetWindowThreadProcessId(foreground, out _);
        uint thisThread = Native.GetCurrentThreadId();
        bool attached = foregroundThread != 0 && foregroundThread != thisThread &&
                        Native.AttachThreadInput(thisThread, foregroundThread, true);
        try
        {
            Native.BringWindowToTop(hwnd);
            if (!NativeMethods.SetForegroundWindow(hwnd))
            {
                // Windows' foreground lock (the user's last keys went to the dialog's app) can
                // refuse even this: then the window is at least put on top, above the dialog,
                // where one click makes it active
                const uint flags = NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE;
                NativeMethods.SetWindowPos(hwnd, NativeMethods.HWND_TOPMOST, 0, 0, 0, 0, flags);
                NativeMethods.SetWindowPos(hwnd, NativeMethods.HWND_NOTOPMOST, 0, 0, 0, 0, flags);
            }

            Log($"BringToFront {hwnd:X} attached={attached} fg={NativeMethods.GetForegroundWindow():X}");
        }
        finally
        {
            if (attached)
            {
                Native.AttachThreadInput(thisThread, foregroundThread, false);
            }
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        End();
        _disposed = true;
        if (_hook != IntPtr.Zero)
        {
            NativeMethods.UnhookWinEvent(_hook);
        }

        if (_showHook != IntPtr.Zero)
        {
            NativeMethods.UnhookWinEvent(_showHook);
        }

        if (_hotkeyRegistered)
        {
            NativeMethods.UnregisterHotKey(_hotkeyWindow.Handle, HotkeyId);
            _hotkeyRegistered = false;
        }

        _watchTimer.Dispose();
        _hotkeyWindow.Dispose();
    }

    private sealed class HotkeyWindow : NativeWindow, IDisposable
    {
        private readonly Action _onHotkey;

        public HotkeyWindow(Action onHotkey)
        {
            _onHotkey = onHotkey;
            CreateHandle(new CreateParams());
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == NativeMethods.WM_HOTKEY && m.WParam.ToInt32() == HotkeyId)
            {
                _onHotkey();
                return;
            }

            base.WndProc(ref m);
        }

        public void Dispose()
        {
            if (Handle != IntPtr.Zero)
            {
                DestroyHandle();
            }
        }
    }

    private static class Native
    {
        public delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr lParam);

        [DllImport("user32.dll")]
        public static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

        [DllImport("kernel32.dll")]
        public static extern uint GetCurrentThreadId();

        [DllImport("user32.dll")]
        public static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);

        public const uint GA_ROOTOWNER = 3;

        [DllImport("user32.dll")]
        public static extern IntPtr GetAncestor(IntPtr hWnd, uint flags);

        [DllImport("user32.dll")]
        public static extern bool BringWindowToTop(IntPtr hWnd);

        [StructLayout(LayoutKind.Sequential)]
        private struct LASTINPUTINFO
        {
            public uint cbSize;
            public uint dwTime;
        }

        [DllImport("user32.dll")]
        private static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);

        /// <summary>When the user last used mouse or keyboard (tick count).</summary>
        public static uint LastInputTick()
        {
            LASTINPUTINFO info = new() { cbSize = (uint)Marshal.SizeOf<LASTINPUTINFO>() };
            return GetLastInputInfo(ref info) ? info.dwTime : 0;
        }
    }
}
