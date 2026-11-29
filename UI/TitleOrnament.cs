using System.Drawing.Drawing2D;

namespace Explorer2.UI;

/// <summary>
/// An optional pattern "engraved" into the title bar behind the tabs (Preferences > Title Bar
/// Ornament): Leaves, Greek Key, Floral or Stars. Drawn in code as a repeating tile: a dark line
/// with a faint light line just below it, so it reads as cut into the bar.
/// </summary>
internal static class TitleOrnament
{
    public const string None = "None";

    /// <summary>The ornaments, in menu order.</summary>
    public static readonly string[] Names = [None, "Leaves", "Greek Key", "Floral", "Stars"];

    private static (string Kind, Color Bar, int Height, bool Dark)? _cachedKey;
    private static TextureBrush? _cachedBrush;

    /// <summary>Fills <paramref name="area"/> with the ornament (nothing for None or an unknown name).</summary>
    public static void Draw(Graphics g, Rectangle area, string? kind, Color bar, bool dark)
    {
        if (string.IsNullOrEmpty(kind) || kind == None || !Names.Contains(kind) || area.Width <= 0 || area.Height <= 0)
        {
            return;
        }

        var key = (kind, bar, area.Height, dark);
        if (_cachedBrush is null || _cachedKey != key)
        {
            _cachedBrush?.Dispose();
            _cachedBrush = CreateBrush(kind, bar, area.Height, dark);
            _cachedKey = key;
        }

        _cachedBrush.ResetTransform();
        _cachedBrush.TranslateTransform(area.Left, area.Top);
        g.FillRectangle(_cachedBrush, area);
    }

    private static TextureBrush CreateBrush(string kind, Color bar, int height, bool dark)
    {
        int width = kind switch
        {
            "Greek Key" => 48,
            "Leaves" => 48,
            "Floral" => 40,
            _ => 168
        };

        using Bitmap tile = new(width, height);
        using (Graphics g = Graphics.FromImage(tile))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);

            Color shadow = Configuration.ThemePalette.Mix(bar, Color.Black, dark ? 0.55 : 0.2);
            Color light = Configuration.ThemePalette.Mix(bar, Color.White, dark ? 0.07 : 0.5);
            if (kind == "Stars")
            {
                // Stars shine on a dark bar and are engraved on a light one
                if (dark)
                {
                    shadow = Configuration.ThemePalette.Mix(bar, Color.White, 0.5);
                }

                DrawStars(g, width, height, shadow);
                return new TextureBrush(tile, WrapMode.Tile);
            }

            // The light line first, one pixel lower, then the dark cut over it
            foreach ((Color color, float dy) in new[] { (light, 1f), (shadow, 0f) })
            {
                using Pen pen = new(color, 1.2f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
                g.ResetTransform();
                g.TranslateTransform(0, dy);
                switch (kind)
                {
                    case "Greek Key":
                        DrawGreekKey(g, pen, width, height);
                        break;
                    case "Leaves":
                        DrawLeaves(g, pen, width, height);
                        break;
                    case "Floral":
                        DrawFloral(g, pen, width, height);
                        break;
                }
            }
        }

