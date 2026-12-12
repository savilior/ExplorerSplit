using System.Diagnostics;
using System.Media;
using Explorer2.Core;
using Explorer2.Interop;

namespace Explorer2.UI;

/// <summary>
/// Total Commander style pane behaviour. In both modes Space / Insert toggle the focused item's
/// selection and move down, Num * inverts the selection, and cursor keys keep the marks. In split
/// mode also F3 View, F4 Edit, F5 Copy, F6 Move, F7 New Folder, F8 Delete (also as buttons in the
/// status bar). Backspace goes up one folder in both modes.
/// </summary>
internal sealed partial class DualPaneExplorerForm
{
    private void ApplyCommanderMode()
    {
        _functionKeyBar.SetSplitMode(_isSplitEnabled);
        _functionKeyBar.Visible = true;
        LayoutFunctionKeyBar();
        _leftFilesPane.ShowActionStrip(_isSplitEnabled);
        _rightFilesPane.ShowActionStrip(_isSplitEnabled);

        // In split mode each pane has its own address, search, navigation and command buttons, so
        // the window's address row and command bar go; Split and Preview move into the title bar,
        // next to the gear
        _topNavRow.Visible = !_isSplitEnabled;
        _topNavDivider.Visible = !_isSplitEnabled;
        _commandBarRow.Visible = !_isSplitEnabled;
        _commandBottomBorder.Visible = !_isSplitEnabled;
        if (_isSplitEnabled && _topRow.IsEditingAddress)
        {
            _topRow.ExitAddressEditMode();
        }

        PlaceWindowCommands();
        PlaceSearchButtons();
        _titleTabBar.Invalidate();
    }

    /// <summary>Height of a pane's action strip.</summary>
    private const int PaneActionStripHeight = 30;

    // Each pane's action strip, and its New / Sort / View buttons (shown without labels when narrow)
    private readonly Dictionary<TabbedExplorerPane, FlowLayoutPanel> _paneStrips = new();
    private readonly Dictionary<TabbedExplorerPane, (Control New, Control Sort, Control View)> _paneDropdowns = new();

    // Where Search options / Close search sit in the window's command bar (after View)
    private int _searchButtonsHomeIndex;

    /// <summary>
    /// Puts Split and Preview in the title bar after the gear (split mode) or back at the right end
    /// of the window's command bar.
    /// </summary>
    private void PlaceWindowCommands()
    {
        if (_isSplitEnabled)
        {
            if (_splitBtn.Parent != _titleTabBar)
            {
                _titleTabBar.Controls.AddRange([_splitBtn, _previewBtn]);
            }
        }
        else if (_splitBtn.Parent != _rightCommandFlow)
        {
            _rightCommandFlow.Controls.AddRange([_splitBtn, _previewBtn]);
        }

        LayoutTitleBarCommands();
    }

    /// <summary>Left edge of the title bar's buttons (gear, and Split, Preview in split mode).</summary>
    private int TitleBarCommandsLeft => _gearBtn is { Parent: not null } gear ? gear.Left - 6 : int.MaxValue;

    /// <summary>Lines up the gear (and in split mode Split and Preview after it) right before Minimize.</summary>
    private void LayoutTitleBarCommands()
    {
        if (_gearBtn is null)
        {
            return;
        }

        const int captionButtonsWidth = 46 * 3;
        int x = _titleTabBar.Width - captionButtonsWidth - 8;
        Control[] buttons = _splitBtn.Parent == _titleTabBar
            ? [_previewBtn, _splitBtn, _gearBtn]
            : [_gearBtn];
        foreach (Control button in buttons)
        {
            x -= button.Width;
            button.Location = new Point(x, (_titleTabBar.Height - 1 - button.Height) / 2);
            x -= 2;
        }
    }

