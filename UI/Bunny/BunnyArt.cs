using System.Drawing.Drawing2D;

namespace Explorer2.UI.Bunny;

internal enum BunnyPoseKind
{
    Sit,
    Hop,
    Groom,
    Sniff,
    Alert,
    Sleep
}

/// <summary>One frame of the bunny: the pose plus the small motions that animate it.</summary>
internal readonly record struct BunnyPose(
    BunnyPoseKind Kind,
    bool FacingRight,
    float Lift = 0f,        // pixels above the ground (a hop)
    float Stretch = 0f,     // 0..1 through a hop (tucked → stretched)
    float EarTilt = 0f,     // degrees added to the near ear (twitches)
    float HeadBob = 0f,     // pixels the head drops (grooming, sniffing)
    bool EyesClosed = false,
    bool NoseUp = false,    // nose wiggle frame
    float PawLift = 0f,     // 0..1, grooming paws
    float ZPhase = 0f);     // 0..1, sleeping "z" drifting up

/// <summary>
/// Draws the bunny in code (no image files) on a 64 x 64 canvas, feet on the bottom edge, facing
/// right unless the pose says otherwise.
/// </summary>
internal static class BunnyArt
{
    public const int CanvasSize = 64;

    private static readonly Color Body = Color.FromArgb(240, 235, 228);
    private static readonly Color Shade = Color.FromArgb(222, 214, 204);
    private static readonly Color Outline = Color.FromArgb(98, 86, 80);
    private static readonly Color InnerEar = Color.FromArgb(242, 178, 190);
    private static readonly Color Eye = Color.FromArgb(38, 30, 30);
    private static readonly Color Nose = Color.FromArgb(228, 128, 150);

    public static void Draw(Graphics g, BunnyPose pose)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        GraphicsState state = g.Save();
        if (!pose.FacingRight)
        {
            g.TranslateTransform(CanvasSize, 0);
            g.ScaleTransform(-1, 1);
        }

        // The poses are drawn with the ground at y = 50; the canvas adds 12 px of sky for ears and z's
        g.TranslateTransform(0, 12 - pose.Lift);

        using Pen outline = new(Outline, 1.2f) { LineJoin = LineJoin.Round };
        using SolidBrush body = new(Body);
        using SolidBrush shade = new(Shade);

        switch (pose.Kind)
        {
            case BunnyPoseKind.Hop:
                DrawHop(g, pose, outline, body, shade);
                break;
            case BunnyPoseKind.Alert:
                DrawAlert(g, pose, outline, body, shade);
                break;
            case BunnyPoseKind.Sleep:
                DrawSleep(g, pose, outline, body, shade);
                break;
            default:
                DrawSit(g, pose, outline, body, shade);
                break;
        }

