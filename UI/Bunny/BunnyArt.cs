using System.Drawing.Drawing2D;

namespace Explorer2.UI.Bunny;

internal enum BunnyPoseKind
{
    Sit,
    Hop,
    Groom,
    Sniff,
    Alert,
    Sleep,
    LookDown, // peering down over an edge
    Chin,     // rubbing its chin on something (marking it as its own)
    Pet       // lying flat, eyes closed, while its head is stroked
}

/// <summary>A heart floating up from a petted bunny, in canvas units (not mirrored).</summary>
internal sealed class BunnyHeart
{
    public float X;
    public float Y;
    public float Vx;
    public float Vy;
    public float Age;
    public float Life;
    public float Size;
    public float Tilt;
}

/// <summary>One frame of the bunny: the pose plus the small motions that animate it.</summary>
internal readonly record struct BunnyPose(
    BunnyPoseKind Kind,
    bool FacingRight,
    float Lift = 0f,        // pixels above the ground (a hop)
    float Stretch = 0f,     // 0..1 through a hop (tucked → stretched)
    float EarTilt = 0f,     // degrees added to the near ear (twitches)
    float HeadBob = 0f,     // pixels the head drops (grooming, sniffing, chinning)
    bool EyesClosed = false,
    bool NoseUp = false,    // nose wiggle frame
    float PawLift = 0f,     // 0..1, grooming paws
    float ZPhase = 0f,      // 0..1, sleeping "z" drifting up
    float Pitch = 0f,       // degrees the whole bunny tips forward (diving) or back (climbing out)
    bool Shadow = true,
    float HopPhase = 0f);   // 0..1 from take-off to landing (picks the hop picture)

/// <summary>
/// Draws the bunny in code (no image files) on a 76 x 76 canvas, feet at y = 74, facing right
/// unless the pose says otherwise: a soft storybook style, with shaped outlines in a warm brown of
/// two weights, shading, big eyes with highlights, whiskers and a fluffy tail.
/// </summary>
internal static class BunnyArt
{
    public const int CanvasSize = 76;

    /// <summary>The ground line on the canvas.</summary>
    public const float FeetY = 74f;

    // The poses are drawn on a 64-wide stage with the ground at y = 50, centered on the canvas; the
    // room around it is for bigger pictures and the top of a hop
    private const float StageX = (CanvasSize - 64) / 2f;
    private const float StageY = FeetY - 50;

    private static readonly Color FurLight = Color.FromArgb(253, 250, 245);
    private static readonly Color FurMid = Color.FromArgb(236, 226, 214);
    private static readonly Color FurShade = Color.FromArgb(212, 196, 181);
    private static readonly Color Ink = Color.FromArgb(96, 72, 60);
    private static readonly Color InnerEarDeep = Color.FromArgb(240, 160, 176);
    private static readonly Color InnerEarLight = Color.FromArgb(251, 214, 220);
    private static readonly Color IrisTop = Color.FromArgb(24, 16, 14);
    private static readonly Color IrisBottom = Color.FromArgb(98, 62, 44);
    private static readonly Color NoseColor = Color.FromArgb(222, 116, 138);

    public static void Draw(Graphics g, BunnyPose pose)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        GraphicsState state = g.Save();
        if (!pose.FacingRight)
        {
            g.TranslateTransform(CanvasSize, 0);
            g.ScaleTransform(-1, 1);
        }

        g.TranslateTransform(StageX, StageY);
        if (pose.Shadow)
        {
            DrawShadow(g, pose.Lift);
        }

        // Hop pictures follow the hop's arc themselves
        bool pictureArc = pose.Kind == BunnyPoseKind.Hop && BunnySprites.OwnsHopArc;
        if (!pictureArc)
        {
            g.TranslateTransform(0, -pose.Lift);
        }

        if (pose.Pitch != 0)
        {
            g.TranslateTransform(32, 40);
            g.RotateTransform(pose.Pitch);
            g.TranslateTransform(-32, -40);
        }

        if (BunnySprites.Available)
        {
            // Pictures from the Bunny folder take over from the drawn-in-code bunny
            BunnySprites.Draw(g, pose, groundY: 50, centerX: 32);
            if (pose.Kind == BunnyPoseKind.Sleep)
            {
                DrawZ(g, pose.ZPhase);
            }

            g.Restore(state);
            return;
        }

