using System.Drawing.Drawing2D;
using Explorer2.Configuration;

namespace Explorer2.UI;

/// <summary>
/// Preferences > Theme > Customize...: makes a color theme from six colors and a title bar ornament
/// (<see cref="TitleOrnament"/>), with a drawn copy of an
/// Explorer2 window that shows them at once. Real windows change on Apply or Save (they reopen to
/// take new colors). A theme saved under a built-in theme's name replaces its colors until Reset.
/// Themes are shared as one line of text (Copy code / Paste code).
/// </summary>
internal sealed class ThemeEditorForm : Form
{
    private readonly Action<ThemePalette> _save;
    private readonly Action<string> _delete;

    private readonly ComboBox _startFrom;
    private readonly MockupPanel _mockup;
    private readonly RadioButton _lightList;
    private readonly RadioButton _darkList;
    private readonly ComboBox _ornament;
    private readonly TextBox _name;
    private readonly Button _resetOrDelete;
    private readonly Label _status;
    private readonly Button[] _swatches = new Button[6];

    private readonly Color[] _colors = new Color[6];
    private bool _loading;

    private static readonly string[] SwatchNames =
    [
        "Title bar && tabs",
        "Address row && status bar",
        "Command bar",
        "Boxes (address, search)",
        "Text",
        "Accent (highlights, focus)"
    ];

    public ThemeEditorForm(ThemePalette start, Action<ThemePalette> save, Action<string> delete)
    {
        _save = save;
        _delete = delete;

        Text = "Theme Editor";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = true;
        ShowInTaskbar = true;
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Segoe UI", 9f);
        ClientSize = new Size(600, 582);

        Label startLabel = new() { Text = "Start from:", Location = new Point(16, 17), AutoSize = true };
        _startFrom = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Location = new Point(96, 13),
            Size = new Size(220, 24)
        };
        _startFrom.SelectedIndexChanged += (_, _) => LoadFromChoice();

        _mockup = new MockupPanel { Location = new Point(16, 48), Size = new Size(568, 236) };

        // Six swatches in two columns
        for (int i = 0; i < 6; i++)
        {
            int index = i;
            int x = 16 + (i % 2) * 290, y = 298 + (i / 2) * 34;
            _swatches[i] = new Button
            {
                Location = new Point(x, y),
                Size = new Size(44, 26),
                FlatStyle = FlatStyle.Flat,
                TabIndex = 10 + i
            };
            _swatches[i].FlatAppearance.BorderColor = Color.FromArgb(150, 150, 150);
            _swatches[i].Click += (_, _) => PickColor(index);
            Label label = new()
            {
                Text = SwatchNames[i],
                Location = new Point(x + 52, y + 4),
                AutoSize = true,
                UseMnemonic = true
            };
            Controls.Add(_swatches[i]);
            Controls.Add(label);
        }

        Label listLabel = new() { Text = "File list and folder tree:", Location = new Point(16, 406), AutoSize = true };
        _lightList = new RadioButton { Text = "Light", Location = new Point(170, 403), AutoSize = true };
        _darkList = new RadioButton { Text = "Dark", Location = new Point(240, 403), AutoSize = true };
        _lightList.CheckedChanged += (_, _) => UpdatePreview();
        Label listNote = new()
        {
            Text = "Windows draws these, light or dark only.",
            Location = new Point(310, 406),
            AutoSize = true,
            ForeColor = SystemColors.GrayText
        };

