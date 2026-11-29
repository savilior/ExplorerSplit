using System.Drawing.Drawing2D;
using Explorer2.Interop;

namespace Explorer2.UI;

internal sealed class Win11MenuRenderer : ToolStripProfessionalRenderer
{
    private readonly Color _bgColor;
    private readonly Color _borderColor;
    private readonly Color _hoverColor;
    private readonly Color _textColor;
    private readonly Color _disabledTextColor;
    private readonly Color _separatorColor;
    private readonly Color _accentColor;

    public Win11MenuRenderer(bool isDarkMode) : base(new Win11ColorTable(isDarkMode))
    {
        RoundedEdges = false;

        Configuration.ThemePalette palette = Configuration.ThemePalette.For(isDarkMode);
        _bgColor = palette.MenuBack;
        _borderColor = palette.MenuBorder;
        _hoverColor = palette.MenuHover;
        _textColor = palette.MenuText;
        _disabledTextColor = palette.MenuDisabledText;
        _separatorColor = palette.MenuSeparator;
        _iconAccentColor = palette.MenuIconAccent;
        _accentColor = palette.Accent;
    }

    private readonly Color _iconAccentColor;

    public static ContextMenuStrip CreateMenu(bool isDarkMode, Font font)
    {
        Win11MenuRenderer renderer = new(isDarkMode);
        ContextMenuStrip menu = new()
        {
            Renderer = renderer,
            Font = font,
            ShowImageMargin = false,
            ShowCheckMargin = true,
            BackColor = renderer._bgColor,
            ForeColor = renderer._textColor,
            Padding = new Padding(4, 6, 4, 6)
        };

        ApplyRoundedCornersOnHandle(menu);
        menu.Opened += (_, _) => LastOpenedMenu = menu;
        return menu;
    }

    /// <summary>The menu that opened last (the guided tour points at its items).</summary>
    internal static ContextMenuStrip? LastOpenedMenu { get; private set; }

    public static ToolStripMenuItem CreateMenuItem(
        string text,
        bool isDarkMode,
        EventHandler? onClick = null,
        bool isChecked = false,
        string? shortcutDisplay = null,
        bool isCheckBox = false)
    {
        ToolStripMenuItem item = new(text)
        {
            Checked = isChecked,
            Tag = isCheckBox ? "checkbox" : null,
            Padding = new Padding(6, 5, 12, 5),
            Margin = new Padding(0, 1, 0, 1),
            ShortcutKeyDisplayString = shortcutDisplay ?? string.Empty
        };

        if (onClick is not null)
        {
            item.Click += onClick;
        }

        item.DropDownOpened += (_, _) =>
        {
            if (item.DropDown is ToolStripDropDownMenu subMenu)
            {
                subMenu.ShowImageMargin = false;
                subMenu.ShowCheckMargin = true;
                subMenu.Padding = new Padding(4, 6, 4, 6);
                subMenu.BackColor = Configuration.ThemePalette.For(isDarkMode).MenuBack;
                ApplyRoundedCorners(subMenu.Handle);
            }
        };

        return item;
    }

    /// <summary>
    /// A menu item with an icon drawn in the left margin, like File Explorer's command bar menus.
    /// The icon is drawn with (graphics, bounds, text color, accent color).
    /// </summary>
    public static ToolStripMenuItem CreateIconMenuItem(
        string text,
        bool isDarkMode,
        Action<Graphics, Rectangle, Color, Color> drawIcon,
        EventHandler? onClick = null,
        string? shortcutDisplay = null)
    {
        ToolStripMenuItem item = CreateMenuItem(text, isDarkMode, onClick, shortcutDisplay: shortcutDisplay);
        item.Tag = new MenuIcon(drawIcon);
        return item;
    }

    /// <summary>An icon drawn from a Segoe Fluent Icons glyph (falls back to Segoe MDL2 Assets).</summary>
    public static Action<Graphics, Rectangle, Color, Color> Glyph(string glyph, bool accent = false) =>
        (g, r, text, accentColor) => DrawGlyph(g, r, glyph, accent ? accentColor : text);