    /// <summary>
    /// Search options / Close search (shown while searching): in the window's command bar, or in
    /// split mode on the selected pane's strip, compact (icon only, with tooltips).
    /// </summary>
    private void PlaceSearchButtons()
    {
        if (_isSplitEnabled && _paneStrips.TryGetValue(_selectedPane, out FlowLayoutPanel? strip))
        {
            if (_searchOptionsBtn.Parent != strip)
            {
                strip.Controls.AddRange([_searchOptionsBtn, _closeSearchBtn]);
                _searchOptionsBtn.Size = new Size(CompactDropdownWidth, PaneActionStripHeight - 3);
                _closeSearchBtn.Size = new Size(32, PaneActionStripHeight - 3);
                _toolTip.SetToolTip(_searchOptionsBtn, "Search options");
                FitPaneStrip(_selectedPane);
            }
        }
        else if (!_isSplitEnabled && _searchOptionsBtn.Parent != _leftCommandFlow)
        {
            _searchOptionsBtn.Size = new Size(132, 32);
            _closeSearchBtn.Size = new Size(112, 32);
            _toolTip.SetToolTip(_searchOptionsBtn, null);
            _leftCommandFlow.Controls.AddRange([_searchOptionsBtn, _closeSearchBtn]);
            _leftCommandFlow.Controls.SetChildIndex(_searchOptionsBtn, _searchButtonsHomeIndex);
            _leftCommandFlow.Controls.SetChildIndex(_closeSearchBtn, _searchButtonsHomeIndex + 1);
        }
    }

    /// <summary>
    /// Shows New, Sort and View with their labels when the pane is wide enough for the whole strip,
    /// otherwise as icon + chevron only, so the buttons on the right stay visible.
    /// </summary>
    private void FitPaneStrip(TabbedExplorerPane pane)
    {
        if (!_paneStrips.TryGetValue(pane, out FlowLayoutPanel? strip) ||
            !_paneDropdowns.TryGetValue(pane, out var dropdowns))
        {
            return;
        }

        const int newWide = 74, sortWide = 72, viewWide = 74;
        int otherWidth = 0;
        foreach (Control c in strip.Controls)
        {
            if (c.Visible && c != dropdowns.New && c != dropdowns.Sort && c != dropdowns.View)
            {
                otherWidth += c.Width + c.Margin.Horizontal;
            }
        }

        // Sort and View lose their labels first, New last
        int available = strip.ClientSize.Width - otherWidth - strip.Padding.Horizontal - 3 * 2;
        bool sortViewCompact = newWide + sortWide + viewWide > available;
        bool newCompact = newWide + 2 * CompactDropdownWidth > available;
        dropdowns.New.Width = newCompact ? CompactDropdownWidth : newWide;
        dropdowns.Sort.Width = sortViewCompact ? CompactDropdownWidth : sortWide;
        dropdowns.View.Width = sortViewCompact ? CompactDropdownWidth : viewWide;
    }

    /// <summary>A split pane's own address bar and search box (acting on that pane only).</summary>
    private AddressSearchRow CreatePaneAddressRow(TabbedExplorerPane pane) =>
        new(this, () => pane, () => SetSelectedPane(pane, moveTreeHighlight: false),
            height: 38, padding: new Padding(6, 5, 6, 5), maxSearchWidth: 150);

