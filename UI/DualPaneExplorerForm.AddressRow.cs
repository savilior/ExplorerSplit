using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using Explorer2.Core;

namespace Explorer2.UI;

internal sealed partial class DualPaneExplorerForm
{
    private readonly record struct BreadcrumbSegment(
        string Label,
        string TargetPath,
        Rectangle LabelBounds,
        Rectangle ChevronBounds);

    /// <summary>
    /// A breadcrumb address bar with a search box on its right, acting on one pane's active tab.
    /// The window has one at the top (following the selected pane); in split mode each pane has its
    /// own above its command strip.
    /// </summary>
    private sealed class AddressSearchRow
    {
        private readonly DualPaneExplorerForm _f;
        private readonly Func<TabbedExplorerPane?> _pane;
        private readonly Action _beforeAction;

        private readonly List<BreadcrumbSegment> _breadcrumbs = new();
        private Rectangle _rootIconBounds;
        private Rectangle _rootChevronBounds;
        private Rectangle _historyChevronBounds;
        private bool _hoveredHistoryChevron;
        private bool _hoveredRootIcon;
        private bool _hoveredRootChevron;
        private int _hoveredBreadcrumbIndex = -1;
        private int _hoveredChevronIndex = -1;
        private string _searchPlaceholder = "Search Home";
        private bool _isSearchPlaceholderActive = true;
        private readonly System.Windows.Forms.Timer _searchTypingTimer;

        /// <param name="pane">The pane whose active tab this row shows and drives.</param>
        /// <param name="beforeAction">Runs before the row acts on the pane (makes it the selected pane).</param>
        /// <param name="maxSearchWidth">The search box's width; narrower when the row is narrow.</param>
        public AddressSearchRow(DualPaneExplorerForm form, Func<TabbedExplorerPane?> pane, Action beforeAction,
            int height, Padding padding, int maxSearchWidth)
        {
            _f = form;
            _pane = pane;
            _beforeAction = beforeAction;

            Root = new Panel
            {
                Dock = DockStyle.Top,
                Height = height,
                BackColor = form._surfaceBg,
                Padding = padding
            };

            Panel searchOuter = new()
            {
                Dock = DockStyle.Right,
                Width = maxSearchWidth,
                Padding = new Padding(8, 0, 0, 0),
                BackColor = form._surfaceBg
            };

            // Narrow rows (a split pane) get a narrower search box, as File Explorer's shrinks
            Root.Resize += (_, _) =>
                searchOuter.Width = Math.Clamp(Root.Width * 2 / 5, Math.Min(140, maxSearchWidth), maxSearchWidth);

            RoundedBoxPanel searchFrame = new(form._controlBg, form._borderColor)
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(10, 6, 30, 4)
            };

            Control searchIconBtn = new DoubleBufferedControl
            {
                Size = new Size(26, 26),
                Dock = DockStyle.Right,
                Cursor = Cursors.Hand,
                BackColor = form._controlBg
            };
            searchIconBtn.Paint += (_, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                DrawSearchMagnifierIcon(e.Graphics, searchIconBtn.ClientRectangle, _f._mutedTextColor);
            };
            searchIconBtn.Click += (_, _) => RunSearch();

            SearchTextBox = new TextBox
            {
                Dock = DockStyle.Fill,
                BorderStyle = BorderStyle.None,
                BackColor = form._controlBg,
                ForeColor = form._mutedTextColor,
                Font = form._addressFont,
                Text = _searchPlaceholder
            };
            SearchTextBox.GotFocus += (_, _) =>
            {
                if (_isSearchPlaceholderActive)
                {
                    _isSearchPlaceholderActive = false;
                    SearchTextBox.Text = string.Empty;
                    SearchTextBox.ForeColor = _f._textColor;
                }
            };
            SearchTextBox.LostFocus += (_, _) =>
            {
                if (string.IsNullOrWhiteSpace(SearchTextBox.Text))
                {
                    ShowSearchPlaceholder();
                }
            };

