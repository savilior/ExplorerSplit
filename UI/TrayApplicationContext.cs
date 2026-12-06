using System.IO.Pipes;
using Explorer2.Configuration;
using Explorer2.Core;
using Explorer2.Interop;

namespace Explorer2.UI;

internal sealed class TrayApplicationContext : ApplicationContext
{
    public static readonly string IpcPipeName = "Explorer2_WindowIPC" + AppPaths.InstanceSuffix;
    private const int HotkeyId = 1;

    private readonly AppSettings _settings;
    private readonly SplitManager _splitManager;
    private readonly TitleBarOverlayButton _overlayButton;
    private readonly HotkeyMessageWindow _hotkeyWindow;
    private readonly NotifyIcon _notifyIcon;
    private readonly Icon _trayIcon;
    private readonly System.Windows.Forms.Timer _overlayGuardTimer;
    private readonly SynchronizationContext? _uiSyncContext;
    private readonly CancellationTokenSource _ipcCts = new();

    private readonly ToolStripMenuItem _newWindowItem;
    private readonly ToolStripMenuItem _unpairAllItem;
    private readonly ContextMenuStrip _menu;

    private readonly DialogPicker? _dialogPicker;

    private IntPtr _lastExplorerHwnd;
    private bool _isHotkeyRegistered;
    private bool _disposed;

    /// <summary>The running tray context; windows use it for their Preferences menu.</summary>
    internal static TrayApplicationContext? Current { get; private set; }

    /// <summary>Makes one preferences menu item in the caller's menu style (radio items sit in submenus).</summary>
    internal delegate ToolStripMenuItem PreferenceItemFactory(string text, EventHandler? onClick, bool isChecked, bool isRadio);

    public TrayApplicationContext(string? startupFolder = null)
    {
        Current = this;
        _uiSyncContext = SynchronizationContext.Current;
        _settings = AppSettings.Load();
        _splitManager = new SplitManager(_settings);
        _overlayButton = new TitleBarOverlayButton();
        _hotkeyWindow = new HotkeyMessageWindow();
        _trayIcon = IconFactory.CreateTrayIcon();

        _splitManager.StateChanged += RefreshOverlayAndHotkey;
        _splitManager.ForegroundWindowChanged += OnForegroundWindowChanged;
        _splitManager.TrackedExplorerMoved += OnTrackedExplorerMoved;
        _overlayButton.SplitToggleRequested += OnOverlaySplitRequested;
        _hotkeyWindow.HotkeyPressed += OnHotkeyPressed;

        _newWindowItem = new ToolStripMenuItem("New Explorer2 Window", null, (_, _) => _splitManager.OpenNewWindow());
        _unpairAllItem = new ToolStripMenuItem("Close All Windows", null, (_, _) => _splitManager.UnpairAll(closeSecondary: false));
        ToolStripMenuItem exitItem = new("Exit", null, (_, _) => ExitApplication());

        // The tray is a helper: windows and exit only. The settings are in a window's "..." > Preferences.
        _menu = new ContextMenuStrip();
        _menu.Items.AddRange([
            _newWindowItem,
            new ToolStripSeparator(),
            _unpairAllItem,
            exitItem
        ]);
        if (!AppPaths.IsDemo)
        {
            _menu.Items.Insert(1, new ToolStripMenuItem("Take the Tour", null, (_, _) => TourLauncher.Launch()));
        }
        _menu.Opening += (_, _) => SyncMenuState();

        _notifyIcon = new NotifyIcon
        {
            Icon = _trayIcon,
            Text = AppPaths.IsDemo ? "Explorer2 (demo)" : "Explorer2 — File Explorer",
            ContextMenuStrip = _menu,
            Visible = true
        };
        _notifyIcon.DoubleClick += (_, _) => _splitManager.OpenNewWindow();

        _overlayGuardTimer = new System.Windows.Forms.Timer { Interval = 200 };
        _overlayGuardTimer.Tick += (_, _) => RefreshOverlayAndHotkey();
        _overlayGuardTimer.Start();

        ExplorerReplacementManager.SetEnabled(_settings.ReplaceDefaultExplorer);
        StartupManager.MigrateLegacyEntry();

        SyncMenuState();
        RefreshOverlayAndHotkey();
        StartIpcServer();

        // Other apps' Open / Save dialogs (not for a demo instance: the installed copy does it)
        if (!AppPaths.IsDemo)
        {
            _dialogPicker = new DialogPicker(_settings, () => _splitManager.Windows, () =>
            {
                _splitManager.OpenNewWindow();
                return _splitManager.Windows.LastOrDefault();
            });
        }

        string? initialFolder = startupFolder;
        if (string.IsNullOrWhiteSpace(initialFolder))
        {
            IntPtr existingExplorer = ExplorerDetector.GetAllExplorerWindows().FirstOrDefault();
            if (existingExplorer != IntPtr.Zero)
            {
                initialFolder = ExplorerDetector.GetActiveFolderPath(existingExplorer);
            }
        }

        _splitManager.OpenNewWindow(initialFolder);
        if (_settings.ReplaceDefaultExplorer)
        {
            _splitManager.InterceptExistingExplorerWindowsIfEnabled();
        }
    }