    /// <summary>
    /// What a pane shows above its file list in split mode: its address + search row, then a strip
    /// with New | Back, Forward, Up, Refresh | Cut, Copy, Paste, Rename, Share, Delete | Sort, View | See more for that pane
    /// (a click also makes it the active pane), so the commands are close to the files they act on.
    /// </summary>
    private void AddPaneActionStrip(TabbedExplorerPane pane, AddressSearchRow row)
    {
        FlowLayoutPanel strip = new()
        {
            Dock = DockStyle.Top,
            Height = PaneActionStripHeight,
            WrapContents = false,
            Margin = Padding.Empty,
            Padding = new Padding(4, 1, 0, 0),
            BackColor = _commandBarBg, // the command bar's color, as the row of icons above it
            AccessibleName = $"{(pane == _leftFilesPane ? "Left" : "Right")} pane commands",
            AccessibleRole = AccessibleRole.ToolBar
        };

        // A divider line between the strip and the column headers below it
        strip.Paint += (_, e) =>
        {
            using Pen divider = new(_borderColor);
            e.Graphics.DrawLine(divider, 0, strip.Height - 1, strip.Width, strip.Height - 1);
        };
        strip.Resize += (_, _) => strip.Invalidate();

        // refocus: put focus back on the file list afterwards (not for Rename, whose name box has it)
        Control Add(string tooltip, Action<Graphics, Rectangle, Color> icon, Action<ExplorerTabInstance> run, bool refocus = true)
        {
            Control button = CreateVectorIconButton(tooltip, 28, PaneActionStripHeight - 3, icon, () =>
            {
                SetSelectedPane(pane, moveTreeHighlight: false);
                if (pane.ActiveTab is { } tab)
                {
                    if (refocus)
                    {
                        tab.FocusFileListView();
                    }

                    run(tab);
                }
            });
            button.Margin = new Padding(0, 0, 2, 0);
            strip.Controls.Add(button);
            return button;
        }

        void AddSeparator()
        {
            Control sep = CreateVerticalCommandSeparator();
            sep.Size = new Size(1, 18);
            sep.Margin = new Padding(5, 5, 7, 0);
            strip.Controls.Add(sep);
        }

        Control newBtn = CreateCommandBarDropdownButton("New", 74, DrawNewPlusCircleIcon, anchor =>
        {
            SetSelectedPane(pane, moveTreeHighlight: false);
            ShowNewMenu(anchor);
        });
        newBtn.Height = PaneActionStripHeight - 3;
        newBtn.Margin = new Padding(0, 0, 2, 0);
        _toolTip.SetToolTip(newBtn, "Create a new item");
        strip.Controls.Add(newBtn);
        AddSeparator();

        Add("Back (Alt+Left)", DrawBackIcon, tab => tab.NavigateRelative(ShellBrowserInterop.SBSP_NAVIGATEBACK));
        Add("Forward (Alt+Right)", DrawForwardIcon, tab => tab.NavigateRelative(ShellBrowserInterop.SBSP_NAVIGATEFORWARD));
        Add("Up one level (Alt+Up)", DrawUpIcon, tab => tab.NavigateRelative(ShellBrowserInterop.SBSP_PARENT));
        Add("Refresh (F5)", DrawRefreshIcon, tab => tab.RefreshView());
        AddSeparator();

        Add("Cut (Ctrl+X)", DrawCutScissorsIcon, tab => tab.CutSelection());
        Add("Copy (Ctrl+C)", DrawCopyPagesIcon, tab => tab.InvokeShellVerb("copy"));
        Add("Paste (Ctrl+V)", DrawPasteClipboardIcon, tab => tab.InvokeShellVerb("paste", onBackground: true));
        Add("Rename (F2)", DrawRenameBoxIcon, tab => tab.RenameSelectedItem(), refocus: false);
        Control? share = null;
        share = Add("Share", DrawShareArrowIcon, _ => ShareOrCopyActiveSelection(share!), refocus: false);
        Add("Delete (Del)", DrawTrashCanIcon, tab => tab.InvokeShellVerb("delete"));
        AddSeparator();

        Control AddDropdown(string label, int width, Action<Graphics, Rectangle, Color> icon, Action<Control> open)
        {
            Control button = CreateCommandBarDropdownButton(label, width, icon, anchor =>
            {
                SetSelectedPane(pane, moveTreeHighlight: false);
                open(anchor);
            });
            button.Height = PaneActionStripHeight - 3;
            button.Margin = new Padding(0, 0, 2, 0);
            _toolTip.SetToolTip(button, label);
            strip.Controls.Add(button);
            return button;
        }

        Control sortBtn = AddDropdown("Sort", 72, DrawSortArrowsIcon, ShowSortMenu);
        Control viewBtn = AddDropdown("View", 74, DrawViewLinesIcon, ShowViewMenu);
        AddSeparator();

        // The pane's own "See more" menu (Undo, selection, Properties ...)
        Control? moreBtn = null;
        moreBtn = CreateVectorIconButton("See more", 28, PaneActionStripHeight - 3, DrawMoreDotsIcon, () =>
        {
            SetSelectedPane(pane, moveTreeHighlight: false);
            ShowMoreMenu(moreBtn!);
        });
        moreBtn.Margin = new Padding(0, 0, 2, 0);
        strip.Controls.Add(moreBtn);

        _paneStrips[pane] = strip;
        _paneDropdowns[pane] = (newBtn, sortBtn, viewBtn);
        strip.Resize += (_, _) => FitPaneStrip(pane);

        // The address row on top, the strip under it
        Panel header = new()
        {
            Height = row.Root.Height + strip.Height,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
            BackColor = _surfaceBg
        };
        header.Controls.Add(strip);
        header.Controls.Add(row.Root);
        pane.SetActionStrip(header);
    }