        Label ornamentLabel = new() { Text = "Title bar ornament:", Location = new Point(16, 440), AutoSize = true };
        _ornament = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Location = new Point(170, 436),
            Size = new Size(146, 24)
        };
        _ornament.Items.AddRange(TitleOrnament.Names);
        _ornament.SelectedIndexChanged += (_, _) => UpdatePreview();
        Label ornamentNote = new()
        {
            Text = "A pattern behind the tabs.",
            Location = new Point(326, 440),
            AutoSize = true,
            ForeColor = SystemColors.GrayText
        };

        Label nameLabel = new() { Text = "Name:", Location = new Point(16, 476), AutoSize = true };
        _name = new TextBox { Location = new Point(96, 472), Size = new Size(220, 24), MaxLength = 40 };
        _name.TextChanged += (_, _) => UpdateButtons();

        _resetOrDelete = new Button { Location = new Point(326, 471), Size = new Size(110, 27) };
        _resetOrDelete.Click += (_, _) => ResetOrDelete();

        Button copy = new() { Text = "Copy code", Location = new Point(16, 510), Size = new Size(96, 27) };
        copy.Click += (_, _) => CopyCode();
        Button paste = new() { Text = "Paste code", Location = new Point(118, 510), Size = new Size(96, 27) };
        paste.Click += (_, _) => PasteCode();
        _status = new Label { Location = new Point(220, 515), Size = new Size(364, 20), ForeColor = SystemColors.GrayText };

        Button apply = new() { Text = "Apply", Location = new Point(334, 544), Size = new Size(80, 27) };
        apply.Click += (_, _) => Store(close: false);
        Button saveButton = new() { Text = "Save", Location = new Point(420, 544), Size = new Size(80, 27) };
        saveButton.Click += (_, _) => Store(close: true);
        Button cancel = new() { Text = "Cancel", Location = new Point(506, 544), Size = new Size(80, 27) };
        cancel.Click += (_, _) => Close();

        Controls.AddRange([startLabel, _startFrom, _mockup, listLabel, _lightList, _darkList, listNote,
            ornamentLabel, _ornament, ornamentNote,
            nameLabel, _name, _resetOrDelete, copy, paste, _status, apply, saveButton, cancel]);
        AcceptButton = saveButton;
        CancelButton = cancel;

        FillStartFrom(start.Name);
    }

    // ---- choosing a starting theme ---------------------------------------------------------

    private void FillStartFrom(string select)
    {
        _loading = true;
        _startFrom.Items.Clear();
        _startFrom.Items.Add(ThemePalette.Light.Name);
        _startFrom.Items.Add(ThemePalette.Dark.Name);
        foreach (ThemePalette theme in ThemePalette.ColorThemes)
        {
            _startFrom.Items.Add(theme.Name);
        }

        _loading = false;
        int index = _startFrom.Items.IndexOf(select);
        _startFrom.SelectedIndex = index >= 0 ? index : 0;
    }

    private static ThemePalette? Lookup(string name) =>
        name == ThemePalette.Light.Name ? ThemePalette.Light
        : name == ThemePalette.Dark.Name ? ThemePalette.Dark
        : ThemePalette.Find(name);

    private void LoadFromChoice()
    {
        if (_loading || _startFrom.SelectedItem is not string name || Lookup(name) is not { } theme)
        {
            return;
        }

        // Light and Dark are File Explorer's own look: changes to them become a new theme
        string newName = theme.IsColorTheme ? theme.Name : "My theme";
        LoadTheme(theme, newName);
        _status.Text = "";
    }

    private void LoadTheme(ThemePalette theme, string name)
    {
        _loading = true;
        ThemeKeys k = theme.Keys;
        _colors[0] = k.TitleBar;
        _colors[1] = k.Surface;
        _colors[2] = k.CommandBar;
        _colors[3] = k.Control;
        _colors[4] = k.Text;
        _colors[5] = k.Accent;
        _darkList.Checked = theme.IsDark;
        _lightList.Checked = !theme.IsDark;
        _ornament.SelectedItem = theme.Ornament ?? TitleOrnament.None;
        _name.Text = name;
        _loading = false;
        UpdatePreview();
        UpdateButtons();
    }

    // ---- editing ---------------------------------------------------------------------------

    private void PickColor(int index)
    {
        using ColorDialog dialog = new() { Color = _colors[index], FullOpen = true, AnyColor = true };
        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            _colors[index] = dialog.Color;
            UpdatePreview();
        }
    }

    private ThemePalette Current(string? name = null) => ThemePalette.FromKeys(
        name ?? (_name.Text.Trim() is { Length: > 0 } n ? n : "My theme"),
        _darkList.Checked,
        new ThemeKeys(_colors[0], _colors[1], _colors[2], _colors[3], _colors[4], _colors[5]),
        _ornament.SelectedItem as string);

    private void UpdatePreview()
    {
        if (_loading)
        {
            return;
        }

        for (int i = 0; i < 6; i++)
        {
            _swatches[i].BackColor = _colors[i];
            _swatches[i].FlatAppearance.MouseOverBackColor = _colors[i];
            _swatches[i].FlatAppearance.MouseDownBackColor = _colors[i];
        }

        _mockup.Palette = Current();
    }

    private void UpdateButtons()
    {
        string name = _name.Text.Trim();
        if (ThemePalette.IsBuiltInName(name))
        {
            _resetOrDelete.Text = "Reset colors";
            _resetOrDelete.Visible = ThemePalette.IsOverridden(name);
        }
        else
        {
            _resetOrDelete.Text = "Delete theme";
            _resetOrDelete.Visible = ThemePalette.Find(name) is not null;
        }
    }

    // ---- saving, deleting, sharing ---------------------------------------------------------

    private void Store(bool close)
    {
        string name = _name.Text.Trim();
        if (!ThemePalette.IsValidName(name))
        {
            _status.Text = "Give the theme a name (not Light or Dark, no ';').";
            _name.Focus();
            return;
        }

        _save(Current(name));
        if (close)
        {
            Close();
            return;
        }

        FillStartFrom(name);
        _status.Text = $"Applied \"{name}\".";
    }

    private void ResetOrDelete()
    {
        string name = _name.Text.Trim();
        bool builtIn = ThemePalette.IsBuiltInName(name);
        string question = builtIn
            ? $"Reset \"{name}\" to its original colors?"
            : $"Delete the theme \"{name}\"?";
        if (MessageBox.Show(this, question, Text, MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK)
        {
            return;
        }

        _delete(name);
        FillStartFrom(builtIn ? name : ThemePalette.Current.Name);
        _status.Text = builtIn ? $"\"{name}\" has its original colors again." : $"Deleted \"{name}\".";
    }

    private void CopyCode()
    {
        string name = _name.Text.Trim();
        if (!ThemePalette.IsValidName(name))
        {
            _status.Text = "Give the theme a name first.";
            return;
        }

        try
        {
            Clipboard.SetText(Current(name).ToCode());
            _status.Text = "Theme code copied. Paste it in a message to share the theme.";
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            _status.Text = "The clipboard is busy; try again.";
        }
    }

    private void PasteCode()
    {
        string? text = null;
        try
        {
            text = Clipboard.GetText();
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            // Reported below as nothing to paste
        }

        if (!ThemePalette.TryParseCode(text, out ThemePalette? theme))
        {
            _status.Text = "No theme code on the clipboard (it starts with Explorer2Theme:).";
            return;
        }

        LoadTheme(theme, theme.Name);
        _status.Text = $"Pasted \"{theme.Name}\". Save to keep it.";
    }

    // ---- the drawn window ------------------------------------------------------------------

    /// <summary>A small drawing of an Explorer2 window in the theme's colors.</summary>
    private sealed class MockupPanel : Control
    {
        private ThemePalette _palette = ThemePalette.Light;

        public MockupPanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }

        public ThemePalette Palette
        {
            get => _palette;
            set
            {
                _palette = value;
                Invalidate();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            ThemePalette p = _palette;
            float s = DeviceDpi / 96f;
            int W = Width, H = Height;
            int titleH = (int)(34 * s), addressH = (int)(38 * s), commandH = (int)(32 * s), statusH = (int)(24 * s);
            using Font font = new("Segoe UI", 9f);
            using Font small = new("Segoe UI", 8f);
            using Font glyphs = new("Segoe Fluent Icons", 9f);
            bool fluent = glyphs.Name == "Segoe Fluent Icons";

            // Title bar (with the theme's ornament) and two tabs: the selected one joins the address row below
            Fill(g, p.TitleBar, 0, 0, W, titleH);
            TitleOrnament.Draw(g, new Rectangle(0, 0, W - (int)(104 * s), titleH - 1), p.Ornament, p.TitleBar, p.IsDark);
            Rectangle selected = new((int)(8 * s), (int)(6 * s), (int)(150 * s), titleH - (int)(6 * s) + 1);
            using (GraphicsPath tab = TopRounded(selected, (int)(7 * s)))
            using (SolidBrush brush = new(p.Surface))
            using (Pen border = new(p.Border))
            {
                g.FillPath(brush, tab);
                g.DrawPath(border, tab);
            }

            Fill(g, p.Surface, selected.Left + 1, titleH - 1, selected.Width - 1, 2);
            Write(g,"Documents", font, p.Text, selected.Left + (int)(12 * s), selected.Top + (int)(6 * s));
            Write(g,"✕", small, p.MutedText, selected.Right - (int)(20 * s), selected.Top + (int)(7 * s));
            Rectangle other = new(selected.Right + (int)(4 * s), selected.Top, selected.Width, selected.Height - 2);
            Write(g,"Downloads", font, p.MutedText, other.Left + (int)(12 * s), other.Top + (int)(6 * s));
            Write(g,"+", font, p.Text, other.Right + (int)(6 * s), other.Top + (int)(5 * s));
            Write(g,"—     ☐     ✕", font, p.Text, W - (int)(96 * s), (int)(8 * s));

            // Address row: arrows, address box, search box (with the accent focus line)
            int y = titleH;
            Fill(g, p.Surface, 0, y, W, addressH);
            Write(g,fluent ? "      " : "←   →   ↑", fluent ? glyphs : font, p.Text, (int)(12 * s), y + (int)(11 * s));
            Rectangle address = new((int)(92 * s), y + (int)(6 * s), W - (int)(300 * s), addressH - (int)(12 * s));
            Box(g, address, p.Control, p.Border, (int)(4 * s));
            Write(g,"This PC  ›  Documents", font, p.Text, address.Left + (int)(10 * s), address.Top + (int)(5 * s));
            Rectangle search = new(address.Right + (int)(10 * s), address.Top, W - address.Right - (int)(22 * s), address.Height);
            Box(g, search, p.Control, p.Border, (int)(4 * s));
            Fill(g, p.Accent, search.Left + 2, search.Bottom - (int)(2 * s), search.Width - 4, Math.Max(2, (int)(2 * s)));
            Write(g,"Search Documents", font, p.MutedText, search.Left + (int)(10 * s), search.Top + (int)(5 * s));

            // Command bar, one button hovered
            y += addressH;
            Fill(g, p.CommandBar, 0, y, W, commandH);
            string[] commands = ["New", "Cut", "Copy", "Paste", "Rename", "Sort", "View", "···"];
            int x = (int)(12 * s);
            for (int i = 0; i < commands.Length; i++)
            {
                Size size = TextRenderer.MeasureText(commands[i], font);
                if (i == 2)
                {
                    Box(g, new Rectangle(x - (int)(6 * s), y + (int)(4 * s), size.Width + (int)(8 * s), commandH - (int)(8 * s)),
                        p.ControlHover, p.ControlHover, (int)(4 * s));
                }

                Write(g,commands[i], font, p.Text, x, y + (int)(8 * s));
                x += size.Width + (int)(14 * s);
            }

            y += commandH;
            Fill(g, p.Border, 0, y, W, 1);

            // The file list: Windows' own light or dark
            int listTop = y + 1, listH = H - statusH - listTop;
            Color listBack = p.IsDark ? Color.FromArgb(25, 25, 25) : Color.White;
            Color listText = p.IsDark ? Color.FromArgb(240, 240, 240) : Color.FromArgb(26, 26, 26);
            Color listMuted = p.IsDark ? Color.FromArgb(160, 160, 160) : Color.FromArgb(110, 110, 110);
            Color listSelect = p.IsDark ? Color.FromArgb(68, 68, 68) : Color.FromArgb(204, 232, 255);
            Fill(g, listBack, 0, listTop, W, listH);
            int row = (int)(22 * s);
            Write(g,"Name", small, listMuted, (int)(16 * s), listTop + (int)(5 * s));
            Write(g,"Date modified", small, listMuted, (int)(210 * s), listTop + (int)(5 * s));
            Write(g,"Size", small, listMuted, (int)(330 * s), listTop + (int)(5 * s));
            string[] files = ["Projects", "Notes.txt", "Budget.xlsx"];
            for (int i = 0; i < files.Length; i++)
            {
                int ry = listTop + row * (i + 1);
                if (ry + row > listTop + listH)
                {
                    break;
                }

                if (i == 1)
                {
                    Fill(g, listSelect, (int)(8 * s), ry, (int)(380 * s), row - 1);
                }

                Write(g,files[i], font, listText, (int)(16 * s), ry + (int)(3 * s));
                Write(g,"11/29/2026", font, listMuted, (int)(210 * s), ry + (int)(3 * s));
                Write(g,i == 0 ? "" : "4 KB", font, listMuted, (int)(330 * s), ry + (int)(3 * s));
            }

            // A menu open over the list
            Rectangle menu = new(W - (int)(170 * s), listTop + (int)(8 * s), (int)(150 * s), (int)(92 * s));
            if (menu.Bottom < listTop + listH)
            {
                Box(g, menu, p.MenuBack, p.MenuBorder, (int)(6 * s));
                int my = menu.Top + (int)(6 * s);
                Write(g,"Open", font, p.MenuText, menu.Left + (int)(30 * s), my);
                my += row;
                Box(g, new Rectangle(menu.Left + (int)(4 * s), my - (int)(2 * s), menu.Width - (int)(8 * s), row), p.MenuHover, p.MenuHover, (int)(4 * s));
                using (SolidBrush icon = new(p.MenuIconAccent))
                {
                    g.FillEllipse(icon, menu.Left + (int)(12 * s), my + (int)(4 * s), 9 * s, 9 * s);
                }

                Write(g,"Copy", font, p.MenuText, menu.Left + (int)(30 * s), my);
                my += row;
                Write(g,"Paste", font, p.MenuDisabledText, menu.Left + (int)(30 * s), my);
                my += row;
                Fill(g, p.MenuSeparator, menu.Left + (int)(8 * s), my - (int)(2 * s), menu.Width - (int)(16 * s), 1);
                Write(g,"Properties", font, p.MenuText, menu.Left + (int)(30 * s), my + (int)(1 * s));
            }

            // Status bar
            Fill(g, p.Surface, 0, H - statusH, W, statusH);
            Write(g,"3 items     1 item selected  4 KB", small, p.MutedText, (int)(12 * s), H - statusH + (int)(5 * s));

            using Pen frame = new(p.Border);
            g.DrawRectangle(frame, 0, 0, W - 1, H - 1);
        }

        private static void Fill(Graphics g, Color c, int x, int y, int w, int h)
        {
            using SolidBrush brush = new(c);
            g.FillRectangle(brush, x, y, w, h);
        }

        private static void Write(Graphics g, string text, Font font, Color c, int x, int y) =>
            TextRenderer.DrawText(g, text, font, new Point(x, y), c, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

        private static void Box(Graphics g, Rectangle r, Color fill, Color border, int radius)
        {
            using GraphicsPath path = Rounded(r, radius);
            using SolidBrush brush = new(fill);
            using Pen pen = new(border);
            g.FillPath(brush, path);
            g.DrawPath(pen, path);
        }

        private static GraphicsPath Rounded(Rectangle r, int radius)
        {
            int d = radius * 2;
            GraphicsPath path = new();
            path.AddArc(r.Left, r.Top, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        private static GraphicsPath TopRounded(Rectangle r, int radius)
        {
            int d = radius * 2;
            GraphicsPath path = new();
            path.AddLine(r.Left, r.Bottom, r.Left, r.Top + radius);
            path.AddArc(r.Left, r.Top, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
            path.AddLine(r.Right, r.Top + radius, r.Right, r.Bottom);
            return path;
        }
    }
}
