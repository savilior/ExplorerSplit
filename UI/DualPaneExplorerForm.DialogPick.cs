namespace Explorer2.UI;

/// <summary>
/// Picking for another app's Open / Save dialog (driven by <see cref="DialogPicker"/>): a bar under
/// the title bar says what the dialog wants, with OK and Cancel. The window keeps its folders.
/// </summary>
internal sealed partial class DualPaneExplorerForm
{
    private Panel? _pickBar;
    private Label? _pickMessage;
    private string _pickMessageText = string.Empty;
    private System.Windows.Forms.Timer? _pickFlashTimer;
    private Action? _pickCancel;

    /// <summary>The bar for picking is shown.</summary>
    internal bool IsPickingForDialog => _pickBar is not null;

    /// <summary>
    /// Shows the bar. <paramref name="onGoToDialogFolder"/> null hides the "Dialog's folder" button
    /// (the dialog's folder couldn't be read).
    /// </summary>
    internal void ShowDialogPickBar(
        string message,
        string appName,
        Action onOk,
        Action onCancel,
        Action? onGoToDialogFolder,
        Action onExclude)
    {
        HideDialogPickBar();
        _pickCancel = onCancel;

        // A selection left from before the dialog came isn't a choice for it
        _leftFilesPane.ActiveTab?.ForgetSelectionIsUsers();
        _rightFilesPane.ActiveTab?.ForgetSelectionIsUsers();
        _pickMessageText = message;

        Color surface = _palette.Surface;
        Color accent = _palette.Accent;
        Color barBack = Blend(surface, accent, _isDarkMode ? 0.22 : 0.12);

        Panel bar = new()
        {
            Dock = DockStyle.Top,
            Height = 44,
            BackColor = barBack,
            Padding = new Padding(14, 7, 12, 7)
        };

        // The bar's actions run once the click is over: ending picking takes the bar away, and the
        // button's own mouse-up handling must not run on a disposed button
        void Later(Action action) => BeginInvoke(action);

        Button okButton = MakePickButton("OK", accent, Color.White, 84);
        okButton.Click += (_, _) => Later(onOk);
        Button cancelButton = MakePickButton("Cancel", _palette.Control, _palette.Text, 84);
        cancelButton.Click += (_, _) => Later(onCancel);

        FlowLayoutPanel buttons = new()
        {
            Dock = DockStyle.Right,
            AutoSize = true,
            WrapContents = false,
            FlowDirection = FlowDirection.LeftToRight,
            BackColor = barBack,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };

        LinkLabel exclude = new()
        {
            Text = $"Always use the normal dialog for {appName}",
            AutoSize = true,
            LinkColor = _palette.MutedText,
            ActiveLinkColor = _palette.Text,
            VisitedLinkColor = _palette.MutedText,
            LinkBehavior = LinkBehavior.HoverUnderline,
            Font = _uiFont,
            Margin = new Padding(0, 8, 14, 0)
        };
        exclude.LinkClicked += (_, _) => Later(onExclude);
        buttons.Controls.Add(exclude);

        if (onGoToDialogFolder is not null)
        {
            Button dialogFolder = MakePickButton("Dialog's folder", _palette.Control, _palette.Text, 118);
            dialogFolder.Click += (_, _) => Later(onGoToDialogFolder);
            _toolTip.SetToolTip(dialogFolder, "Go to the folder the dialog is showing");
            buttons.Controls.Add(dialogFolder);
        }

        buttons.Controls.Add(okButton);
        buttons.Controls.Add(cancelButton);

        _pickMessage = new Label
        {
            Dock = DockStyle.Fill,
            Text = message,
            TextAlign = ContentAlignment.MiddleLeft,
            ForeColor = _palette.Text,
            BackColor = barBack,
            Font = new Font(_uiFont.FontFamily, 10f, FontStyle.Regular),
            AutoEllipsis = true
        };

        bar.Controls.Add(_pickMessage);
        bar.Controls.Add(buttons);

        Panel divider = new() { Dock = DockStyle.Bottom, Height = 1, BackColor = _palette.Border };
        bar.Controls.Add(divider);

        SuspendLayout();
        Controls.Add(bar);
        // Docked right under the title bar: docking goes from the last control in the list
        // (the title bar) inward, so the bar sits just before it
        Controls.SetChildIndex(bar, Controls.GetChildIndex(_titleTabBar));
        ResumeLayout(true);
        _pickBar = bar;
        AcceptButton = null;
        SyncAllPaneViewRects();
    }