        using Pen ink = new(Ink, 1.35f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
        using Pen fine = new(Color.FromArgb(150, Ink), 0.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round };

        switch (pose.Kind)
        {
            case BunnyPoseKind.Hop:
                DrawHop(g, pose, ink, fine);
                break;
            case BunnyPoseKind.Alert:
                DrawAlert(g, pose, ink, fine);
                break;
            case BunnyPoseKind.Sleep:
                DrawSleep(g, pose, ink, fine);
                break;
            case BunnyPoseKind.Pet:
                DrawSleep(g, pose, ink, fine, z: false);
                break;
            default:
                DrawSit(g, pose, ink, fine);
                break;
        }

        g.Restore(state);
    }

    private static void DrawShadow(Graphics g, float lift)
    {
        float k = Math.Clamp(1 - lift / 24f, 0.35f, 1f);
        float w = 38 * k;
        using SolidBrush shadow = new(Color.FromArgb((int)(46 * k), 40, 24, 16));
        g.FillEllipse(shadow, 30 - w / 2, 48.6f, w, 3.6f);
    }

    // ---- poses -----------------------------------------------------------------------------

    private static void DrawSit(Graphics g, BunnyPose pose, Pen ink, Pen fine)
    {
        (float headX, float headY, float tilt) = pose.Kind switch
        {
            BunnyPoseKind.Sniff => (46.5f, 26f, 16f),
            BunnyPoseKind.Groom => (44.5f, 25.5f, 12f),
            BunnyPoseKind.LookDown => (46f, 26f, 30f),
            BunnyPoseKind.Chin => (48f, 30f, 28f),
            _ => (44.5f, 23.5f, 0f)
        };
        headY += pose.HeadBob;

        DrawTail(g, ink, 10.5f, 39.5f);

        using GraphicsPath body = new();
        body.AddBezier(38, 28, 44, 34, 45, 44, 41, 49);
        body.AddLine(41, 49, 20, 50);
        body.AddBezier(20, 50, 12, 50, 9, 43, 11, 37);
        body.AddBezier(11, 37, 13, 29, 22, 25, 30, 26);
        body.AddBezier(30, 26, 34, 26, 36, 27, 38, 28);
        body.CloseFigure();
        Fill(g, body, ink, new RectangleF(9, 25, 37, 26));

        DrawHaunch(g, fine, 12.5f, 31.5f, 24, 18.5f);
        Foot(g, ink, fine, 13, 45.5f, 17, 5.5f);
        ChestFluff(g, fine, 41.5f, 31.5f);
        Foot(g, ink, fine, 37.5f, 45, 10, 5);

        DrawHead(g, pose, ink, fine, headX, headY, tilt, earAngle: -8);

        if (pose.Kind == BunnyPoseKind.Groom)
        {
            float lift = pose.PawLift * 3;
            Foot(g, ink, fine, headX + 1.5f, headY + 6.5f - lift, 6.5f, 4.5f);
            Foot(g, ink, fine, headX - 1.5f, headY + 8.5f - lift * 0.5f, 6.5f, 4.5f);
        }
    }

    private static void DrawHop(Graphics g, BunnyPose pose, Pen ink, Pen fine)
    {
        float s = pose.Stretch;
        DrawTail(g, ink, 8 - s * 4, 36 - s);

        // Hind legs push back while stretched, front legs reach forward
        Foot(g, ink, fine, 4 - s * 7, 42 - s * 4, 16 + s * 6, 5.5f);

        using GraphicsPath body = new();
        float back = s * 4, front = s * 3;
        body.AddBezier(40 + front, 29, 46 + front, 33, 46 + front, 42, 40 + front, 45);
        body.AddLine(40 + front, 45, 16 - back, 46);
        body.AddBezier(16 - back, 46, 8 - back, 46, 6 - back, 38, 10 - back, 33);
        body.AddBezier(10 - back, 33, 14 - back, 28, 26, 26, 34, 27);
        body.AddBezier(34, 27, 37, 27, 39 + front, 28, 40 + front, 29);
        body.CloseFigure();
        Fill(g, body, ink, new RectangleF(6 - back, 26, 41 + back + front, 21));

        DrawHaunch(g, fine, 10 - back, 30, 22, 15);
        Foot(g, ink, fine, 42 + s * 5, 42 - s * 3, 10, 4.5f);
        DrawHead(g, pose, ink, fine, 46 + s * 3, 23 + s * 2, -4, earAngle: -34 - s * 10);
    }

