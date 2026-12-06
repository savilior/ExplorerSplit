using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using Explorer2.Configuration;
using Explorer2.Core;
using Explorer2.Interop;
using Microsoft.Win32;

namespace Explorer2.UI;

internal sealed partial class DualPaneExplorerForm : Form, IMessageFilter
{
    private readonly record struct BreadcrumbSegment(
        string Label,
        string TargetPath,
        Rectangle LabelBounds,
        Rectangle ChevronBounds);

    private readonly record struct TitleTabHitBox(
        TabbedExplorerPane Pane,
        ExplorerTabInstance Tab,
        int TabIndexInPane,
        Rectangle TabBounds,
        Rectangle CloseBounds);

    private readonly Panel _titleTabBar;
    private readonly LeftSourceTreePane _leftSourceTree;
    private readonly TabbedExplorerPane _leftFilesPane;
    private readonly TabbedExplorerPane _rightFilesPane;
    private readonly SplitContainer _mainSplit;
    private readonly SplitContainer _filesSplit;
    private readonly PreviewPaneControl _previewPane;

    private readonly Panel _breadcrumbView;
    private readonly TextBox _addressTextBox;
    private readonly TextBox _searchTextBox;
    private readonly Panel _statusBarPanel;
    private readonly FunctionKeyBar _functionKeyBar;
    private int _statusLeftContentRight;
    private Rectangle _appIconBounds;
    private readonly System.Windows.Forms.Timer _statusTimer;

    private readonly ToolTip _toolTip;
    private readonly Font _uiFont;
    private readonly Font _tabFont;
    private readonly Font _tabActiveFont;
    private readonly Font _addressFont;
    private readonly Font _statusFont;
    private readonly Icon _windowIcon;
    private readonly Bitmap _titleAppIcon;

    private readonly bool _isDarkMode;
    private readonly Color _titleBarBg;
    private readonly Color _titleTabHoverBg;
    private readonly Color _surfaceBg;
    private readonly Color _commandBarBg;
    private readonly Color _controlBg;
    private readonly Color _controlHoverBg;
    private readonly Color _textColor;
    private readonly Color _mutedTextColor;
    private readonly Color _borderColor;
    private readonly Color _accentColor;
    private readonly ThemePalette _palette;

    // Unified top title-bar tab state
    private readonly List<TitleTabHitBox> _titleTabHits = new();
    private Rectangle _leftPaneAddTabBounds;
    private Rectangle _rightPaneAddTabBounds;
    private Rectangle _minCaptionBounds;
    private Rectangle _maxCaptionBounds;
    private Rectangle _closeCaptionBounds;
    private int _hoveredTitleTabIndex = -1;
    private int _hoveredTitleTabCloseIndex = -1;
    private int _hoveredAddBtnZone; // 0 = none, 1 = left pane '+', 2 = right pane '+'
    private int _hoveredCaptionBtn; // 0 = none, 1 = min, 2 = max, 3 = close

    // Tab drag-to-rearrange state
    private ExplorerTabInstance? _pressedTab;
    private TabbedExplorerPane? _pressedTabPane;
    private Point _tabMouseDownLocation;
    private bool _isDraggingTab;

    private readonly List<BreadcrumbSegment> _breadcrumbs = new();
    private Rectangle _rootIconBounds;
    private Rectangle _rootChevronBounds;
    private Rectangle _historyChevronBounds;
    private bool _hoveredHistoryChevron;
    private bool _hoveredRootIcon;
    private bool _hoveredRootChevron;
    private int _hoveredBreadcrumbIndex = -1;
    private int _hoveredChevronIndex = -1;
    private bool _isEditingAddress;
    private string _searchPlaceholder = "Search Home";
    private bool _isSearchPlaceholderActive = true;
    private readonly System.Windows.Forms.Timer _searchTypingTimer;
    private readonly Control _searchOptionsBtn;
    private readonly Control _closeSearchBtn;

    private TabbedExplorerPane _selectedPane;
    private bool _isSplitEnabled;
    private bool _isPreviewEnabled;
    private bool _sortAscending = true;
    private ShellBrowserInterop.PROPERTYKEY _currentSortKey = ShellBrowserInterop.PKEY_ItemNameDisplay;
    private ShellBrowserInterop.PROPERTYKEY? _currentGroupByKey;
    private bool _groupAscending = true;

    private FolderStatusInfo _currentStatus;
    private Rectangle _statusDetailsBtnBounds;
    private Rectangle _statusIconsBtnBounds;
    private int _hoveredStatusViewBtn; // 0 = none, 1 = details, 2 = icons

    public DualPaneExplorerForm(
        string? initialLeftPath = null,
        string? initialRightPath = null,
        Rectangle? initialBounds = null,
        bool startInSplit = false)
    {
        _isSplitEnabled = startInSplit;
        _isDarkMode = AppTheme.IsDark;

        _palette = ThemePalette.For(_isDarkMode);
        _titleBarBg = _palette.TitleBar;
        _titleTabHoverBg = _palette.TabHover;
        _surfaceBg = _palette.Surface;
        _commandBarBg = _palette.CommandBar;
        _controlBg = _palette.Control;
        _controlHoverBg = _palette.ControlHover;
        _textColor = _palette.Text;
        _mutedTextColor = _palette.MutedText;
        _borderColor = _palette.Border;
        _accentColor = _palette.Accent;

        _windowIcon = IconFactory.CreateTrayIcon();
        _titleAppIcon = _windowIcon.ToBitmap();
        _uiFont = new Font("Segoe UI", 9f, FontStyle.Regular);
        _tabFont = new Font("Segoe UI", 9f, FontStyle.Regular);
        _tabActiveFont = new Font("Segoe UI", 9f, FontStyle.Bold);
        _addressFont = new Font("Segoe UI", 9.25f, FontStyle.Regular);
        _statusFont = new Font("Segoe UI", 8.75f, FontStyle.Regular);
        _toolTip = new ToolTip { InitialDelay = 300, ReshowDelay = 150 };

        Text = "File Explorer";
        Icon = _windowIcon;
        FormBorderStyle = FormBorderStyle.Sizable;
        // Keep WS_SYSMENU so the window has a native system menu (app icon click, Alt+Space, About).
        // The caption itself is custom-drawn; WM_NCCALCSIZE removes the native title bar.
        ControlBox = true;
        Padding = Padding.Empty;
        BackColor = _surfaceBg;
        ForeColor = _textColor;
        Font = _uiFont;
        MinimumSize = new Size(900, 540);

        if (initialBounds is { Width: > 400, Height: > 300 } bounds)
        {
            StartPosition = FormStartPosition.Manual;
            Bounds = bounds;
        }
        else
        {
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(1380, 840);
        }

        // =====================================================================
        // ROW 0 (VERY TOP): Unified Title Bar & Dual-Zone Tab Strip + Min/Max/Close
        // =====================================================================
        _titleTabBar = new TitleBarHitPanel
        {
            Dock = DockStyle.Top,
            Height = 42,
            BackColor = _titleBarBg,
            // Over Maximize the form answers HTMAXBUTTON, so Windows 11 shows Snap layouts on hover
            IsMaximizeButton = pt => _maxCaptionBounds.Contains(pt)
        };
        _titleTabBar.Paint += OnTitleTabBarPaint;
        _titleTabBar.MouseMove += OnTitleTabBarMouseMove;
        _titleTabBar.MouseLeave += OnTitleTabBarMouseLeave;
        _titleTabBar.MouseDown += OnTitleTabBarMouseDown;
        _titleTabBar.MouseUp += OnTitleTabBarMouseUp;
        _titleTabBar.MouseDoubleClick += OnTitleTabBarMouseDoubleClick;
        _titleTabBar.Resize += (_, _) => _titleTabBar.Invalidate();

        // =====================================================================
        // ROW 1: Back, Forward, Up, Refresh + Breadcrumb Address Bar + Search Box
        // =====================================================================
        Panel navAddressSearchRow = new()
        {
            Dock = DockStyle.Top,
            Height = 46,
            BackColor = _surfaceBg,
            Padding = new Padding(8, 7, 10, 7)
        };

        FlowLayoutPanel navButtons = new()
        {
            Dock = DockStyle.Left,
            AutoSize = true,
            WrapContents = false,
            Margin = Padding.Empty,
            Padding = new Padding(0, 0, 6, 0)
        };

        Control backBtn = CreateVectorIconButton("Back (Alt+Left)", 34, 32, DrawBackIcon, () =>
            _selectedPane?.ActiveTab?.NavigateRelative(ShellBrowserInterop.SBSP_NAVIGATEBACK));

        Control forwardBtn = CreateVectorIconButton("Forward (Alt+Right)", 34, 32, DrawForwardIcon, () =>
            _selectedPane?.ActiveTab?.NavigateRelative(ShellBrowserInterop.SBSP_NAVIGATEFORWARD));

        Control upBtn = CreateVectorIconButton("Up one level (Alt+Up)", 34, 32, DrawUpIcon, () =>
            _selectedPane?.ActiveTab?.NavigateRelative(ShellBrowserInterop.SBSP_PARENT));

        Control refreshBtn = CreateVectorIconButton("Refresh (F5)", 34, 32, DrawRefreshIcon, () =>
            _selectedPane?.ActiveTab?.RefreshView());

        navButtons.Controls.AddRange([backBtn, forwardBtn, upBtn, refreshBtn]);

        Panel searchOuter = new()
        {
            Dock = DockStyle.Right,
            Width = 256,
            Padding = new Padding(8, 0, 0, 0),
            BackColor = _surfaceBg
        };

        RoundedBoxPanel searchFrame = new(_controlBg, _borderColor)
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(10, 6, 30, 4)
        };