    /// <summary>Removes the bar (picking ended).</summary>
    internal void HideDialogPickBar()
    {
        _pickFlashTimer?.Stop();
        _pickCancel = null;
        if (_pickBar is null)
        {
            return;
        }

        Panel bar = _pickBar;
        _pickBar = null;
        _pickMessage = null;
        if (IsDisposed)
        {
            bar.Dispose();
            return;
        }

        // The keyboard goes back to the files, not to a hidden parking window when the focused
        // button goes. Only while this window is active: focusing it otherwise could take the
        // foreground from the dialog just brought back.
        if (bar.ContainsFocus)
        {
            if (Form.ActiveForm == this)
            {
                FocusActiveFileList();
            }
            else
            {
                ActiveControl = null;
            }
        }

        // Hidden now, disposed once the click that may have ended picking (on the bar's own OK /
        // Cancel) is done. Not Controls.Remove: that moves it into WinForms' hidden parking
        // window, which would come to the front when the bar is then disposed.
        bar.Visible = false;
        SyncAllPaneViewRects();
        BeginInvoke(() =>
        {
            // The window's tooltip would keep the "Dialog's folder" button after it is disposed
            foreach (Control child in bar.Controls.OfType<FlowLayoutPanel>().SelectMany(p => p.Controls.Cast<Control>()))
            {
                _toolTip.SetToolTip(child, null);
            }

            bar.Dispose();
            if (!IsDisposed)
            {
                SyncAllPaneViewRects();
            }
        });
    }

    /// <summary>Shows a short note in the bar for a few seconds (e.g. "choose a folder on a drive").</summary>
    internal void FlashDialogPickMessage(string note)
    {
        if (_pickMessage is null)
        {
            return;
        }

        _pickMessage.Text = note;
        _pickMessage.ForeColor = _isDarkMode ? Color.FromArgb(255, 170, 160) : Color.FromArgb(180, 30, 20);
        _pickFlashTimer ??= new System.Windows.Forms.Timer { Interval = 3500 };
        _pickFlashTimer.Stop();
        _pickFlashTimer.Tick -= OnPickFlashTimerTick;
        _pickFlashTimer.Tick += OnPickFlashTimerTick;
        _pickFlashTimer.Start();
    }

    private void OnPickFlashTimerTick(object? sender, EventArgs e)
    {
        _pickFlashTimer?.Stop();
        if (_pickMessage is not null)
        {
            _pickMessage.Text = _pickMessageText;
            _pickMessage.ForeColor = _palette.Text;
        }
    }

    /// <summary>
    /// What the user chose in the active tab: its folder (null when it isn't a folder on disk), the
    /// selected items' paths (file-system items only) and how many items are selected in all.
    /// </summary>
    internal (string? Folder, List<string> Selected, int SelectedCount) GetPickSelection()
    {
        ExplorerTabInstance? tab = _selectedPane?.ActiveTab;
        if (tab is null)
        {
            return (null, [], 0);
        }

        string folder = tab.FolderPath;
        string? folderOrNull = Directory.Exists(folder) ? folder : null;

        // The first item selected on opening a folder (or the folder we came from) isn't a choice
        return tab.SelectionIsUsers
            ? (folderOrNull, tab.GetSelectedItemPaths(), tab.GetSelectedItemCount())
            : (folderOrNull, [], 0);
    }

    /// <summary>The tab is one of this window's.</summary>
    internal bool OwnsTab(ExplorerTabInstance tab) => !IsDisposed && Contains(tab.HostPanel);

    /// <summary>Opens the folder in the active tab.</summary>
    internal void NavigateActiveTabTo(string path) => _selectedPane?.ActiveTab?.NavigateToPath(path);

    /// <summary>Puts the keyboard in the active tab's file list.</summary>
    internal void FocusActiveFileList() => _selectedPane?.ActiveTab?.FocusFileListView();

    /// <summary>Esc while picking (nothing selected): back to the dialog.</summary>
    private bool CancelDialogPickFromKey()
    {
        if (_pickCancel is null)
        {
            return false;
        }

        _pickCancel();
        return true;
    }

    private Button MakePickButton(string text, Color back, Color fore, int width)
    {
        Button button = new PickButton
        {
            Text = text,
            Width = width,
            Height = 30,
            FlatStyle = FlatStyle.Flat,
            BackColor = back,
            ForeColor = fore,
            Font = _uiFont,
            Margin = new Padding(6, 0, 0, 0),
            Cursor = Cursors.Hand,
            UseVisualStyleBackColor = false
        };
        button.FlatAppearance.BorderColor = Blend(back, _palette.Border, 0.6);
        button.FlatAppearance.MouseOverBackColor = Blend(back, fore, 0.12);
        return button;
    }

    /// <summary>
    /// A bar button that doesn't take the keyboard: it stays where the user was choosing.
    /// </summary>
    private sealed class PickButton : Button
    {
        public PickButton() => SetStyle(ControlStyles.Selectable, false);
    }

    private static Color Blend(Color a, Color b, double amount) => Color.FromArgb(
        (int)(a.R + (b.R - a.R) * amount),
        (int)(a.G + (b.G - a.G) * amount),
        (int)(a.B + (b.B - a.B) * amount));
}
