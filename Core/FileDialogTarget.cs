using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace Explorer2.Core;

internal enum FileDialogKind
{
    Open,
    Save,
    Folder
}

/// <summary>
/// Another app's Windows Open / Save / Select-folder dialog, recognized by its window structure
/// (works for the modern IFileDialog and the old GetOpenFileName style), and the few things
/// Explorer2 does with it: read its folder, and hand it a path by typing it into the file-name box
/// and pressing the OK button, as a user would.
/// </summary>
/// <remarks>
/// Window layout, from real dialogs:
/// <list type="bullet">
/// <item>Modern Open: Edit id 1148 (in ComboBoxEx32 1148), a DUIViewWndClassName child.</item>
/// <item>Modern Save: Edit id 1001 deep inside the DUIViewWndClassName.</item>
/// <item>Modern Select Folder: Edit id 1152 ("Folder:").</item>
/// <item>Old style: Edit id 1148 (or 1152), a SHELLDLL_DefView child, no DUIViewWndClassName.</item>
/// <item>Modern dialogs show their folder in a ToolbarWindow32 titled "Address: C:\...".</item>
/// </list>
/// Every one has a SHELLDLL_DefView somewhere and an OK button with id 1. Self-contained (own
/// P/Invoke) so a test harness can compile it alone.
/// </remarks>
internal sealed class FileDialogTarget
{
    private const int IdOk = 1;
    private const int IdNameCombo = 1148;  // cmb13
    private const int IdNameEdit = 1152;   // edt1
    private const int IdSaveNameEdit = 1001;

    private FileDialogTarget(IntPtr handle, FileDialogKind kind, IntPtr nameEdit, IntPtr okButton, bool isModern, uint processId)
    {
        Handle = handle;
        Kind = kind;
        NameEdit = nameEdit;
        OkButton = okButton;
        IsModern = isModern;
        ProcessId = processId;
    }

    public IntPtr Handle { get; }

    public FileDialogKind Kind { get; }

    public IntPtr NameEdit { get; }

    public IntPtr OkButton { get; }

    public bool IsModern { get; }

    public uint ProcessId { get; }

    /// <summary>The dialog is still open and shown.</summary>
    public bool IsAlive => Native.IsWindow(Handle) && Native.IsWindowVisible(Handle);

    /// <summary>The dialog's window, if it is a file dialog; otherwise null.</summary>
    public static FileDialogTarget? TryInspect(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero || !Native.IsWindow(hwnd) || GetClass(hwnd) != "#32770")
        {
            return null;
        }

        IntPtr ok = IntPtr.Zero;
        IntPtr comboEdit = IntPtr.Zero;   // 1148
        IntPtr plainEdit = IntPtr.Zero;   // 1152
        IntPtr saveEdit = IntPtr.Zero;    // 1001
        bool hasShellView = false;
        bool isModern = false;

        Native.EnumChildWindows(hwnd, (child, _) =>
        {
            string cls = GetClass(child);
            int id = Native.GetDlgCtrlID(child);
            switch (cls)
            {
                case "SHELLDLL_DefView":
                    hasShellView = true;
                    break;
                case "DUIViewWndClassName":
                    isModern = true;
                    break;
                case "Button" when id == IdOk && Native.GetParent(child) == hwnd:
                    ok = child;
                    break;
                case "Edit" when id == IdNameCombo && comboEdit == IntPtr.Zero:
                    comboEdit = child;
                    break;
                case "Edit" when id == IdNameEdit && plainEdit == IntPtr.Zero:
                    plainEdit = child;
                    break;
                case "Edit" when id == IdSaveNameEdit && saveEdit == IntPtr.Zero:
                    saveEdit = child;
                    break;
            }

            return true;
        }, IntPtr.Zero);

        if (!hasShellView || ok == IntPtr.Zero)
        {
            return null;
        }