    /// <summary>
    /// A folder you just entered (from the file list, the navigation pane or the address bar) gets
    /// the cursor on its first item, so Enter / Space / arrows work immediately, in both modes
    /// (going up, back or forward keeps the shell's own selection).
    /// </summary>
    private void OnActiveTabNavigated(TabbedExplorerPane pane, ExplorerTabInstance tab)
    {
        // Not for search results, and not while the user is typing in the search / address box:
        // putting the cursor on an item would pull keyboard focus out of the text box.
        if (!tab.LastNavigationRestoresSelection && !tab.IsShowingSearch &&
            !IsTextEditControlFocused(NativeMethods.GetFocus()))
        {
            tab.SelectFirstItemWhenReady();
        }
    }

    // Native window that had keyboard focus when this window was deactivated.
    private IntPtr _focusBeforeDeactivate;

    protected override void OnDeactivate(EventArgs e)
    {
        // WM_ACTIVATE(inactive) arrives before WM_KILLFOCUS, so focus is still ours here.
        IntPtr focused = NativeMethods.GetFocus();
        _focusBeforeDeactivate = focused != IntPtr.Zero && IsHandleCreated && NativeMethods.IsChild(Handle, focused)
            ? focused
            : IntPtr.Zero;
        base.OnDeactivate(e);
    }

    protected override void OnActivated(EventArgs e)
    {
        base.OnActivated(e);

        // WinForms restores focus to its own last ActiveControl, which for the native file list is
        // the pane divider (SplitContainer). Put focus back where it really was — normally the
        // active tab's file list — after WinForms has finished.
        IntPtr previous = _focusBeforeDeactivate;
        BeginInvoke(() =>
        {
            if (IsDisposed || Form.ActiveForm != this)
            {
                return;
            }

            if (previous != IntPtr.Zero && NativeMethods.IsWindow(previous) && NativeMethods.IsChild(Handle, previous))
            {
                NativeMethods.SetFocus(previous);
            }
            else if (ActiveControl is not TextBoxBase)
            {
                _selectedPane?.ActiveTab?.FocusFileListView();
            }
        });
    }

    /// <summary>
    /// The split toggle hotkey (configurable from the tray menu, Ctrl+Shift+S by default) handled
    /// inside the window, so it also works for windows not managed by the tray process.
    /// </summary>
    private static bool IsSplitToggleHotkey(Keys keyCode, Keys modifiers)
    {
        if (modifiers == Keys.None || keyCode is Keys.ShiftKey or Keys.ControlKey or Keys.Menu)
        {
            return false;
        }

        Configuration.AppSettings settings = Configuration.AppSettings.Load();
        uint mods = 0;
        if ((modifiers & Keys.Control) != 0) mods |= NativeMethods.MOD_CONTROL;
        if ((modifiers & Keys.Alt) != 0) mods |= NativeMethods.MOD_ALT;
        if ((modifiers & Keys.Shift) != 0) mods |= NativeMethods.MOD_SHIFT;

        uint wanted = settings.HotkeyModifiers & (NativeMethods.MOD_CONTROL | NativeMethods.MOD_ALT | NativeMethods.MOD_SHIFT);
        return keyCode == settings.HotkeyKey && mods == wanted && (settings.HotkeyModifiers & NativeMethods.MOD_WIN) == 0;
    }

