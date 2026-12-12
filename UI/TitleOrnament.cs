using System.Drawing.Drawing2D;

namespace Explorer2.UI;

/// <summary>
/// The pattern a color theme draws into the title bar behind the tabs (its <c>Ornament</c>, chosen in
/// the theme editor): Leaves, Greek Key, Floral or Stars. Drawn in code as a tile repeated along the
/// bar. Leaves and Greek Key are engraved (a dark shape with a faint light edge just below it), Stars
/// shine on a dark bar, and Floral is painted in its own colors.
/// </summary>
internal static class TitleOrnament
{
    public const string None = "None";

    /// <summary>The ornaments, in menu order.</summary>
    public static readonly string[] Names = [None, "Leaves", "Greek Key", "Floral", "Stars"];

    /// <summary>The ornament's name if it is a real one (not None), else null.</summary>
    public static string? Normalize(string? kind) =>
        kind is not null && kind != None && Names.Contains(kind) ? kind : null;

    // Tiles in use (the windows' title bars, the theme editor's preview); rebuilt when it grows past a few
    private static readonly Dictionary<(string Kind, Color Bar, int Height, bool Dark), TextureBrush> Cache = new();

    /// <summary>Fills <paramref name="area"/> with the ornament (nothing for None or an unknown name).</summary>
    public static void Draw(Graphics g, Rectangle area, string? kind, Color bar, bool dark)
    {
        if (Normalize(kind) is not { } name || area.Width <= 0 || area.Height <= 0)
        {
            return;
        }

        var key = (name, bar, area.Height, dark);
        if (!Cache.TryGetValue(key, out TextureBrush? brush))
        {
            if (Cache.Count >= 8)
            {
                foreach (TextureBrush old in Cache.Values)
                {
                    old.Dispose();
                }

                Cache.Clear();
            }

            brush = CreateBrush(name, bar, area.Height, dark);
            Cache[key] = brush;
        }

        brush.ResetTransform();
        brush.TranslateTransform(area.Left, area.Top);
        g.FillRectangle(brush, area);
    }

    private static TextureBrush CreateBrush(string kind, Color bar, int height, bool dark)
    {
        int greekUnit = Math.Max(2, (height - 10) / GreekRows.Length);
        int width = kind switch
        {
            "Greek Key" => greekUnit * GreekRows[0].Length,
            "Leaves" => 168,
            "Floral" => 236,
            _ => 168
        };

        using Bitmap tile = new(width, height);
        using (Graphics g = Graphics.FromImage(tile))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);