        g.Restore(state);
    }

    private static void DrawSit(Graphics g, BunnyPose pose, Pen outline, Brush body, Brush shade)
    {
        bool sniff = pose.Kind == BunnyPoseKind.Sniff;
        bool groom = pose.Kind == BunnyPoseKind.Groom;
        float headY = 15 + pose.HeadBob + (sniff ? 4 : 0) + (groom ? 3 : 0);
        float headX = 34 + (sniff ? 2 : 0);

        Blob(g, outline, body, 8, 35, 10, 10); // tail
        Ear(g, outline, body, headX + 6, headY + 3, -24, 19, inner: false);
        Blob(g, outline, body, 14, 27, 32, 23);
        Blob(g, outline, shade, 13, 33, 22, 17); // haunch
        Blob(g, outline, body, 40, 45, 9, 5);    // front paw
        DrawHead(g, pose, outline, body, headX, headY, earAngle: -10);

        if (groom)
        {
            // Paws rubbing up the cheek, below the eye
            float lift = pose.PawLift * 3;
            Blob(g, outline, body, headX + 11, headY + 13 - lift, 6, 4);
            Blob(g, outline, body, headX + 8, headY + 15 - lift * 0.5f, 6, 4);
        }
    }

    private static void DrawHop(Graphics g, BunnyPose pose, Pen outline, Brush body, Brush shade)
    {
        float s = pose.Stretch;
        float headY = 16 + s * 2;

        Blob(g, outline, body, 7 - s * 2, 33, 10, 10); // tail
        Ear(g, outline, body, 40, headY + 3, -38 - s * 10, 19, inner: false);
        // Hind legs push back while stretched, front legs reach forward
        Blob(g, outline, shade, 5 - s * 6, 42 - s * 4, 14 + s * 6, 6);
        Blob(g, outline, body, 12 - s * 3, 28 + s, 36 + s * 6, 20 - s * 3);
        Blob(g, outline, body, 42 + s * 5, 42 - s * 3, 10, 5);
        DrawHead(g, pose, outline, body, 35 + s * 3, headY, earAngle: -30 - s * 8);
    }

    private static void DrawAlert(Graphics g, BunnyPose pose, Pen outline, Brush body, Brush shade)
    {
        Blob(g, outline, body, 15, 38, 10, 10); // tail
        Ear(g, outline, body, 35, 11, -6, 17, inner: false);
        Blob(g, outline, body, 22, 23, 22, 27);
        Blob(g, outline, shade, 18, 35, 20, 15); // haunch
        Blob(g, outline, body, 38, 45, 9, 5);    // hind foot
        Blob(g, outline, body, 40, 29, 6, 5);    // front paws held up
        DrawHead(g, pose, outline, body, 28, 8, earAngle: 4);
    }

    private static void DrawSleep(Graphics g, BunnyPose pose, Pen outline, Brush body, Brush shade)
    {
        Blob(g, outline, body, 7, 40, 9, 9); // tail
        Blob(g, outline, body, 10, 36, 42, 14);
        Blob(g, outline, shade, 11, 39, 20, 11);
        Blob(g, outline, body, 37, 33, 19, 15); // head resting
        // Ears laid back along the body
        Ear(g, outline, body, 41, 37, -78, 18, inner: false);
        Ear(g, outline, body, 43, 36, -72, 18, inner: true);
        ClosedEye(g, 48, 40);
        using (SolidBrush nose = new(Nose))
        {
            g.FillEllipse(nose, 54, 41, 2.4f, 2.4f);
        }

        // A small "z" drifting up and fading
        int alpha = (int)(220 * (1 - pose.ZPhase));
        using Pen z = new(Color.FromArgb(Math.Clamp(alpha, 0, 255), Outline), 1.3f);
        float zx = 52 + pose.ZPhase * 6, zy = 26 - pose.ZPhase * 22, zs = 3 + pose.ZPhase * 2;
        g.DrawLines(z, new[]
        {
            new PointF(zx, zy), new PointF(zx + zs, zy), new PointF(zx, zy + zs), new PointF(zx + zs, zy + zs)
        });
    }

    private static void DrawHead(Graphics g, BunnyPose pose, Pen outline, Brush body, float x, float y, float earAngle)
    {
        Blob(g, outline, body, x, y, 21, 17);
        Ear(g, outline, body, x + 9, y + 3, earAngle + pose.EarTilt, 20, inner: true);

        if (pose.EyesClosed)
        {
            ClosedEye(g, x + 13, y + 6);
        }
        else
        {
            using SolidBrush eye = new(Eye);
            g.FillEllipse(eye, x + 12.2f, y + 4.3f, 3.8f, 3.8f);
            using SolidBrush glint = new(Color.White);
            g.FillEllipse(glint, x + 13.6f, y + 4.9f, 1.2f, 1.2f);
        }

        using SolidBrush nose = new(Nose);
        float r = pose.NoseUp ? 2.2f : 2.7f;
        g.FillEllipse(nose, x + 19.3f, y + 7.5f - (pose.NoseUp ? 0.6f : 0), r, r);
    }

    private static void ClosedEye(Graphics g, float x, float y)
    {
        using Pen lid = new(Eye, 1.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawArc(lid, x - 0.5f, y - 1.5f, 4, 3, 10, 160);
    }

    /// <summary>An ear from <paramref name="x"/>,<paramref name="y"/> pointing up, tilted by <paramref name="angle"/>.</summary>
    private static void Ear(Graphics g, Pen outline, Brush body, float x, float y, float angle, float length, bool inner)
    {
        GraphicsState state = g.Save();
        g.TranslateTransform(x, y);
        g.RotateTransform(angle);
        g.FillEllipse(body, -3.6f, -length, 7.2f, length + 2);
        g.DrawEllipse(outline, -3.6f, -length, 7.2f, length + 2);
        if (inner)
        {
            using SolidBrush pink = new(InnerEar);
            g.FillEllipse(pink, -1.6f, -length + 3, 3.2f, length - 5);
        }

        g.Restore(state);
    }

    private static void Blob(Graphics g, Pen outline, Brush fill, float x, float y, float w, float h)
    {
        g.FillEllipse(fill, x, y, w, h);
        g.DrawEllipse(outline, x, y, w, h);
    }
}
