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
    /// <summary>How tall the sitting bunny stands on the canvas, ears included (before sizes.txt).</summary>
    private const float SitHeight = 46f;

    /// <summary>
    /// Pictures drawn smaller than the sitting bunny, set to match it by eye: the hop frames, and
    /// the stretched one (hop-3) most.
    /// </summary>
    private static readonly Dictionary<string, float> Sizes = new()
    {
        ["hop"] = 1.15f,
        ["hop-3"] = 1.35f
    };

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

    /// <summary>
    /// How high (canvas units) the middle of a hopping bunny rises per unit of the hop's
    /// <see cref="BunnyPose.Lift"/> (9 at the top of a hop): the stretched picture is at the top
    /// of the arc.
    /// </summary>
    private const float ArcPerLift = 3.6f;

    /// <summary>The hop pictures are placed along the arc themselves (see <see cref="Draw"/>).</summary>
    public static bool OwnsHopArc => Available && _poses!.TryGetValue("hop", out PoseFrames? hop) && hop.Numbered.Count > 0;

    /// <summary>
    /// Draws the pose centered on <paramref name="centerX"/> with its feet on
    /// <paramref name="groundY"/>, facing right. Hop pictures are placed by the middle of the body
    /// instead: it follows the hop's arc from the crouch on the ground, so the stretched picture
    /// is at the top; feet never go below the ground.
    /// </summary>
    public static void Draw(Graphics g, BunnyPose pose, float groundY, float centerX)
    {
        Frame? frame = Pick(pose);
        if (frame is null)
        {
            return;
        }

        // Frames wider than the canvas shrink to fit
        float fit = Math.Min(1f, BunnyArt.CanvasSize / frame.Width);
        float w = frame.Width * fit, h = frame.Height * fit;
        float bottom = groundY;
        if (pose.Kind == BunnyPoseKind.Hop && OwnsHopArc)
        {
            float restMiddle = _poses!["hop"].Numbered[0].Height / 2;
            float middle = Math.Max(h / 2, restMiddle + pose.Lift * ArcPerLift);
            bottom = groundY - (middle - h / 2);
        }

        RectangleF dest = new(centerX - w / 2, bottom - h, w, h);

        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.DrawImage(frame.Image, dest);
    }

    private static Frame? Pick(BunnyPose pose)
    {
        PoseFrames sit = _poses!["sit"];
        // Petted, it lies down as it does asleep, unless there are pictures of its own (pet.png)
        PoseFrames? own = Find(pose.Kind) ?? (pose.Kind == BunnyPoseKind.Pet ? Find(BunnyPoseKind.Sleep) : null);
        PoseFrames set = own is { Numbered.Count: > 0 } ? own : sit;

        if (pose.EyesClosed || (pose.Kind == BunnyPoseKind.Sleep && own is null))
        {
            if ((own ?? sit).Blink is { } blink)
            {
                return blink;
            }
        }

        List<Frame> frames = set.Numbered;
        if (pose.Kind == BunnyPoseKind.Hop && set == own)
        {
            return frames[HopFrame(pose.HopPhase, frames.Count)];
        }

        float t = pose.Kind switch
        {
            BunnyPoseKind.Groom => pose.PawLift,
            BunnyPoseKind.Sleep or BunnyPoseKind.Pet => pose.ZPhase,
            BunnyPoseKind.Sniff => pose.NoseUp ? 1 : 0,
            _ => 0
        };

        int index = Math.Clamp((int)MathF.Round(t * (frames.Count - 1)), 0, frames.Count - 1);
        return frames[index];
    }

    /// <summary>
    /// The hop pictures play in order from take-off to landing. With the usual four (crouch, push
    /// off, stretched, land) the stretched one holds through the top of the arc.
    /// </summary>
    private static int HopFrame(float phase, int count)
    {
        if (count == 4)
        {
            return phase < 0.15f ? 0 : phase < 0.35f ? 1 : phase < 0.75f ? 2 : 3;
        }

        return Math.Clamp((int)(phase * count), 0, count - 1);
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

        var raw = new List<(string Pose, string? Tag, Bitmap Image, Rectangle Bounds)>();
        foreach (string file in Directory.EnumerateFiles(Folder, "*.png").OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
        {
            Match m = NamePattern.Match(Path.GetFileNameWithoutExtension(file));
            if (!m.Success)
            {
                continue;
            }

            (Bitmap image, Rectangle bounds) = LoadKeyed(file);
            if (bounds.IsEmpty)
            {
                image.Dispose();
                continue;
            }

            raw.Add((m.Groups["pose"].Value.ToLowerInvariant(), m.Groups["tag"].Success ? m.Groups["tag"].Value.ToLowerInvariant() : null, image, bounds));
        }

        // The pictures of one pose (a blink, a nose twitch, a breath) share one crop, so the bunny
        // doesn't shift between them when one has a whisker more; hop frames each get their own
        var crops = raw.GroupBy(r => r.Pose).ToDictionary(
            gr => gr.Key,
            gr => gr.Select(r => r.Bounds).Aggregate(Rectangle.Union));
        Rectangle CropOf((string Pose, string? Tag, Bitmap Image, Rectangle Bounds) r) =>
            r.Pose == "hop" ? r.Bounds : crops[r.Pose];

        // One scale for all, from the sitting bunny's height
        if (!crops.TryGetValue("sit", out Rectangle sitCrop) || !raw.Any(r => r.Pose == "sit" && r.Tag is null or "1"))
        {
            raw.ForEach(r => r.Image.Dispose());
            return null;
        }

        float unitsPerPixel = SitHeight / sitCrop.Height;
        var poses = new Dictionary<string, PoseFrames>();
        foreach (var r in raw.OrderBy(r => r.Tag is null ? 0 : int.TryParse(r.Tag, out int n) ? n : 0))
        {
            (string pose, string? tag) = (r.Pose, r.Tag);
            Rectangle crop = CropOf(r);

            // A picture's own size ("hop-3") beats its pose's ("hop")
            float size = tag is not null && Sizes.TryGetValue($"{pose}-{tag}", out float own) ? own
                : Sizes.TryGetValue(pose, out float forPose) ? forPose
                : 1f;
            float w = crop.Width * unitsPerPixel * size, h = crop.Height * unitsPerPixel * size;
            Frame frame;
            using (Bitmap cropped = r.Image.Clone(crop, PixelFormat.Format32bppArgb))
            {
                frame = new(Resize(cropped, w * Supersample, h * Supersample), w, h);
            }

            r.Image.Dispose();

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

    /// <summary>The picture with a flat background keyed out, and the box around its visible pixels.</summary>
    private static (Bitmap Image, Rectangle Bounds) LoadKeyed(string file)
    {
        using Bitmap loaded = new(file);
        Bitmap argb = loaded.Clone(new Rectangle(0, 0, loaded.Width, loaded.Height), PixelFormat.Format32bppArgb);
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

        return (argb, maxX < 0 ? Rectangle.Empty : Rectangle.FromLTRB(minX, minY, maxX + 1, maxY + 1));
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