    private void StartIpcServer()
    {
        _ = Task.Run(async () =>
        {
            while (!_ipcCts.Token.IsCancellationRequested)
            {
                try
                {
                    using NamedPipeServerStream server = new(
                        IpcPipeName,
                        PipeDirection.In,
                        NamedPipeServerStream.MaxAllowedServerInstances,
                        PipeTransmissionMode.Byte,
                        PipeOptions.Asynchronous);

                    await server.WaitForConnectionAsync(_ipcCts.Token);
                    using StreamReader reader = new(server);
                    string? folderArg = await reader.ReadLineAsync(_ipcCts.Token);

                    if (_uiSyncContext is not null)
                    {
                        _uiSyncContext.Post(_ =>
                        {
                            if (!_disposed)
                            {
                                _splitManager.OpenNewWindow(string.IsNullOrWhiteSpace(folderArg) ? null : folderArg);
                            }
                        }, null);
                    }
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch
                {
                    await Task.Delay(100, _ipcCts.Token).ConfigureAwait(false);
                }
            }
        }, _ipcCts.Token);
    }

    private void OnForegroundWindowChanged(IntPtr hwnd)
    {
        IntPtr resolvedExplorer = _splitManager.ResolveExplorerWindow(hwnd);
        if (resolvedExplorer != IntPtr.Zero)
        {
            _lastExplorerHwnd = resolvedExplorer;
        }

        UpdateContextualHotkey(resolvedExplorer);
        RefreshOverlayForWindow(resolvedExplorer);
    }

    private void OnTrackedExplorerMoved(IntPtr hwnd)
    {
        IntPtr resolvedExplorer = _splitManager.ResolveExplorerWindow(hwnd);
        if (resolvedExplorer != IntPtr.Zero)
        {
            _lastExplorerHwnd = resolvedExplorer;
        }

        RefreshOverlayForWindow(resolvedExplorer);
    }

    private void RefreshOverlayAndHotkey()
    {
        IntPtr foreground = NativeMethods.GetForegroundWindow();
        IntPtr resolvedExplorer = _splitManager.ResolveExplorerWindow(foreground);
        if (resolvedExplorer != IntPtr.Zero)
        {
            _lastExplorerHwnd = resolvedExplorer;
        }

        UpdateContextualHotkey(resolvedExplorer);
        RefreshOverlayForWindow(resolvedExplorer);
    }

    private void RefreshOverlayForWindow(IntPtr explorerHwnd)
    {
        // Demo mode leaves File Explorer's windows to the installed Explorer2
        if (_disposed || AppPaths.IsDemo)
        {
            return;
        }

        bool isExplorer = explorerHwnd != IntPtr.Zero && ExplorerDetector.IsExplorerWindow(explorerHwnd);
        bool isSplit = isExplorer && _splitManager.IsPaired(explorerHwnd);
        _overlayButton.UpdatePosition(explorerHwnd, isSplit, _settings.ShowTitleBarButton);
    }

    private void UpdateContextualHotkey(IntPtr explorerHwnd)
    {
        if (_disposed || AppPaths.IsDemo)
        {
            return;
        }

        bool shouldRegister = explorerHwnd != IntPtr.Zero;
        if (shouldRegister && !_isHotkeyRegistered)
        {
            _isHotkeyRegistered = NativeMethods.RegisterHotKey(
                _hotkeyWindow.Handle,
                HotkeyId,
                _settings.HotkeyModifiers | NativeMethods.MOD_NOREPEAT,
                (uint)_settings.HotkeyKey);
        }
        else if (!shouldRegister && _isHotkeyRegistered)
        {
            NativeMethods.UnregisterHotKey(_hotkeyWindow.Handle, HotkeyId);
            _isHotkeyRegistered = false;
        }
    }

    private void ReapplyHotkeyRegistration()
    {
        if (_isHotkeyRegistered)
        {
            NativeMethods.UnregisterHotKey(_hotkeyWindow.Handle, HotkeyId);
            _isHotkeyRegistered = false;
        }

        IntPtr resolvedExplorer = _splitManager.ResolveExplorerWindow(NativeMethods.GetForegroundWindow());
        UpdateContextualHotkey(resolvedExplorer);
    }

    private void OnHotkeyPressed()
    {
        IntPtr resolvedExplorer = _splitManager.ResolveExplorerWindow(NativeMethods.GetForegroundWindow());
        if (resolvedExplorer != IntPtr.Zero)
        {
            _ = _splitManager.ToggleSplitAsync(resolvedExplorer);
        }
    }

    private void OnOverlaySplitRequested(IntPtr explorerHwnd)
    {
        if (ExplorerDetector.IsExplorerWindow(explorerHwnd))
        {
            _ = _splitManager.ToggleSplitAsync(explorerHwnd);
        }
    }

    private void OnToggleReplaceDefaultExplorer(object? sender, EventArgs e)
    {
        if (AppPaths.IsDemo)
        {
            return; // a demo instance must not take over File Explorer
        }

        _settings.ReplaceDefaultExplorer = !_settings.ReplaceDefaultExplorer;
        _settings.Save();

        ExplorerReplacementManager.SetEnabled(_settings.ReplaceDefaultExplorer);
        _splitManager.UpdateWinEHook();

        if (_settings.ReplaceDefaultExplorer)
        {
            _overlayButton.HideOverlay();
            _splitManager.InterceptExistingExplorerWindowsIfEnabled();
        }

        SyncMenuState();
        RefreshOverlayAndHotkey();
    }

    private void OnToggleDefaultSplitMode(object? sender, EventArgs e)
    {
        _settings.DefaultStartInSplitMode = !_settings.DefaultStartInSplitMode;
        _settings.Save();
        SyncMenuState();
    }

    private void OnToggleGlobalDetailsAndNoGroup(object? sender, EventArgs e)
    {
        _settings.EnforceGlobalDetailsAndNoGroup = !AppSettings.GlobalDetailsAndNoGroupEnabled;
        _settings.Save();
        SyncMenuState();
    }

    private void OnToggleTitleBarButton(object? sender, EventArgs e)
    {
        _settings.ShowTitleBarButton = !_settings.ShowTitleBarButton;
        _settings.Save();
        RefreshOverlayAndHotkey();
    }

    /// <summary>F5/F6 ask for the destination (on) or go straight to the other pane (off).</summary>
    /// <summary>The bunny on each window's edge; shown or removed at once.</summary>
    private void OnToggleBunny(object? sender, EventArgs e)
    {
        _settings.BunnyCompanion = !_settings.BunnyCompanion;
        _settings.Save();
        foreach (DualPaneExplorerForm form in _splitManager.Windows)
        {
            form.SetBunny(_settings.BunnyCompanion);
        }
    }

    private void OnToggleFileDialogs(object? sender, EventArgs e)
    {
        _settings.UseForFileDialogs = !_settings.UseForFileDialogs;
        _settings.Save();
    }

    private void RemoveFileDialogExclusion(string exe)
    {
        _settings.FileDialogExcludedApps.RemoveAll(e => e.Equals(exe, StringComparison.OrdinalIgnoreCase));
        _settings.Save();
    }

    private void OnToggleAskCopyMove(object? sender, EventArgs e)
    {
        _settings.AskBeforeCopyMove = !_settings.AskBeforeCopyMove;
        _settings.Save();
        SyncMenuState();
    }

    /// <summary>
    /// Favorites (on) or the native Quick access pins (off) in the navigation pane. Like the theme, open
    /// windows are reopened in place to show it.
    /// </summary>
    private void OnToggleFavorites(object? sender, EventArgs e)
    {
        _settings.FavoritesSection = !_settings.FavoritesSection;
        _settings.Save();
        SyncMenuState();
        ReopenWindowsSoon();
    }

    private void OnConfigureTopSection(object? sender, EventArgs e)
    {
        using TopSectionDialog dialog = new();
        if (dialog.ShowDialog() == DialogResult.OK)
        {
            TopSection.SetHidden(dialog.HiddenIds);
        }
    }

    private void OnConfigureHotkey(object? sender, EventArgs e)
    {
        using HotkeyConfigDialog dialog = new(_settings.HotkeyModifiers, _settings.HotkeyKey);
        if (dialog.ShowDialog() == DialogResult.OK)
        {
            _settings.HotkeyModifiers = dialog.SelectedModifiers;
            _settings.HotkeyKey = dialog.SelectedKey;
            _settings.Save();
            ReapplyHotkeyRegistration();
            SyncMenuState();
        }
    }

    private void SetRightPaneMode(RightPanePathMode mode)
    {
        _settings.DefaultRightPaneMode = mode;
        _settings.Save();
        SyncMenuState();
    }

    private void OnSelectCustomRightPanePath(object? sender, EventArgs e)
    {
        using FolderBrowserDialog dialog = new()
        {
            Description = "Select the default folder for the Right pane when opening Split View:",
            UseDescriptionForTitle = true,
            SelectedPath = Directory.Exists(_settings.CustomRightPanePath)
                ? _settings.CustomRightPanePath
                : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)
        };

        if (dialog.ShowDialog() == DialogResult.OK && !string.IsNullOrWhiteSpace(dialog.SelectedPath))
        {
            _settings.CustomRightPanePath = dialog.SelectedPath;
            _settings.DefaultRightPaneMode = RightPanePathMode.Custom;
            _settings.Save();
            SyncMenuState();
        }
    }