            // Search as you type, like File Explorer: each edit (re)runs the search after a short pause;
            // emptying the box returns to the folder.
            _searchTypingTimer = new System.Windows.Forms.Timer { Interval = 450 };
            _searchTypingTimer.Tick += (_, _) =>
            {
                _searchTypingTimer.Stop();
                RunSearch();
            };
            SearchTextBox.TextChanged += (_, _) =>
            {
                if (SearchTextBox.Focused && !_isSearchPlaceholderActive)
                {
                    _searchTypingTimer.Stop();
                    _searchTypingTimer.Start();
                }
            };
            SearchTextBox.KeyDown += (_, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    e.Handled = true;
                    _searchTypingTimer.Stop();
                    RunSearch();
                }
                else if (e.KeyCode == Keys.Escape)
                {
                    e.SuppressKeyPress = true;
                    e.Handled = true;
                    ClearSearchText();
                    Tab?.ExecuteSearch(null);
                    Tab?.HostPanel.Focus();
                }
            };

            // Clear (X) button: shown while the box holds a typed query
            Control searchClearBtn = new DoubleBufferedControl
            {
                Size = new Size(22, 26),
                Dock = DockStyle.Right,
                Cursor = Cursors.Hand,
                BackColor = form._controlBg,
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
                    using SolidBrush hover = new(_f._controlHoverBg);
                    e.Graphics.FillEllipse(hover, r.X + (r.Width - 18) / 2, r.Y + (r.Height - 18) / 2, 18, 18);
                }