    /// <summary>
    /// Centers the function key buttons in the status bar, keeping clear of the item counts on the
    /// left and the view buttons on the right.
    /// </summary>
    private void LayoutFunctionKeyBar()
    {
        if (!_functionKeyBar.Visible || _statusBarPanel.Width <= 0)
        {
            return;
        }

        int height = Math.Max(16, _statusBarPanel.Height - 4);
        int width = _functionKeyBar.PreferredBarWidth;
        int minLeft = _statusLeftContentRight + 12;
        int maxRight = (_statusDetailsBtnBounds.Width > 0 ? _statusDetailsBtnBounds.Left : _statusBarPanel.Width - 70) - 12;

        int x = Math.Max(minLeft, (_statusBarPanel.Width - width) / 2);
        int available = Math.Max(0, maxRight - x);
        Rectangle bounds = new(x, (_statusBarPanel.Height - height) / 2 + 1, Math.Min(width, available), height);

        if (_functionKeyBar.Bounds != bounds)
        {
            _functionKeyBar.Bounds = bounds;
        }
    }

    /// <summary>Called by <see cref="CommanderKeyClaim"/>: should this window take a plain F6 press?</summary>
    internal bool WantsClaimedF6() =>
        _isSplitEnabled && !IsTextEditControlFocused(NativeMethods.GetFocus());

    /// <summary>F6 delivered by <see cref="CommanderKeyClaim"/> (it never reaches the message loop).</summary>
    internal void OnClaimedF6()
    {
        if (!IsDisposed && _isSplitEnabled)
        {
            RunCommanderFunctionKey(Keys.F6, Keys.None);
        }
    }

    private TabbedExplorerPane OtherPane(TabbedExplorerPane pane) =>
        pane == _leftFilesPane ? _rightFilesPane : _leftFilesPane;

    /// <summary>Handles a key press in split mode. Returns true when the key was consumed.</summary>
    private bool HandleCommanderKey(IntPtr hwnd, Keys keyCode, Keys modifiers)
    {
        TabbedExplorerPane pane = _selectedPane;
        ExplorerTabInstance? tab = pane.ActiveTab;
        if (tab is null)
        {
            return false;
        }

        // Function keys (split mode only) work wherever focus is in the window (except text fields).
        if (_isSplitEnabled && modifiers == Keys.None && keyCode is >= Keys.F3 and <= Keys.F8)
        {
            RunCommanderFunctionKey(keyCode, modifiers);
            return true;
        }

        // Normal mode: F7 and F8 too (File Explorer gives them no meaning); F3 and F4 keep File
        // Explorer's search and address bar, their buttons still run View and Edit.
        if (!_isSplitEnabled && modifiers == Keys.None && keyCode is Keys.F7 or Keys.F8)
        {
            RunCommanderFunctionKey(keyCode, modifiers);
            return true;
        }

        if (_isSplitEnabled && modifiers == Keys.Shift && keyCode == Keys.F3)
        {
            CommanderOpenWithDefaultApp(tab);
            return true;
        }

        if (_isSplitEnabled && modifiers == Keys.Shift && keyCode == Keys.F6)
        {
            tab.InvokeShellVerb("rename");
            return true;
        }

        // Marking keys below work in both modes, in the file list only.

        bool inFileList = pane.IsHandleCreated && NativeMethods.IsChild(pane.Handle, hwnd);
        if (!inFileList)
        {
            return false;
        }

        if (modifiers == Keys.None && keyCode is Keys.Space or Keys.Insert)
        {
            ToggleSelectionAndAdvance(tab);
            return true;
        }

        if (modifiers == Keys.None && keyCode == Keys.Multiply)
        {
            tab.InvertSelection();
            return true;
        }

        // Total Commander: once items are marked, cursor keys move only the cursor and keep the
        // marks (the shell view would otherwise select the item under the cursor and drop the rest).
        if (modifiers == Keys.None &&
            keyCode is Keys.Up or Keys.Down or Keys.PageUp or Keys.PageDown or Keys.Home or Keys.End &&
            tab.HasCommanderMarks)
        {
            int steps = keyCode switch
            {
                Keys.Up => -1,
                Keys.Down => 1,
                Keys.PageUp => -tab.EstimatedPageRows,
                Keys.PageDown => tab.EstimatedPageRows,
                Keys.Home => int.MinValue,
                _ => int.MaxValue
            };
            tab.MoveCursorKeepingMarks(steps);
            return true;
        }

        return false;
    }