    /// <summary>
    /// Colors are set when a window is built, so open windows are reopened in place to show the theme.
    /// </summary>
    internal void SetTheme(ThemeMode mode)
    {
        if (_settings.Theme == mode && _settings.ColorTheme is null)
        {
            return;
        }

        _settings.Theme = mode;
        _settings.ColorTheme = null;
        _settings.Save();
        AppTheme.Mode = mode;
        AppTheme.ColorTheme = null;
        AppTheme.ApplyToProcess();
        SyncMenuState();
        ReopenWindowsSoon();
    }

    /// <summary>The pattern engraved into the title bar; shown at once in every open window.</summary>
    internal void SetTitleOrnament(string name)
    {
        string? value = name == TitleOrnament.None ? null : name;
        _settings.TitleOrnament = value;
        _settings.Save();
        AppTheme.TitleOrnament = value;
        foreach (DualPaneExplorerForm form in _splitManager.Windows)
        {
            form.RepaintTitleBar();
        }
    }

    /// <summary>A color theme (Preferences > Theme): Explorer2's own parts take its colors.</summary>
    internal void SetColorTheme(string name) => SetColorTheme(name, force: false);

    private void SetColorTheme(string name, bool force)
    {
        if (_settings.ColorTheme == name && !force)
        {
            return;
        }

        _settings.ColorTheme = name;
        _settings.Save();
        AppTheme.ColorTheme = name;
        AppTheme.ApplyToProcess();
        SyncMenuState();
        ReopenWindowsSoon();
    }