        Control searchIconBtn = new DoubleBufferedControl
        {
            Size = new Size(26, 26),
            Dock = DockStyle.Right,
            Cursor = Cursors.Hand,
            BackColor = _controlBg
        };
        searchIconBtn.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            DrawSearchMagnifierIcon(e.Graphics, searchIconBtn.ClientRectangle, _mutedTextColor);
        };
        searchIconBtn.Click += (_, _) => RunSearchFromBox();

        _searchTextBox = new TextBox
        {
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyle.None,
            BackColor = _controlBg,
            ForeColor = _mutedTextColor,
            Font = _addressFont,
            Text = _searchPlaceholder
        };
        _searchTextBox.GotFocus += (_, _) =>
        {
            if (_isSearchPlaceholderActive)
            {
                _isSearchPlaceholderActive = false;
                _searchTextBox.Text = string.Empty;
                _searchTextBox.ForeColor = _textColor;
            }
        };
        _searchTextBox.LostFocus += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(_searchTextBox.Text))
            {
                _isSearchPlaceholderActive = true;
                _searchTextBox.ForeColor = _mutedTextColor;
                _searchTextBox.Text = _searchPlaceholder;
            }
        };
        // Search as you type, like File Explorer: each edit (re)runs the search after a short pause;
        // emptying the box returns to the folder.
        _searchTypingTimer = new System.Windows.Forms.Timer { Interval = 450 };
        _searchTypingTimer.Tick += (_, _) =>
        {
            _searchTypingTimer.Stop();
            RunSearchFromBox();
        };
        _searchTextBox.TextChanged += (_, _) =>
        {
            if (_searchTextBox.Focused && !_isSearchPlaceholderActive)
            {
                _searchTypingTimer.Stop();
                _searchTypingTimer.Start();
            }
        };
        _searchTextBox.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                e.Handled = true;
                _searchTypingTimer.Stop();
                RunSearchFromBox();
            }
            else if (e.KeyCode == Keys.Escape)
            {
                e.SuppressKeyPress = true;
                e.Handled = true;
                _searchTypingTimer.Stop();
                _searchTextBox.Text = string.Empty;
                _searchTypingTimer.Stop();
                _selectedPane?.ActiveTab?.ExecuteSearch(null);
                _selectedPane?.ActiveTab?.HostPanel.Focus();
            }
        };

        // Clear (X) button: shown while the box holds a typed query
        Control searchClearBtn = new DoubleBufferedControl
        {
            Size = new Size(22, 26),
            Dock = DockStyle.Right,
            Cursor = Cursors.Hand,
            BackColor = _controlBg,
            Visible = false
        };
        bool clearHovered = false;
        searchClearBtn.MouseEnter += (_, _) => { clearHovered = true; searchClearBtn.Invalidate(); };
        searchClearBtn.MouseLeave += (_, _) => { clearHovered = false; searchClearBtn.Invalidate(); };
        searchClearBtn.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = searchClearBtn.ClientRectangle;
            if (clearHovered)
            {
                using SolidBrush hover = new(_controlHoverBg);
                e.Graphics.FillEllipse(hover, r.X + (r.Width - 18) / 2, r.Y + (r.Height - 18) / 2, 18, 18);
            }

            using Pen pen = new(clearHovered ? _textColor : _mutedTextColor, 1.4f);
            float cx = r.X + r.Width / 2f;
            float cy = r.Y + r.Height / 2f;
            const float h = 4f;
            e.Graphics.DrawLine(pen, cx - h, cy - h, cx + h, cy + h);
            e.Graphics.DrawLine(pen, cx - h, cy + h, cx + h, cy - h);
        };
        searchClearBtn.Click += (_, _) =>
        {
            _isSearchPlaceholderActive = false;
            _searchTextBox.Text = string.Empty;
            _searchTypingTimer.Stop();
            _searchTextBox.ForeColor = _textColor;
            _selectedPane?.ActiveTab?.ExecuteSearch(null);
            _searchTextBox.Focus();
        };
        _toolTip.SetToolTip(searchClearBtn, "Clear search (Esc)");
        _searchTextBox.TextChanged += (_, _) =>
            searchClearBtn.Visible = !_isSearchPlaceholderActive && _searchTextBox.Text.Length > 0;

        searchFrame.Controls.Add(_searchTextBox);
        searchFrame.Controls.Add(searchClearBtn);
        searchFrame.Controls.Add(searchIconBtn);
        searchOuter.Controls.Add(searchFrame);

        RoundedBoxPanel addressFrame = new(_controlBg, _borderColor)
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(2, 2, 2, 2)
        };

        _addressTextBox = new TextBox
        {
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyle.None,
            BackColor = _controlBg,
            ForeColor = _textColor,
            Font = _addressFont,
            Visible = false
        };
        _addressTextBox.KeyDown += OnAddressTextBoxKeyDown;
        _addressTextBox.LostFocus += (_, _) => ExitAddressEditMode();

        _breadcrumbView = new DoubleBufferedPanel
        {
            Dock = DockStyle.Fill,
            BackColor = _controlBg,
            Cursor = Cursors.IBeam
        };
        _breadcrumbView.Paint += OnBreadcrumbPaint;
        _breadcrumbView.MouseMove += OnBreadcrumbMouseMove;
        _breadcrumbView.MouseLeave += (_, _) =>
        {
            if (_hoveredBreadcrumbIndex != -1 || _hoveredHistoryChevron)
            {
                _hoveredBreadcrumbIndex = -1;
                _hoveredHistoryChevron = false;
                _breadcrumbView.Invalidate();
            }
        };
        _breadcrumbView.MouseDown += OnBreadcrumbMouseDown;
        _breadcrumbView.MouseUp += OnBreadcrumbMouseUp;
        _breadcrumbView.Resize += (_, _) =>
        {
            RebuildBreadcrumbs(_selectedPane?.ActiveTab);
            _breadcrumbView.Invalidate();
        };

        Panel textBoxHost = new()
        {
            Dock = DockStyle.Fill,
            BackColor = _controlBg,
            Padding = new Padding(8, 4, 8, 2),
            Visible = false
        };
        textBoxHost.Controls.Add(_addressTextBox);
        _addressTextBox.Tag = textBoxHost;

        addressFrame.Controls.Add(_breadcrumbView);
        addressFrame.Controls.Add(textBoxHost);

        navAddressSearchRow.Controls.Add(addressFrame);
        navAddressSearchRow.Controls.Add(searchOuter);
        _addressFrame = addressFrame;
        _searchFrame = searchFrame;
        navAddressSearchRow.Controls.Add(navButtons);

        Panel navDivider = new()
        {
            Dock = DockStyle.Top,
            Height = 1,
            BackColor = _borderColor
        };

        // =====================================================================
        // ROW 2: Windows 11 Command Bar (New v | Cut Copy Paste Rename Share Delete | Sort v View v ... | Split)
        // =====================================================================
        Panel commandBarRow = new()
        {
            Dock = DockStyle.Top,
            Height = 44,
            BackColor = _commandBarBg,
            Padding = new Padding(10, 6, 12, 6)
        };

        FlowLayoutPanel leftCommandFlow = new()
        {
            Dock = DockStyle.Left,
            AutoSize = true,
            WrapContents = false,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };

        Control newDropdownBtn = CreateCommandBarDropdownButton("New", 78, DrawNewPlusCircleIcon, ShowNewMenu);
        Control cutCmdBtn = CreateVectorIconButton("Cut (Ctrl+X)", 36, 32, DrawCutScissorsIcon, () =>
            _selectedPane?.ActiveTab?.CutSelection());
        Control copyCmdBtn = CreateVectorIconButton("Copy (Ctrl+C)", 36, 32, DrawCopyPagesIcon, () =>
            _selectedPane?.ActiveTab?.InvokeShellVerb("copy"));
        Control pasteCmdBtn = CreateVectorIconButton("Paste (Ctrl+V)", 36, 32, DrawPasteClipboardIcon, () =>
            _selectedPane?.ActiveTab?.InvokeShellVerb("paste", onBackground: true));
        Control renameCmdBtn = CreateVectorIconButton("Rename (F2)", 36, 32, DrawRenameBoxIcon, () =>
            _selectedPane?.ActiveTab?.RenameSelectedItem());
        Control? shareCmdBtn = null;
        shareCmdBtn = CreateVectorIconButton("Share", 36, 32, DrawShareArrowIcon, () =>
            ShareOrCopyActiveSelection(shareCmdBtn!));
        Control deleteCmdBtn = CreateVectorIconButton("Delete (Del)", 36, 32, DrawTrashCanIcon, () =>
            _selectedPane?.ActiveTab?.InvokeShellVerb("delete"));

        Control sortDropdownBtn = CreateCommandBarDropdownButton("Sort", 76, DrawSortArrowsIcon, ShowSortMenu);
        Control viewDropdownBtn = CreateCommandBarDropdownButton("View", 78, DrawViewLinesIcon, ShowViewMenu);
        Control? moreBtn = null;
        moreBtn = CreateVectorIconButton("See more", 36, 32, DrawMoreDotsIcon, () => ShowMoreMenu(moreBtn!));

        // Shown only while the active tab shows search results (like File Explorer's search mode)
        _searchOptionsBtn = CreateCommandBarDropdownButton("Search options", 132, DrawSearchMagnifierIcon, ShowSearchOptionsMenu);
        _searchOptionsBtn.Visible = false;
        _closeSearchBtn = CreateCommandBarToggleButton(
            "Close search",
            112,
            DrawCloseSearchIcon,
            () => false,
            CloseActiveSearch,
            "Close search and go back to the folder (Esc in the search box)");
        _closeSearchBtn.Visible = false;

        leftCommandFlow.Controls.AddRange([
            newDropdownBtn,
            CreateVerticalCommandSeparator(),
            cutCmdBtn,
            copyCmdBtn,
            pasteCmdBtn,
            renameCmdBtn,
            shareCmdBtn,
            deleteCmdBtn,
            CreateVerticalCommandSeparator(),
            sortDropdownBtn,
            viewDropdownBtn,
            _searchOptionsBtn,
            _closeSearchBtn,
            CreateVerticalCommandSeparator(),
            moreBtn
        ]);

        FlowLayoutPanel rightCommandFlow = new()
        {
            Dock = DockStyle.Right,
            AutoSize = true,
            WrapContents = false,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };

        Control previewBtn = CreateCommandBarToggleButton(
            "Preview",
            86,
            DrawPreviewPaneIcon,
            () => _isPreviewEnabled,
            TogglePreviewPane,
            "Show or hide the preview pane (Alt+P)");
        Control splitBtn = CreateCommandBarToggleButton(
            "Split",
            76,
            DrawSplitPaneIcon,
            () => _isSplitEnabled,
            ToggleDualPaneSplit,
            "Toggle side-by-side Split View (Ctrl+Shift+S)");

        rightCommandFlow.Controls.AddRange([splitBtn, previewBtn]);
        commandBarRow.Controls.Add(rightCommandFlow);
        commandBarRow.Controls.Add(leftCommandFlow);

        Panel commandBottomBorder = new()
        {
            Dock = DockStyle.Top,
            Height = 1,
            BackColor = _borderColor
        };

        // =====================================================================
        // BOTTOM: Native Windows 11 Status Bar ("12 items | 1 item selected 40.1 MB" + View Toggle Icons)
        // =====================================================================
        _statusBarPanel = new DoubleBufferedPanel
        {
            Dock = DockStyle.Bottom,
            Height = 28,
            BackColor = _surfaceBg
        };
        _statusBarPanel.Paint += OnStatusBarPaint;
        _statusBarPanel.MouseMove += OnStatusBarMouseMove;
        _statusBarPanel.MouseLeave += (_, _) =>
        {
            if (_hoveredStatusViewBtn != 0)
            {
                _hoveredStatusViewBtn = 0;
                _statusBarPanel.Invalidate();
            }
        };
        _statusBarPanel.MouseDown += OnStatusBarMouseDown;

        // Total Commander style F3..F8 buttons, centered inside the status bar (F5 / F6 in split mode only)
        _functionKeyBar = new FunctionKeyBar(_isDarkMode, _surfaceBg) { Visible = false };
        _statusBarPanel.Controls.Add(_functionKeyBar);
        _statusBarPanel.Resize += (_, _) => LayoutFunctionKeyBar();
        _functionKeyBar.FunctionKeyClicked += key =>
        {
            RunCommanderFunctionKey(key, Keys.None);
            _selectedPane?.ActiveTab?.FocusFileListView();
        };

        // =====================================================================
        // CENTER: Left Source Tree Pane | Nested Dual File Panes (tabs are on the top title bar!)
        // =====================================================================
        _mainSplit = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Vertical,
            SplitterWidth = 4,
            FixedPanel = FixedPanel.Panel1,
            BackColor = _borderColor,
            TabStop = false // the divider never takes the keyboard focus (arrows would move it)
        };
        _mainSplit.SplitterMoved += (_, _) =>
        {
            _titleTabBar.Invalidate();
            SyncAllPaneViewRects();
        };

        _leftSourceTree = new LeftSourceTreePane(_isDarkMode, Configuration.AppSettings.FavoritesSectionEnabled);
        _leftSourceTree.SourceSelected += path =>
        {
            // Opening a folder from the tree keeps the keyboard in the tree, as in File Explorer
            // (the new view would otherwise take the focus, and the next arrow key would move in
            // the file list instead of the tree)
            _refocusTreeAfterNavigation = _leftSourceTree.HasKeyboardFocus;
            _selectedPane?.ActiveTab?.NavigateToPath(path);
        };
        _mainSplit.Panel1.Controls.Add(_leftSourceTree);

        _filesSplit = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Vertical,
            SplitterWidth = 5,
            BackColor = _borderColor,
            TabStop = false
        };
        _filesSplit.SplitterMoved += (_, _) =>
        {
            _titleTabBar.Invalidate();
            SyncAllPaneViewRects();
        };

        _leftFilesPane = new TabbedExplorerPane("LEFT PANE", _isDarkMode);
        _rightFilesPane = new TabbedExplorerPane("RIGHT PANE", _isDarkMode);

        AddPaneActionStrip(_leftFilesPane);
        AddPaneActionStrip(_rightFilesPane);

        _leftFilesPane.PaneSelected += pane => SetSelectedPane(pane);
        _rightFilesPane.PaneSelected += pane => SetSelectedPane(pane);

        // Favorites: open in a new tab / in the other pane
        _leftSourceTree.OpenInNewTabRequested += path => _selectedPane?.AddNewTab(path, activate: true);
        _leftSourceTree.OtherPaneOpener = () => _isSplitEnabled
            ? path =>
            {
                TabbedExplorerPane other = _selectedPane == _leftFilesPane ? _rightFilesPane : _leftFilesPane;
                SetSelectedPane(other, moveTreeHighlight: false);
                other.ActiveTab?.NavigateToPath(path);
            }
            : null;

        _leftFilesPane.ActiveTabStateChanged += OnPaneActiveTabStateChanged;
        _rightFilesPane.ActiveTabStateChanged += OnPaneActiveTabStateChanged;

        _leftFilesPane.TabsChanged += _ => _titleTabBar.Invalidate();
        _rightFilesPane.TabsChanged += _ => _titleTabBar.Invalidate();

        _leftFilesPane.LastTabCloseRequested += _ => OnLeftPaneLastTabClosing();
        _rightFilesPane.LastTabCloseRequested += _ => OnRightPaneLastTabClosing();

        _leftFilesPane.ActiveTabNavigated += OnActiveTabNavigated;
        _rightFilesPane.ActiveTabNavigated += OnActiveTabNavigated;

        _previewPane = new PreviewPaneControl(_isDarkMode);
        _previewPane.SizeChanged += (_, _) =>
        {
            // Dragging the preview pane's edge: the file views follow
            _titleTabBar.Invalidate();
            SyncAllPaneViewRects();
        };

        _filesSplit.Panel1.Controls.Add(_leftFilesPane);
        _filesSplit.Panel2.Controls.Add(_rightFilesPane);
        _mainSplit.Panel2.Controls.Add(_filesSplit);

        Controls.Add(_mainSplit);
        Controls.Add(_previewPane);
        Controls.Add(_statusBarPanel);
        Controls.Add(commandBottomBorder);
        Controls.Add(commandBarRow);
        Controls.Add(navDivider);
        Controls.Add(navAddressSearchRow);
        Controls.Add(_titleTabBar);

        _selectedPane = _leftFilesPane;
        _leftFilesPane.SetIsActivePane(true);
        _rightFilesPane.SetIsActivePane(false);

        string startLeft = !string.IsNullOrWhiteSpace(initialLeftPath)
            ? initialLeftPath
            : ExplorerDetector.StartLocation;
        string startRight = !string.IsNullOrWhiteSpace(initialRightPath)
            ? initialRightPath
            : startLeft;

        _leftFilesPane.AddNewTab(startLeft, activate: true);
        _rightFilesPane.AddNewTab(startRight, activate: true);
        _filesSplit.Panel2Collapsed = !_isSplitEnabled;
        ApplyCommanderMode();

        _statusTimer = new System.Windows.Forms.Timer { Interval = 250 };
        _statusTimer.Tick += (_, _) => RefreshStatusInfo();
        _statusTimer.Start();

        Application.AddMessageFilter(this);
    }

    public bool IsSplitEnabled => _isSplitEnabled;

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        AddAboutToSystemMenu();
        CommanderKeyClaim.Register(this);

        try
        {
            int cornerPref = NativeMethods.DWMWCP_ROUND;
            NativeMethods.DwmSetWindowAttribute(
                Handle,
                NativeMethods.DWMWA_WINDOW_CORNER_PREFERENCE,
                ref cornerPref,
                sizeof(int));
        }
        catch
        {
            // Ignore on older OS builds
        }
    }

    private Bunny.BunnyCompanion? _bunny;
    private Control? _addressFrame;
    private Control? _searchFrame;

    /// <summary>Where the bunny can go, in screen coordinates: address bar, search box, tabs, status bar, resize bars.</summary>
    internal Bunny.BunnyHabitat GetBunnyHabitat()
    {
        static Rectangle OnScreen(Control? c) =>
            c is { IsHandleCreated: true, Visible: true } ? c.RectangleToScreen(c.ClientRectangle) : Rectangle.Empty;

        List<Rectangle> tabs = _titleTabBar.IsHandleCreated
            ? _titleTabHits.Select(h => _titleTabBar.RectangleToScreen(h.TabBounds)).ToList()
            : [];

        // The bars that resize the panes: navigation pane | files, left | right pane, files | preview
        List<int> bars = [];
        if (_mainSplit.IsHandleCreated && !_mainSplit.Panel1Collapsed)
        {
            Rectangle r = _mainSplit.RectangleToScreen(_mainSplit.SplitterRectangle);
            bars.Add(r.Left + r.Width / 2);
        }

        if (_isSplitEnabled && _filesSplit.IsHandleCreated && !_filesSplit.Panel2Collapsed)
        {
            Rectangle r = _filesSplit.RectangleToScreen(_filesSplit.SplitterRectangle);
            bars.Add(r.Left + r.Width / 2);
        }

        if (_previewPane is { Visible: true, IsHandleCreated: true })
        {
            bars.Add(_previewPane.RectangleToScreen(_previewPane.ClientRectangle).Left);
        }

        bars.Sort();
        return new Bunny.BunnyHabitat(Bounds, OnScreen(_addressFrame), OnScreen(_searchFrame), tabs, OnScreen(_statusBarPanel), bars);
    }

    /// <summary>Shows or removes the bunny on this window's edge (Preferences > Bunny Companion).</summary>
    internal void SetBunny(bool on)
    {
        if (on && _bunny is null && !IsDisposed)
        {
            _bunny = new Bunny.BunnyCompanion(this, GetBunnyHabitat);
        }
        else if (!on && _bunny is not null)
        {
            _bunny.Dispose();
            _bunny = null;
        }
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        SetBunny(false);
        base.OnFormClosed(e);
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        AppTheme.AllowDarkForWindowTree(Handle);
        SetBunny(AppSettings.Load().BunnyCompanion);

        try
        {
            if (_mainSplit.Width > 600)
            {
                _mainSplit.Panel1MinSize = 160;
                _mainSplit.Panel2MinSize = 360;
                _mainSplit.SplitterDistance = Math.Clamp(225, _mainSplit.Panel1MinSize, _mainSplit.Width - _mainSplit.Panel2MinSize);
            }

            if (_filesSplit.Width > 500)
            {
                _filesSplit.Panel1MinSize = 200;
                _filesSplit.Panel2MinSize = 200;
                _filesSplit.SplitterDistance = _filesSplit.Width / 2;
            }
        }
        catch
        {
            // Ignore layout sizing exceptions on narrow startup states
        }

        SetSelectedPane(_leftFilesPane);
        _leftFilesPane.ActiveTab?.EnsureInitialized();
        if (_isSplitEnabled)
        {
            _rightFilesPane.ActiveTab?.EnsureInitialized();
        }
        SyncAllPaneViewRects();
        _titleTabBar.Invalidate();

        // Start with the keyboard in the file list, as File Explorer does. The view may not exist
        // yet: then the first finished navigation focuses it (OnPaneActiveTabStateChanged).
        _initialFocusPending = true;
        FocusInitialFileList();
    }

    private bool _initialFocusPending;
    private bool _refocusTreeAfterNavigation;
    private long _lastFormInputTick;

    /// <summary>
    /// The new shell view takes the keyboard focus while it loads and puts the cursor on its first
    /// item, after the navigation has completed. Takes it back for the tree during the first second,
    /// unless the user pressed a key or clicked meanwhile (then the focus is where they put it).
    /// </summary>
    private async void KeepFocusInTreeAfterNavigation(TabbedExplorerPane pane)
    {
        long started = Environment.TickCount64;
        foreach (int delay in new[] { 0, 100, 250, 500, 900, 1300 })
        {
            await Task.Delay(delay);
            if (IsDisposed || _lastFormInputTick > started)
            {
                return;
            }

            if (pane.ContainsFocus)
            {
                _leftSourceTree.FocusTree();
            }
        }
    }

    private void FocusInitialFileList()
    {
        if (!_initialFocusPending || _selectedPane.ActiveTab is not { } tab)
        {
            return;
        }

        tab.FocusFileListView();
        if (_selectedPane.ContainsFocus)
        {
            _initialFocusPending = false;
        }
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        SyncAllPaneViewRects();
        _titleTabBar?.Invalidate();
    }

    private void SyncAllPaneViewRects()
    {
        if (IsDisposed)
        {
            return;
        }

        _leftFilesPane?.ActiveTab?.SyncRectForced();
        if (_isSplitEnabled)
        {
            _rightFilesPane?.ActiveTab?.SyncRectForced();
        }

        if (IsHandleCreated)
        {
            BeginInvoke(() =>
            {
                if (!IsDisposed)
                {
                    _leftFilesPane?.ActiveTab?.SyncRectForced();
                    if (_isSplitEnabled)
                    {
                        _rightFilesPane?.ActiveTab?.SyncRectForced();
                    }
                }
            });
        }
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WmSysCommand && (m.WParam.ToInt64() & 0xFFF0) == SysMenuAboutId)
        {
            ShowAboutDialog();
            return;
        }

        if (HandleMaximizeButtonMessage(ref m))
        {
            return;
        }

        if (m.Msg == NativeMethods.WM_NCCALCSIZE && m.WParam != IntPtr.Zero)
        {
            NativeMethods.NCCALCSIZE_PARAMS ncParams =
                Marshal.PtrToStructure<NativeMethods.NCCALCSIZE_PARAMS>(m.LParam);

            if (WindowState == FormWindowState.Maximized)
            {
                ncParams.rgrc0.Left += 8;
                ncParams.rgrc0.Top += 8;
                ncParams.rgrc0.Right -= 8;
                ncParams.rgrc0.Bottom -= 8;
            }
            else
            {
                // Preserve native 7px invisible Windows 11 DWM resize border on Left, Right, and Bottom
                ncParams.rgrc0.Left += 7;
                ncParams.rgrc0.Top += 1;
                ncParams.rgrc0.Right -= 7;
                ncParams.rgrc0.Bottom -= 7;
            }

            Marshal.StructureToPtr(ncParams, m.LParam, false);
            m.Result = IntPtr.Zero;
            return;
        }

        base.WndProc(ref m);

        if (m.Msg == NativeMethods.WM_NCHITTEST &&
            WindowState == FormWindowState.Normal &&
            m.Result == (IntPtr)NativeMethods.HTCLIENT)
        {
            Point pt = PointToClient(new Point(m.LParam.ToInt32()));
            const int grip = 7;
            const int corner = 14;

            bool left = pt.X < grip;
            bool right = pt.X >= ClientSize.Width - grip;
            bool top = pt.Y < grip;
            bool bottom = pt.Y >= ClientSize.Height - grip;

            if (top && pt.X < corner) m.Result = (IntPtr)NativeMethods.HTTOPLEFT;
            else if (top && pt.X >= ClientSize.Width - corner) m.Result = (IntPtr)NativeMethods.HTTOPRIGHT;
            else if (bottom && pt.X < corner) m.Result = (IntPtr)NativeMethods.HTBOTTOMLEFT;
            else if (bottom && pt.X >= ClientSize.Width - corner) m.Result = (IntPtr)NativeMethods.HTBOTTOMRIGHT;
            else if (left) m.Result = (IntPtr)NativeMethods.HTLEFT;
            else if (right) m.Result = (IntPtr)NativeMethods.HTRIGHT;
            else if (top) m.Result = (IntPtr)NativeMethods.HTTOP;
            else if (bottom) m.Result = (IntPtr)NativeMethods.HTBOTTOM;
        }

        if (m.Msg == NativeMethods.WM_NCHITTEST &&
            m.Result == (IntPtr)NativeMethods.HTCLIENT &&
            _titleTabBar.IsHandleCreated &&
            _maxCaptionBounds.Contains(_titleTabBar.PointToClient(ScreenPointFromLParam(m.LParam))))
        {
            m.Result = (IntPtr)HtMaxButton;
        }
    }

    private const int HtMaxButton = 9;
    private const int WmNcMouseMove = 0x00A0;
    private const int WmNcLButtonDown = 0x00A1;
    private const int WmNcLButtonUp = 0x00A2;
    private const int WmNcLButtonDblClk = 0x00A3;
    private const int WmNcMouseLeave = 0x02A2;
    private bool _maxButtonPressed;

    /// <summary>
    /// The drawn Maximize button, reached through HTMAXBUTTON (needed for Windows 11 Snap layouts):
    /// non-client hover, press and release are handled here instead of by Windows' classic caption button.
    /// </summary>
    private bool HandleMaximizeButtonMessage(ref Message m)
    {
        bool onMax = m.WParam.ToInt64() == HtMaxButton;
        switch (m.Msg)
        {
            case WmNcMouseMove:
                if (onMax)
                {
                    TrackNonClientLeave();
                    SetCaptionHover(2);
                }
                else
                {
                    SetCaptionHover(0);
                }

                return false;
            case WmNcMouseLeave:
                _maxButtonPressed = false;
                SetCaptionHover(0);
                return false;
            case WmNcLButtonDown or WmNcLButtonDblClk when onMax:
                _maxButtonPressed = true;
                m.Result = IntPtr.Zero;
                return true;
            case WmNcLButtonUp when onMax:
                if (_maxButtonPressed)
                {
                    _maxButtonPressed = false;
                    ToggleMaximizeRestore();
                }

                m.Result = IntPtr.Zero;
                return true;
            default:
                return false;
        }
    }

    private void SetCaptionHover(int button)
    {
        if (_hoveredCaptionBtn != button)
        {
            _hoveredCaptionBtn = button;
            _titleTabBar.Invalidate();
        }
    }

    private void TrackNonClientLeave()
    {
        NativeMethods.TRACKMOUSEEVENT tme = new()
        {
            cbSize = (uint)Marshal.SizeOf<NativeMethods.TRACKMOUSEEVENT>(),
            dwFlags = 0x00000002 /* TME_LEAVE */ | 0x00000010 /* TME_NONCLIENT */,
            hwndTrack = Handle
        };
        NativeMethods.TrackMouseEvent(ref tme);
    }

    private static Point ScreenPointFromLParam(IntPtr lParam)
    {
        long value = lParam.ToInt64();
        return new Point((short)(value & 0xFFFF), (short)((value >> 16) & 0xFFFF));
    }

    private void ToggleMaximizeRestore()
    {
        if (WindowState == FormWindowState.Maximized)
        {
            WindowState = FormWindowState.Normal;
        }
        else
        {
            MaximizedBounds = Screen.FromHandle(Handle).WorkingArea;
            WindowState = FormWindowState.Maximized;
        }

        _titleTabBar.Invalidate();
    }

    // =====================================================================
    // Unified Top Title & Dual-Zone Tab Bar (Tabs + Minimize/Maximize/Close)
    // =====================================================================
    private int GetLeftFilesPaneHorizontalStartX()
    {
        int x = _mainSplit.Left + _mainSplit.SplitterDistance + _mainSplit.SplitterWidth;
        int maxStart = Math.Max(160, _titleTabBar.Width - 138 - 260);
        return Math.Clamp(x, 120, maxStart);
    }

    private int GetRightFilesPaneHorizontalStartX()
    {
        int x = GetLeftFilesPaneHorizontalStartX() +
                _filesSplit.SplitterDistance + _filesSplit.SplitterWidth;
        int maxStart = Math.Max(320, _titleTabBar.Width - 138 - 160);
        return Math.Clamp(x, GetLeftFilesPaneHorizontalStartX() + 140, maxStart);
    }

    /// <summary>Redraws the title bar (after the title bar ornament changed).</summary>
    internal void RepaintTitleBar() => _titleTabBar.Invalidate();

    private void OnTitleTabBarPaint(object? sender, PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        int barW = _titleTabBar.Width;
        int barH = _titleTabBar.Height;

        // Optional pattern engraved behind the tabs (Preferences > Title Bar Ornament)
        // (clear of the app icon on the left and the Minimize / Maximize / Close buttons on the right)
        TitleOrnament.Draw(g, new Rectangle(40, 0, Math.Max(0, barW - 40 - 46 * 3), barH - 1),
            AppTheme.TitleOrnament, _titleBarBg, _isDarkMode);

        // Bottom border separating title bar from the Navigation/Address row
        using (Pen bottomPen = new(_borderColor, 1))
        {
            g.DrawLine(bottomPen, 0, barH - 1, barW, barH - 1);
        }

        // 1. Caption buttons on the far right (Minimize, Maximize/Restore, Close)
        const int capBtnW = 46;
        int capBtnH = barH - 1;
        _closeCaptionBounds = new Rectangle(barW - capBtnW, 0, capBtnW, capBtnH);
        _maxCaptionBounds = new Rectangle(barW - capBtnW * 2, 0, capBtnW, capBtnH);
        _minCaptionBounds = new Rectangle(barW - capBtnW * 3, 0, capBtnW, capBtnH);

        DrawCaptionButtons(g);

        _titleTabHits.Clear();
        _leftPaneAddTabBounds = Rectangle.Empty;
        _rightPaneAddTabBounds = Rectangle.Empty;

        int captionLeft = _minCaptionBounds.Left;
        int leftZoneStartX = GetLeftFilesPaneHorizontalStartX();

        // Draw App Icon and Name ("Explorer2") on the left side of the title bar above the Left Source Pane
        int iconY = (barH - 18) / 2;
        g.DrawImage(_titleAppIcon, new Rectangle(12, iconY, 18, 18));
        _appIconBounds = new Rectangle(6, 0, 30, barH);

        // The "Explorer2" name is shown only in split mode, where the tabs start above the file pane;
        // in normal mode the tabs start right after the icon, like File Explorer.
        int brandMaxRight = Math.Max(40, leftZoneStartX - 10);
        if (_isSplitEnabled && brandMaxRight > 42)
        {
            Rectangle brandTextRect = new(36, 0, brandMaxRight - 36, barH);
            TextRenderer.DrawText(
                g,
                "Explorer2",
                _tabActiveFont,
                brandTextRect,
                _textColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        if (_isSplitEnabled)
        {
            int rightZoneStartX = GetRightFilesPaneHorizontalStartX();
            int leftZoneMaxRight = Math.Max(leftZoneStartX + 110, rightZoneStartX - 10);
            int rightZoneMaxRight = Math.Max(rightZoneStartX + 110, captionLeft - 10);

            // Zone 1 (Vertically aligned above Left Files Pane): Tabs for Left Files Pane
            DrawPaneTabZone(
                g,
                _leftFilesPane,
                startX: leftZoneStartX,
                maxRightX: leftZoneMaxRight,
                isLeftZone: true,
                out _leftPaneAddTabBounds);

            // Zone 2 (Vertically aligned above Right Files Pane): Tabs for Right Files Pane
            DrawPaneTabZone(
                g,
                _rightFilesPane,
                startX: rightZoneStartX,
                maxRightX: rightZoneMaxRight,
                isLeftZone: false,
                out _rightPaneAddTabBounds);
        }
        else
        {
            // Single-pane mode: tabs start right after the app icon
            int normalStartX = _appIconBounds.Right + 4;
            DrawPaneTabZone(
                g,
                _leftFilesPane,
                startX: normalStartX,
                maxRightX: Math.Max(normalStartX + 140, captionLeft - 12),
                isLeftZone: true,
                out _leftPaneAddTabBounds);
        }
    }

    private void DrawPaneTabZone(
        Graphics g,
        TabbedExplorerPane pane,
        int startX,
        int maxRightX,
        bool isLeftZone,
        out Rectangle addBtnBounds)
    {
        IReadOnlyList<ExplorerTabInstance> tabs = pane.Tabs;
        int count = tabs.Count;
        int topY = 7;
        int tabHeight = _titleTabBar.Height - topY;
        const int addBtnW = 30;
        const int addBtnH = 24;

        int availableWidth = Math.Max(80, maxRightX - startX - addBtnW - 8);
        int tabWidth = count > 0 ? Math.Clamp(availableWidth / count, 96, 220) : 180;

        int currentX = startX;
        for (int i = 0; i < count; i++)
        {
            ExplorerTabInstance tab = tabs[i];
            bool isPaneActiveTab = tab == pane.ActiveTab;
            bool isWindowSelectedTab = isPaneActiveTab && pane == _selectedPane;

            int hitIndex = _titleTabHits.Count;
            bool isHovered = hitIndex == _hoveredTitleTabIndex;

            Rectangle tabRect = new(currentX, topY, tabWidth - 2, tabHeight);
            Rectangle closeRect = new(tabRect.Right - 24, tabRect.Top + (tabRect.Height - 18) / 2, 18, 18);
            _titleTabHits.Add(new TitleTabHitBox(pane, tab, i, tabRect, closeRect));

            bool isBeingDragged = _isDraggingTab && tab == _pressedTab;
            if (isPaneActiveTab || isBeingDragged)
            {
                Color tabFill = isWindowSelectedTab
                    ? _surfaceBg
                    : _palette.InactiveTab;

                using (GraphicsPath tabPath = CreateTopRoundedTabPath(tabRect, 8))
                using (SolidBrush tabBrush = new(tabFill))
                using (Pen tabBorderPen = new(isBeingDragged ? _accentColor : _borderColor, isBeingDragged ? 1.5f : 1f))
                {
                    g.FillPath(tabBrush, tabPath);
                    g.DrawPath(tabBorderPen, tabPath);
                }

                // Seamlessly connect the active tab to the Navigation/Address row below
                if (isWindowSelectedTab)
                {
                    using SolidBrush seamlessBottom = new(_surfaceBg);
                    g.FillRectangle(seamlessBottom, tabRect.Left + 1, tabRect.Bottom - 2, tabRect.Width - 2, 3);
                }
            }
            else
            {
                if (isHovered)
                {
                    Rectangle hoverRect = new(tabRect.Left + 2, tabRect.Top + 2, tabRect.Width - 4, tabRect.Height - 4);
                    using GraphicsPath hoverPath = IconFactory.CreateRoundedRect(hoverRect, 6);
                    using SolidBrush hoverBrush = new(_titleTabHoverBg);
                    g.FillPath(hoverBrush, hoverPath);
                }

                bool nextIsActive = i + 1 < count && tabs[i + 1] == pane.ActiveTab;
                if (!nextIsActive)
                {
                    using Pen divPen = new(_borderColor, 1f);
                    g.DrawLine(divPen, tabRect.Right, tabRect.Top + 7, tabRect.Right, tabRect.Bottom - 7);
                }
            }

            // 16x16 native folder/device icon on left of tab
            int textLeft = tabRect.Left + 10;
            if (tab.TabIcon is not null)
            {
                int iconY = tabRect.Top + (tabRect.Height - 16) / 2;
                g.DrawImage(tab.TabIcon, new Rectangle(textLeft, iconY, 16, 16));
                textLeft += 22;
            }

            Rectangle textRect = new(textLeft, tabRect.Top + 1, Math.Max(10, closeRect.Left - textLeft - 4), tabRect.Height - 2);
            TextRenderer.DrawText(
                g,
                tab.TabDisplayHeader,
                isWindowSelectedTab ? _tabActiveFont : _tabFont,
                textRect,
                isPaneActiveTab ? _textColor : _mutedTextColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            if (_hoveredTitleTabCloseIndex == hitIndex)
            {
                using GraphicsPath closeBgPath = IconFactory.CreateRoundedRect(closeRect, 4);
                using SolidBrush closeHoverBrush = new(_palette.TabCloseHover);
                g.FillPath(closeHoverBrush, closeBgPath);
            }

            Color closeColor = isPaneActiveTab ? _textColor : _mutedTextColor;
            using (Pen xPen = new(closeColor, 1.3f))
            {
                int cx = closeRect.Left + closeRect.Width / 2;
                int cy = closeRect.Top + closeRect.Height / 2;
                g.DrawLine(xPen, cx - 3.5f, cy - 3.5f, cx + 3.5f, cy + 3.5f);
                g.DrawLine(xPen, cx + 3.5f, cy - 3.5f, cx - 3.5f, cy + 3.5f);
            }

            currentX += tabWidth;
        }

        // '+' Add New Tab button for this pane's tab zone
        addBtnBounds = new Rectangle(currentX + 4, topY + (tabHeight - addBtnH) / 2, addBtnW, addBtnH);
        bool addHovered = (isLeftZone && _hoveredAddBtnZone == 1) || (!isLeftZone && _hoveredAddBtnZone == 2);
        if (addHovered)
        {
            using GraphicsPath addPath = IconFactory.CreateRoundedRect(addBtnBounds, 5);
            using SolidBrush addHoverBrush = new(_titleTabHoverBg);
            g.FillPath(addHoverBrush, addPath);
        }

        using (Pen plusPen = new(_textColor, 1.4f))
        {
            int px = addBtnBounds.Left + addBtnBounds.Width / 2;
            int py = addBtnBounds.Top + addBtnBounds.Height / 2;
            g.DrawLine(plusPen, px - 4.5f, py, px + 4.5f, py);
            g.DrawLine(plusPen, px, py - 4.5f, px, py + 4.5f);
        }
    }

    private void DrawCaptionButtons(Graphics g)
    {
        // Minimize button (─)
        if (_hoveredCaptionBtn == 1)
        {
            using SolidBrush b = new(_titleTabHoverBg);
            g.FillRectangle(b, _minCaptionBounds);
        }
        using (Pen p = new(_textColor, 1.2f))
        {
            int cx = _minCaptionBounds.Left + _minCaptionBounds.Width / 2;
            int cy = _minCaptionBounds.Top + _minCaptionBounds.Height / 2;
            g.DrawLine(p, cx - 5, cy, cx + 5, cy);
        }

        // Maximize / Restore button (□)
        if (_hoveredCaptionBtn == 2)
        {
            using SolidBrush b = new(_titleTabHoverBg);
            g.FillRectangle(b, _maxCaptionBounds);
        }
        using (Pen p = new(_textColor, 1.2f))
        {
            int cx = _maxCaptionBounds.Left + _maxCaptionBounds.Width / 2;
            int cy = _maxCaptionBounds.Top + _maxCaptionBounds.Height / 2;
            if (WindowState == FormWindowState.Maximized)
            {
                g.DrawRectangle(p, cx - 5, cy - 3, 8, 8);
                g.DrawLine(p, cx - 3, cy - 5, cx + 5, cy - 5);
                g.DrawLine(p, cx + 5, cy - 5, cx + 5, cy + 3);
            }
            else
            {
                g.DrawRectangle(p, cx - 5, cy - 5, 10, 10);
            }
        }

        // Close button (✕)
        Color closeIconColor = _textColor;
        if (_hoveredCaptionBtn == 3)
        {
            using SolidBrush b = new(Color.FromArgb(196, 43, 28));
            g.FillRectangle(b, _closeCaptionBounds);
            closeIconColor = Color.White;
        }
        using (Pen p = new(closeIconColor, 1.3f))
        {
            int cx = _closeCaptionBounds.Left + _closeCaptionBounds.Width / 2;
            int cy = _closeCaptionBounds.Top + _closeCaptionBounds.Height / 2;
            g.DrawLine(p, cx - 4.5f, cy - 4.5f, cx + 4.5f, cy + 4.5f);
            g.DrawLine(p, cx + 4.5f, cy - 4.5f, cx - 4.5f, cy + 4.5f);
        }
    }

    private void OnTitleTabBarMouseMove(object? sender, MouseEventArgs e)
    {
        if (_pressedTab is not null && _pressedTabPane is not null && (e.Button & MouseButtons.Left) != 0)
        {
            if (!_isDraggingTab && Math.Abs(e.X - _tabMouseDownLocation.X) >= 6)
            {
                _isDraggingTab = true;
            }

            if (_isDraggingTab)
            {
                HandleTabDragMove(e.X);
                return;
            }
        }

        int newCaption = 0;
        if (_minCaptionBounds.Contains(e.Location)) newCaption = 1;
        else if (_maxCaptionBounds.Contains(e.Location)) newCaption = 2;
        else if (_closeCaptionBounds.Contains(e.Location)) newCaption = 3;

        int newAddZone = 0;
        if (_leftPaneAddTabBounds.Contains(e.Location)) newAddZone = 1;
        else if (_isSplitEnabled && _rightPaneAddTabBounds.Contains(e.Location)) newAddZone = 2;

        int newTabIdx = -1;
        int newCloseIdx = -1;

        for (int i = 0; i < _titleTabHits.Count; i++)
        {
            if (_titleTabHits[i].TabBounds.Contains(e.Location))
            {
                newTabIdx = i;
                if (_titleTabHits[i].CloseBounds.Contains(e.Location))
                {
                    newCloseIdx = i;
                }
                break;
            }
        }

        if (newCaption != _hoveredCaptionBtn ||
            newAddZone != _hoveredAddBtnZone ||
            newTabIdx != _hoveredTitleTabIndex ||
            newCloseIdx != _hoveredTitleTabCloseIndex)
        {
            _hoveredCaptionBtn = newCaption;
            _hoveredAddBtnZone = newAddZone;
            _hoveredTitleTabIndex = newTabIdx;
            _hoveredTitleTabCloseIndex = newCloseIdx;
            _titleTabBar.Invalidate();
        }
    }

    private void OnTitleTabBarMouseLeave(object? sender, EventArgs e)
    {
        // Moving onto Maximize leaves the panel (the form takes the mouse there as HTMAXBUTTON)
        if (_maxCaptionBounds.Contains(_titleTabBar.PointToClient(Cursor.Position)))
        {
            if (_hoveredAddBtnZone != 0 || _hoveredTitleTabIndex != -1 || _hoveredTitleTabCloseIndex != -1)
            {
                _hoveredAddBtnZone = 0;
                _hoveredTitleTabIndex = -1;
                _hoveredTitleTabCloseIndex = -1;
                _titleTabBar.Invalidate();
            }

            return;
        }

        if (_hoveredCaptionBtn != 0 ||
            _hoveredAddBtnZone != 0 ||
            _hoveredTitleTabIndex != -1 ||
            _hoveredTitleTabCloseIndex != -1)
        {
            _hoveredCaptionBtn = 0;
            _hoveredAddBtnZone = 0;
            _hoveredTitleTabIndex = -1;
            _hoveredTitleTabCloseIndex = -1;
            _titleTabBar.Invalidate();
        }
    }

    private void OnTitleTabBarMouseDown(object? sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left && _appIconBounds.Contains(e.Location))
        {
            // Like a native window: clicking the app icon opens the window (system) menu
            ShowSystemMenu(_titleTabBar.PointToScreen(new Point(_appIconBounds.Left, _appIconBounds.Bottom)));
            return;
        }

        if (e.Button == MouseButtons.Left)
        {
            if (_minCaptionBounds.Contains(e.Location))
            {
                WindowState = FormWindowState.Minimized;
                return;
            }

            if (_maxCaptionBounds.Contains(e.Location))
            {
                ToggleMaximizeRestore();
                return;
            }

            if (_closeCaptionBounds.Contains(e.Location))
            {
                Close();
                return;
            }

            if (_leftPaneAddTabBounds.Contains(e.Location))
            {
                SetSelectedPane(_leftFilesPane);
                _leftFilesPane.AddNewTab(activate: true);
                return;
            }

            if (_isSplitEnabled && _rightPaneAddTabBounds.Contains(e.Location))
            {
                SetSelectedPane(_rightFilesPane);
                _rightFilesPane.AddNewTab(activate: true);
                return;
            }

            for (int i = 0; i < _titleTabHits.Count; i++)
            {
                TitleTabHitBox hit = _titleTabHits[i];
                if (hit.CloseBounds.Contains(e.Location))
                {
                    hit.Pane.CloseTab(hit.Tab);
                    return;
                }

                if (hit.TabBounds.Contains(e.Location))
                {
                    SetSelectedPane(hit.Pane);
                    hit.Pane.SelectTab(hit.Tab, notifyPaneSelected: true);
                    _pressedTab = hit.Tab;
                    _pressedTabPane = hit.Pane;
                    _tabMouseDownLocation = e.Location;
                    _isDraggingTab = false;
                    _titleTabBar.Capture = true;
                    return;
                }
            }

            // Dragging unoccupied title-bar space moves the window natively
            NativeMethods.ReleaseCapture();
            NativeMethods.SendMessage(
                Handle,
                (uint)NativeMethods.WM_NCLBUTTONDOWN,
                (IntPtr)NativeMethods.HTCAPTION,
                IntPtr.Zero);
        }
        else if (e.Button == MouseButtons.Middle)
        {
            for (int i = 0; i < _titleTabHits.Count; i++)
            {
                if (_titleTabHits[i].TabBounds.Contains(e.Location))
                {
                    _titleTabHits[i].Pane.CloseTab(_titleTabHits[i].Tab);
                    return;
                }
            }
        }
    }

    private void OnTitleTabBarMouseUp(object? sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Right)
        {
            for (int i = 0; i < _titleTabHits.Count; i++)
            {
                if (_titleTabHits[i].TabBounds.Contains(e.Location))
                {
                    ShowTabContextMenu(_titleTabHits[i].Pane, _titleTabHits[i].Tab, _titleTabBar.PointToScreen(e.Location));
                    return;
                }
            }

            // Empty title-bar space and the app icon: the window menu, as on a native title bar
            if (!_minCaptionBounds.Contains(e.Location) &&
                !_maxCaptionBounds.Contains(e.Location) &&
                !_closeCaptionBounds.Contains(e.Location) &&
                !_leftPaneAddTabBounds.Contains(e.Location) &&
                !(_isSplitEnabled && _rightPaneAddTabBounds.Contains(e.Location)))
            {
                ShowSystemMenu(_titleTabBar.PointToScreen(e.Location));
            }

            return;
        }

        if (_pressedTab is not null || _isDraggingTab)
        {
            _pressedTab = null;
            _pressedTabPane = null;
            _isDraggingTab = false;
            _titleTabBar.Capture = false;
            _titleTabBar.Invalidate();
        }
    }

    /// <summary>File Explorer's tab menu (Windows 11 22H2+), plus moving the tab to the other pane in split mode.</summary>
    private void ShowTabContextMenu(TabbedExplorerPane pane, ExplorerTabInstance tab, Point screenPoint)
    {
        ContextMenuStrip menu = Win11MenuRenderer.CreateMenu(_isDarkMode, _uiFont);
        void Add(string text, Action onClick, bool enabled = true, string? shortcut = null)
        {
            ToolStripMenuItem item = Win11MenuRenderer.CreateMenuItem(text, _isDarkMode, (_, _) => onClick(), shortcutDisplay: shortcut);
            item.Enabled = enabled;
            menu.Items.Add(item);
        }

        int index = pane.IndexOfTab(tab);
        int count = pane.Tabs.Count;

        Add("New tab", () =>
        {
            SetSelectedPane(pane);
            pane.AddNewTab(activate: true);
        }, shortcut: "Ctrl+T");
        Add("Duplicate tab", () =>
        {
            SetSelectedPane(pane);
            ExplorerTabInstance copy = pane.AddNewTab(tab.FolderPath, activate: true);
            int from = pane.IndexOfTab(copy);
            int to = pane.IndexOfTab(tab) + 1;
            if (from > to)
            {
                pane.MoveTab(from, to);
            }
        });

        if (_isSplitEnabled)
        {
            TabbedExplorerPane other = pane == _leftFilesPane ? _rightFilesPane : _leftFilesPane;
            Add(pane == _leftFilesPane ? "Move tab to right pane" : "Move tab to left pane", () =>
            {
                if (pane.TryTransferTabTo(tab, other, other.Tabs.Count))
                {
                    SetSelectedPane(other);
                    _titleTabBar.Invalidate();
                }
            }, enabled: count > 1);
        }

        menu.Items.Add(new ToolStripSeparator());
        Add("Close tab", () => pane.CloseTab(tab), shortcut: "Ctrl+W");
        Add("Close other tabs", () =>
        {
            foreach (ExplorerTabInstance other in pane.Tabs.Where(t => t != tab).ToList())
            {
                pane.CloseTab(other);
            }
        }, enabled: count > 1);
        Add("Close tabs to the right", () =>
        {
            foreach (ExplorerTabInstance other in pane.Tabs.Skip(pane.IndexOfTab(tab) + 1).ToList())
            {
                pane.CloseTab(other);
            }
        }, enabled: index >= 0 && index < count - 1);

        menu.Show(screenPoint);
    }

    private void HandleTabDragMove(int mouseX)
    {
        if (_pressedTab is null || _pressedTabPane is null)
        {
            return;
        }

        // Support dragging a tab across to the other pane when Split View is active and source pane has >1 tab
        if (_isSplitEnabled && _pressedTabPane.Tabs.Count > 1)
        {
            int rightZoneStart = GetRightFilesPaneHorizontalStartX();
            if (_pressedTabPane == _leftFilesPane && mouseX >= rightZoneStart + 10)
            {
                if (_leftFilesPane.TryTransferTabTo(_pressedTab, _rightFilesPane, 0))
                {
                    _pressedTabPane = _rightFilesPane;
                    SetSelectedPane(_rightFilesPane);
                    _titleTabBar.Invalidate();
                    return;
                }
            }
            else if (_pressedTabPane == _rightFilesPane && mouseX < rightZoneStart - 10)
            {
                if (_rightFilesPane.TryTransferTabTo(_pressedTab, _leftFilesPane, _leftFilesPane.Tabs.Count))
                {
                    _pressedTabPane = _leftFilesPane;
                    SetSelectedPane(_leftFilesPane);
                    _titleTabBar.Invalidate();
                    return;
                }
            }
        }

        int currentIdx = _pressedTabPane.IndexOfTab(_pressedTab);
        if (currentIdx < 0)
        {
            return;
        }

        foreach (TitleTabHitBox hit in _titleTabHits)
        {
            if (hit.Pane != _pressedTabPane || hit.Tab == _pressedTab)
            {
                continue;
            }

            int midX = hit.TabBounds.Left + hit.TabBounds.Width / 2;
            if ((currentIdx < hit.TabIndexInPane && mouseX > midX) ||
                (currentIdx > hit.TabIndexInPane && mouseX < midX))
            {
                _pressedTabPane.MoveTab(currentIdx, hit.TabIndexInPane);
                _titleTabBar.Invalidate();
                break;
            }
        }
    }

    private void OnTitleTabBarMouseDoubleClick(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left)
        {
            return;
        }

        // Only toggle maximize/restore when double-clicking empty title-bar area
        if (_minCaptionBounds.Contains(e.Location) ||
            _maxCaptionBounds.Contains(e.Location) ||
            _closeCaptionBounds.Contains(e.Location) ||
            _leftPaneAddTabBounds.Contains(e.Location) ||
            (_isSplitEnabled && _rightPaneAddTabBounds.Contains(e.Location)))
        {
            return;
        }

        for (int i = 0; i < _titleTabHits.Count; i++)
        {
            if (_titleTabHits[i].TabBounds.Contains(e.Location))
            {
                return;
            }
        }

        ToggleMaximizeRestore();
    }

    private static GraphicsPath CreateTopRoundedTabPath(Rectangle rect, int radius)
    {
        GraphicsPath path = new();
        int d = Math.Max(2, radius * 2);
        path.AddLine(rect.Left, rect.Bottom, rect.Left, rect.Top + radius);
        path.AddArc(rect.Left, rect.Top, d, d, 180, 90);
        path.AddArc(rect.Right - d, rect.Top, d, d, 270, 90);
        path.AddLine(rect.Right, rect.Top + radius, rect.Right, rect.Bottom);
        return path;
    }

    // =====================================================================
    // Dual-Pane & Active Pane Management
    // =====================================================================
    public void OpenOrFocusFolder(string? leftPath, string? rightPath = null, bool ensureSplitOn = true)
    {
        if (WindowState == FormWindowState.Minimized)
        {
            WindowState = FormWindowState.Normal;
        }

        if (ensureSplitOn && !_isSplitEnabled)
        {
            ToggleDualPaneSplit();
        }

        if (!string.IsNullOrWhiteSpace(leftPath))
        {
            if (_leftFilesPane.ActiveTab is not null)
            {
                _leftFilesPane.ActiveTab.NavigateToPath(leftPath);
            }
            else
            {
                _leftFilesPane.AddNewTab(leftPath, activate: true);
            }
        }

        if (!string.IsNullOrWhiteSpace(rightPath))
        {
            if (_rightFilesPane.ActiveTab is not null)
            {
                _rightFilesPane.ActiveTab.NavigateToPath(rightPath);
            }
            else
            {
                _rightFilesPane.AddNewTab(rightPath, activate: true);
            }
        }

        Show();
        Activate();
        NativeMethods.SetForegroundWindow(Handle);

        if (_isSplitEnabled && _filesSplit.Width > 500)
        {
            try
            {
                _filesSplit.SplitterDistance = _filesSplit.Width / 2;
            }
            catch
            {
                // Ignore
            }
        }

        SyncAllPaneViewRects();
    }

    /// <summary>
    /// Closing the last left tab: in split mode the right pane's tabs move into the (single) left
    /// pane and become current, and the window drops to normal mode. Otherwise the window closes.
    /// </summary>
    private void OnLeftPaneLastTabClosing()
    {
        ExplorerTabInstance? closingTab = _leftFilesPane.ActiveTab;
        if (!_isSplitEnabled || _rightFilesPane.Tabs.Count == 0 || closingTab is null)
        {
            Close();
            return;
        }

        _rightFilesPane.MoveAllTabsTo(_leftFilesPane);
        _leftFilesPane.CloseTab(closingTab);
        CollapseSplitToLeftPane();
    }

    /// <summary>
    /// Closing the last right tab closes the right pane and returns to normal mode.
    /// </summary>
    private void OnRightPaneLastTabClosing()
    {
        if (!_isSplitEnabled)
        {
            return;
        }

        _rightFilesPane.CloseAllTabs();
        CollapseSplitToLeftPane();
    }

    private void CollapseSplitToLeftPane()
    {
        if (_isSplitEnabled)
        {
            ToggleDualPaneSplit();
        }

        SetSelectedPane(_leftFilesPane);
        _leftFilesPane.ActiveTab?.FocusFileListView();
    }

    public void ToggleDualPaneSplit()
    {
        _isSplitEnabled = !_isSplitEnabled;
        _filesSplit.Panel2Collapsed = !_isSplitEnabled;

        if (_isSplitEnabled && _rightFilesPane.Tabs.Count == 0)
        {
            // The right pane was closed earlier; reopen it on the left pane's current folder.
            _rightFilesPane.AddNewTab(_leftFilesPane.ActiveTab?.FolderPath, activate: true);
        }

        if (_isSplitEnabled)
        {
            if (_filesSplit.Width > 500)
            {
                try
                {
                    _filesSplit.SplitterDistance = _filesSplit.Width / 2;
                }
                catch
                {
                    // Ignore
                }
            }

            _rightFilesPane.ActiveTab?.EnsureInitialized();
            SetSelectedPane(_rightFilesPane);
            _rightFilesPane.ActiveTab?.FocusFileListView();
        }
        else if (_selectedPane == _rightFilesPane)
        {
            SetSelectedPane(_leftFilesPane);
        }

        ApplyCommanderMode();
        SyncAllPaneViewRects();
        _titleTabBar.Invalidate();
        Invalidate(true);
    }

    public void TogglePreviewPane()
    {
        _isPreviewEnabled = !_isPreviewEnabled;
        _previewPane.Visible = _isPreviewEnabled;
        if (_isPreviewEnabled)
        {
            _previewPane.UpdatePreview(_selectedPane?.ActiveTab?.GetFirstSelectedItemPath());
        }
        else
        {
            _previewPane.ClearPreview();
        }

        SyncAllPaneViewRects();
        Invalidate(true);
    }

    /// <param name="moveTreeHighlight">
    /// False when only focus moves between the panes (Tab, a click in the other pane): the nav tree
    /// keeps its highlight and changes only when a pane navigates.
    /// </param>
    public void SetSelectedPane(TabbedExplorerPane pane, bool moveTreeHighlight = true)
    {
        if (!_isSplitEnabled && pane == _rightFilesPane)
        {
            pane = _leftFilesPane;
        }

        _selectedPane = pane;
        _leftFilesPane.SetIsActivePane(pane == _leftFilesPane);
        _rightFilesPane.SetIsActivePane(pane == _rightFilesPane);

        _titleTabBar.Invalidate();
        SyncTopAndBottomBarsWithActiveTab(pane.ActiveTab, moveTreeHighlight);
    }

    private void OnPaneActiveTabStateChanged(TabbedExplorerPane pane, ExplorerTabInstance tab)
    {
        // A navigation creates a new shell view window: let it show dark menus too
        if (IsHandleCreated)
        {
            AppTheme.AllowDarkForWindowTree(Handle);
        }

        if (_initialFocusPending && pane == _selectedPane && IsHandleCreated)
        {
            BeginInvoke(FocusInitialFileList);
        }

        if (_refocusTreeAfterNavigation && pane == _selectedPane && IsHandleCreated)
        {
            _refocusTreeAfterNavigation = false;
            KeepFocusInTreeAfterNavigation(pane);
        }

        _titleTabBar.Invalidate();
        if (pane == _selectedPane)
        {
            SyncTopAndBottomBarsWithActiveTab(tab);
        }
    }

    private void SyncTopAndBottomBarsWithActiveTab(ExplorerTabInstance? tab, bool moveTreeHighlight = true)
    {
        if (tab is null)
        {
            return;
        }

        if (!_isEditingAddress)
        {
            _addressTextBox.Text = tab.DisplayPath;
            RebuildBreadcrumbs(tab);
            _breadcrumbView.Invalidate();
        }

        // The search box follows the active tab: its query while it shows results, else the placeholder.
        _searchPlaceholder = tab.IsShowingSearch ? "Search" : $"Search {tab.Title}";
        if (!_searchTextBox.Focused)
        {
            if (tab.IsShowingSearch && !string.IsNullOrEmpty(tab.SearchQuery))
            {
                _isSearchPlaceholderActive = false;
                _searchTextBox.ForeColor = _textColor;
                _searchTextBox.Text = tab.SearchQuery;
            }
            else
            {
                _isSearchPlaceholderActive = true;
                _searchTextBox.ForeColor = _mutedTextColor;
                _searchTextBox.Text = _searchPlaceholder;
            }

            _searchTextBox.SelectionStart = 0;
        }

        _searchOptionsBtn.Visible = tab.IsShowingSearch;
        _closeSearchBtn.Visible = tab.IsShowingSearch;

        Text = $"{tab.Title} — File Explorer";
        if (moveTreeHighlight)
        {
            _leftSourceTree.SyncHighlightToPath(tab.FolderPath);
        }

        _titleTabBar.Invalidate();
        RefreshStatusInfo(forceRepaint: true);
    }

    private void RefreshStatusInfo(bool forceRepaint = false)
    {
        if (IsDisposed || !Visible)
        {
            return;
        }

        ExplorerTabInstance? activeTab = _selectedPane?.ActiveTab;
        if (activeTab is null)
        {
            return;
        }

        FolderStatusInfo newStatus = activeTab.GetStatusInfo();
        if (forceRepaint || newStatus != _currentStatus)
        {
            _currentStatus = newStatus;
            _statusBarPanel.Invalidate();
        }

        if (_isPreviewEnabled)
        {
            _previewPane.UpdatePreview(activeTab.GetFirstSelectedItemPath());
        }
    }

    // =====================================================================
    // Breadcrumb Address Bar Rendering & Interaction (Matching Native Explorer)
    // =====================================================================
    private void RebuildBreadcrumbs(ExplorerTabInstance? tab)
    {
        _breadcrumbs.Clear();
        _hoveredRootIcon = false;
        _hoveredRootChevron = false;
        _hoveredBreadcrumbIndex = -1;
        _hoveredChevronIndex = -1;

        if (tab is null)
        {
            return;
        }

        List<(string Label, string Target)> rawParts = new();
        string path = tab.DisplayPath;

        if (string.IsNullOrWhiteSpace(path) ||
            path.Equals(ExplorerDetector.HomeShellGuid, StringComparison.OrdinalIgnoreCase) ||
            path.Equals("Home", StringComparison.OrdinalIgnoreCase))
        {
            rawParts.Add(("Home", ExplorerDetector.HomeShellGuid));
        }
        else if (path.Equals("::{20D04FE0-3AEA-1069-A2D8-08002B30309D}", StringComparison.OrdinalIgnoreCase) ||
                 path.Equals("This PC", StringComparison.OrdinalIgnoreCase))
        {
            rawParts.Add(("This PC", "::{20D04FE0-3AEA-1069-A2D8-08002B30309D}"));
        }
        else if (path.Contains(Path.DirectorySeparatorChar) || (path.Length >= 2 && path[1] == ':'))
        {
            rawParts.Add(("This PC", "::{20D04FE0-3AEA-1069-A2D8-08002B30309D}"));

            string[] parts = path.Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries);
            string running = string.Empty;
            for (int i = 0; i < parts.Length; i++)
            {
                running = i == 0 ? parts[0] + Path.DirectorySeparatorChar : Path.Combine(running, parts[i]);
                rawParts.Add((parts[i], running));
            }
        }
        else
        {
            rawParts.Add((tab.Title, tab.ParsingPath));
        }

        int maxSegments = 6;
        if (rawParts.Count > maxSegments)
        {
            rawParts = rawParts.Skip(rawParts.Count - maxSegments).ToList();
        }

        int height = Math.Max(22, _breadcrumbView.Height - 4);
        int topY = (_breadcrumbView.Height - height) / 2;

        _rootIconBounds = new Rectangle(6, topY, 24, height);
        _rootChevronBounds = new Rectangle(30, topY, 16, height);
        _historyChevronBounds = new Rectangle(_breadcrumbView.Width - 30, topY, 26, height);

        int currentX = _rootChevronBounds.Right + 2;
        foreach ((string label, string target) in rawParts)
        {
            Size textSize = TextRenderer.MeasureText(label, _addressFont);
            int segWidth = Math.Min(180, textSize.Width + 14);
            Rectangle labelRect = new(currentX, topY, segWidth, height);
            Rectangle chevRect = new(labelRect.Right, topY, 16, height);
            _breadcrumbs.Add(new BreadcrumbSegment(label, target, labelRect, chevRect));
            currentX = chevRect.Right + 2;
        }
    }

    private void OnBreadcrumbPaint(object? sender, PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        if (_hoveredRootIcon)
        {
            using GraphicsPath p = IconFactory.CreateRoundedRect(_rootIconBounds, 4);
            using SolidBrush b = new(_controlHoverBg);
            g.FillPath(b, p);
        }

        ExplorerTabInstance? tab = _selectedPane?.ActiveTab;
        if (tab?.TabIcon is not null)
        {
            int iconY = (_breadcrumbView.Height - 16) / 2;
            g.DrawImage(tab.TabIcon, new Rectangle(10, iconY, 16, 16));
        }

        if (_hoveredRootChevron)
        {
            using GraphicsPath p = IconFactory.CreateRoundedRect(_rootChevronBounds, 4);
            using SolidBrush b = new(_controlHoverBg);
            g.FillPath(b, p);
        }

        DrawRightChevron(g, _rootChevronBounds, _mutedTextColor);

        for (int i = 0; i < _breadcrumbs.Count; i++)
        {
            BreadcrumbSegment seg = _breadcrumbs[i];

            if (i == _hoveredBreadcrumbIndex)
            {
                using GraphicsPath hoverPath = IconFactory.CreateRoundedRect(seg.LabelBounds, 4);
                using SolidBrush hoverBrush = new(_controlHoverBg);
                g.FillPath(hoverBrush, hoverPath);
            }

            TextRenderer.DrawText(
                g,
                seg.Label,
                _addressFont,
                seg.LabelBounds,
                _textColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            if (i == _hoveredChevronIndex)
            {
                using GraphicsPath chevHoverPath = IconFactory.CreateRoundedRect(seg.ChevronBounds, 4);
                using SolidBrush chevHoverBrush = new(_controlHoverBg);
                g.FillPath(chevHoverBrush, chevHoverPath);
            }

            DrawRightChevron(g, seg.ChevronBounds, _mutedTextColor);
        }

        // Recent folders (like File Explorer's address bar arrow)
        if (_historyChevronBounds.Width > 0)
        {
            using (SolidBrush cover = new(_breadcrumbView.BackColor))
            {
                g.FillRectangle(cover, Rectangle.FromLTRB(_historyChevronBounds.Left - 6, 0, _breadcrumbView.Width, _breadcrumbView.Height));
            }

            if (_hoveredHistoryChevron)
            {
                using GraphicsPath p = IconFactory.CreateRoundedRect(_historyChevronBounds, 4);
                using SolidBrush b = new(_controlHoverBg);
                g.FillPath(b, p);
            }

            DrawDownChevron(g, _historyChevronBounds, _mutedTextColor);
        }
    }

    /// <summary>The address bar's arrow: recently opened folders, newest first.</summary>
    private void ShowFolderHistoryDropdown()
    {
        ContextMenuStrip menu = Win11MenuRenderer.CreateMenu(_isDarkMode, _uiFont);
        foreach (Core.FolderHistoryEntry entry in Core.FolderHistory.Entries)
        {
            string target = entry.Path;
            string text = target.StartsWith("::", StringComparison.Ordinal) || target.StartsWith("shell:", StringComparison.OrdinalIgnoreCase)
                ? entry.Name
                : target;
            menu.Items.Add(Win11MenuRenderer.CreateMenuItem(text, _isDarkMode, (_, _) =>
                _selectedPane?.ActiveTab?.NavigateToPath(target)));
        }

        if (menu.Items.Count == 0)
        {
            ToolStripMenuItem empty = Win11MenuRenderer.CreateMenuItem("(No recent folders)", _isDarkMode);
            empty.Enabled = false;
            menu.Items.Add(empty);
        }
        else
        {
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(Win11MenuRenderer.CreateMenuItem("Clear history", _isDarkMode, (_, _) => Core.FolderHistory.Clear()));
        }

        // As wide as the address bar, like File Explorer's list
        menu.MinimumSize = new Size(_breadcrumbView.Width, 0);
        menu.Show(_breadcrumbView, new Point(0, _breadcrumbView.Height + 2));
    }

    private void OnBreadcrumbMouseMove(object? sender, MouseEventArgs e)
    {
        bool newRootIcon = _rootIconBounds.Contains(e.Location);
        bool newRootChev = !newRootIcon && _rootChevronBounds.Contains(e.Location);
        bool newHistory = _historyChevronBounds.Contains(e.Location);
        int hoveredLabel = -1;
        int hoveredChev = -1;

        if (newHistory != _hoveredHistoryChevron)
        {
            _hoveredHistoryChevron = newHistory;
            _breadcrumbView.Invalidate();
        }

        if (newHistory)
        {
            _breadcrumbView.Cursor = Cursors.Hand;
            if (_hoveredBreadcrumbIndex != -1 || _hoveredChevronIndex != -1 || _hoveredRootIcon || _hoveredRootChevron)
            {
                _hoveredBreadcrumbIndex = -1;
                _hoveredChevronIndex = -1;
                _hoveredRootIcon = false;
                _hoveredRootChevron = false;
                _breadcrumbView.Invalidate();
            }

            return;
        }

        if (!newRootIcon && !newRootChev)
        {
            for (int i = 0; i < _breadcrumbs.Count; i++)
            {
                if (_breadcrumbs[i].LabelBounds.Contains(e.Location))
                {
                    hoveredLabel = i;
                    break;
                }

                if (_breadcrumbs[i].ChevronBounds.Contains(e.Location))
                {
                    hoveredChev = i;
                    break;
                }
            }
        }

        _breadcrumbView.Cursor = (newRootIcon || newRootChev || hoveredLabel >= 0 || hoveredChev >= 0)
            ? Cursors.Hand
            : Cursors.IBeam;

        if (newRootIcon != _hoveredRootIcon ||
            newRootChev != _hoveredRootChevron ||
            hoveredLabel != _hoveredBreadcrumbIndex ||
            hoveredChev != _hoveredChevronIndex)
        {
            _hoveredRootIcon = newRootIcon;
            _hoveredRootChevron = newRootChev;
            _hoveredBreadcrumbIndex = hoveredLabel;
            _hoveredChevronIndex = hoveredChev;
            _breadcrumbView.Invalidate();
        }
    }

    /// <summary>File Explorer's address bar menu; on a folder segment it also opens that folder in a new tab.</summary>
    private void OnBreadcrumbMouseUp(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Right)
        {
            return;
        }

        BreadcrumbSegment? segment = null;
        foreach (BreadcrumbSegment s in _breadcrumbs)
        {
            if (s.LabelBounds.Contains(e.Location))
            {
                segment = s;
                break;
            }
        }

        ContextMenuStrip menu = Win11MenuRenderer.CreateMenu(_isDarkMode, _uiFont);
        if (segment is { } seg)
        {
            menu.Items.Add(Win11MenuRenderer.CreateMenuItem("Open in new tab", _isDarkMode,
                (_, _) => _selectedPane?.AddNewTab(seg.TargetPath, activate: true)));
            menu.Items.Add(new ToolStripSeparator());
        }

        string address = segment is { } target && !target.TargetPath.StartsWith("::", StringComparison.Ordinal)
            ? target.TargetPath
            : segment?.Label ?? _selectedPane?.ActiveTab?.DisplayPath ?? string.Empty;
        ToolStripMenuItem copy = Win11MenuRenderer.CreateMenuItem("Copy address as text", _isDarkMode, (_, _) =>
        {
            try
            {
                Clipboard.SetText(address);
            }
            catch (ExternalException)
            {
                // The clipboard is held by another program
            }
        });
        copy.Enabled = address.Length > 0;
        menu.Items.Add(copy);
        menu.Items.Add(Win11MenuRenderer.CreateMenuItem("Edit address", _isDarkMode, (_, _) => EnterAddressEditMode()));
        ToolStripMenuItem deleteHistory = Win11MenuRenderer.CreateMenuItem("Delete history", _isDarkMode, (_, _) => Core.FolderHistory.Clear());
        deleteHistory.Enabled = Core.FolderHistory.Entries.Count > 0;
        menu.Items.Add(deleteHistory);
        menu.Show(_breadcrumbView.PointToScreen(e.Location));
    }

    private void OnBreadcrumbMouseDown(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left)
        {
            return;
        }

        // Pressing the first breadcrumb icon brings the proper full path and selects it
        if (_rootIconBounds.Contains(e.Location))
        {
            EnterAddressEditMode();
            return;
        }

        if (_rootChevronBounds.Contains(e.Location))
        {
            ShowBreadcrumbRootDropdown(_rootChevronBounds);
            return;
        }

        if (_historyChevronBounds.Contains(e.Location))
        {
            ShowFolderHistoryDropdown();
            return;
        }

        for (int i = 0; i < _breadcrumbs.Count; i++)
        {
            if (_breadcrumbs[i].LabelBounds.Contains(e.Location))
            {
                _selectedPane?.ActiveTab?.NavigateToPath(_breadcrumbs[i].TargetPath);
                return;
            }

            if (_breadcrumbs[i].ChevronBounds.Contains(e.Location))
            {
                ShowBreadcrumbSubfolderDropdown(_breadcrumbs[i].TargetPath, _breadcrumbs[i].ChevronBounds);
                return;
            }
        }

        EnterAddressEditMode();
    }

    private void ShowBreadcrumbRootDropdown(Rectangle anchorRect)
    {
        ContextMenuStrip menu = Win11MenuRenderer.CreateMenu(_isDarkMode, _uiFont);
        menu.Items.Add(Win11MenuRenderer.CreateMenuItem("Home", _isDarkMode, (_, _) =>
            _selectedPane?.ActiveTab?.NavigateToPath(ExplorerDetector.HomeShellGuid)));
        menu.Items.Add(Win11MenuRenderer.CreateMenuItem("This PC", _isDarkMode, (_, _) =>
            _selectedPane?.ActiveTab?.NavigateToPath("::{20D04FE0-3AEA-1069-A2D8-08002B30309D}")));
        menu.Items.Add(Win11MenuRenderer.CreateMenuItem("Desktop", _isDarkMode, (_, _) =>
            _selectedPane?.ActiveTab?.NavigateToPath(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory))));
        menu.Items.Add(Win11MenuRenderer.CreateMenuItem("Documents", _isDarkMode, (_, _) =>
            _selectedPane?.ActiveTab?.NavigateToPath(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments))));
        menu.Items.Add(Win11MenuRenderer.CreateMenuItem("Downloads", _isDarkMode, (_, _) =>
            _selectedPane?.ActiveTab?.NavigateToPath(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"))));
        menu.Items.Add(Win11MenuRenderer.CreateMenuItem("Recycle Bin", _isDarkMode, (_, _) =>
            _selectedPane?.ActiveTab?.NavigateToPath("::{645FF040-5081-101B-9F08-00AA002F954E}")));

        menu.Show(_breadcrumbView, new Point(anchorRect.Left, anchorRect.Bottom + 2));
    }

    private void ShowBreadcrumbSubfolderDropdown(string folderPath, Rectangle anchorRect)
    {
        ContextMenuStrip menu = Win11MenuRenderer.CreateMenu(_isDarkMode, _uiFont);

        if (folderPath.Equals("::{20D04FE0-3AEA-1069-A2D8-08002B30309D}", StringComparison.OrdinalIgnoreCase))
        {
            foreach (DriveInfo drive in DriveInfo.GetDrives())
            {
                try
                {
                    if (!drive.IsReady) continue;
                    string label = string.IsNullOrWhiteSpace(drive.VolumeLabel)
                        ? $"Local Disk ({drive.Name.TrimEnd('\\')})"
                        : $"{drive.VolumeLabel} ({drive.Name.TrimEnd('\\')})";
                    string target = drive.RootDirectory.FullName;
                    menu.Items.Add(Win11MenuRenderer.CreateMenuItem(label, _isDarkMode, (_, _) =>
                        _selectedPane?.ActiveTab?.NavigateToPath(target)));
                }
                catch
                {
                    // Ignore inaccessible drives
                }
            }
        }
        else if (Directory.Exists(folderPath))
        {
            try
            {
                int added = 0;
                foreach (DirectoryInfo dir in new DirectoryInfo(folderPath).EnumerateDirectories())
                {
                    if ((dir.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0)
                    {
                        continue;
                    }

                    string target = dir.FullName;
                    menu.Items.Add(Win11MenuRenderer.CreateMenuItem(dir.Name, _isDarkMode, (_, _) =>
                        _selectedPane?.ActiveTab?.NavigateToPath(target)));

                    added++;
                    if (added >= 40)
                    {
                        break;
                    }
                }
            }
            catch
            {
                // Ignore access denied
            }
        }

        if (menu.Items.Count == 0)
        {
            ToolStripMenuItem empty = Win11MenuRenderer.CreateMenuItem("(No subfolders)", _isDarkMode);
            empty.Enabled = false;
            menu.Items.Add(empty);
        }

        menu.Show(_breadcrumbView, new Point(anchorRect.Left, anchorRect.Bottom + 2));
    }

    private void EnterAddressEditMode()
    {
        if (_isEditingAddress)
        {
            return;
        }

        _isEditingAddress = true;
        _addressTextBox.Text = _selectedPane?.ActiveTab?.DisplayPath ?? string.Empty;
        _breadcrumbView.Visible = false;
        if (_addressTextBox.Tag is Control host)
        {
            host.Visible = true;
        }
        _addressTextBox.Visible = true;
        _addressTextBox.Focus();
        _addressTextBox.SelectAll();
    }

    private void ExitAddressEditMode()
    {
        if (!_isEditingAddress)
        {
            return;
        }

        _isEditingAddress = false;
        _addressTextBox.Visible = false;
        if (_addressTextBox.Tag is Control host)
        {
            host.Visible = false;
        }
        _breadcrumbView.Visible = true;
        RebuildBreadcrumbs(_selectedPane?.ActiveTab);
        _breadcrumbView.Invalidate();
    }

    private void OnAddressTextBoxKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Enter)
        {
            e.SuppressKeyPress = true;
            e.Handled = true;

            string input = _addressTextBox.Text;
            ExitAddressEditMode();

            ExplorerTabInstance? activeTab = _selectedPane?.ActiveTab;
            if (activeTab is not null)
            {
                activeTab.NavigateToPath(input);
                activeTab.HostPanel.Focus();
            }
        }
        else if (e.KeyCode == Keys.Escape)
        {
            e.SuppressKeyPress = true;
            e.Handled = true;
            ExitAddressEditMode();
            _selectedPane?.ActiveTab?.HostPanel.Focus();
        }
    }

    private void RunSearchFromBox()
    {
        if (_isSearchPlaceholderActive)
        {
            return;
        }

        string query = _searchTextBox.Text.Trim();
        _selectedPane?.ActiveTab?.ExecuteSearch(query);
    }

    // =====================================================================
    // Bottom Status Bar Rendering & Interaction (Matching Image 2)
    // =====================================================================
    private void OnStatusBarPaint(object? sender, PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        using (Pen topBorder = new(_borderColor, 1))
        {
            g.DrawLine(topBorder, 0, 0, _statusBarPanel.Width, 0);
        }

        int currentX = 14;
        int centerY = _statusBarPanel.Height / 2;

        string totalText = _currentStatus.TotalItems == 1 ? "1 item" : $"{_currentStatus.TotalItems:N0} items";
        Size totalSize = TextRenderer.MeasureText(g, totalText, _statusFont, Size.Empty, TextFormatFlags.NoPadding);
        Rectangle totalRect = new(currentX, 0, totalSize.Width + 4, _statusBarPanel.Height);
        TextRenderer.DrawText(
            g,
            totalText,
            _statusFont,
            totalRect,
            _textColor,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

        currentX = totalRect.Right + 10;

        using (Pen sepPen = new(_borderColor, 1))
        {
            g.DrawLine(sepPen, currentX, centerY - 7, currentX, centerY + 7);
        }

        currentX += 12;

        if (_currentStatus.SelectedItems > 0)
        {
            string selText = _currentStatus.SelectedItems == 1
                ? "1 item selected"
                : $"{_currentStatus.SelectedItems:N0} items selected";

            if (_currentStatus.HasSelectedFileSize)
            {
                selText += $"  {FormatFileSize(_currentStatus.SelectedSizeBytes)}";
            }

            Size selSize = TextRenderer.MeasureText(g, selText, _statusFont, Size.Empty, TextFormatFlags.NoPadding);
            Rectangle selRect = new(currentX, 0, selSize.Width + 8, _statusBarPanel.Height);
            TextRenderer.DrawText(
                g,
                selText,
                _statusFont,
                selRect,
                _textColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            currentX = selRect.Right + 10;
            using Pen sepPen2 = new(_borderColor, 1);
            g.DrawLine(sepPen2, currentX, centerY - 7, currentX, centerY + 7);
        }

        int btnW = 24;
        int btnH = 22;
        int btnY = (_statusBarPanel.Height - btnH) / 2;

        _statusIconsBtnBounds = new Rectangle(_statusBarPanel.Width - 10 - btnW, btnY, btnW, btnH);
        _statusDetailsBtnBounds = new Rectangle(_statusIconsBtnBounds.Left - 4 - btnW, btnY, btnW, btnH);

        uint currentViewMode = _selectedPane?.ActiveTab?.CurrentViewMode ?? ShellBrowserInterop.FVM_DETAILS;
        bool isDetailsActive = currentViewMode == ShellBrowserInterop.FVM_DETAILS;
        bool isIconsActive = !isDetailsActive;

        DrawStatusViewToggleButton(g, _statusDetailsBtnBounds, isDetailsActive, _hoveredStatusViewBtn == 1, isDetailsIcon: true);
        DrawStatusViewToggleButton(g, _statusIconsBtnBounds, isIconsActive, _hoveredStatusViewBtn == 2, isDetailsIcon: false);

        _statusLeftContentRight = currentX;
        LayoutFunctionKeyBar();
    }

    private void DrawStatusViewToggleButton(Graphics g, Rectangle bounds, bool isActive, bool isHovered, bool isDetailsIcon)
    {
        if (isActive)
        {
            Color activeFill = _palette.ToggleOn;
            Color activeBorder = _palette.ToggleOnBorder;
            using SolidBrush fillBrush = new(activeFill);
            using Pen borderPen = new(activeBorder, 1f);
            g.FillRectangle(fillBrush, bounds);
            g.DrawRectangle(borderPen, bounds.Left, bounds.Top, bounds.Width - 1, bounds.Height - 1);
        }
        else if (isHovered)
        {
            using SolidBrush hoverBrush = new(_controlHoverBg);
            g.FillRectangle(hoverBrush, bounds);
        }

        using Pen iconPen = new(_textColor, 1.2f);
        if (isDetailsIcon)
        {
            int left = bounds.Left + 5;
            int right = bounds.Right - 5;
            int midY = bounds.Top + bounds.Height / 2;
            g.DrawLine(iconPen, left, midY - 5, right, midY - 5);
            g.DrawLine(iconPen, left, midY - 2, right, midY - 2);
            g.DrawLine(iconPen, left, midY + 1, right, midY + 1);
            g.DrawLine(iconPen, left, midY + 4, right, midY + 4);
        }
        else
        {
            Rectangle box = new(bounds.Left + 5, bounds.Top + 4, bounds.Width - 10, bounds.Height - 9);
            g.DrawRectangle(iconPen, box);
            g.DrawLine(iconPen, box.Left + 1, box.Bottom + 2, box.Right - 1, box.Bottom + 2);
        }
    }

    private void OnStatusBarMouseMove(object? sender, MouseEventArgs e)
    {
        int hovered = 0;
        if (_statusDetailsBtnBounds.Contains(e.Location))
        {
            hovered = 1;
        }
        else if (_statusIconsBtnBounds.Contains(e.Location))
        {
            hovered = 2;
        }

        if (hovered != _hoveredStatusViewBtn)
        {
            _hoveredStatusViewBtn = hovered;
            _statusBarPanel.Invalidate();
        }
    }

    private void OnStatusBarMouseDown(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left)
        {
            return;
        }

        if (_statusDetailsBtnBounds.Contains(e.Location))
        {
            _selectedPane?.ActiveTab?.SetViewMode(ShellBrowserInterop.FVM_DETAILS);
            _statusBarPanel.Invalidate();
        }
        else if (_statusIconsBtnBounds.Contains(e.Location))
        {
            _selectedPane?.ActiveTab?.SetViewMode(ShellBrowserInterop.FVM_ICON);
            _statusBarPanel.Invalidate();
        }
    }

    private static string FormatFileSize(long bytes)
    {
        if (bytes < 1024)
        {
            return $"{bytes} bytes";
        }

        double kb = bytes / 1024.0;
        if (kb < 1024)
        {
            return $"{kb:0.#} KB";
        }

        double mb = kb / 1024.0;
        if (mb < 1024)
        {
            return $"{mb:0.#} MB";
        }

        double gb = mb / 1024.0;
        return $"{gb:0.##} GB";
    }

    // =====================================================================
    // Command Bar Menus (New, Sort + Group By, View, More, Share/Copy Path)
    // =====================================================================
    private void ShowNewMenu(Control anchor)
    {
        ContextMenuStrip menu = Win11MenuRenderer.CreateMenu(_isDarkMode, _uiFont);
        menu.Items.Add(Win11MenuRenderer.CreateMenuItem("Folder", _isDarkMode, (_, _) => _selectedPane?.ActiveTab?.CreateNewFolder(), shortcutDisplay: "Ctrl+Shift+N"));
        menu.Items.Add(Win11MenuRenderer.CreateMenuItem("Shortcut", _isDarkMode, (_, _) => _selectedPane?.ActiveTab?.CreateNewShortcut()));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(Win11MenuRenderer.CreateMenuItem("Bitmap image", _isDarkMode, (_, _) => _selectedPane?.ActiveTab?.CreateNewBitmapImage()));
        menu.Items.Add(Win11MenuRenderer.CreateMenuItem("Rich Text Document", _isDarkMode, (_, _) => _selectedPane?.ActiveTab?.CreateNewRichTextDocument()));
        menu.Items.Add(Win11MenuRenderer.CreateMenuItem("Text Document", _isDarkMode, (_, _) => _selectedPane?.ActiveTab?.CreateNewTextDocument()));
        menu.Items.Add(Win11MenuRenderer.CreateMenuItem("Compressed (zipped) Folder", _isDarkMode, (_, _) => _selectedPane?.ActiveTab?.CreateNewZipArchive()));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(Win11MenuRenderer.CreateMenuItem("New Tab in Active Pane", _isDarkMode, (_, _) => _selectedPane?.AddNewTab(activate: true), shortcutDisplay: "Ctrl+T"));
        menu.Show(anchor, new Point(0, anchor.Height + 2));
    }

    private void ShareOrCopyActiveSelection(Control anchor)
    {
        ExplorerTabInstance? activeTab = _selectedPane?.ActiveTab;
        if (activeTab is null)
        {
            return;
        }

        // Open the native Windows share sheet for the selection (what File Explorer's Share does).
        // The Windows.ModernShare verb is a no-op outside explorer.exe, and invoking the
        // ModernSharing handler CLSID as an IExplorerCommand crashed with an AccessViolation.
        List<string> selectedPaths = activeTab.GetSelectedItemPaths();
        if (selectedPaths.Count > 0 && NativeShare.TryShowShareSheet(Handle, selectedPaths))
        {
            return;
        }

        ContextMenuStrip menu = Win11MenuRenderer.CreateMenu(_isDarkMode, _uiFont);
        menu.Items.Add(Win11MenuRenderer.CreateMenuItem("Copy as path", _isDarkMode, (_, _) => CopySelectedOrCurrentPathToClipboard()));
        menu.Items.Add(Win11MenuRenderer.CreateMenuItem("Copy file", _isDarkMode, (_, _) => activeTab.InvokeShellVerb("copy"), shortcutDisplay: "Ctrl+C"));
        menu.Items.Add(Win11MenuRenderer.CreateMenuItem("Properties", _isDarkMode, (_, _) => activeTab.InvokeShellVerb("properties"), shortcutDisplay: "Alt+Enter"));
        menu.Show(anchor, new Point(0, anchor.Height + 2));
    }

    private void ShowSortMenu(Control anchor)
    {
        ContextMenuStrip menu = Win11MenuRenderer.CreateMenu(_isDarkMode, _uiFont);

        void AddSortField(string label, ShellBrowserInterop.PROPERTYKEY key)
        {
            ToolStripMenuItem item = Win11MenuRenderer.CreateMenuItem(
                label,
                _isDarkMode,
                (_, _) =>
                {
                    _currentSortKey = key;
                    _selectedPane?.ActiveTab?.ApplySort(_currentSortKey, _sortAscending);
                },
                isChecked: _currentSortKey.pid == key.pid);
            menu.Items.Add(item);
        }

        AddSortField("Name", ShellBrowserInterop.PKEY_ItemNameDisplay);
        AddSortField("Date modified", ShellBrowserInterop.PKEY_DateModified);
        AddSortField("Type", ShellBrowserInterop.PKEY_ItemTypeText);
        AddSortField("Size", ShellBrowserInterop.PKEY_Size);

        menu.Items.Add(new ToolStripSeparator());

        menu.Items.Add(Win11MenuRenderer.CreateMenuItem(
            "Ascending",
            _isDarkMode,
            (_, _) =>
            {
                _sortAscending = true;
                _selectedPane?.ActiveTab?.ApplySort(_currentSortKey, true);
            },
            isChecked: _sortAscending));

        menu.Items.Add(Win11MenuRenderer.CreateMenuItem(
            "Descending",
            _isDarkMode,
            (_, _) =>
            {
                _sortAscending = false;
                _selectedPane?.ActiveTab?.ApplySort(_currentSortKey, false);
            },
            isChecked: !_sortAscending));

        menu.Items.Add(new ToolStripSeparator());

        // "Group by" submenu (matching native Windows 11 File Explorer)
        ToolStripMenuItem groupByMenu = Win11MenuRenderer.CreateMenuItem("Group by", _isDarkMode);

        groupByMenu.DropDownItems.Add(Win11MenuRenderer.CreateMenuItem(
            "(None)",
            _isDarkMode,
            (_, _) =>
            {
                _currentGroupByKey = null;
                _selectedPane?.ActiveTab?.ApplyGroupBy(null, _groupAscending);
            },
            isChecked: _currentGroupByKey is null));

        void AddGroupField(string label, ShellBrowserInterop.PROPERTYKEY key)
        {
            ToolStripMenuItem item = Win11MenuRenderer.CreateMenuItem(
                label,
                _isDarkMode,
                (_, _) =>
                {
                    _currentGroupByKey = key;
                    _selectedPane?.ActiveTab?.ApplyGroupBy(_currentGroupByKey, _groupAscending);
                },
                isChecked: _currentGroupByKey is { } gk && gk.pid == key.pid);
            groupByMenu.DropDownItems.Add(item);
        }

        AddGroupField("Name", ShellBrowserInterop.PKEY_ItemNameDisplay);
        AddGroupField("Date modified", ShellBrowserInterop.PKEY_DateModified);
        AddGroupField("Type", ShellBrowserInterop.PKEY_ItemTypeText);
        AddGroupField("Size", ShellBrowserInterop.PKEY_Size);

        groupByMenu.DropDownItems.Add(new ToolStripSeparator());

        groupByMenu.DropDownItems.Add(Win11MenuRenderer.CreateMenuItem(
            "Ascending",
            _isDarkMode,
            (_, _) =>
            {
                _groupAscending = true;
                if (_currentGroupByKey is not null)
                {
                    _selectedPane?.ActiveTab?.ApplyGroupBy(_currentGroupByKey, true);
                }
            },
            isChecked: _groupAscending));

        groupByMenu.DropDownItems.Add(Win11MenuRenderer.CreateMenuItem(
            "Descending",
            _isDarkMode,
            (_, _) =>
            {
                _groupAscending = false;
                if (_currentGroupByKey is not null)
                {
                    _selectedPane?.ActiveTab?.ApplyGroupBy(_currentGroupByKey, false);
                }
            },
            isChecked: !_groupAscending));

        menu.Items.Add(groupByMenu);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(Win11MenuRenderer.CreateMenuItem(
            "Always Use View: Details && Group: None",
            _isDarkMode,
            (_, _) => ToggleGlobalDetailsAndNoGroup(),
            isChecked: AppSettings.GlobalDetailsAndNoGroupEnabled,
            isCheckBox: true));
        menu.Show(anchor, new Point(0, anchor.Height + 2));
    }

    private void ShowViewMenu(Control anchor)
    {
        ContextMenuStrip menu = Win11MenuRenderer.CreateMenu(_isDarkMode, _uiFont);
        uint currentMode = _selectedPane?.ActiveTab?.CurrentViewMode ?? ShellBrowserInterop.FVM_DETAILS;
        int currentIconSize = _selectedPane?.ActiveTab?.CurrentIconSize ?? 16;

        void AddViewOption(string label, uint mode, int iconSize, bool isChecked)
        {
            ToolStripMenuItem item = Win11MenuRenderer.CreateMenuItem(
                label,
                _isDarkMode,
                (_, _) =>
                {
                    _selectedPane?.ActiveTab?.SetViewMode(mode, iconSize);
                    _statusBarPanel.Invalidate();
                },
                isChecked: isChecked);
            menu.Items.Add(item);
        }

        bool isIconMode = currentMode == ShellBrowserInterop.FVM_ICON ||
                          currentMode == ShellBrowserInterop.FVM_THUMBNAIL;

        AddViewOption("Extra large icons", ShellBrowserInterop.FVM_ICON, 256, isIconMode && currentIconSize >= 128);
        AddViewOption("Large icons", ShellBrowserInterop.FVM_ICON, 96, isIconMode && currentIconSize >= 64 && currentIconSize < 128);
        AddViewOption("Medium icons", ShellBrowserInterop.FVM_ICON, 48, isIconMode && currentIconSize < 64);
        AddViewOption("Small icons", ShellBrowserInterop.FVM_SMALLICON, 16, currentMode == ShellBrowserInterop.FVM_SMALLICON);
        AddViewOption("List", ShellBrowserInterop.FVM_LIST, 16, currentMode == ShellBrowserInterop.FVM_LIST);
        AddViewOption("Details", ShellBrowserInterop.FVM_DETAILS, 16, currentMode == ShellBrowserInterop.FVM_DETAILS);
        AddViewOption("Tiles", ShellBrowserInterop.FVM_TILE, 48, currentMode == ShellBrowserInterop.FVM_TILE);
        AddViewOption("Content", ShellBrowserInterop.FVM_CONTENT, 32, currentMode == ShellBrowserInterop.FVM_CONTENT || currentMode == ShellBrowserInterop.FVM_THUMBSTRIP);

        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(Win11MenuRenderer.CreateMenuItem(
            "Always Use View: Details && Group: None",
            _isDarkMode,
            (_, _) => ToggleGlobalDetailsAndNoGroup(),
            isChecked: AppSettings.GlobalDetailsAndNoGroupEnabled,
            isCheckBox: true));

        menu.Show(anchor, new Point(0, anchor.Height + 2));
    }

    private void ToggleGlobalDetailsAndNoGroup()
    {
        bool next = !AppSettings.GlobalDetailsAndNoGroupEnabled;
        AppSettings.SetGlobalDetailsAndNoGroup(next);
        if (next)
        {
            _currentGroupByKey = null;
        }

        // Recreate the shell browsers only after the menu has fully closed; tearing down
        // IExplorerBrowser synchronously inside the menu click handler is unsafe.
        BeginInvoke(() =>
        {
            if (IsDisposed)
            {
                return;
            }

            foreach (ExplorerTabInstance tab in _leftFilesPane.Tabs.Concat(_rightFilesPane.Tabs).ToList())
            {
                tab.ReinitializeAtCurrentPath();
            }

            _statusBarPanel.Invalidate();
        });
    }

    private const string ThisPcPath = "::{20D04FE0-3AEA-1069-A2D8-08002B30309D}";
    private const string NetworkPath = "::{F02C1A0D-BE21-4350-88B0-7367FC96EF3C}";

    /// <summary>
    /// The command bar's "See more" (...) menu, laid out like File Explorer's: its items depend on
    /// the location (This PC adds the network drive commands) and on the selection.
    /// </summary>
    private void ShowMoreMenu(Control anchor)
    {
        ExplorerTabInstance? tab = _selectedPane?.ActiveTab;
        if (tab is null)
        {
            return;
        }

        string folder = tab.FolderPath ?? string.Empty;
        bool isThisPc = folder.Equals(ThisPcPath, StringComparison.OrdinalIgnoreCase);
        int selectedCount = tab.GetSelectedItemCount();
        List<string> selectedPaths = selectedCount > 0 ? tab.GetSelectedItemPaths() : new List<string>();
        bool selectionIsFileSystem = selectedCount > 0 && selectedPaths.Count == selectedCount;

        ContextMenuStrip menu = Win11MenuRenderer.CreateMenu(_isDarkMode, _uiFont);
        void Add(string text, Action<Graphics, Rectangle, Color, Color> icon, Action onClick, string? shortcut = null) =>
            menu.Items.Add(Win11MenuRenderer.CreateIconMenuItem(text, _isDarkMode, icon, (_, _) => onClick(), shortcut));

        Add("Undo", Win11MenuRenderer.Glyph("", accent: true), tab.UndoLastAction, "Ctrl+Z");
        Add("Redo", Win11MenuRenderer.Glyph("", accent: true), tab.RedoLastAction, "Ctrl+Y");

        if (isThisPc)
        {
            menu.Items.Add(new ToolStripSeparator());
            Add("Connect to a media server", Win11MenuRenderer.Glyph(""), () => tab.NavigateToPath(NetworkPath));
            Add("Add a network location", Win11MenuRenderer.Glyph(""), AddNetworkLocation);
            Add("Map network drive", Win11MenuRenderer.Glyph(""),
                () => NativeMethods.WNetConnectionDialog(Handle, NativeMethods.RESOURCETYPE_DISK));
            Add("Disconnect network drive", Win11MenuRenderer.Glyph(""),
                () => NativeMethods.WNetDisconnectDialog(Handle, NativeMethods.RESOURCETYPE_DISK));
        }
        else if (selectedCount == 0)
        {
            if (Directory.Exists(folder))
            {
                menu.Items.Add(new ToolStripSeparator());
                Add("Pin to Quick access", Win11MenuRenderer.Glyph("", accent: true), () => PinFolderToQuickAccess(folder));
            }
        }
        else if (selectionIsFileSystem)
        {
            menu.Items.Add(new ToolStripSeparator());
            Add("Compress to ZIP file", Win11MenuRenderer.Glyph(""), tab.CompressSelectionToZip);
            if (selectedPaths.All(Directory.Exists))
            {
                Add("Pin to Quick access", Win11MenuRenderer.Glyph("", accent: true), () =>
                {
                    tab.InvokeShellVerb("pintohome");
                    NotifyPinsChangedSoon();
                });
            }
            else
            {
                Add("Add to favorites", Win11MenuRenderer.Glyph("", accent: true), () => tab.InvokeShellVerb("pintohome"));
            }

            Add("Copy path", Win11MenuRenderer.Glyph(""), () => CopyQuotedPaths(selectedPaths));
        }

        menu.Items.Add(new ToolStripSeparator());
        Add("Select all", (g, r, text, accent) => DrawSelectionIcon(g, r, accent, text, filled: [true, true, true, true]), tab.SelectAllItems, "Ctrl+A");
        Add("Select none", (g, r, text, _) => DrawSelectionIcon(g, r, text, text, filled: null), tab.SelectNoneItems);
        Add("Invert selection", (g, r, text, accent) => DrawSelectionIcon(g, r, accent, text, filled: [false, true, true, false]), tab.InvertSelection);

        menu.Items.Add(new ToolStripSeparator());
        Add("Properties", Win11MenuRenderer.Glyph(""),
            () => tab.InvokeShellVerb("properties", onBackground: tab.GetSelectedItemCount() == 0), "Alt+Enter");
        Add("Options", Win11MenuRenderer.Glyph(""), OpenWindowsFolderOptions);
        if (TrayApplicationContext.Current is { } tray)
        {
            // Explorer2's own settings: the same list as the tray icon's menu
            ToolStripMenuItem preferences = Win11MenuRenderer.CreateIconMenuItem("Preferences", _isDarkMode, Win11MenuRenderer.Glyph(""));
            preferences.DropDownItems.AddRange(tray.CreatePreferenceItems((text, onClick, isChecked, isRadio) =>
                Win11MenuRenderer.CreateMenuItem(text, _isDarkMode, onClick, isChecked: isChecked, isCheckBox: !isRadio)).ToArray());
            menu.Items.Add(preferences);
        }

        if (!Configuration.AppPaths.IsDemo)
        {
            Add("Take the tour", Win11MenuRenderer.Glyph(""), TourLauncher.Launch);
        }

        // Explorer2's own additions, below the File Explorer commands
        menu.Items.Add(new ToolStripSeparator());
        Add("Open in Terminal", Win11MenuRenderer.Glyph(""), OpenActiveFolderInTerminal);
        if (_isSplitEnabled)
        {
            Add("Sync other pane to this folder", DrawSplitPaneMenuIcon, SyncInactivePaneToActive);
        }

        menu.Show(anchor, new Point(0, anchor.Height + 2));
    }

    // Select all / Select none / Invert selection icons as in File Explorer: four squares, the
    // selected ones filled, inside a dashed selection frame (no frame for Select none).
    private static void DrawSelectionIcon(Graphics g, Rectangle r, Color fillColor, Color lineColor, bool[]? filled)
    {
        float cx = r.X + r.Width / 2f;
        float cy = r.Y + r.Height / 2f;
        const float cell = 4.5f;
        const float gap = 2f;
        float start = -(cell + gap / 2f);

        if (filled is not null)
        {
            using Pen frame = new(Color.FromArgb(150, lineColor), 1f) { DashPattern = [2f, 2f] };
            g.DrawRectangle(frame, cx - 8f, cy - 8f, 16f, 16f);
        }

        using SolidBrush fill = new(fillColor);
        using Pen square = new(lineColor, 1f);
        for (int i = 0; i < 4; i++)
        {
            float x = cx + start + (i % 2) * (cell + gap);
            float y = cy + start + (i / 2) * (cell + gap);
            if (filled is not null && filled[i])
            {
                g.FillRectangle(fill, x, y, cell, cell);
            }
            else
            {
                g.DrawRectangle(square, x, y, cell - 1, cell - 1);
            }
        }
    }

    private static void DrawSplitPaneMenuIcon(Graphics g, Rectangle r, Color text, Color accent)
    {
        float cx = r.X + r.Width / 2f;
        float cy = r.Y + r.Height / 2f;
        using Pen p = new(text, 1.1f);
        g.DrawRectangle(p, cx - 7, cy - 5.5f, 14, 11);
        using Pen mid = new(accent, 1.4f);
        g.DrawLine(mid, cx, cy - 5.5f, cx, cy + 5.5f);
    }

    private static void PinFolderToQuickAccess(string folder)
    {
        try
        {
            Process.Start(new ProcessStartInfo(folder) { Verb = "pintohome", UseShellExecute = true });
            NotifyPinsChangedSoon();
        }
        catch
        {
            // Verb not available (e.g. a policy removed Quick access)
        }
    }

    /// <summary>The pin verb finishes shortly after it returns; then the navigation trees show the new pin.</summary>
    private static async void NotifyPinsChangedSoon()
    {
        await Task.Delay(1000);
        QuickAccessPins.NotifyChanged();
    }

    private static void AddNetworkLocation()
    {
        try
        {
            Process.Start(new ProcessStartInfo("rundll32.exe", "shwebsvc.dll,AddNetPlaceRunDll") { UseShellExecute = false });
        }
        catch
        {
            // Ignore
        }
    }

    // File Explorer's "Copy path": each selected path in quotes, one per line.
    private static void CopyQuotedPaths(List<string> paths)
    {
        if (paths.Count == 0)
        {
            return;
        }

        try
        {
            Clipboard.SetText(string.Join(Environment.NewLine, paths.Select(p => $"\"{p}\"")));
        }
        catch
        {
            // Ignore clipboard contention
        }
    }

    // =====================================================================
    // Search options (File Explorer's search-mode command bar)
    // =====================================================================
    private void CloseActiveSearch()
    {
        _searchTypingTimer.Stop();
        _searchTextBox.Text = string.Empty;
        _searchTypingTimer.Stop();
        _selectedPane?.ActiveTab?.ExecuteSearch(null);
        _selectedPane?.ActiveTab?.FocusFileListView();
    }

    private static void DrawCloseSearchIcon(Graphics g, Rectangle r, Color c)
    {
        using Pen pen = new(c, 1.5f);
        float cx = r.X + r.Width / 2f;
        float cy = r.Y + r.Height / 2f;
        const float h = 5f;
        g.DrawLine(pen, cx - h, cy - h, cx + h, cy + h);
        g.DrawLine(pen, cx - h, cy + h, cx + h, cy - h);
    }

    /// <summary>
    /// Adds a search filter to the query in the search box, replacing an existing filter on the
    /// same property (as File Explorer does), and runs the search. With <paramref name="run"/> false
    /// the text is only inserted for the user to complete (e.g. "name:").
    /// </summary>
    private void ApplySearchFilter(string property, string? value, bool run = true)
    {
        string current = _isSearchPlaceholderActive ? string.Empty : _searchTextBox.Text;
        string pattern = $@"(?i)(^|\s){System.Text.RegularExpressions.Regex.Escape(property)}:(""[^""]*""|\S*)";
        string cleaned = System.Text.RegularExpressions.Regex.Replace(current, pattern, string.Empty).Trim();
        string token = value is null ? $"{property}:" : $"{property}:{value}";
        string updated = string.IsNullOrEmpty(cleaned) ? token : $"{cleaned} {token}";

        _isSearchPlaceholderActive = false;
        _searchTextBox.ForeColor = _textColor;
        _searchTextBox.Text = updated;
        _searchTypingTimer.Stop();

        if (run)
        {
            RunSearchFromBox();
        }
        else
        {
            _searchTextBox.Focus();
            _searchTextBox.SelectionStart = _searchTextBox.Text.Length;
            _searchTypingTimer.Stop();
        }
    }

    private void ShowSearchOptionsMenu(Control anchor)
    {
        ExplorerTabInstance? tab = _selectedPane?.ActiveTab;
        if (tab is null)
        {
            return;
        }

        ContextMenuStrip menu = Win11MenuRenderer.CreateMenu(_isDarkMode, _uiFont);

        // Location
        menu.Items.Add(Win11MenuRenderer.CreateMenuItem("Current folder", _isDarkMode, (_, _) =>
        {
            tab.SearchSubfolders = false;
            tab.RerunSearch();
        }, isChecked: !tab.SearchSubfolders));
        menu.Items.Add(Win11MenuRenderer.CreateMenuItem("All subfolders", _isDarkMode, (_, _) =>
        {
            tab.SearchSubfolders = true;
            tab.RerunSearch();
        }, isChecked: tab.SearchSubfolders));
        menu.Items.Add(new ToolStripSeparator());

        ToolStripMenuItem AddFilterMenu(string label, string property, (string Label, string Value)[] choices)
        {
            ToolStripMenuItem parent = Win11MenuRenderer.CreateMenuItem(label, _isDarkMode);
            foreach ((string choiceLabel, string value) in choices)
            {
                parent.DropDownItems.Add(Win11MenuRenderer.CreateMenuItem(
                    choiceLabel, _isDarkMode, (_, _) => ApplySearchFilter(property, value)));
            }

            menu.Items.Add(parent);
            return parent;
        }

        AddFilterMenu("Date modified", "datemodified",
        [
            ("Today", "today"), ("Yesterday", "yesterday"), ("This week", "\"this week\""),
            ("Last week", "\"last week\""), ("This month", "\"this month\""), ("Last month", "\"last month\""),
            ("This year", "\"this year\""), ("Last year", "\"last year\"")
        ]);

        string[] kinds =
        [
            "Calendar", "Communication", "Contact", "Document", "Email", "Feed", "Folder", "Game",
            "Instant Message", "Journal", "Link", "Movie", "Music", "Note", "Picture", "Playlist",
            "Program", "Recorded TV", "Saved Search", "Task", "Video", "Web History", "Unknown"
        ];
        AddFilterMenu("Kind", "kind",
            kinds.Select(k => (k, k.Contains(' ') ? $"=\"{k.ToLowerInvariant()}\"" : $"={k.ToLowerInvariant()}")).ToArray());

        AddFilterMenu("Size", "size",
        [
            ("Empty (0 KB)", "empty"), ("Tiny (0 – 16 KB)", "tiny"), ("Small (16 KB – 1 MB)", "small"),
            ("Medium (1 – 128 MB)", "medium"), ("Large (128 MB – 1 GB)", "large"),
            ("Huge (1 – 4 GB)", "huge"), ("Gigantic (> 4 GB)", "gigantic")
        ]);

        ToolStripMenuItem other = Win11MenuRenderer.CreateMenuItem("Other properties", _isDarkMode);
        foreach ((string label, string property) in new[] { ("Type", "type"), ("Name", "name"), ("Folder path", "folderpath"), ("Tags", "tags") })
        {
            other.DropDownItems.Add(Win11MenuRenderer.CreateMenuItem(
                label, _isDarkMode, (_, _) => ApplySearchFilter(property, null, run: false)));
        }

        menu.Items.Add(other);
        menu.Items.Add(new ToolStripSeparator());

        // Advanced options: File Explorer's own search settings (shared with File Explorer)
        ToolStripMenuItem advanced = Win11MenuRenderer.CreateMenuItem("Advanced options", _isDarkMode);
        void AddSetting(string label, bool isOn, Action<bool> set)
        {
            advanced.DropDownItems.Add(Win11MenuRenderer.CreateMenuItem(label, _isDarkMode, (_, _) =>
            {
                set(!isOn);
                tab.RerunSearch();
            }, isChecked: isOn, isCheckBox: true));
        }

        AddSetting("File contents", SearchPreferences.FileContents, v => SearchPreferences.FileContents = v);
        AddSetting("System files", SearchPreferences.SystemFiles, v => SearchPreferences.SystemFiles = v);
        AddSetting("Zipped (compressed) folders", SearchPreferences.ZippedFolders, v => SearchPreferences.ZippedFolders = v);
        advanced.DropDownItems.Add(new ToolStripSeparator());
        advanced.DropDownItems.Add(Win11MenuRenderer.CreateMenuItem("Change indexed locations", _isDarkMode, (_, _) =>
        {
            try
            {
                Process.Start(new ProcessStartInfo("rundll32.exe", "shell32.dll,Control_RunDLL srchadmin.dll") { UseShellExecute = true });
            }
            catch
            {
                // Ignore if the indexing options cannot be opened
            }
        }));
        menu.Items.Add(advanced);
        menu.Items.Add(new ToolStripSeparator());

        // Open file location: go to the selected result's folder and select it
        List<string> selected = tab.GetSelectedItemPaths();
        ToolStripMenuItem openLocation = Win11MenuRenderer.CreateMenuItem("Open file location", _isDarkMode, (_, _) =>
        {
            string? folder = Path.GetDirectoryName(selected[0]);
            if (!string.IsNullOrEmpty(folder))
            {
                _searchTextBox.Text = string.Empty;
                tab.NavigateToPath(folder);
                tab.SelectItemByNameWhenReady(Path.GetFileName(selected[0]));
            }
        });
        openLocation.Enabled = selected.Count == 1;
        menu.Items.Add(openLocation);

        menu.Show(anchor, new Point(0, anchor.Height + 2));
    }

    private void OpenActiveFolderInTerminal()
    {
        string? folder = _selectedPane?.ActiveTab?.DisplayPath;
        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
        {
            folder = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        }

        try
        {
            Process.Start(new ProcessStartInfo("wt.exe", $"-d \"{folder}\"") { UseShellExecute = true });
        }
        catch
        {
            try
            {
                Process.Start(new ProcessStartInfo("powershell.exe", $"-NoExit -Command \"Set-Location -LiteralPath '{folder}'\"")
                {
                    UseShellExecute = true
                });
            }
            catch
            {
                // Ignore if terminal cannot be started
            }
        }
    }

    private static void OpenWindowsFolderOptions()
    {
        try
        {
            Process.Start(new ProcessStartInfo("rundll32.exe", "shell32.dll,Options_RunDLL 0")
            {
                UseShellExecute = false
            });
        }
        catch
        {
            // Ignore
        }
    }

    private void CopySelectedOrCurrentPathToClipboard()
    {
        string? path = _selectedPane?.ActiveTab?.GetFirstSelectedOrCurrentPath();
        if (!string.IsNullOrWhiteSpace(path))
        {
            try
            {
                Clipboard.SetText(path);
            }
            catch
            {
                // Ignore clipboard contention
            }
        }
    }

    private void SyncInactivePaneToActive()
    {
        string? activePath = _selectedPane?.ActiveTab?.FolderPath;
        if (string.IsNullOrWhiteSpace(activePath))
        {
            return;
        }

        if (!_isSplitEnabled)
        {
            ToggleDualPaneSplit();
        }

        TabbedExplorerPane otherPane = _selectedPane == _leftFilesPane ? _rightFilesPane : _leftFilesPane;
        otherPane.ActiveTab?.NavigateToPath(activePath);
    }

    // =====================================================================
    // Windows 11 Vector Icon Controls & Drawing Helpers
    // =====================================================================
    private Control CreateVectorIconButton(
        string tooltip,
        int width,
        int height,
        Action<Graphics, Rectangle, Color> drawIcon,
        Action onClick)
    {
        DoubleBufferedControl btn = new()
        {
            Size = new Size(width, height),
            Margin = new Padding(1, 0, 1, 0),
            Cursor = Cursors.Hand,
            AccessibleName = tooltip,
            AccessibleRole = AccessibleRole.PushButton,
            // UI Automation names these drawn buttons from the window text (it is not painted)
            Text = tooltip
        };

        bool hovered = false;
        btn.MouseEnter += (_, _) => { hovered = true; btn.Invalidate(); };
        btn.MouseLeave += (_, _) => { hovered = false; btn.Invalidate(); };
        btn.Click += (_, _) => onClick();
        btn.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            if (hovered)
            {
                using GraphicsPath path = IconFactory.CreateRoundedRect(new Rectangle(1, 1, btn.Width - 2, btn.Height - 2), 4);
                using SolidBrush hoverBrush = new(_controlHoverBg);
                e.Graphics.FillPath(hoverBrush, path);
            }

            drawIcon(e.Graphics, btn.ClientRectangle, _textColor);
        };

        _toolTip.SetToolTip(btn, tooltip);
        return btn;
    }

    private Control CreateCommandBarDropdownButton(
        string label,
        int width,
        Action<Graphics, Rectangle, Color> drawIcon,
        Action<Control> onOpenMenu)
    {
        DoubleBufferedControl btn = new()
        {
            Size = new Size(width, 32),
            Margin = new Padding(2, 0, 2, 0),
            Cursor = Cursors.Hand
        };

        bool hovered = false;
        btn.MouseEnter += (_, _) => { hovered = true; btn.Invalidate(); };
        btn.MouseLeave += (_, _) => { hovered = false; btn.Invalidate(); };
        btn.Click += (_, _) => onOpenMenu(btn);
        btn.Paint += (_, e) =>
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            if (hovered)
            {
                using GraphicsPath path = IconFactory.CreateRoundedRect(new Rectangle(1, 1, btn.Width - 2, btn.Height - 2), 4);
                using SolidBrush hoverBrush = new(_controlHoverBg);
                g.FillPath(hoverBrush, path);
            }

            Rectangle iconBox = new(6, 4, 22, 24);
            drawIcon(g, iconBox, _textColor);

            Rectangle textBox = new(28, 0, btn.Width - 44, btn.Height);
            TextRenderer.DrawText(
                g,
                label,
                _uiFont,
                textBox,
                _textColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            DrawDownChevron(g, new Rectangle(btn.Width - 16, (btn.Height - 8) / 2 + 1, 8, 8), _mutedTextColor);
        };

        return btn;
    }

    private Control CreateCommandBarToggleButton(
        string label,
        int width,
        Action<Graphics, Rectangle, Color> drawIcon,
        Func<bool> isToggledOn,
        Action onClick,
        string tooltip)
    {
        DoubleBufferedControl btn = new()
        {
            Size = new Size(width, 32),
            Margin = new Padding(2, 0, 2, 0),
            Cursor = Cursors.Hand
        };

        bool hovered = false;
        btn.MouseEnter += (_, _) => { hovered = true; btn.Invalidate(); };
        btn.MouseLeave += (_, _) => { hovered = false; btn.Invalidate(); };
        btn.Click += (_, _) => { onClick(); btn.Invalidate(); };
        btn.Paint += (_, e) =>
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            bool active = isToggledOn();
            if (active || hovered)
            {
                Color fill = active
                    ? (_palette.IsColorTheme ? _palette.ToggleOn : _isDarkMode ? Color.FromArgb(26, 62, 98) : Color.FromArgb(224, 238, 252))
                    : _controlHoverBg;

                using GraphicsPath path = IconFactory.CreateRoundedRect(new Rectangle(1, 1, btn.Width - 2, btn.Height - 2), 4);
                using SolidBrush brush = new(fill);
                g.FillPath(brush, path);
            }

            Rectangle iconBox = new(8, 4, 22, 24);
            drawIcon(g, iconBox, _textColor);

            Rectangle textBox = new(32, 0, btn.Width - 36, btn.Height);
            TextRenderer.DrawText(
                g,
                label,
                _uiFont,
                textBox,
                _textColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        };

        _toolTip.SetToolTip(btn, tooltip);
        return btn;
    }

    private Control CreateVerticalCommandSeparator()
    {
        Panel sep = new()
        {
            Size = new Size(1, 22),
            Margin = new Padding(7, 5, 7, 5),
            BackColor = _borderColor
        };
        return sep;
    }

    private static void DrawBackIcon(Graphics g, Rectangle r, Color c)
    {
        using Pen p = new(c, 1.4f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        int cx = r.Left + r.Width / 2;
        int cy = r.Top + r.Height / 2;
        g.DrawLine(p, cx + 6, cy, cx - 5, cy);
        g.DrawLine(p, cx - 5, cy, cx - 1, cy - 4);
        g.DrawLine(p, cx - 5, cy, cx - 1, cy + 4);
    }

    private static void DrawForwardIcon(Graphics g, Rectangle r, Color c)
    {
        using Pen p = new(c, 1.4f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        int cx = r.Left + r.Width / 2;
        int cy = r.Top + r.Height / 2;
        g.DrawLine(p, cx - 6, cy, cx + 5, cy);
        g.DrawLine(p, cx + 5, cy, cx + 1, cy - 4);
        g.DrawLine(p, cx + 5, cy, cx + 1, cy + 4);
    }

    private static void DrawUpIcon(Graphics g, Rectangle r, Color c)
    {
        using Pen p = new(c, 1.4f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        int cx = r.Left + r.Width / 2;
        int cy = r.Top + r.Height / 2;
        g.DrawLine(p, cx, cy + 6, cx, cy - 5);
        g.DrawLine(p, cx, cy - 5, cx - 4, cy - 1);
        g.DrawLine(p, cx, cy - 5, cx + 4, cy - 1);
    }

    private static void DrawRefreshIcon(Graphics g, Rectangle r, Color c)
    {
        using Pen p = new(c, 1.4f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        int cx = r.Left + r.Width / 2;
        int cy = r.Top + r.Height / 2;
        Rectangle arcRect = new(cx - 5, cy - 5, 10, 10);
        g.DrawArc(p, arcRect, 35, 290);
        g.DrawLine(p, cx + 4, cy - 5, cx + 5, cy - 1);
        g.DrawLine(p, cx + 1, cy - 2, cx + 5, cy - 1);
    }

    private static void DrawSearchMagnifierIcon(Graphics g, Rectangle r, Color c)
    {
        using Pen p = new(c, 1.3f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        int cx = r.Left + r.Width / 2 - 1;
        int cy = r.Top + r.Height / 2 - 1;
        g.DrawEllipse(p, cx - 4, cy - 4, 8, 8);
        g.DrawLine(p, cx + 2, cy + 2, cx + 6, cy + 6);
    }

    private static void DrawRightChevron(Graphics g, Rectangle r, Color c)
    {
        using Pen p = new(c, 1.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        int cx = r.Left + r.Width / 2;
        int cy = r.Top + r.Height / 2;
        g.DrawLine(p, cx - 2, cy - 3, cx + 1, cy);
        g.DrawLine(p, cx + 1, cy, cx - 2, cy + 3);
    }

    private static void DrawDownChevron(Graphics g, Rectangle r, Color c)
    {
        using Pen p = new(c, 1.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        int cx = r.Left + r.Width / 2;
        int cy = r.Top + r.Height / 2;
        g.DrawLine(p, cx - 3, cy - 1, cx, cy + 2);
        g.DrawLine(p, cx, cy + 2, cx + 3, cy - 1);
    }

    private void DrawNewPlusCircleIcon(Graphics g, Rectangle r, Color c)
    {
        int cx = r.Left + r.Width / 2;
        int cy = r.Top + r.Height / 2;
        using Pen circlePen = new(_accentColor, 1.4f);
        g.DrawEllipse(circlePen, cx - 7, cy - 7, 14, 14);
        using Pen plusPen = new(_accentColor, 1.4f);
        g.DrawLine(plusPen, cx - 3.5f, cy, cx + 3.5f, cy);
        g.DrawLine(plusPen, cx, cy - 3.5f, cx, cy + 3.5f);
    }

    private static void DrawCutScissorsIcon(Graphics g, Rectangle r, Color c)
    {
        using Pen p = new(c, 1.3f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        int cx = r.Left + r.Width / 2;
        int cy = r.Top + r.Height / 2;
        g.DrawEllipse(p, cx - 6, cy + 1, 4.5f, 4.5f);
        g.DrawEllipse(p, cx + 1.5f, cy + 1, 4.5f, 4.5f);
        g.DrawLine(p, cx - 2.5f, cy + 1.5f, cx + 4.5f, cy - 6.5f);
        g.DrawLine(p, cx + 2.5f, cy + 1.5f, cx - 4.5f, cy - 6.5f);
    }

    private static void DrawCopyPagesIcon(Graphics g, Rectangle r, Color c)
    {
        using Pen p = new(c, 1.25f) { LineJoin = LineJoin.Round };
        int cx = r.Left + r.Width / 2;
        int cy = r.Top + r.Height / 2;
        // Back page
        g.DrawLine(p, cx - 5, cy + 3, cx - 5, cy - 6);
        g.DrawLine(p, cx - 5, cy - 6, cx + 3, cy - 6);
        // Front page
        using GraphicsPath front = IconFactory.CreateRoundedRect(new Rectangle(cx - 2, cy - 3, 8, 10), 1);
        g.DrawPath(p, front);
    }

    private static void DrawPasteClipboardIcon(Graphics g, Rectangle r, Color c)
    {
        using Pen p = new(c, 1.25f) { LineJoin = LineJoin.Round };
        int cx = r.Left + r.Width / 2;
        int cy = r.Top + r.Height / 2;
        // Clipboard board
        using GraphicsPath board = IconFactory.CreateRoundedRect(new Rectangle(cx - 6, cy - 5, 10, 12), 1);
        g.DrawPath(p, board);
        // Top clip
        g.DrawRectangle(p, cx - 3, cy - 7, 4, 2);
        // Small document overlay on bottom-right
        using SolidBrush fill = new(Color.FromArgb(40, c));
        g.FillRectangle(fill, cx, cy, 5, 6);
        g.DrawRectangle(p, cx, cy, 5, 6);
    }

    private void DrawRenameBoxIcon(Graphics g, Rectangle r, Color c)
    {
        int cx = r.Left + r.Width / 2;
        int cy = r.Top + r.Height / 2;
        using Pen p = new(c, 1.25f);
        using GraphicsPath box = IconFactory.CreateRoundedRect(new Rectangle(cx - 7, cy - 4, 14, 9), 1);
        g.DrawPath(p, box);

        // 'A' inside left side of box
        using Pen aPen = new(c, 1.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawLine(aPen, cx - 4.5f, cy + 2.5f, cx - 2.5f, cy - 2);
        g.DrawLine(aPen, cx - 2.5f, cy - 2, cx - 0.5f, cy + 2.5f);
        g.DrawLine(aPen, cx - 4, cy + 1, cx - 1, cy + 1);

        // I-beam cursor on right side
        using Pen beam = new(_accentColor, 1.4f);
        g.DrawLine(beam, cx + 3, cy - 6, cx + 3, cy + 7);
        g.DrawLine(beam, cx + 1.5f, cy - 6, cx + 4.5f, cy - 6);
        g.DrawLine(beam, cx + 1.5f, cy + 7, cx + 4.5f, cy + 7);
    }

    private static void DrawShareArrowIcon(Graphics g, Rectangle r, Color c)
    {
        // Render Windows 11 native Fluent Share glyph (\uE72D) when available
        using Font fluentFont = new("Segoe Fluent Icons", 12.5f, FontStyle.Regular, GraphicsUnit.Point);
        if (fluentFont.Name.Equals("Segoe Fluent Icons", StringComparison.OrdinalIgnoreCase))
        {
            TextRenderer.DrawText(
                g,
                "\uE72D",
                fluentFont,
                r,
                c,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            return;
        }

        using Pen p = new(c, 1.25f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        int cx = r.Left + r.Width / 2;
        int cy = r.Top + r.Height / 2;
        // Open rounded square (top-right corner open for arrow)
        g.DrawLine(p, cx, cy - 4, cx - 5, cy - 4);
        g.DrawLine(p, cx - 5, cy - 4, cx - 5, cy + 5);
        g.DrawLine(p, cx - 5, cy + 5, cx + 4, cy + 5);
        g.DrawLine(p, cx + 4, cy + 5, cx + 4, cy);
        // Arrow emerging up-right
        g.DrawLine(p, cx - 1, cy + 1, cx + 6, cy - 6);
        g.DrawLine(p, cx + 2, cy - 6, cx + 6, cy - 6);
        g.DrawLine(p, cx + 6, cy - 6, cx + 6, cy - 2);
    }

    private static void DrawTrashCanIcon(Graphics g, Rectangle r, Color c)
    {
        using Pen p = new(c, 1.25f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        int cx = r.Left + r.Width / 2;
        int cy = r.Top + r.Height / 2;
        // Lid and handle
        g.DrawLine(p, cx - 6, cy - 4, cx + 6, cy - 4);
        g.DrawLine(p, cx - 2, cy - 4, cx - 2, cy - 6);
        g.DrawLine(p, cx - 2, cy - 6, cx + 2, cy - 6);
        g.DrawLine(p, cx + 2, cy - 6, cx + 2, cy - 4);
        // Bin body
        g.DrawLine(p, cx - 4.5f, cy - 4, cx - 3.5f, cy + 6);
        g.DrawLine(p, cx - 3.5f, cy + 6, cx + 3.5f, cy + 6);
        g.DrawLine(p, cx + 3.5f, cy + 6, cx + 4.5f, cy - 4);
        // Inner ribs
        g.DrawLine(p, cx - 1.5f, cy - 1.5f, cx - 1.5f, cy + 3.5f);
        g.DrawLine(p, cx + 1.5f, cy - 1.5f, cx + 1.5f, cy + 3.5f);
    }

    private void DrawPreviewPaneIcon(Graphics g, Rectangle r, Color c)
    {
        int cx = r.Left + r.Width / 2;
        int cy = r.Top + r.Height / 2;
        Rectangle box = new(cx - 7, cy - 5, 14, 11);
        using Pen p = new(c, 1.25f);
        using GraphicsPath path = IconFactory.CreateRoundedRect(box, 2);
        g.DrawPath(p, path);
        using Pen div = new(_accentColor, 1.4f);
        g.DrawLine(div, cx + 1, box.Top + 1, cx + 1, box.Bottom - 1);
    }

    private void DrawSortArrowsIcon(Graphics g, Rectangle r, Color c)
    {
        int cx = r.Left + r.Width / 2;
        int cy = r.Top + r.Height / 2;
        using Pen upPen = new(_accentColor, 1.4f);
        g.DrawLine(upPen, cx - 3, cy + 5, cx - 3, cy - 5);
        g.DrawLine(upPen, cx - 3, cy - 5, cx - 6, cy - 2);
        g.DrawLine(upPen, cx - 3, cy - 5, cx, cy - 2);

        using Pen downPen = new(c, 1.4f);
        g.DrawLine(downPen, cx + 3, cy - 5, cx + 3, cy + 5);
        g.DrawLine(downPen, cx + 3, cy + 5, cx, cy + 2);
        g.DrawLine(downPen, cx + 3, cy + 5, cx + 6, cy + 2);
    }

    private static void DrawViewLinesIcon(Graphics g, Rectangle r, Color c)
    {
        using Pen p = new(c, 1.4f);
        int cx = r.Left + r.Width / 2;
        int cy = r.Top + r.Height / 2;
        g.DrawLine(p, cx - 6, cy - 4, cx + 6, cy - 4);
        g.DrawLine(p, cx - 6, cy, cx + 6, cy);
        g.DrawLine(p, cx - 6, cy + 4, cx + 6, cy + 4);
    }

    private static void DrawMoreDotsIcon(Graphics g, Rectangle r, Color c)
    {
        using SolidBrush b = new(c);
        int cx = r.Left + r.Width / 2;
        int cy = r.Top + r.Height / 2;
        g.FillEllipse(b, cx - 7, cy - 1, 3, 3);
        g.FillEllipse(b, cx - 1, cy - 1, 3, 3);
        g.FillEllipse(b, cx + 5, cy - 1, 3, 3);
    }

    private void DrawSplitPaneIcon(Graphics g, Rectangle r, Color c)
    {
        int cx = r.Left + r.Width / 2;
        int cy = r.Top + r.Height / 2;
        Rectangle box = new(cx - 7, cy - 5, 14, 11);
        using Pen p = new(c, 1.3f);
        g.DrawRectangle(p, box);
        using Pen accent = new(_accentColor, 1.6f);
        g.DrawLine(accent, cx, box.Top, cx, box.Bottom);
    }

    // =====================================================================
    // Message Filter for Active Pane Selection & Keyboard Shortcuts
    // =====================================================================
    public bool PreFilterMessage(ref Message m)
    {
        if (IsDisposed || !Visible)
        {
            return false;
        }

        // Keys and clicks other than moving within the navigation pane (Tab, a click in the files…):
        // the user moved on, so stop giving the tree the focus back (KeepFocusInTreeAfterNavigation)
        if (m.Msg is NativeMethods.WM_KEYDOWN or NativeMethods.WM_LBUTTONDOWN or NativeMethods.WM_RBUTTONDOWN or NativeMethods.WM_MBUTTONDOWN)
        {
            bool movingInTree = _leftSourceTree.ContainsWindow(m.HWnd) &&
                                (m.Msg != NativeMethods.WM_KEYDOWN ||
                                 ((Keys)m.WParam.ToInt32() & Keys.KeyCode) is Keys.Up or Keys.Down or Keys.Left or Keys.Right
                                     or Keys.Home or Keys.End or Keys.PageUp or Keys.PageDown);
            if (!movingInTree)
            {
                _lastFormInputTick = Environment.TickCount64;
            }

            // Whether a selection is the user's own (picking for an Open / Save dialog)
            _leftFilesPane.ActiveTab?.NoteInput(m.HWnd);
            _rightFilesPane.ActiveTab?.NoteInput(m.HWnd);
        }

        if (m.Msg is NativeMethods.WM_LBUTTONDOWN or NativeMethods.WM_RBUTTONDOWN or NativeMethods.WM_MBUTTONDOWN)
        {
            if (_isEditingAddress &&
                m.HWnd != _addressTextBox.Handle &&
                !NativeMethods.IsChild(_breadcrumbView.Parent?.Handle ?? IntPtr.Zero, m.HWnd))
            {
                ExitAddressEditMode();
            }

            TabbedExplorerPane? clickedPane = null;
            if (_leftFilesPane.IsHandleCreated &&
                (m.HWnd == _leftFilesPane.Handle || NativeMethods.IsChild(_leftFilesPane.Handle, m.HWnd)))
            {
                clickedPane = _leftFilesPane;
            }
            else if (_isSplitEnabled &&
                     _rightFilesPane.IsHandleCreated &&
                     (m.HWnd == _rightFilesPane.Handle || NativeMethods.IsChild(_rightFilesPane.Handle, m.HWnd)))
            {
                clickedPane = _rightFilesPane;
            }

            if (clickedPane is not null)
            {
                if (_selectedPane != clickedPane)
                {
                    SetSelectedPane(clickedPane, moveTreeHighlight: false);
                }

                if (m.Msg == NativeMethods.WM_LBUTTONDOWN && (Control.ModifierKeys & (Keys.Control | Keys.Shift)) == 0)
                {
                    clickedPane.ActiveTab?.ResetMarking();
                }
            }
        }

        // Keys pressed with Alt come as WM_SYSKEYDOWN. Only the window's own Alt keys are taken;
        // the rest (Alt+F4, Alt+Space, menu access keys) go on to Windows.
        if (m.Msg == NativeMethods.WM_SYSKEYDOWN && (Form.ActiveForm == this || _tourKeyModifiers is not null) &&
            HandleAltKey(m.HWnd, (Keys)m.WParam.ToInt32() & Keys.KeyCode, _tourKeyModifiers ?? Control.ModifierKeys))
        {
            return true;
        }

        if (m.Msg == NativeMethods.WM_KEYDOWN && (Form.ActiveForm == this || _tourKeyModifiers is not null))
        {
            Keys keyCode = (Keys)m.WParam.ToInt32() & Keys.KeyCode;
            Keys modifiers = _tourKeyModifiers ?? Control.ModifierKeys;

            if (IsSplitToggleHotkey(keyCode, modifiers))
            {
                ToggleDualPaneSplit();
                return true;
            }

            if (!IsTextEditControlFocused(m.HWnd) && HandleCommanderKey(m.HWnd, keyCode, modifiers))
            {
                return true;
            }

            if (modifiers == Keys.Control && keyCode == Keys.T)
            {
                _selectedPane.AddNewTab(activate: true);
                return true;
            }

            if (modifiers == Keys.Control && keyCode == Keys.W)
            {
                _selectedPane.CloseActiveTab();
                return true;
            }

            if (modifiers == Keys.Control && keyCode == Keys.Tab)
            {
                _selectedPane.CycleTab(forward: true);
                return true;
            }

            if (modifiers == (Keys.Control | Keys.Shift) && keyCode == Keys.Tab)
            {
                _selectedPane.CycleTab(forward: false);
                return true;
            }

            if (modifiers == (Keys.Control | Keys.Shift) && keyCode == Keys.N)
            {
                _selectedPane.ActiveTab?.CreateNewFolder();
                return true;
            }

            if ((modifiers == Keys.Control && keyCode == Keys.L) ||
                (modifiers == Keys.None && keyCode == Keys.F4))
            {
                EnterAddressEditMode();
                return true;
            }

            if ((modifiers == Keys.Control && keyCode == Keys.F) ||
                (modifiers == Keys.None && keyCode == Keys.F3))
            {
                _searchTextBox.Focus();
                _searchTextBox.SelectAll();
                return true;
            }

            if (modifiers == Keys.None && keyCode == Keys.F5)
            {
                _selectedPane.ActiveTab?.RefreshView();
                return true;
            }

            if (!IsTextEditControlFocused(m.HWnd))
            {
                // Backspace goes up a folder level
                if (modifiers == Keys.None && keyCode == Keys.Back)
                {
                    _selectedPane.ActiveTab?.NavigateRelative(ShellBrowserInterop.SBSP_PARENT);
                    return true;
                }

                // Ctrl+Shift+E: to the navigation pane, as in File Explorer
                if (modifiers == (Keys.Control | Keys.Shift) && keyCode == Keys.E)
                {
                    _leftSourceTree.FocusTree();
                    return true;
                }

                // Tab / Shift+Tab. From the navigation pane: back to the active files pane.
                // Split mode: between the two files panes (Ctrl+Shift+E reaches the navigation pane).
                // Single pane: between the navigation pane and the files.
                if (keyCode == Keys.Tab && modifiers is Keys.None or Keys.Shift)
                {
                    if (_leftSourceTree.ContainsWindow(m.HWnd))
                    {
                        _selectedPane.ActiveTab?.FocusFileListView();
                    }
                    else if (_isSplitEnabled)
                    {
                        TabbedExplorerPane nextPane = _selectedPane == _leftFilesPane ? _rightFilesPane : _leftFilesPane;
                        SetSelectedPane(nextPane, moveTreeHighlight: false);
                        nextPane.ActiveTab?.FocusFileListView();
                    }
                    else if (_leftFilesPane.ContainsFocus)
                    {
                        _leftSourceTree.FocusTree();
                    }
                    else
                    {
                        _leftFilesPane.ActiveTab?.FocusFileListView();
                    }

                    return true;
                }

                if (modifiers == Keys.None && keyCode == Keys.F2)
                {
                    _selectedPane.ActiveTab?.InvokeShellVerb("rename");
                    return true;
                }

                // Esc in the file list clears the selection (renames, menus and text boxes keep their Esc)
                if (modifiers == Keys.None && keyCode == Keys.Escape &&
                    _selectedPane.ActiveTab is { } escTab &&
                    NativeMethods.IsChild(_selectedPane.Handle, m.HWnd) &&
                    escTab.GetSelectedItemCount() > 0)
                {
                    escTab.SelectNoneItems();
                    return true;
                }

                // Esc while picking for an Open / Save dialog (nothing selected): back to the dialog
                if (modifiers == Keys.None && keyCode == Keys.Escape && CancelDialogPickFromKey())
                {
                    return true;
                }

                if (_selectedPane.ActiveTab is not null &&
                    NativeMethods.IsChild(_selectedPane.Handle, m.HWnd))
                {
                    NativeMethods.MSG nativeMsg = new()
                    {
                        hwnd = m.HWnd,
                        message = (uint)m.Msg,
                        wParam = m.WParam,
                        lParam = m.LParam
                    };

                    if (_selectedPane.ActiveTab.TranslateAccelerator(ref nativeMsg))
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    /// <summary>
    /// The window's keys pressed with Alt (they come as WM_SYSKEYDOWN): Alt+D edits the address;
    /// outside text fields Alt+Left / Alt+Right go back / forward, Alt+Up goes up a folder and
    /// Alt+Enter shows Properties (of the selection, or of the folder when nothing is selected).
    /// </summary>
    private bool HandleAltKey(IntPtr hwnd, Keys keyCode, Keys modifiers)
    {
        if (IsSplitToggleHotkey(keyCode, modifiers))
        {
            ToggleDualPaneSplit();
            return true;
        }

        if (modifiers != Keys.Alt)
        {
            return false;
        }

        if (keyCode == Keys.D)
        {
            EnterAddressEditMode();
            return true;
        }

        if (IsTextEditControlFocused(hwnd) || _selectedPane.ActiveTab is not { } tab)
        {
            return false;
        }

        switch (keyCode)
        {
            case Keys.Left:
                tab.NavigateRelative(ShellBrowserInterop.SBSP_NAVIGATEBACK);
                return true;
            case Keys.Right:
                tab.NavigateRelative(ShellBrowserInterop.SBSP_NAVIGATEFORWARD);
                return true;
            case Keys.Up:
                tab.NavigateRelative(ShellBrowserInterop.SBSP_PARENT);
                return true;
            case Keys.Return:
                tab.InvokeShellVerb("properties", onBackground: tab.GetSelectedItemCount() == 0);
                return true;
            default:
                return false;
        }
    }

    private bool IsTextEditControlFocused(IntPtr hwnd)
    {
        if (_addressTextBox.Focused || _searchTextBox.Focused ||
            hwnd == _addressTextBox.Handle || hwnd == _searchTextBox.Handle)
        {
            return true;
        }

        if (hwnd != IntPtr.Zero)
        {
            System.Text.StringBuilder sb = new(32);
            if (NativeMethods.GetClassName(hwnd, sb, sb.Capacity) > 0 &&
                sb.ToString().Equals("Edit", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Application.RemoveMessageFilter(this);
            CommanderKeyClaim.Unregister(this);
            if (IsHandleCreated)
            {
                NativeShare.Forget(Handle);
            }

            _statusTimer.Stop();
            _statusTimer.Dispose();
            _toolTip.Dispose();
            _uiFont.Dispose();
            _tabFont.Dispose();
            _tabActiveFont.Dispose();
            _addressFont.Dispose();
            _statusFont.Dispose();
            _titleAppIcon.Dispose();
            _windowIcon.Dispose();
        }

        base.Dispose(disposing);
    }

    private class DoubleBufferedPanel : Panel
    {
        public DoubleBufferedPanel()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
        }
    }

    private sealed class TitleBarHitPanel : DoubleBufferedPanel
    {
        public Func<Point, bool>? IsMaximizeButton { get; init; }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg == NativeMethods.WM_NCHITTEST && m.Result == (IntPtr)NativeMethods.HTCLIENT)
            {
                Point pt = PointToClient(ScreenPointFromLParam(m.LParam));
                if (pt.Y < 7 || pt.X < 7 || pt.X >= Width - 7 || IsMaximizeButton?.Invoke(pt) == true)
                {
                    m.Result = (IntPtr)NativeMethods.HTTRANSPARENT;
                }
            }
        }
    }

    private sealed class DoubleBufferedControl : Control
    {
        public DoubleBufferedControl()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
            SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
            BackColor = Color.Transparent;
        }
    }

    private sealed class RoundedBoxPanel : Panel
    {
        private readonly Color _fillColor;
        private readonly Color _borderColor;

        public RoundedBoxPanel(Color fillColor, Color borderColor)
        {
            _fillColor = fillColor;
            _borderColor = borderColor;
            DoubleBuffered = true;
            ResizeRedraw = true;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle rect = new(0, 0, Width - 1, Height - 1);
            using GraphicsPath path = IconFactory.CreateRoundedRect(rect, 4);
            using SolidBrush fillBrush = new(_fillColor);
            using Pen borderPen = new(_borderColor, 1f);
            e.Graphics.FillPath(fillBrush, path);
            e.Graphics.DrawPath(borderPen, path);
        }
    }
}