    private static void ToggleSelectionAndAdvance(ExplorerTabInstance tab) =>
        tab.ToggleFocusedSelectionAndAdvance();

    private void RunCommanderFunctionKey(Keys key, Keys modifiers)
    {
        ExplorerTabInstance? tab = _selectedPane.ActiveTab;
        if (tab is null)
        {
            return;
        }

        switch (key)
        {
            case Keys.F3:
                CommanderView(tab);
                break;
            case Keys.F4:
                CommanderEdit(tab);
                break;
            case Keys.F5:
                CommanderTransfer(tab, FileTransfer.Operation.Copy);
                break;
            case Keys.F6:
                CommanderTransfer(tab, FileTransfer.Operation.Move);
                break;
            case Keys.F7:
                CommanderNewFolder(tab);
                break;
            case Keys.F8:
                if (tab.GetSelectedItemCount() > 0)
                {
                    tab.InvokeShellVerb("delete");
                }
                else
                {
                    SystemSounds.Beep.Play();
                }

                break;
        }
    }

    /// <summary>
    /// F3: open the quick viewer (Total Commander's Lister) on the selected file; N / P in the viewer
    /// step through the folder's files in display order. A single selected folder is entered instead.
    /// </summary>
    private void CommanderView(ExplorerTabInstance tab)
    {
        List<string> selected = tab.GetSelectedItemPaths();
        if (selected.Count == 0)
        {
            SystemSounds.Beep.Play();
            return;
        }

        if (selected.Count == 1 && Directory.Exists(selected[0]))
        {
            tab.NavigateToPath(selected[0]);
            return;
        }

        string? first = selected.FirstOrDefault(File.Exists);
        if (first is null)
        {
            SystemSounds.Beep.Play();
            return;
        }

        List<string> files = tab.GetAllItemPathsInViewOrder().Where(File.Exists).ToList();
        int index = files.FindIndex(p => string.Equals(p, first, StringComparison.OrdinalIgnoreCase));
        if (index < 0)
        {
            files = selected.Where(File.Exists).ToList();
            index = 0;
        }

        QuickViewerForm viewer = new(files, index, _isDarkMode, _windowIcon, this);
        viewer.FormClosed += (_, _) =>
        {
            if (!IsDisposed)
            {
                Activate();
                tab.FocusFileListView();
            }
        };
        viewer.Show(this);
    }

    /// <summary>Shift+F3: open the selection with its default app (a single folder is entered).</summary>
    private void CommanderOpenWithDefaultApp(ExplorerTabInstance tab)
    {
        List<string> paths = tab.GetSelectedItemPaths();
        if (paths.Count == 0)
        {
            SystemSounds.Beep.Play();
            return;
        }

        if (paths.Count == 1 && Directory.Exists(paths[0]))
        {
            tab.NavigateToPath(paths[0]);
            return;
        }

        tab.InvokeShellVerb("open");
    }