    private ThemeEditorForm? _themeEditor;

    /// <summary>Preferences > Theme > Customize...: one editor at a time, starting from the current theme.</summary>
    private void OpenThemeEditor()
    {
        if (_themeEditor is { IsDisposed: false })
        {
            _themeEditor.Activate();
            return;
        }

        // Not owned by a window: Apply reopens the windows, which would close an owned editor
        _themeEditor = new ThemeEditorForm(ThemePalette.Current, SaveUserTheme, DeleteUserTheme);
        _themeEditor.FormClosed += (_, _) => _themeEditor = null;
        _themeEditor.Show();
    }

    /// <summary>Stores a theme from the editor (replacing one of that name) and switches to it.</summary>
    private void SaveUserTheme(ThemePalette theme)
    {
        List<string> codes = ThemePalette.CustomThemeCodes;
        codes.RemoveAll(code => ThemePalette.TryParseCode(code, out ThemePalette? old) && old.Name == theme.Name);
        codes.Add(theme.ToCode());
        _settings.CustomThemes = codes;
        _settings.Save();
        SetColorTheme(theme.Name, force: true);
    }

    /// <summary>
    /// Deletes the user's theme of that name; for a built-in theme that resets its colors. If it was
    /// in use, the windows show the reset colors, or Light / Dark after a delete.
    /// </summary>
    private void DeleteUserTheme(string name)
    {
        List<string> codes = ThemePalette.CustomThemeCodes;
        codes.RemoveAll(code => ThemePalette.TryParseCode(code, out ThemePalette? old) && old.Name == name);
        _settings.CustomThemes = codes;
        if (_settings.ColorTheme == name)
        {
            if (ThemePalette.IsBuiltInName(name))
            {
                SetColorTheme(name, force: true);
                return;
            }

            SetTheme(_settings.Theme); // back to Light / Dark as before the color theme
            return;
        }

        _settings.Save();
    }