    private static void DrawAlert(Graphics g, BunnyPose pose, Pen ink, Pen fine)
    {
        DrawTail(g, ink, 17, 41);

        using GraphicsPath body = new();
        body.AddBezier(34, 24, 42, 26, 44, 40, 42, 49);
        body.AddLine(42, 49, 24, 50);
        body.AddBezier(24, 50, 18, 49, 18, 38, 22, 30);
        body.AddBezier(22, 30, 25, 25, 30, 23, 34, 24);
        body.CloseFigure();
        Fill(g, body, ink, new RectangleF(18, 23, 26, 28));

        DrawHaunch(g, fine, 18, 34.5f, 20, 15.5f);
        Foot(g, ink, fine, 36, 45.5f, 12, 5);
        ChestFluff(g, fine, 39.5f, 30);
        Foot(g, ink, fine, 39, 29, 6.5f, 5); // front paws held up
        DrawHead(g, pose, ink, fine, 38.5f, 16.5f, -6, earAngle: 4);
    }

    private static void DrawSleep(Graphics g, BunnyPose pose, Pen ink, Pen fine, bool z = true)
    {
        DrawTail(g, ink, 9, 43);

        using GraphicsPath body = new();
        body.AddEllipse(9, 36, 44, 14.5f);
        Fill(g, body, ink, new RectangleF(9, 36, 44, 14.5f));
        DrawHaunch(g, fine, 11, 38.5f, 21, 11.5f);
        Foot(g, ink, fine, 41, 46, 10, 4.5f);
        DrawHead(g, pose with { EyesClosed = true }, ink, fine, 46, 40.5f, 10, earAngle: -80);
        if (z)
        {
            DrawZ(g, pose.ZPhase);
        }
    }