            Color shadow = Configuration.ThemePalette.Mix(bar, Color.Black, dark ? 0.55 : 0.2);
            Color light = Configuration.ThemePalette.Mix(bar, Color.White, dark ? 0.07 : 0.5);
            switch (kind)
            {
                case "Stars":
                    // Stars shine on a dark bar and are engraved on a light one
                    DrawStars(g, width, height, dark ? Configuration.ThemePalette.Mix(bar, Color.White, 0.5) : shadow);
                    break;
                case "Floral":
                    DrawFloral(g, width, height, bar, dark);
                    break;
                default:
                    // The light edge first, one pixel lower, then the dark cut over it
                    foreach ((Color color, int dy) in new[] { (light, 1), (shadow, 0) })
                    {
                        g.ResetTransform();
                        g.TranslateTransform(0, dy);
                        if (kind == "Greek Key")
                        {
                            DrawGreekKey(g, color, greekUnit, height);
                        }
                        else
                        {
                            DrawLeaves(g, color, width, height);
                        }
                    }

                    break;
            }
        }

        return new TextureBrush(tile, WrapMode.Tile);
    }

    // ---- Greek Key ---------------------------------------------------------------------------

    // One unit of the meander between its two border lines, '1' = ink. The line rises from the base,
    // turns right, down, left and up into a square spiral; strokes and gaps are the same width.
    private static readonly string[] GreekRows =
    [
        "1111111",
        "0000000",
        "1111110",
        "1000010",
        "1011010",
        "1010010",
        "1011110",
        "1000000",
        "1111111"
    ];

    /// <summary>A bold meander frieze in a frame of two lines, drawn as solid blocks.</summary>
    private static void DrawGreekKey(Graphics g, Color color, int u, int height)
    {
        SmoothingMode smoothing = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.None;
        using SolidBrush brush = new(color);
        int top = (height - GreekRows.Length * u) / 2;
        for (int row = 0; row < GreekRows.Length; row++)
        {
            string cells = GreekRows[row];
            for (int col = 0; col < cells.Length; col++)
            {
                if (cells[col] == '1')
                {
                    g.FillRectangle(brush, col * u, top + row * u, u, u);
                }
            }
        }

        g.SmoothingMode = smoothing;
    }

    // ---- Leaves ------------------------------------------------------------------------------

    /// <summary>
    /// A flowing vine: a wavy stem with solid pointed leaves on both sides and curling tendrils.
    /// Drawn three times, a tile apart, so leaves crossing the tile's edge join the next tile.
    /// </summary>
    private static void DrawLeaves(Graphics g, Color color, int width, int height)
    {
        float mid = height / 2f, amp = height * 0.14f;
        float Y(float x) => mid + amp * MathF.Sin(x / width * MathF.Tau);
        float Slope(float x) => amp * MathF.Tau / width * MathF.Cos(x / width * MathF.Tau);

        using SolidBrush brush = new(color);
        using Pen stem = new(color, 2.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        using Pen fine = new(color, 1.3f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };

        var stemPoints = new List<PointF>();
        for (float x = -2; x <= width + 2; x += 2)
        {
            stemPoints.Add(new PointF(x, Y(x)));
        }

        g.DrawLines(stem, stemPoints.ToArray());

        // (where along the tile, above (-1) or below (+1), size)
        (float At, int Side, float Size)[] leaves =
        [
            (0.03f, -1, 1.0f), (0.12f, 1, 0.8f), (0.19f, -1, 0.65f), (0.33f, 1, 1.0f),
            (0.45f, -1, 0.9f), (0.55f, 1, 0.7f), (0.70f, -1, 1.0f), (0.79f, 1, 0.9f), (0.88f, -1, 0.7f)
        ];
        float leafLength = height * 0.44f;
        foreach (float shift in new[] { -width, 0f, width })
        {
            foreach ((float at, int side, float size) in leaves)
            {
                float x = at * width;
                float tangent = MathF.Atan(Slope(x)) * 180f / MathF.PI;
                PointF baseAt = new(x + shift, Y(x));
                // A short stalk, then the leaf leaning forward along the stem
                float angle = tangent + side * 48f;
                PointF tip = Along(baseAt, angle, 2.5f);
                g.DrawLine(fine, baseAt, tip);
                FillLeaf(g, brush, tip, angle, leafLength * size);
            }

            // Tendrils: a thin curl coming off the stem
            foreach ((float at, int side) in new[] { (0.24f, -1), (0.61f, 1), (0.93f, 1) })
            {
                float x = at * width;
                DrawCurl(g, fine, new PointF(x + shift, Y(x)), side, height * 0.19f);
            }
        }
    }

    private static PointF Along(PointF p, float degrees, float distance)
    {
        float r = degrees * MathF.PI / 180f;
        return new PointF(p.X + MathF.Cos(r) * distance, p.Y + MathF.Sin(r) * distance);
    }

    /// <summary>A solid pointed leaf from <paramref name="baseAt"/>, a little fuller on one side.</summary>
    private static void FillLeaf(Graphics g, Brush brush, PointF baseAt, float angle, float length)
    {
        GraphicsState state = g.Save();
        g.TranslateTransform(baseAt.X, baseAt.Y);
        g.RotateTransform(angle);
        float l = length;
        using GraphicsPath leaf = new();
        leaf.AddBezier(0, 0, l * 0.18f, -l * 0.5f, l * 0.7f, -l * 0.42f, l, 0);
        leaf.AddBezier(l, 0, l * 0.74f, l * 0.3f, l * 0.28f, l * 0.42f, 0, 0);
        leaf.CloseFigure();
        g.FillPath(brush, leaf);
        g.Restore(state);
    }

    /// <summary>A spiral tendril of about one and a half turns, leaving the stem at <paramref name="from"/>.</summary>
    private static void DrawCurl(Graphics g, Pen pen, PointF from, int side, float radius)
    {
        // The spiral's center sits off the stem; the line starts on the stem and winds inward
        PointF center = new(from.X + radius * 0.6f, from.Y + side * radius);
        float start = MathF.Atan2(from.Y - center.Y, from.X - center.X);
        float turns = MathF.Tau * 1.5f;
        var points = new List<PointF>();
        for (float t = 0; t <= turns; t += 0.15f)
        {
            float r = radius * (1f - t / turns * 0.85f);
            float a = start - side * t;
            points.Add(new PointF(center.X + r * MathF.Cos(a), center.Y + r * MathF.Sin(a)));
        }

        g.DrawCurve(pen, points.ToArray(), 0.5f);
    }

    // ---- Floral ------------------------------------------------------------------------------

    /// <summary>
    /// A flowering branch in its own colors: pink five-petal blossoms, buds, green leaves on a brown
    /// branch, and a small blue bird perched on it. Softer on a light bar, a little deeper on a dark one.
    /// </summary>
    private static void DrawFloral(Graphics g, int width, int height, Color bar, bool dark)
    {
        float mid = height * 0.58f, amp = height * 0.12f;
        float Y(float x) => mid + amp * MathF.Sin(x / width * MathF.Tau);

        // Blend toward the bar so the painting sits in it rather than on it
        double blend = dark ? 0.3 : 0.18;
        Color Tone(int r, int gr, int b) => Configuration.ThemePalette.Mix(Color.FromArgb(r, gr, b), bar, blend);

        Color branch = Tone(122, 84, 56);
        Color leafColor = Tone(118, 168, 96), leafDark = Tone(76, 128, 70);
        Color petal = Tone(246, 184, 200), petalEdge = Tone(222, 120, 152), heart = Tone(196, 64, 96), pollen = Tone(250, 214, 96);

        using Pen branchPen = new(branch, 1.9f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        using Pen twigPen = new(branch, 1.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        var points = new List<PointF>();
        for (float x = -2; x <= width + 2; x += 2)
        {
            points.Add(new PointF(x, Y(x)));
        }

        g.DrawLines(branchPen, points.ToArray());

        float r = height * 0.17f;
        foreach (float shift in new[] { -width, 0f, width })
        {
            // Twigs up and down from the branch, each ending in a blossom or a bud
            (float At, float Dx, float Dy, bool Blossom)[] twigs =
            [
                (0.05f, 7, -0.3f, true), (0.13f, 5, 0.15f, false), (0.40f, 7, -0.34f, true),
                (0.49f, 6, 0.14f, true), (0.60f, 4, -0.36f, false), (0.72f, 7, -0.3f, true),
                (0.84f, 6, 0.12f, true), (0.93f, 4, -0.32f, false)
            ];
            foreach ((float at, float dx, float dy, bool blossom) in twigs)
            {
                float x = at * width;
                PointF from = new(x + shift, Y(x));
                PointF to = new(from.X + dx, from.Y + dy * height);
                g.DrawBezier(twigPen, from, new PointF(from.X + dx * 0.2f, from.Y + dy * height * 0.6f),
                    new PointF(to.X - dx * 0.3f, to.Y), to);
                if (blossom)
                {
                    DrawBlossom(g, to, r, petal, petalEdge, heart, pollen, at * 300f);
                }
                else
                {
                    DrawBud(g, to, r * 0.55f, petal, petalEdge, dy < 0 ? -80f : 80f);
                }
            }

            // Leaves in pairs along the branch
            (float At, int Side, float Size)[] leaves =
            [
                (0.09f, -1, 0.9f), (0.17f, 1, 1.0f), (0.35f, -1, 0.85f), (0.45f, 1, 0.8f),
                (0.55f, -1, 1.0f), (0.66f, 1, 0.75f), (0.78f, -1, 0.85f), (0.89f, 1, 0.8f)
            ];
            foreach ((float at, int side, float size) in leaves)
            {
                float x = at * width;
                DrawColoredLeaf(g, new PointF(x + shift, Y(x)), side * 42f + 8f, height * 0.3f * size, leafColor, leafDark);
            }

            // Perched where the branch dips lowest, so it has room above
            float birdX = 0.26f * width;
            DrawBird(g, new PointF(birdX + shift, Y(birdX)), height, Tone);
        }
    }

    private static void DrawBlossom(Graphics g, PointF center, float r, Color petal, Color edge, Color heart, Color pollen, float turn)
    {
        using SolidBrush petalBrush = new(petal);
        using Pen edgePen = new(edge, 0.8f);
        for (int i = 0; i < 5; i++)
        {
            GraphicsState state = g.Save();
            g.TranslateTransform(center.X, center.Y);
            g.RotateTransform(turn + i * 72f);
            RectangleF petalBounds = new(r * 0.15f, -r * 0.42f, r * 0.95f, r * 0.84f);
            g.FillEllipse(petalBrush, petalBounds);
            g.DrawEllipse(edgePen, petalBounds);
            g.Restore(state);
        }

        using SolidBrush heartBrush = new(heart);
        g.FillEllipse(heartBrush, center.X - r * 0.3f, center.Y - r * 0.3f, r * 0.6f, r * 0.6f);
        using SolidBrush pollenBrush = new(pollen);
        for (int i = 0; i < 5; i++)
        {
            PointF dot = Along(center, turn + 36f + i * 72f, r * 0.42f);
            g.FillEllipse(pollenBrush, dot.X - 0.8f, dot.Y - 0.8f, 1.6f, 1.6f);
        }
    }

    private static void DrawBud(Graphics g, PointF at, float r, Color petal, Color edge, float angle)
    {
        GraphicsState state = g.Save();
        g.TranslateTransform(at.X, at.Y);
        g.RotateTransform(angle);
        using SolidBrush brush = new(petal);
        using Pen pen = new(edge, 0.8f);
        RectangleF bounds = new(-r * 0.2f, -r * 0.6f, r * 2f, r * 1.2f);
        g.FillEllipse(brush, bounds);
        g.DrawEllipse(pen, bounds);
        g.Restore(state);
    }

    private static void DrawColoredLeaf(Graphics g, PointF baseAt, float angle, float length, Color fill, Color vein)
    {
        GraphicsState state = g.Save();
        g.TranslateTransform(baseAt.X, baseAt.Y);
        g.RotateTransform(angle);
        float l = length;
        using GraphicsPath leaf = new();
        leaf.AddBezier(0, 0, l * 0.25f, -l * 0.36f, l * 0.7f, -l * 0.3f, l, 0);
        leaf.AddBezier(l, 0, l * 0.7f, l * 0.3f, l * 0.25f, l * 0.36f, 0, 0);
        leaf.CloseFigure();
        using SolidBrush brush = new(fill);
        g.FillPath(brush, leaf);
        using Pen pen = new(vein, 0.8f);
        g.DrawLine(pen, 0, 0, l * 0.85f, 0);
        g.Restore(state);
    }

    /// <summary>A small blue tit perched with its feet at <paramref name="perch"/>, facing left.</summary>
    private static void DrawBird(Graphics g, PointF perch, int height, Func<int, int, int, Color> tone)
    {
        float s = height / 41f;
        GraphicsState state = g.Save();
        g.TranslateTransform(perch.X, perch.Y);
        g.ScaleTransform(s, s);

        using SolidBrush tail = new(tone(52, 92, 150));
        using SolidBrush back = new(tone(104, 140, 120));
        using SolidBrush belly = new(tone(244, 214, 92));
        using SolidBrush cap = new(tone(56, 120, 206));
        using SolidBrush white = new(tone(250, 250, 246));
        using SolidBrush ink = new(tone(30, 34, 44));
        using Pen legs = new(tone(70, 70, 80), 1f);

        g.DrawLine(legs, -1, -4, -2, 0);
        g.DrawLine(legs, 2, -4, 2, 0);

        // Tail, then body (green-grey back, yellow belly), blue wing, head
        g.FillPolygon(tail, new[] { new PointF(5, -8), new PointF(16, -4), new PointF(15, -1), new PointF(4, -5) });
        g.FillEllipse(back, -6, -15, 14, 11);
        g.FillEllipse(belly, -6, -12, 11, 9);
        g.FillPolygon(tail, new[] { new PointF(-1, -13), new PointF(9, -11), new PointF(7, -7), new PointF(0, -9) });
        g.FillEllipse(white, -11, -21, 9, 9);
        g.FillPie(cap, -11, -22, 9, 8, 180, 180);
        g.FillEllipse(ink, -9f, -17.5f, 1.8f, 1.8f);
        g.FillPolygon(ink, new[] { new PointF(-11, -17), new PointF(-13.5f, -16), new PointF(-11, -15) });
        g.Restore(state);
    }

    // ---- Stars -------------------------------------------------------------------------------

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