        return new TextureBrush(tile, WrapMode.Tile);
    }

    /// <summary>A meander frieze: border lines with a square spiral rising from the base in each unit.</summary>
    private static void DrawGreekKey(Graphics g, Pen pen, int width, int height)
    {
        const float u = 4f;
        float top = (height - 6 * u) / 2f;
        float y(float row) => top + row * u;

        g.DrawLine(pen, -1, y(0), width + 1, y(0));
        g.DrawLine(pen, -1, y(6), width + 1, y(6));
        for (float x0 = 0; x0 < width; x0 += 4 * u)
        {
            float x(float col) => x0 + col * u;
            g.DrawLines(pen, new[]
            {
                new PointF(x(0), y(6)), new PointF(x(0), y(1.5f)), new PointF(x(3), y(1.5f)),
                new PointF(x(3), y(4.5f)), new PointF(x(1.5f), y(4.5f)), new PointF(x(1.5f), y(3))
            });
        }
    }

    /// <summary>A vine: a wavy stem with a leaf above and a leaf below in each tile.</summary>
    private static void DrawLeaves(Graphics g, Pen pen, int width, int height)
    {
        float mid = height / 2f;
        float w = width;
        // One full wave per tile, so the stem joins the next tile
        g.DrawBezier(pen, 0, mid, w * 0.17f, mid - 6, w * 0.33f, mid - 6, w * 0.5f, mid);
        g.DrawBezier(pen, w * 0.5f, mid, w * 0.67f, mid + 6, w * 0.83f, mid + 6, w, mid);

        DrawLeaf(g, pen, new PointF(w * 0.25f, mid - 4.5f), -55f);
        DrawLeaf(g, pen, new PointF(w * 0.75f, mid + 4.5f), 125f);
    }

    private static void DrawLeaf(Graphics g, Pen pen, PointF baseAt, float angle)
    {
        GraphicsState state = g.Save();
        g.TranslateTransform(baseAt.X, baseAt.Y);
        g.RotateTransform(angle);
        using GraphicsPath leaf = new();
        leaf.AddBezier(0, 0, 4, -4, 9, -3, 12, 0);
        leaf.AddBezier(12, 0, 9, 3, 4, 4, 0, 0);
        g.DrawPath(pen, leaf);
        g.DrawLine(pen, 1.5f, 0, 9.5f, 0);
        g.Restore(state);
    }

    /// <summary>Five-petal flowers with a pair of buds between them.</summary>
    private static void DrawFloral(Graphics g, Pen pen, int width, int height)
    {
        float mid = height / 2f;
        PointF center = new(width * 0.3f, mid);
        for (int i = 0; i < 5; i++)
        {
            GraphicsState state = g.Save();
            g.TranslateTransform(center.X, center.Y);
            g.RotateTransform(i * 72f - 90f);
            g.DrawEllipse(pen, 2.2f, -2.4f, 6.5f, 4.8f);
            g.Restore(state);
        }

        g.DrawEllipse(pen, center.X - 1.4f, center.Y - 1.4f, 2.8f, 2.8f);

        float bx = width * 0.8f;
        g.DrawEllipse(pen, bx - 1.5f, mid - 7f, 3f, 3f);
        g.DrawEllipse(pen, bx - 1.5f, mid + 4f, 3f, 3f);
        g.DrawBezier(pen, bx, mid - 4f, bx + 2f, mid - 1f, bx - 2f, mid + 1f, bx, mid + 4f);
    }

    /// <summary>A scatter of dots and a few four-point sparkles (fixed, so the tile never changes).</summary>
    private static void DrawStars(Graphics g, int width, int height, Color color)
    {
        using SolidBrush brush = new(color);
        using Pen pen = new(color, 1f);
        Random random = new(42);
        for (int i = 0; i < 26; i++)
        {
            float x = (float)random.NextDouble() * width;
            float y = 3 + (float)random.NextDouble() * (height - 6);
            float r = random.NextDouble() < 0.75 ? 0.7f : 1.2f;
            g.FillEllipse(brush, x - r, y - r, r * 2, r * 2);
        }

        foreach ((float fx, float fy) in new[] { (0.18f, 0.35f), (0.55f, 0.7f), (0.86f, 0.28f) })
        {
            float x = fx * width, y = fy * height;
            g.DrawLine(pen, x - 4, y, x + 4, y);
            g.DrawLine(pen, x, y - 4, x, y + 4);
            g.DrawLine(pen, x - 1.5f, y - 1.5f, x + 1.5f, y + 1.5f);
            g.DrawLine(pen, x - 1.5f, y + 1.5f, x + 1.5f, y - 1.5f);
        }
    }
}