    /// <summary>
    /// Hearts on the canvas (canvas units, drawn after the bunny): each pops in a little over size,
    /// settles, and fades out over the last part of its life.
    /// </summary>
    public static void DrawHearts(Graphics g, IEnumerable<BunnyHeart> hearts)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        foreach (BunnyHeart h in hearts)
        {
            float p = h.Age / h.Life;
            float pop = h.Age < 0.12f ? h.Age / 0.12f * 1.3f : 1 + 0.3f * Math.Max(0, 1 - (h.Age - 0.12f) / 0.15f);
            int alpha = p < 0.55f ? 255 : (int)(255 * Math.Max(0, (1 - p) / 0.45f));
            if (alpha <= 0 || pop <= 0)
            {
                continue;
            }

            GraphicsState state = g.Save();
            g.TranslateTransform(h.X, h.Y);
            g.RotateTransform(h.Tilt);
            g.ScaleTransform(h.Size * pop, h.Size * pop);

            using GraphicsPath heart = new();
            heart.AddBezier(0, 0.45f, -0.15f, 0.3f, -0.5f, 0.1f, -0.5f, -0.15f);
            heart.AddBezier(-0.5f, -0.15f, -0.5f, -0.42f, -0.18f, -0.52f, 0, -0.26f);
            heart.AddBezier(0, -0.26f, 0.18f, -0.52f, 0.5f, -0.42f, 0.5f, -0.15f);
            heart.AddBezier(0.5f, -0.15f, 0.5f, 0.1f, 0.15f, 0.3f, 0, 0.45f);
            heart.CloseFigure();

            using (LinearGradientBrush fill = new(new RectangleF(-0.5f, -0.5f, 1, 1),
                       Color.FromArgb(alpha, 250, 132, 156), Color.FromArgb(alpha, 222, 58, 96), 90f))
            {
                g.FillPath(fill, heart);
            }

            using (Pen edge = new(Color.FromArgb(alpha * 3 / 4, 160, 40, 72), 0.9f / h.Size))
            {
                g.DrawPath(edge, heart);
            }

            using (SolidBrush shine = new(Color.FromArgb(alpha * 4 / 5, 255, 255, 255)))
            {
                g.FillEllipse(shine, -0.33f, -0.3f, 0.16f, 0.12f);
            }

            g.Restore(state);
        }
    }

    /// <summary>A small "z" drifting up and fading over a sleeping bunny.</summary>
    private static void DrawZ(Graphics g, float phase)
    {
        int alpha = Math.Clamp((int)(230 * (1 - phase)), 0, 255);
        using Pen z = new(Color.FromArgb(alpha, Ink), 1.3f) { LineJoin = LineJoin.Round };
        float zx = 52 + phase * 5, zy = 27 - phase * 22, zs = 3 + phase * 2.5f;
        g.DrawLines(z, new[]
        {
            new PointF(zx, zy), new PointF(zx + zs, zy), new PointF(zx, zy + zs), new PointF(zx + zs, zy + zs)
        });
    }

    // ---- parts ------------------------------------------------------------------------------

    /// <summary>
    /// The head centered on <paramref name="cx"/>,<paramref name="cy"/>, tipped down by
    /// <paramref name="tilt"/> degrees around the neck; the ears are drawn first so the head covers
    /// their roots.
    /// </summary>
    private static void DrawHead(Graphics g, BunnyPose pose, Pen ink, Pen fine, float cx, float cy, float tilt, float earAngle)
    {
        GraphicsState state = g.Save();
        g.TranslateTransform(cx, cy);
        if (tilt != 0)
        {
            g.TranslateTransform(-4.5f, 4.5f);
            g.RotateTransform(tilt);
            g.TranslateTransform(4.5f, -4.5f);
        }

        Ear(g, ink, -2f, -6.5f, earAngle - 14, 19, near: false);
        Ear(g, ink, 1.5f, -7.5f, earAngle + pose.EarTilt, 21, near: true);

        using GraphicsPath head = new();
        head.AddBezier(-9, 2, -10, -6, -3, -10, 3, -9);
        head.AddBezier(3, -9, 8, -8, 11, -3, 11.5f, 1);
        head.AddBezier(11.5f, 1, 12, 3, 11, 5, 9, 6.5f);
        head.AddBezier(9, 6.5f, 6, 9, 1, 9.5f, -3, 8.5f);
        head.AddBezier(-3, 8.5f, -7, 7.5f, -9, 5, -9, 2);
        head.CloseFigure();
        Fill(g, head, ink, new RectangleF(-10, -10, 22, 20));

        // Cheek fluff
        g.DrawBezier(fine, -4.5f, 6.5f, -3.5f, 8, -2.5f, 8.6f, -1.2f, 8.8f);
        g.DrawLine(fine, -6.5f, 4.8f, -5.2f, 6.4f);

        if (pose.EyesClosed)
        {
            using Pen lid = new(Ink, 1.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawArc(lid, 1.8f, -3.2f, 5.4f, 3.6f, 15, 150);
            g.DrawLine(fine, 2.2f, -1.2f, 1.3f, -0.4f); // lashes
        }
        else
        {
            RectangleF eye = new(2f, -4.4f, 5.4f, 6f);
            using (LinearGradientBrush iris = new(eye, IrisTop, IrisBottom, 90f))
            {
                g.FillEllipse(iris, eye);
            }

            using (Pen rim = new(IrisTop, 0.7f))
            {
                g.DrawEllipse(rim, eye);
            }

            using SolidBrush shine = new(Color.White);
            g.FillEllipse(shine, 4.4f, -3.7f, 2f, 2f);
            g.FillEllipse(shine, 3.0f, -0.4f, 0.9f, 0.9f);
            using Pen lid = new(Ink, 1.1f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawArc(lid, 1.3f, -5.4f, 6.6f, 4.6f, 195, 150);
        }

        float noseY = pose.NoseUp ? -0.4f : 0f;
        using (GraphicsPath nose = new())
        {
            nose.AddBezier(10.2f, 1 + noseY, 11, 0.6f + noseY, 12.1f, 0.9f + noseY, 12.4f, 1.4f + noseY);
            nose.AddBezier(12.4f, 1.4f + noseY, 12.2f, 2.3f + noseY, 11.6f, 2.9f + noseY, 11.1f, 3f + noseY);
            nose.AddBezier(11.1f, 3f + noseY, 10.6f, 2.6f + noseY, 10.1f, 1.8f + noseY, 10.2f, 1 + noseY);
            nose.CloseFigure();
            using SolidBrush pink = new(NoseColor);
            g.FillPath(pink, nose);
        }

        // Mouth and whiskers
        g.DrawLine(fine, 11.1f, 3f + noseY, 10.9f, 4.4f);
        g.DrawBezier(fine, 10.9f, 4.4f, 10.4f, 5.4f, 9.4f, 5.6f, 8.6f, 5.1f);
        using Pen whisker = new(Color.FromArgb(110, Ink), 0.6f);
        g.DrawBezier(whisker, 9.6f, 3.4f, 12, 2.6f, 14.5f, 2.0f, 16.6f, 1.6f);
        g.DrawBezier(whisker, 9.7f, 4.1f, 12, 4.0f, 14.5f, 4.1f, 16.8f, 4.5f);
        g.DrawBezier(whisker, 9.5f, 4.7f, 11.5f, 5.4f, 13.8f, 6.2f, 15.8f, 7.0f);

        g.Restore(state);
    }

    /// <summary>A tapered ear from <paramref name="x"/>,<paramref name="y"/>, tilted by <paramref name="angle"/>.</summary>
    private static void Ear(Graphics g, Pen ink, float x, float y, float angle, float length, bool near)
    {
        GraphicsState state = g.Save();
        g.TranslateTransform(x, y);
        g.RotateTransform(angle);

        using GraphicsPath ear = new();
        ear.AddBezier(-3.2f, 1, -4.8f, -length * 0.45f, -2.6f, -length, 0.6f, -length);
        ear.AddBezier(0.6f, -length, 3.6f, -length, 4.6f, -length * 0.45f, 3.4f, 1);
        ear.CloseFigure();
        RectangleF bounds = new(-5, -length - 1, 10, length + 3);
        using (LinearGradientBrush fur = new(bounds, near ? FurLight : FurMid, near ? FurMid : FurShade, 90f))
        {
            g.FillPath(fur, ear);
        }

        g.DrawPath(ink, ear);

        using GraphicsPath inner = new();
        inner.AddBezier(-1.4f, -1, -2.4f, -length * 0.45f, -1.2f, -length + 3.2f, 0.6f, -length + 3.2f);
        inner.AddBezier(0.6f, -length + 3.2f, 2.2f, -length + 3.2f, 2.8f, -length * 0.45f, 1.8f, -1);
        inner.CloseFigure();
        using LinearGradientBrush pink = new(bounds, InnerEarLight, InnerEarDeep, 90f);
        if (!near)
        {
            pink.SetSigmaBellShape(0.5f, 0.6f);
        }

        g.FillPath(pink, inner);
        g.Restore(state);
    }

    private static void DrawTail(Graphics g, Pen ink, float x, float y)
    {
        (float dx, float dy, float r)[] puffs = [(0, 0, 4.6f), (-2.6f, 3.2f, 3.6f), (1.8f, 3.6f, 3.4f), (-1, -2.8f, 3.2f)];
        using SolidBrush white = new(Color.White);
        foreach ((float dx, float dy, float r) in puffs)
        {
            g.FillEllipse(white, x + dx - r, y + dy - r, r * 2, r * 2);
            g.DrawEllipse(ink, x + dx - r, y + dy - r, r * 2, r * 2);
        }

        // Fill again slightly smaller so only the outer edge of the puff keeps its outline
        foreach ((float dx, float dy, float r) in puffs)
        {
            float ri = r - 0.75f;
            g.FillEllipse(white, x + dx - ri, y + dy - ri, ri * 2, ri * 2);
        }
    }

    private static void DrawHaunch(Graphics g, Pen fine, float x, float y, float w, float h)
    {
        RectangleF bounds = new(x, y, w, h);
        using LinearGradientBrush shade = new(bounds, Color.FromArgb(0, FurShade), Color.FromArgb(170, FurShade), 70f);
        g.FillEllipse(shade, bounds);
        g.DrawArc(fine, bounds, 175, 165);
    }

    private static void Foot(Graphics g, Pen ink, Pen fine, float x, float y, float w, float h)
    {
        RectangleF bounds = new(x, y, w, h);
        using LinearGradientBrush fur = new(bounds, FurLight, FurMid, 90f);
        g.FillEllipse(fur, bounds);
        g.DrawEllipse(ink, bounds);
        if (w >= 9)
        {
            // Toes
            g.DrawLine(fine, x + w * 0.62f, y + h * 0.35f, x + w * 0.62f, y + h * 0.95f);
            g.DrawLine(fine, x + w * 0.8f, y + h * 0.35f, x + w * 0.8f, y + h * 0.95f);
        }
    }

    private static void ChestFluff(Graphics g, Pen fine, float x, float y)
    {
        g.DrawBezier(fine, x, y, x + 0.8f, y + 1, x + 1.4f, y + 1.8f, x + 1.6f, y + 2.6f);
        g.DrawBezier(fine, x + 1, y + 3.2f, x + 1.8f, y + 4.2f, x + 2.2f, y + 5, x + 2.4f, y + 5.8f);
        g.DrawBezier(fine, x + 0.6f, y + 6.6f, x + 1.4f, y + 7.4f, x + 1.8f, y + 8.2f, x + 2, y + 9);
    }

    private static void Fill(Graphics g, GraphicsPath path, Pen ink, RectangleF bounds)
    {
        using LinearGradientBrush fur = new(bounds, FurLight, FurMid, 90f);
        fur.SetBlendTriangularShape(0.85f, 1f);
        g.FillPath(fur, path);
        g.DrawPath(ink, path);
    }
}