                using Pen pen = new(clearHovered ? _f._textColor : _f._mutedTextColor, 1.4f);
                float cx = r.X + r.Width / 2f;
                float cy = r.Y + r.Height / 2f;
                const float h = 4f;
                e.Graphics.DrawLine(pen, cx - h, cy - h, cx + h, cy + h);
                e.Graphics.DrawLine(pen, cx - h, cy + h, cx + h, cy - h);
            };
            searchClearBtn.Click += (_, _) =>
            {
                _beforeAction();
                ClearSearchText();
                Tab?.ExecuteSearch(null);
                SearchTextBox.Focus();
            };
            form._toolTip.SetToolTip(searchClearBtn, "Clear search (Esc)");
            SearchTextBox.TextChanged += (_, _) =>
                searchClearBtn.Visible = !_isSearchPlaceholderActive && SearchTextBox.Text.Length > 0;

            searchFrame.Controls.Add(SearchTextBox);
            searchFrame.Controls.Add(searchClearBtn);
            searchFrame.Controls.Add(searchIconBtn);
            searchOuter.Controls.Add(searchFrame);

            RoundedBoxPanel addressFrame = new(form._controlBg, form._borderColor)
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(2, 2, 2, 2)
            };

            AddressTextBox = new TextBox
            {
                Dock = DockStyle.Fill,
                BorderStyle = BorderStyle.None,
                BackColor = form._controlBg,
                ForeColor = form._textColor,
                Font = form._addressFont,
                Visible = false
            };
            AddressTextBox.KeyDown += OnAddressTextBoxKeyDown;
            AddressTextBox.LostFocus += (_, _) => ExitAddressEditMode();

            BreadcrumbView = new DoubleBufferedPanel
            {
                Dock = DockStyle.Fill,
                BackColor = form._controlBg,
                Cursor = Cursors.IBeam
            };
            BreadcrumbView.Paint += OnBreadcrumbPaint;
            BreadcrumbView.MouseMove += OnBreadcrumbMouseMove;
            BreadcrumbView.MouseLeave += (_, _) =>
            {
                if (_hoveredBreadcrumbIndex != -1 || _hoveredChevronIndex != -1 ||
                    _hoveredHistoryChevron || _hoveredRootIcon || _hoveredRootChevron)
                {
                    _hoveredBreadcrumbIndex = -1;
                    _hoveredChevronIndex = -1;
                    _hoveredHistoryChevron = false;
                    _hoveredRootIcon = false;
                    _hoveredRootChevron = false;
                    BreadcrumbView.Invalidate();
                }
            };
            BreadcrumbView.MouseDown += OnBreadcrumbMouseDown;
            BreadcrumbView.MouseUp += OnBreadcrumbMouseUp;
            BreadcrumbView.Resize += (_, _) =>
            {
                RebuildBreadcrumbs(Tab);
                BreadcrumbView.Invalidate();
            };

            _addressTextHost = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = form._controlBg,
                Padding = new Padding(8, 4, 8, 2),
                Visible = false
            };
            _addressTextHost.Controls.Add(AddressTextBox);

            addressFrame.Controls.Add(BreadcrumbView);
            addressFrame.Controls.Add(_addressTextHost);

            Root.Controls.Add(addressFrame);
            Root.Controls.Add(searchOuter);
            AddressFrame = addressFrame;
            SearchFrame = searchFrame;
        }

        private readonly Panel _addressTextHost;

        /// <summary>The row itself, docked at the top of its parent.</summary>
        public Panel Root { get; }
        public Control AddressFrame { get; }
        public Control SearchFrame { get; }
        public Panel BreadcrumbView { get; }
        public TextBox AddressTextBox { get; }
        public TextBox SearchTextBox { get; }
        public bool IsEditingAddress { get; private set; }

        private ExplorerTabInstance? Tab => _pane()?.ActiveTab;

        /// <summary>True while one of this row's text boxes has the keyboard focus.</summary>
        public bool OwnsTextFocus(IntPtr hwnd) =>
            AddressTextBox.Focused || SearchTextBox.Focused ||
            (AddressTextBox.IsHandleCreated && hwnd == AddressTextBox.Handle) ||
            (SearchTextBox.IsHandleCreated && hwnd == SearchTextBox.Handle);

        /// <summary>Shows <paramref name="tab"/>'s location, and its query while it shows search results.</summary>
        public void Sync(ExplorerTabInstance tab)
        {
            if (!IsEditingAddress)
            {
                AddressTextBox.Text = tab.DisplayPath;
                RebuildBreadcrumbs(tab);
                BreadcrumbView.Invalidate();
            }

            _searchPlaceholder = tab.IsShowingSearch ? "Search" : $"Search {tab.Title}";
            if (!SearchTextBox.Focused)
            {
                if (tab.IsShowingSearch && !string.IsNullOrEmpty(tab.SearchQuery))
                {
                    _isSearchPlaceholderActive = false;
                    SearchTextBox.ForeColor = _f._textColor;
                    SearchTextBox.Text = tab.SearchQuery;
                }
                else
                {
                    ShowSearchPlaceholder();
                }

                SearchTextBox.SelectionStart = 0;
            }
        }

        private void ShowSearchPlaceholder()
        {
            _isSearchPlaceholderActive = true;
            SearchTextBox.ForeColor = _f._mutedTextColor;
            SearchTextBox.Text = _searchPlaceholder;
        }

        public void FocusSearch()
        {
            SearchTextBox.Focus();
            SearchTextBox.SelectAll();
        }

        /// <summary>Empties the search box without starting a search.</summary>
        public void ClearSearchText()
        {
            _searchTypingTimer.Stop();
            SearchTextBox.Text = string.Empty;
            _searchTypingTimer.Stop();
        }

        private void RunSearch()
        {
            if (_isSearchPlaceholderActive)
            {
                return;
            }

            _beforeAction();
            Tab?.ExecuteSearch(SearchTextBox.Text.Trim());
        }

        /// <summary>
        /// Adds a search filter to the query in the box, replacing an existing filter on the same
        /// property (as File Explorer does), and runs the search. With <paramref name="run"/> false
        /// the text is only inserted for the user to complete (e.g. "name:").
        /// </summary>
        public void ApplySearchFilter(string property, string? value, bool run)
        {
            string current = _isSearchPlaceholderActive ? string.Empty : SearchTextBox.Text;
            string pattern = $@"(?i)(^|\s){System.Text.RegularExpressions.Regex.Escape(property)}:(""[^""]*""|\S*)";
            string cleaned = System.Text.RegularExpressions.Regex.Replace(current, pattern, string.Empty).Trim();
            string token = value is null ? $"{property}:" : $"{property}:{value}";
            string updated = string.IsNullOrEmpty(cleaned) ? token : $"{cleaned} {token}";

            _isSearchPlaceholderActive = false;
            SearchTextBox.ForeColor = _f._textColor;
            SearchTextBox.Text = updated;
            _searchTypingTimer.Stop();

            if (run)
            {
                RunSearch();
            }
            else
            {
                SearchTextBox.Focus();
                SearchTextBox.SelectionStart = SearchTextBox.Text.Length;
                _searchTypingTimer.Stop();
            }
        }

        private void NavigateTo(string path)
        {
            _beforeAction();
            Tab?.NavigateToPath(path);
        }

        // =====================================================================
        // Breadcrumb Address Bar Rendering & Interaction (Matching Native Explorer)
        // =====================================================================
        /// <summary>The part of <paramref name="path"/> below the Documents folder ("" for Documents itself), or null when it isn't in it.</summary>
        private static string? MyDocumentsRelative(string path)
        {
            string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments).TrimEnd(Path.DirectorySeparatorChar);
            if (string.IsNullOrEmpty(documents))
            {
                return null;
            }

            string trimmed = path.TrimEnd(Path.DirectorySeparatorChar);
            if (trimmed.Equals(documents, StringComparison.OrdinalIgnoreCase))
            {
                return "";
            }

            return trimmed.StartsWith(documents + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
                ? trimmed[(documents.Length + 1)..]
                : null;
        }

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
            else if (MyDocumentsRelative(path) is { } inDocuments)
            {
                // The Documents folder and the folders in it start at My Documents, not "This PC › C: › Users › name"
                rawParts.Add(("My Documents", Core.TopSection.MyDocumentsPath));
                string running = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                foreach (string part in inDocuments.Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
                {
                    running = Path.Combine(running, part);
                    rawParts.Add((part, running));
                }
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

            int height = Math.Max(22, BreadcrumbView.Height - 4);
            int topY = (BreadcrumbView.Height - height) / 2;

            _rootIconBounds = new Rectangle(6, topY, 24, height);
            _rootChevronBounds = new Rectangle(30, topY, 16, height);
            _historyChevronBounds = new Rectangle(BreadcrumbView.Width - 30, topY, 26, height);

            // Measure every segment, then drop the leftmost ones until the rest fit (at most 6),
            // so a narrow pane still shows the folders nearest to where you are
            List<(string Label, string Target, int Width)> measured = rawParts
                .Select(p => (p.Label, p.Target, Math.Min(180, TextRenderer.MeasureText(p.Label, _f._addressFont).Width + 14)))
                .ToList();
            int available = _historyChevronBounds.Left - 6 - (_rootChevronBounds.Right + 2);
            while (measured.Count > 1 &&
                   (measured.Count > 6 || measured.Sum(m => m.Width + 18) > available))
            {
                measured.RemoveAt(0);
            }

            int currentX = _rootChevronBounds.Right + 2;
            foreach ((string label, string target, int segWidth) in measured)
            {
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
                using SolidBrush b = new(_f._controlHoverBg);
                g.FillPath(b, p);
            }

            if (Tab?.TabIcon is { } icon)
            {
                int iconY = (BreadcrumbView.Height - 16) / 2;
                g.DrawImage(icon, new Rectangle(10, iconY, 16, 16));
            }

            if (_hoveredRootChevron)
            {
                using GraphicsPath p = IconFactory.CreateRoundedRect(_rootChevronBounds, 4);
                using SolidBrush b = new(_f._controlHoverBg);
                g.FillPath(b, p);
            }

            DrawRightChevron(g, _rootChevronBounds, _f._mutedTextColor);

            for (int i = 0; i < _breadcrumbs.Count; i++)
            {
                BreadcrumbSegment seg = _breadcrumbs[i];

                if (i == _hoveredBreadcrumbIndex)
                {
                    using GraphicsPath hoverPath = IconFactory.CreateRoundedRect(seg.LabelBounds, 4);
                    using SolidBrush hoverBrush = new(_f._controlHoverBg);
                    g.FillPath(hoverBrush, hoverPath);
                }

                TextRenderer.DrawText(
                    g,
                    seg.Label,
                    _f._addressFont,
                    seg.LabelBounds,
                    _f._textColor,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

                if (i == _hoveredChevronIndex)
                {
                    using GraphicsPath chevHoverPath = IconFactory.CreateRoundedRect(seg.ChevronBounds, 4);
                    using SolidBrush chevHoverBrush = new(_f._controlHoverBg);
                    g.FillPath(chevHoverBrush, chevHoverPath);
                }

                DrawRightChevron(g, seg.ChevronBounds, _f._mutedTextColor);
            }

            // Recent folders (like File Explorer's address bar arrow)
            if (_historyChevronBounds.Width > 0)
            {
                using (SolidBrush cover = new(BreadcrumbView.BackColor))
                {
                    g.FillRectangle(cover, Rectangle.FromLTRB(_historyChevronBounds.Left - 6, 0, BreadcrumbView.Width, BreadcrumbView.Height));
                }

                if (_hoveredHistoryChevron)
                {
                    using GraphicsPath p = IconFactory.CreateRoundedRect(_historyChevronBounds, 4);
                    using SolidBrush b = new(_f._controlHoverBg);
                    g.FillPath(b, p);
                }

                DrawDownChevron(g, _historyChevronBounds, _f._mutedTextColor);
            }
        }

        /// <summary>The address bar's arrow: recently opened folders, newest first.</summary>
        private void ShowFolderHistoryDropdown()
        {
            ContextMenuStrip menu = Win11MenuRenderer.CreateMenu(_f._isDarkMode, _f._uiFont);
            foreach (FolderHistoryEntry entry in FolderHistory.Entries)
            {
                string target = entry.Path;
                string text = target.StartsWith("::", StringComparison.Ordinal) || target.StartsWith("shell:", StringComparison.OrdinalIgnoreCase)
                    ? entry.Name
                    : target;
                menu.Items.Add(Win11MenuRenderer.CreateMenuItem(text, _f._isDarkMode, (_, _) => NavigateTo(target)));
            }

            if (menu.Items.Count == 0)
            {
                ToolStripMenuItem empty = Win11MenuRenderer.CreateMenuItem("(No recent folders)", _f._isDarkMode);
                empty.Enabled = false;
                menu.Items.Add(empty);
            }
            else
            {
                menu.Items.Add(new ToolStripSeparator());
                menu.Items.Add(Win11MenuRenderer.CreateMenuItem("Clear history", _f._isDarkMode, (_, _) => FolderHistory.Clear()));
            }

            // As wide as the address bar, like File Explorer's list
            menu.MinimumSize = new Size(BreadcrumbView.Width, 0);
            menu.Show(BreadcrumbView, new Point(0, BreadcrumbView.Height + 2));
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
                BreadcrumbView.Invalidate();
            }

            if (newHistory)
            {
                BreadcrumbView.Cursor = Cursors.Hand;
                if (_hoveredBreadcrumbIndex != -1 || _hoveredChevronIndex != -1 || _hoveredRootIcon || _hoveredRootChevron)
                {
                    _hoveredBreadcrumbIndex = -1;
                    _hoveredChevronIndex = -1;
                    _hoveredRootIcon = false;
                    _hoveredRootChevron = false;
                    BreadcrumbView.Invalidate();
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

            BreadcrumbView.Cursor = (newRootIcon || newRootChev || hoveredLabel >= 0 || hoveredChev >= 0)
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
                BreadcrumbView.Invalidate();
            }
        }

        /// <summary>File Explorer's address bar menu; on a folder segment it also opens that folder in a new tab.</summary>
        private void OnBreadcrumbMouseUp(object? sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Right)
            {
                return;
            }

            _beforeAction();
            BreadcrumbSegment? segment = null;
            foreach (BreadcrumbSegment s in _breadcrumbs)
            {
                if (s.LabelBounds.Contains(e.Location))
                {
                    segment = s;
                    break;
                }
            }

            ContextMenuStrip menu = Win11MenuRenderer.CreateMenu(_f._isDarkMode, _f._uiFont);
            if (segment is { } seg)
            {
                menu.Items.Add(Win11MenuRenderer.CreateMenuItem("Open in new tab", _f._isDarkMode,
                    (_, _) => _pane()?.AddNewTab(seg.TargetPath, activate: true)));
                menu.Items.Add(new ToolStripSeparator());
            }

            string address = segment is { } target && !target.TargetPath.StartsWith("::", StringComparison.Ordinal)
                ? target.TargetPath
                : segment?.Label ?? Tab?.DisplayPath ?? string.Empty;
            ToolStripMenuItem copy = Win11MenuRenderer.CreateMenuItem("Copy address as text", _f._isDarkMode, (_, _) =>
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
            menu.Items.Add(Win11MenuRenderer.CreateMenuItem("Edit address", _f._isDarkMode, (_, _) => EnterAddressEditMode()));
            ToolStripMenuItem deleteHistory = Win11MenuRenderer.CreateMenuItem("Delete history", _f._isDarkMode, (_, _) => FolderHistory.Clear());
            deleteHistory.Enabled = FolderHistory.Entries.Count > 0;
            menu.Items.Add(deleteHistory);
            menu.Show(BreadcrumbView.PointToScreen(e.Location));
        }

        private void OnBreadcrumbMouseDown(object? sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left)
            {
                return;
            }

            _beforeAction();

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
                    NavigateTo(_breadcrumbs[i].TargetPath);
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
            bool dark = _f._isDarkMode;
            ContextMenuStrip menu = Win11MenuRenderer.CreateMenu(dark, _f._uiFont);
            menu.Items.Add(Win11MenuRenderer.CreateMenuItem("Home", dark, (_, _) => NavigateTo(ExplorerDetector.HomeShellGuid)));
            menu.Items.Add(Win11MenuRenderer.CreateMenuItem("This PC", dark, (_, _) => NavigateTo("::{20D04FE0-3AEA-1069-A2D8-08002B30309D}")));
            menu.Items.Add(Win11MenuRenderer.CreateMenuItem("Desktop", dark, (_, _) =>
                NavigateTo(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory))));
            menu.Items.Add(Win11MenuRenderer.CreateMenuItem("Documents", dark, (_, _) =>
                NavigateTo(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments))));
            menu.Items.Add(Win11MenuRenderer.CreateMenuItem("Downloads", dark, (_, _) =>
                NavigateTo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"))));
            menu.Items.Add(Win11MenuRenderer.CreateMenuItem("Recycle Bin", dark, (_, _) => NavigateTo("::{645FF040-5081-101B-9F08-00AA002F954E}")));

            menu.Show(BreadcrumbView, new Point(anchorRect.Left, anchorRect.Bottom + 2));
        }

        private void ShowBreadcrumbSubfolderDropdown(string folderPath, Rectangle anchorRect)
        {
            bool dark = _f._isDarkMode;
            ContextMenuStrip menu = Win11MenuRenderer.CreateMenu(dark, _f._uiFont);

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
                        menu.Items.Add(Win11MenuRenderer.CreateMenuItem(label, dark, (_, _) => NavigateTo(target)));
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
                        menu.Items.Add(Win11MenuRenderer.CreateMenuItem(dir.Name, dark, (_, _) => NavigateTo(target)));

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
                ToolStripMenuItem empty = Win11MenuRenderer.CreateMenuItem("(No subfolders)", dark);
                empty.Enabled = false;
                menu.Items.Add(empty);
            }

            menu.Show(BreadcrumbView, new Point(anchorRect.Left, anchorRect.Bottom + 2));
        }

        public void EnterAddressEditMode()
        {
            if (IsEditingAddress)
            {
                return;
            }

            IsEditingAddress = true;
            AddressTextBox.Text = Tab?.DisplayPath ?? string.Empty;
            BreadcrumbView.Visible = false;
            _addressTextHost.Visible = true;
            AddressTextBox.Visible = true;
            AddressTextBox.Focus();
            AddressTextBox.SelectAll();
        }

        public void ExitAddressEditMode()
        {
            if (!IsEditingAddress)
            {
                return;
            }

            IsEditingAddress = false;
            AddressTextBox.Visible = false;
            _addressTextHost.Visible = false;
            BreadcrumbView.Visible = true;
            RebuildBreadcrumbs(Tab);
            BreadcrumbView.Invalidate();
        }

        /// <summary>A click outside the typed address ends editing (the breadcrumbs come back).</summary>
        public void OnMouseDownAnywhere(IntPtr hwnd)
        {
            if (IsEditingAddress &&
                hwnd != AddressTextBox.Handle &&
                !Interop.NativeMethods.IsChild(AddressFrame.Handle, hwnd))
            {
                ExitAddressEditMode();
            }
        }

        private void OnAddressTextBoxKeyDown(object? sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                e.Handled = true;

                string input = AddressTextBox.Text;
                ExitAddressEditMode();
                _beforeAction();

                if (Tab is { } activeTab)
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
                Tab?.HostPanel.Focus();
            }
        }
    }
}
