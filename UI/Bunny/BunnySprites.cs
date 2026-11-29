using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Text.RegularExpressions;

namespace Explorer2.UI.Bunny;

/// <summary>
/// Hand-made (or AI-made) bunny pictures from the <c>Bunny</c> folder next to the exe, used in
/// place of the drawn-in-code bunny when a <c>sit.png</c> is there. See docs/bunny-art.md for the
/// file names and how to make them.
/// <para>
/// Each picture is trimmed to the bunny, so where it sits in the image doesn't matter; all of them
/// share one scale (taken from sit.png), so draw every pose at the same size and resolution. A
/// picture with no transparency has its flat background (the color in its corners) keyed out.
/// </para>
/// </summary>
internal static class BunnySprites
{
    /// <summary>How tall the sitting bunny stands on the 64 x 64 canvas, ears included.</summary>
    private const float SitHeight = 46f;

    /// <summary>Pictures are kept at this many pixels per canvas unit (sharp up to 300% scaling).</summary>
    private const float Supersample = 3f;

    private static readonly Regex NamePattern = new(@"^(?<pose>[a-z]+)(-(?<tag>\d+|blink))?$", RegexOptions.IgnoreCase);

    private sealed record Frame(Bitmap Image, float Width, float Height);

    private sealed class PoseFrames
    {
        public List<Frame> Numbered { get; } = new();
        public Frame? Blink { get; set; }
    }

    private static Dictionary<string, PoseFrames>? _poses;
    private static bool _loaded;

    public static string Folder => Path.Combine(AppContext.BaseDirectory, "Bunny");

    public static bool Available
    {
        get
        {
            EnsureLoaded();
            return _poses is not null;
        }
    }

    /// <summary>Draws the pose with its feet on the canvas ground (y = 50 in pose units), facing right.</summary>
    public static void Draw(Graphics g, BunnyPose pose, float groundY)
    {
        Frame? frame = Pick(pose);
        if (frame is null)
        {
            return;
        }

        // Frames wider than the canvas (a long hop) shrink to fit
        float fit = Math.Min(1f, BunnyArt.CanvasSize / frame.Width);
        float w = frame.Width * fit, h = frame.Height * fit;
        RectangleF dest = new((BunnyArt.CanvasSize - w) / 2, groundY - h, w, h);

        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.DrawImage(frame.Image, dest);
    }

    private static Frame? Pick(BunnyPose pose)
    {
        PoseFrames sit = _poses!["sit"];
        PoseFrames? own = Find(pose.Kind);
        PoseFrames set = own is { Numbered.Count: > 0 } ? own : sit;

        if (pose.EyesClosed || (pose.Kind == BunnyPoseKind.Sleep && own is null))
        {
            if ((own ?? sit).Blink is { } blink)
            {
                return blink;
            }
        }

        List<Frame> frames = set.Numbered;
        float t = pose.Kind switch
        {
            BunnyPoseKind.Hop => pose.Stretch,
            BunnyPoseKind.Groom => pose.PawLift,
            BunnyPoseKind.Sleep => pose.ZPhase,
            BunnyPoseKind.Sniff => pose.NoseUp ? 1 : 0,
            _ => 0
        };

        int index = Math.Clamp((int)MathF.Round(t * (frames.Count - 1)), 0, frames.Count - 1);
        return frames[index];
    }

    private static PoseFrames? Find(BunnyPoseKind kind) =>
        _poses!.TryGetValue(kind.ToString().ToLowerInvariant(), out PoseFrames? p) ? p : null;

    // ---- loading ------------------------------------------------------------------------------

    private static void EnsureLoaded()
    {
        if (_loaded)
        {
            return;
        }

        _loaded = true;
        try
        {
            _poses = Load();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or OutOfMemoryException)
        {
            _poses = null;
        }
    }