        IntPtr nameEdit;
        FileDialogKind kind;
        if (isModern)
        {
            if (saveEdit != IntPtr.Zero)
            {
                (nameEdit, kind) = (saveEdit, FileDialogKind.Save);
            }
            else if (comboEdit != IntPtr.Zero)
            {
                (nameEdit, kind) = (comboEdit, FileDialogKind.Open);
            }
            else if (plainEdit != IntPtr.Zero)
            {
                (nameEdit, kind) = (plainEdit, FileDialogKind.Folder);
            }
            else
            {
                return null;
            }
        }
        else
        {
            nameEdit = comboEdit != IntPtr.Zero ? comboEdit : plainEdit;
            if (nameEdit == IntPtr.Zero)
            {
                return null;
            }

            // The old dialog looks the same for Open and Save; its OK button (or title) says which
            kind = LooksLikeSave(GetText(ok)) || LooksLikeSave(GetText(hwnd)) ? FileDialogKind.Save : FileDialogKind.Open;
        }

        Native.GetWindowThreadProcessId(hwnd, out uint pid);
        return new FileDialogTarget(hwnd, kind, nameEdit, ok, isModern, pid);
    }

    private static bool LooksLikeSave(string text) => text.Contains("save", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The folder the dialog shows, when it is a folder on disk: read from the modern dialog's
    /// address bar ("Address: C:\..."). Null for the old style or a virtual folder.
    /// </summary>
    public string? ReadFolder()
    {
        string? folder = null;
        Native.EnumChildWindows(Handle, (child, _) =>
        {
            if (GetClass(child) == "ToolbarWindow32" && GetClass(Native.GetParent(child)) == "Breadcrumb Parent")
            {
                string text = GetText(child);
                int colon = text.IndexOf(": ", StringComparison.Ordinal); // "Address: " in any language
                string candidate = colon >= 0 ? text[(colon + 2)..].Trim() : text.Trim();
                if (candidate.Length > 0 && Directory.Exists(candidate))
                {
                    folder = candidate;
                }

                return false;
            }

            return true;
        }, IntPtr.Zero);

        return folder;
    }

    /// <summary>The text in the file-name box.</summary>
    public string ReadName() => GetText(NameEdit);

    /// <summary>
    /// Types <paramref name="path"/> into the file-name box and presses OK. A file closes an Open
    /// dialog with that file; a folder makes the dialog go there (Open / Save), or picks it (Select
    /// folder). After a folder, the file-name box gets <paramref name="nameAfter"/> back (Save keeps
    /// what the user typed). Returns false if the dialog went away or could not be reached.
    /// </summary>
    public async Task<bool> SendAsync(string path, string? nameAfter)
    {
        if (!IsAlive)
        {
            return false;
        }

        bool isFolder = Directory.Exists(path);
        bool alreadyThere = isFolder && SamePath(ReadFolder(), path);
        if (isFolder && Kind == FileDialogKind.Folder)
        {
            // Select folder: a typed folder path only goes there; an empty box + OK then picks it
            if (!alreadyThere)
            {
                if (!await TypeAndPressOkAsync(path) || !await WaitForFolderAsync(path))
                {
                    return false;
                }
            }

            return await TypeAndPressOkAsync(string.Empty);
        }

        if (isFolder)
        {
            if (!alreadyThere && !await TypeAndPressOkAsync(path))
            {
                return false;
            }

            // Give the name box its text back once the dialog shows the folder (the old style
            // can't be read: it goes there while handling OK, which has returned by now)
            if (IsModern && !alreadyThere)
            {
                await WaitForFolderAsync(path);
            }

            if (IsAlive)
            {
                SetNameText(nameAfter ?? string.Empty);
                Native.SendMessageTimeout(NameEdit, Native.EM_SETSEL, IntPtr.Zero, (IntPtr)(-1), Native.SMTO_ABORTIFHUNG, 1000, out _);
            }

            return true;
        }

        return await TypeAndPressOkAsync(path);
    }

    /// <summary>
    /// Puts the text in the file-name box and presses OK (WM_COMMAND IDOK from the button, what a
    /// click sends). Sent, not posted, so the dialog has read the box before anything else changes
    /// it; on a worker thread, as the dialog may stop to ask something ("Replace the file?").
    /// </summary>
    private async Task<bool> TypeAndPressOkAsync(string text)
    {
        if (!IsAlive || !SetNameText(text))
        {
            return false;
        }

        IntPtr dialog = Handle;
        IntPtr ok = OkButton;
        await Task.Run(() => Native.SendMessageTimeout(dialog, Native.WM_COMMAND, (IntPtr)IdOk, ok, Native.SMTO_ABORTIFHUNG, 10000, out _));
        return true;
    }

    /// <summary>Waits (up to 2 s) for a modern dialog to show the folder; true when it does.</summary>
    private async Task<bool> WaitForFolderAsync(string path)
    {
        Stopwatch wait = Stopwatch.StartNew();
        while (wait.ElapsedMilliseconds < 2000 && IsAlive)
        {
            if (SamePath(ReadFolder(), path))
            {
                return true;
            }

            await Task.Delay(60);
        }

        return false;
    }

    private static bool SamePath(string? a, string b) =>
        a is not null && string.Equals(a.TrimEnd('\\'), b.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);

    /// <summary>The app that owns the dialog: its exe name ("notepad.exe") and a friendly name ("Notepad").</summary>
    public (string ExeName, string DisplayName) GetOwnerApp()
    {
        try
        {
            using Process process = Process.GetProcessById((int)ProcessId);
            string? exePath = null;
            try
            {
                exePath = process.MainModule?.FileName;
            }
            catch
            {
                // Access denied for some processes: fall back to the process name
            }

            string exe = exePath is not null ? Path.GetFileName(exePath) : process.ProcessName + ".exe";
            string display = Path.GetFileNameWithoutExtension(exe);
            if (exePath is not null)
            {
                string? description = FileVersionInfo.GetVersionInfo(exePath).FileDescription;
                if (!string.IsNullOrWhiteSpace(description))
                {
                    display = description.Trim();
                }
            }

            return (exe, display);
        }
        catch
        {
            return ("", "the app");
        }
    }

    /// <summary>
    /// The dialog's process runs as administrator while Explorer2 does not: Windows (UIPI) then
    /// drops the messages Explorer2 would send it, so it's left alone.
    /// </summary>
    public bool IsElevatedAboveUs() => IsProcessElevated(ProcessId) && !IsProcessElevated((uint)Environment.ProcessId);

    private static bool IsProcessElevated(uint pid)
    {
        IntPtr process = Native.OpenProcess(Native.PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (process == IntPtr.Zero)
        {
            return true; // can't even look: treat it as out of reach
        }

        try
        {
            if (!Native.OpenProcessToken(process, Native.TOKEN_QUERY, out IntPtr token))
            {
                return true;
            }

            try
            {
                return Native.GetTokenInformation(token, Native.TokenElevation, out int elevated, sizeof(int), out _) && elevated != 0;
            }
            finally
            {
                Native.CloseHandle(token);
            }
        }
        finally
        {
            Native.CloseHandle(process);
        }
    }

    internal static string GetClass(IntPtr hwnd)
    {
        StringBuilder sb = new(256);
        return Native.GetClassName(hwnd, sb, sb.Capacity) > 0 ? sb.ToString() : string.Empty;
    }

    private static string GetText(IntPtr hwnd)
    {
        // WM_GETTEXT is marshaled across processes; the timeout keeps a hung app from hanging Explorer2
        if (Native.SendMessageTimeout(hwnd, Native.WM_GETTEXTLENGTH, IntPtr.Zero, IntPtr.Zero, Native.SMTO_ABORTIFHUNG, 1000, out IntPtr length) == IntPtr.Zero)
        {
            return string.Empty;
        }

        StringBuilder sb = new((int)length + 2);
        return Native.SendMessageTimeoutText(hwnd, Native.WM_GETTEXT, (IntPtr)sb.Capacity, sb, Native.SMTO_ABORTIFHUNG, 1000, out _) == IntPtr.Zero
            ? string.Empty
            : sb.ToString();
    }

    /// <summary>
    /// Puts the text in the file-name box as typing would: the dialog is also told the text
    /// changed. Without that, a "Save as" on an existing file (Notepad's) keeps that file and
    /// ignores what the box says.
    /// </summary>
    private bool SetNameText(string text)
    {
        if (!SetText(NameEdit, text))
        {
            return false;
        }

        // The box's combo box hears "changed" (EN_CHANGE) from it, and tells the dialog (CBN_EDITCHANGE)
        IntPtr combo = Native.GetParent(NameEdit);
        if (GetClass(combo) == "ComboBox")
        {
            IntPtr wParam = (IntPtr)((Native.EN_CHANGE << 16) | (Native.GetDlgCtrlID(NameEdit) & 0xFFFF));
            Native.SendMessageTimeout(combo, Native.WM_COMMAND, wParam, NameEdit, Native.SMTO_ABORTIFHUNG, 1000, out _);
        }

        return true;
    }

    private static bool SetText(IntPtr hwnd, string text) =>
        Native.SendMessageTimeoutString(hwnd, Native.WM_SETTEXT, IntPtr.Zero, text, Native.SMTO_ABORTIFHUNG, 1000, out _) != IntPtr.Zero;

    private static class Native
    {
        public const int WM_SETTEXT = 0x000C;
        public const int WM_GETTEXT = 0x000D;
        public const int WM_GETTEXTLENGTH = 0x000E;
        public const int WM_COMMAND = 0x0111;
        public const int EM_SETSEL = 0x00B1;
        public const int EN_CHANGE = 0x0300;
        public const uint SMTO_ABORTIFHUNG = 0x0002;
        public const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
        public const uint TOKEN_QUERY = 0x0008;
        public const int TokenElevation = 20;

        public delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr lParam);

        [DllImport("user32.dll")]
        public static extern bool EnumChildWindows(IntPtr hWndParent, EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        [DllImport("user32.dll")]
        public static extern int GetDlgCtrlID(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern IntPtr GetParent(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool IsWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

        [DllImport("user32.dll")]
        public static extern bool PostMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        public static extern IntPtr SendMessageTimeout(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam, uint flags, uint timeout, out IntPtr result);

        [DllImport("user32.dll", EntryPoint = "SendMessageTimeoutW", CharSet = CharSet.Unicode)]
        public static extern IntPtr SendMessageTimeoutText(IntPtr hWnd, int msg, IntPtr wParam, StringBuilder lParam, uint flags, uint timeout, out IntPtr result);

        [DllImport("user32.dll", EntryPoint = "SendMessageTimeoutW", CharSet = CharSet.Unicode)]
        public static extern IntPtr SendMessageTimeoutString(IntPtr hWnd, int msg, IntPtr wParam, string lParam, uint flags, uint timeout, out IntPtr result);

        [DllImport("kernel32.dll")]
        public static extern IntPtr OpenProcess(uint access, bool inheritHandle, uint processId);

        [DllImport("kernel32.dll")]
        public static extern bool CloseHandle(IntPtr handle);

        [DllImport("advapi32.dll", SetLastError = true)]
        public static extern bool OpenProcessToken(IntPtr processHandle, uint desiredAccess, out IntPtr tokenHandle);

        [DllImport("advapi32.dll", SetLastError = true)]
        public static extern bool GetTokenInformation(IntPtr tokenHandle, int infoClass, out int info, int infoLength, out int returnLength);
    }
}