    /// <summary>
    /// Reopens the open windows in place so a change applied when a window is built shows at once.
    /// Posted, because the change may come from a menu of one of those windows.
    /// </summary>
    private void ReopenWindowsSoon()
    {
        if (_uiSyncContext is null)
        {
            _splitManager.ReopenAllWindows();
            return;
        }

        _uiSyncContext.Post(_ =>
        {
            if (!_disposed)
            {
                _splitManager.ReopenAllWindows();
            }
        }, null);
    }

    private void OnToggleStartup(object? sender, EventArgs e)
    {
        bool targetState = !StartupManager.IsEnabled();
        StartupManager.SetEnabled(targetState);
        SyncMenuState();
    }

    /// <summary>
    /// The preferences, made fresh with their current state, for a window's "..." > Preferences.
    /// </summary>
    internal List<ToolStripItem> CreatePreferenceItems(PreferenceItemFactory make)
    {
        RightPanePathMode mode = _settings.DefaultRightPaneMode;
        string customText = string.IsNullOrWhiteSpace(_settings.CustomRightPanePath)
            ? "Custom..."
            : $"Custom ({_settings.CustomRightPanePath})...";
        ToolStripMenuItem rightPaneMenu = make("Default Right-Pane Path", null, false, false);
        rightPaneMenu.DropDownItems.AddRange([
            make("Same as Left", (_, _) => SetRightPaneMode(RightPanePathMode.SameAsLeft), mode == RightPanePathMode.SameAsLeft, true),
            make("Home", (_, _) => SetRightPaneMode(RightPanePathMode.Home), mode == RightPanePathMode.Home, true),
            make(customText, OnSelectCustomRightPanePath, mode == RightPanePathMode.Custom, true)
        ]);

        bool plain = ThemePalette.Find(_settings.ColorTheme) is null;
        ToolStripMenuItem themeMenu = make("Theme", null, false, false);
        themeMenu.DropDownItems.AddRange([
            make("Use Windows Setting", (_, _) => SetTheme(ThemeMode.System), plain && _settings.Theme == ThemeMode.System, true),
            make("Light", (_, _) => SetTheme(ThemeMode.Light), plain && _settings.Theme == ThemeMode.Light, true),
            make("Dark", (_, _) => SetTheme(ThemeMode.Dark), plain && _settings.Theme == ThemeMode.Dark, true),
            new ToolStripSeparator()
        ]);

        // Optional color themes (the file list and navigation tree stay Windows' light or dark), the
        // built-in ones first, then the user's own
        bool userThemes = false;
        foreach (ThemePalette palette in ThemePalette.ColorThemes)
        {
            string name = palette.Name;
            if (!userThemes && !ThemePalette.IsBuiltInName(name))
            {
                userThemes = true;
                themeMenu.DropDownItems.Add(new ToolStripSeparator());
            }

            themeMenu.DropDownItems.Add(make(name, (_, _) => SetColorTheme(name), _settings.ColorTheme == name, true));
        }

        themeMenu.DropDownItems.Add(new ToolStripSeparator());
        themeMenu.DropDownItems.Add(make("Customize...", (_, _) => OpenThemeEditor(), false, false));

        string ornament = _settings.TitleOrnament ?? TitleOrnament.None;
        ToolStripMenuItem ornamentMenu = make("Title Bar Ornament", null, false, false);
        foreach (string name in TitleOrnament.Names)
        {
            ornamentMenu.DropDownItems.Add(make(name, (_, _) => SetTitleOrnament(name), ornament == name, true));
        }

        // Open / Save dialogs: the automatic mode, and the apps left to their normal dialog (a click
        // takes one off the list)
        ToolStripMenuItem dialogMenu = make("Open / Save Dialogs", null, false, false);
        dialogMenu.DropDownItems.Add(make("Use Explorer2 for Open/Save Dialogs", OnToggleFileDialogs, _settings.UseForFileDialogs, false));
        dialogMenu.DropDownItems.Add(new ToolStripSeparator());
        if (_settings.FileDialogExcludedApps.Count == 0)
        {
            ToolStripMenuItem none = make("No apps use the normal dialog", null, false, false);
            none.Enabled = false;
            dialogMenu.DropDownItems.Add(none);
        }
        else
        {
            ToolStripMenuItem heading = make("Always the normal dialog for (click to remove):", null, false, false);
            heading.Enabled = false;
            dialogMenu.DropDownItems.Add(heading);
            foreach (string exe in _settings.FileDialogExcludedApps.ToList())
            {
                dialogMenu.DropDownItems.Add(make(exe, (_, _) => RemoveFileDialogExclusion(exe), true, false));
            }
        }

        ToolStripMenuItem hint = make("Ctrl+E in any Open/Save dialog brings Explorer2", null, false, false);
        hint.Enabled = false;
        dialogMenu.DropDownItems.Add(new ToolStripSeparator());
        dialogMenu.DropDownItems.Add(hint);

        return [
            make("Replace Default File Explorer", OnToggleReplaceDefaultExplorer, _settings.ReplaceDefaultExplorer, false),
            dialogMenu,
            make("Start in Split Mode by Default", OnToggleDefaultSplitMode, _settings.DefaultStartInSplitMode, false),
            make("Always Use Details View & Group: None", OnToggleGlobalDetailsAndNoGroup, AppSettings.GlobalDetailsAndNoGroupEnabled, false),
            make("Enable Title Bar Toggle Button", OnToggleTitleBarButton, _settings.ShowTitleBarButton, false),
            make("Favorites in Navigation Pane", OnToggleFavorites, _settings.FavoritesSection, false),
            make("Navigation Pane Top Section...", OnConfigureTopSection, false, false),
            make("Ask Before F5 Copy / F6 Move", OnToggleAskCopyMove, _settings.AskBeforeCopyMove, false),
            make($"Configure Hotkey ({_settings.FormatHotkey()})...", OnConfigureHotkey, false, false),
            rightPaneMenu,
            themeMenu,
            ornamentMenu,
            make("Bunny Companion", OnToggleBunny, _settings.BunnyCompanion, false),
            make("Run at Windows Startup", OnToggleStartup, StartupManager.IsEnabled(), false)
        ];
    }