    private static Dictionary<string, PoseFrames>? Load()
    {
        if (!Directory.Exists(Folder))
        {
            return null;
        }

        // Trim every picture first: the scale comes from the sitting bunny's height
        var raw = new List<(string Pose, string? Tag, Bitmap Trimmed)>();
        foreach (string file in Directory.EnumerateFiles(Folder, "*.png").OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
        {
            Match m = NamePattern.Match(Path.GetFileNameWithoutExtension(file));
            if (!m.Success)
            {
                continue;
            }

            Bitmap? trimmed = LoadTrimmed(file);
            if (trimmed is not null)
            {
                raw.Add((m.Groups["pose"].Value.ToLowerInvariant(), m.Groups["tag"].Success ? m.Groups["tag"].Value.ToLowerInvariant() : null, trimmed));
            }
        }

        var sitSource = raw.FirstOrDefault(r => r.Pose == "sit" && r.Tag is null or "1");
        if (sitSource.Trimmed is null)
        {
            raw.ForEach(r => r.Trimmed.Dispose());
            return null;
        }

        float unitsPerPixel = SitHeight / sitSource.Trimmed.Height;
        var poses = new Dictionary<string, PoseFrames>();
        foreach ((string pose, string? tag, Bitmap trimmed) in raw.OrderBy(r => r.Tag is null ? 0 : int.TryParse(r.Tag, out int n) ? n : 0))
        {
            float w = trimmed.Width * unitsPerPixel, h = trimmed.Height * unitsPerPixel;
            Frame frame = new(Resize(trimmed, w * Supersample, h * Supersample), w, h);
            trimmed.Dispose();

            if (!poses.TryGetValue(pose, out PoseFrames? set))
            {
                poses[pose] = set = new PoseFrames();
            }

            if (tag == "blink")
            {
                set.Blink = frame;
            }
            else
            {
                set.Numbered.Add(frame);
            }
        }

        return poses;
    }

    private static Bitmap Resize(Bitmap source, float width, float height)
    {
        int w = Math.Max(1, (int)MathF.Round(width)), h = Math.Max(1, (int)MathF.Round(height));
        Bitmap result = new(w, h, PixelFormat.Format32bppPArgb);
        using Graphics g = Graphics.FromImage(result);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.CompositingMode = CompositingMode.SourceCopy;
        using ImageAttributes clamp = new();
        clamp.SetWrapMode(WrapMode.TileFlipXY); // no dark fringe at the edges
        g.DrawImage(source, new Rectangle(0, 0, w, h), 0, 0, source.Width, source.Height, GraphicsUnit.Pixel, clamp);
        return result;
    }

    /// <summary>The picture cropped to its visible pixels, with a flat background keyed out first.</summary>
    private static Bitmap? LoadTrimmed(string file)
    {
        using Bitmap loaded = new(file);
        using Bitmap argb = loaded.Clone(new Rectangle(0, 0, loaded.Width, loaded.Height), PixelFormat.Format32bppArgb);
        int width = argb.Width, height = argb.Height;
        int[] px = new int[width * height];
        BitmapData data = argb.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
        try
        {
            System.Runtime.InteropServices.Marshal.Copy(data.Scan0, px, 0, px.Length);
            if (!HasTransparency(px))
            {
                KeyOutBackground(px, width, height);
                System.Runtime.InteropServices.Marshal.Copy(px, 0, data.Scan0, px.Length);
            }
        }
        finally
        {
            argb.UnlockBits(data);
        }

        int minX = width, minY = height, maxX = -1, maxY = -1;
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                if ((px[y * width + x] >>> 24) > 16)
                {
                    minX = Math.Min(minX, x);
                    maxX = Math.Max(maxX, x);
                    minY = Math.Min(minY, y);
                    maxY = Math.Max(maxY, y);
                }
            }
        }

        return maxX < 0 ? null : argb.Clone(Rectangle.FromLTRB(minX, minY, maxX + 1, maxY + 1), PixelFormat.Format32bppArgb);
    }

    private static bool HasTransparency(int[] px)
    {
        int clear = 0;
        foreach (int p in px)
        {
            if ((p >>> 24) < 250 && ++clear > px.Length / 100)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Clears the background color (taken from the corners) wherever it is connected to the image
    /// border, so the bunny's own white fur, inside its outline, is kept; pixels close to the
    /// background color fade out to soften the edge.
    /// </summary>
    private static void KeyOutBackground(int[] px, int width, int height)
    {
        int bg = px[0];
        const int Clear = 40, Soft = 90; // color distance: below Clear goes, up to Soft fades

        int Distance(int p) =>
            Math.Abs(((p >> 16) & 255) - ((bg >> 16) & 255))
            + Math.Abs(((p >> 8) & 255) - ((bg >> 8) & 255))
            + Math.Abs((p & 255) - (bg & 255));

        bool[] seen = new bool[px.Length];
        var queue = new Queue<int>();
        void Seed(int i)
        {
            if (!seen[i] && Distance(px[i]) < Soft)
            {
                seen[i] = true;
                queue.Enqueue(i);
            }
        }

        for (int x = 0; x < width; x++)
        {
            Seed(x);
            Seed((height - 1) * width + x);
        }

        for (int y = 0; y < height; y++)
        {
            Seed(y * width);
            Seed(y * width + width - 1);
        }

        while (queue.Count > 0)
        {
            int i = queue.Dequeue();
            int d = Distance(px[i]);
            if (d < Clear)
            {
                px[i] = 0;
            }
            else
            {
                int alpha = (int)(255f * (d - Clear) / (Soft - Clear));
                px[i] = (alpha << 24) | (px[i] & 0xFFFFFF);
                continue; // an edge pixel: don't spread past it
            }

            int x = i % width, y = i / width;
            if (x > 0) Seed(i - 1);
            if (x < width - 1) Seed(i + 1);
            if (y > 0) Seed(i - width);
            if (y < height - 1) Seed(i + width);
        }
    }
}