    public static void DrawGlyph(Graphics g, Rectangle r, string glyph, Color color)
    {
        using Font font = new("Segoe Fluent Icons", 11f, FontStyle.Regular, GraphicsUnit.Point);
        using Font fallback = new("Segoe MDL2 Assets", 11f, FontStyle.Regular, GraphicsUnit.Point);
        Font use = font.Name.Equals("Segoe Fluent Icons", StringComparison.OrdinalIgnoreCase) ? font : fallback;
        TextRenderer.DrawText(g, glyph, use, r, color,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }

    private sealed record MenuIcon(Action<Graphics, Rectangle, Color, Color> Draw);

    private static void ApplyRoundedCornersOnHandle(ToolStripDropDown dropDown)
    {
        dropDown.HandleCreated += (_, _) => ApplyRoundedCorners(dropDown.Handle);
        dropDown.Opened += (_, _) => ApplyRoundedCorners(dropDown.Handle);
    }

    private static void ApplyRoundedCorners(IntPtr handle)
    {
        if (handle == IntPtr.Zero)
        {
            return;
        }

        try
        {
            int pref = NativeMethods.DWMWCP_ROUND;
            NativeMethods.DwmSetWindowAttribute(
                handle,
                NativeMethods.DWMWA_WINDOW_CORNER_PREFERENCE,
                ref pref,
                sizeof(int));
        }
        catch
        {
            // Ignore on older OS versions
        }
    }

    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
    {
        using SolidBrush b = new(_bgColor);
        e.Graphics.FillRectangle(b, e.AffectedBounds);
    }

    protected override void OnRenderImageMargin(ToolStripRenderEventArgs e)
    {
        // Suppress classic vertical gradient gutter
    }

    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
    {
        using Pen p = new(_borderColor, 1f);
        Rectangle r = new(0, 0, e.AffectedBounds.Width - 1, e.AffectedBounds.Height - 1);
        e.Graphics.DrawRectangle(p, r);
    }

    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
    {
        if (!e.Item.Selected || !e.Item.Enabled)
        {
            return;
        }

        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        Rectangle hoverRect = new(3, 1, e.Item.Width - 6, e.Item.Height - 2);
        using GraphicsPath path = IconFactory.CreateRoundedRect(hoverRect, 4);
        using SolidBrush b = new(_hoverColor);
        e.Graphics.FillPath(b, path);
    }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        e.TextColor = e.Item.Enabled ? _textColor : _disabledTextColor;

        if (e.Item is ToolStripMenuItem && e.Item.Owner is ToolStripDropDownMenu)
        {
            // WinForms lays menu text out from the top of the padded content area, which leaves it
            // a few pixels above the row's middle. Check marks, radio dots and submenu arrows are
            // drawn at the row's vertical center, so center the text on the full row height too.
            Rectangle r = e.TextRectangle;
            e.TextRectangle = new Rectangle(r.X, 0, r.Width, e.Item.Height);
            e.TextFormat = (e.TextFormat & ~(TextFormatFlags.Top | TextFormatFlags.Bottom)) |
                           TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine;

            if (e.Item.Tag is MenuIcon icon && e.TextDirection == ToolStripTextDirection.Horizontal)
            {
                // Icons sit in the check margin, left of the text (as in File Explorer's menus).
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle iconRect = new(r.X - 26, 0, 20, e.Item.Height);
                Color iconText = e.Item.Enabled ? _textColor : _disabledTextColor;
                Color iconAccent = e.Item.Enabled ? _iconAccentColor : _disabledTextColor;
                icon.Draw(e.Graphics, iconRect, iconText, iconAccent);
            }
        }

        base.OnRenderItemText(e);
    }

    protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        int cx = e.ImageRectangle.Left + e.ImageRectangle.Width / 2;
        int cy = e.Item.Height / 2;

        if (e.Item.Tag is string tag && tag == "checkbox")
        {
            using Pen checkPen = new(_textColor, 1.6f)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
                LineJoin = LineJoin.Round
            };
            e.Graphics.DrawLines(checkPen, new Point[]
            {
                new(cx - 4, cy),
                new(cx - 1, cy + 3),
                new(cx + 5, cy - 3)
            });
            return;
        }

        // Draw Windows 11 crisp radio dot bullet '•'
        using SolidBrush dotBrush = new(_accentColor);
        e.Graphics.FillEllipse(dotBrush, cx - 3, cy - 3, 6, 6);
    }

    protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
    {
        int y = e.Item.Height / 2;
        using Pen p = new(_separatorColor, 1f);
        e.Graphics.DrawLine(p, 10, y, e.Item.Width - 10, y);
    }

    protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        Rectangle r = e.ArrowRectangle;
        int cx = r.Left + r.Width / 2;
        int cy = r.Top + r.Height / 2;

        using Pen p = new(_textColor, 1.3f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        e.Graphics.DrawLine(p, cx - 2, cy - 4, cx + 2, cy);
        e.Graphics.DrawLine(p, cx + 2, cy, cx - 2, cy + 4);
    }

    private sealed class Win11ColorTable : ProfessionalColorTable
    {
        private readonly Color _bg;
        private readonly Color _border;

        public Win11ColorTable(bool isDarkMode)
        {
            UseSystemColors = false;
            Configuration.ThemePalette palette = Configuration.ThemePalette.For(isDarkMode);
            _bg = palette.MenuBack;
            _border = palette.MenuBorder;
        }

        public override Color ToolStripDropDownBackground => _bg;
        public override Color MenuBorder => _border;
        public override Color ImageMarginGradientBegin => _bg;
        public override Color ImageMarginGradientMiddle => _bg;
        public override Color ImageMarginGradientEnd => _bg;
    }
}