    private void SyncMenuState()
    {
        int winCount = _splitManager.ActivePairCount;
        _unpairAllItem.Enabled = winCount > 0;
        _unpairAllItem.Text = winCount > 0 ? $"Close All Windows ({winCount})" : "Close All Windows";
    }

    /// <summary>The open Explorer2 windows, oldest first.</summary>
    internal IReadOnlyList<DualPaneExplorerForm> Windows => _splitManager.Windows;

    internal ThemeMode Theme => _settings.Theme;

    internal void ExitApplication()
    {
        Dispose(true);
        ExitThread();
    }

    protected override void Dispose(bool disposing)
    {
        if (_disposed)
        {
            base.Dispose(disposing);
            return;
        }

        _disposed = true;
        if (Current == this)
        {
            Current = null;
        }

        if (disposing)
        {
            _ipcCts.Cancel();
            _ipcCts.Dispose();

            _overlayGuardTimer.Stop();
            _overlayGuardTimer.Dispose();

            if (_isHotkeyRegistered)
            {
                NativeMethods.UnregisterHotKey(_hotkeyWindow.Handle, HotkeyId);
                _isHotkeyRegistered = false;
            }

            _dialogPicker?.Dispose();
            _splitManager.Dispose();
            _overlayButton.Dispose();
            _hotkeyWindow.Dispose();

            _notifyIcon.Visible = false;
            _notifyIcon.Dispose();
            _trayIcon.Dispose();
        }

        base.Dispose(disposing);
    }

    private sealed class HotkeyMessageWindow : NativeWindow, IDisposable
    {
        public event Action? HotkeyPressed;

        public HotkeyMessageWindow()
        {
            CreateHandle(new CreateParams());
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == NativeMethods.WM_HOTKEY && m.WParam.ToInt32() == HotkeyId)
            {
                HotkeyPressed?.Invoke();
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
}