    /// <summary>F4: open the selected files with their Edit verb, falling back to Notepad.</summary>
    private void CommanderEdit(ExplorerTabInstance tab)
    {
        List<string> files = tab.GetSelectedItemPaths().Where(File.Exists).ToList();
        if (files.Count == 0)
        {
            SystemSounds.Beep.Play();
            return;
        }

        if (tab.InvokeShellVerb("edit"))
        {
            return;
        }

        foreach (string file in files.Take(10))
        {
            try
            {
                Process.Start(new ProcessStartInfo("notepad.exe", $"\"{file}\"") { UseShellExecute = true });
            }
            catch
            {
                // Ignore files Notepad cannot open
            }
        }
    }

    /// <summary>F5 / F6: confirm the destination (other pane's folder by default), then copy or move.</summary>
    private void CommanderTransfer(ExplorerTabInstance tab, FileTransfer.Operation operation)
    {
        List<string> sources = tab.GetSelectedItemPaths();
        if (sources.Count == 0)
        {
            SystemSounds.Beep.Play();
            return;
        }

        bool isCopy = operation == FileTransfer.Operation.Copy;
        string verb = isCopy ? "Copy" : "Move";
        string? otherFolder = OtherPane(_selectedPane).ActiveTab?.DisplayPath;
        string defaultTarget = !string.IsNullOrWhiteSpace(otherFolder) && Directory.Exists(otherFolder) ? otherFolder : string.Empty;
        string what = sources.Count == 1
            ? $"\"{Path.GetFileName(sources[0].TrimEnd('\\'))}\""
            : $"{sources.Count} items";

        // "Don't ask" was ticked before: straight to the other pane's folder (Windows still asks
        // before overwriting, and Ctrl+Z undoes it)
        Configuration.AppSettings settings = Configuration.AppSettings.Load();
        if (!settings.AskBeforeCopyMove && defaultTarget.Length > 0)
        {
            FileTransfer.Start(operation, sources, defaultTarget, Handle);
            return;
        }

        using CommanderPromptDialog dialog = new(verb, $"{verb} {what} to:", defaultTarget, verb, _isDarkMode,
            defaultTarget.Length > 0 ? "Don't ask again (turn back on in the tray menu)" : null);
        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        if (dialog.IsChecked)
        {
            settings.AskBeforeCopyMove = false;
            settings.Save();
        }

        string destination = Environment.ExpandEnvironmentVariables(dialog.InputText);
        bool validFolder = Directory.Exists(destination);
        // A single item may also be copied/moved to a new name inside an existing folder.
        bool validNewName = !validFolder && sources.Count == 1 &&
                            Path.GetDirectoryName(destination) is { Length: > 0 } parent && Directory.Exists(parent);

        if (string.IsNullOrWhiteSpace(destination) || (!validFolder && !validNewName))
        {
            MessageBox.Show(this, $"The destination folder was not found:\n{destination}", verb,
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        FileTransfer.Start(operation, sources, destination, Handle);
    }

    /// <summary>F7: ask for a name and create the folder in the active pane.</summary>
    private void CommanderNewFolder(ExplorerTabInstance tab)
    {
        string current = tab.DisplayPath;
        if (string.IsNullOrWhiteSpace(current) || !Directory.Exists(current))
        {
            SystemSounds.Beep.Play();
            return;
        }

        string folderName = Path.GetFileName(current.TrimEnd('\\'));
        if (string.IsNullOrEmpty(folderName))
        {
            folderName = current;
        }

        using CommanderPromptDialog dialog = new(
            "New Folder",
            $"Create new folder in \"{folderName}\":",
            "New folder",
            "Create",
            _isDarkMode);

        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        string name = dialog.InputText;
        char[] invalid = Path.GetInvalidFileNameChars().Where(c => c != '\\').ToArray();
        if (string.IsNullOrWhiteSpace(name) || name.IndexOfAny(invalid) >= 0)
        {
            MessageBox.Show(this, "That isn't a valid folder name.", "New Folder", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        string target = Path.Combine(current, name);
        if (Directory.Exists(target) || File.Exists(target))
        {
            MessageBox.Show(this, $"\"{name}\" already exists.", "New Folder", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        try
        {
            Directory.CreateDirectory(target);
            tab.SelectItemByNameWhenReady(name);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "New Folder", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
