using System.Runtime.InteropServices;

namespace Explorer2.UI.Bunny;

/// <summary>
/// A small bunny that lives on an Explorer2 window (Preferences > Bunny Companion).
/// <list type="bullet">
/// <item>It lives on top of the address bar: sits, hops about, grooms, sniffs, stands up to look
/// around and naps.</item>
/// <item>Now and then it hops up onto a tab top for a look around, and back down.</item>
/// <item>Sometimes it peers down, hops onto the search box and dives into it like a burrow; it
/// pops up from the window's bottom edge, hops across the status bar stopping to rub its chin on
/// each resize bar, dives out of sight at the far side and climbs back out of the search box.</item>
/// <item>The mouse near it: it turns to look at the pointer; with the pointer above it, it stands
/// up on its hind legs (periscope). Asleep, it sleeps on.</item>
/// <item>A click to its left or right, at its feet, drops a treat (a crumb) there: it hops over and
/// eats it. A click on it wakes it when it sleeps; a double-click sends it running into the search
/// box, where it hides for a while.</item>
/// <item>Patting: dragging on its head with the left button down lays it down at once, eyes closed;
/// after a while of stroking, hearts spatter up from it while the strokes go on.</item>
/// </list>
/// It is a click-through layered window owned by the Explorer2 window, so it never takes the focus,
/// and hides with the window. Clicks are seen by a mouse hook, set only while the pointer is over the
/// window, which keeps only the clicks on the bunny or at its feet beside it. Positions are kept
/// relative to the window's top-left corner, so it travels with the window.
/// </summary>
internal sealed class BunnyCompanion : IDisposable
{
    /// <summary>The bunny's size relative to its 76 px drawing canvas.</summary>
    private const float SizeFactor = 0.8f;
    private const int TickMs = 40;

    private enum Place
    {
        Address,
        Tab,
        Search,
        Bottom,
        Hidden
    }

    /// <summary>One step of what the bunny is doing; steps run in order from a queue.</summary>
    private sealed class Step
    {
        public required string Kind { get; init; }
        public float Duration { get; set; }
        public BunnyPoseKind Pose { get; init; } = BunnyPoseKind.Sit;
        public PointF To { get; init; }               // window-relative: canvas left, feet y
        public Place ToPlace { get; init; }
        public float ClipY { get; init; } = float.NaN; // window-relative: hidden below this line
        public bool Flee { get; init; }
        public bool Bounding { get; set; }
        public bool? Face { get; init; }

        // Filled when the step starts
        public PointF From { get; set; }
        public float Elapsed { get; set; }
        public bool Started { get; set; }
    }

    private readonly Form _host;
    private readonly Func<BunnyHabitat> _habitat;
    private readonly TourLayer _layer = new(topMost: false);
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = TickMs };
    private readonly Random _random = new();
    private readonly Queue<Step> _plan = new();
    private Bitmap? _frame;

    private PointF _pos = new(float.NaN, float.NaN); // window-relative: canvas left, feet y
    private Place _place = Place.Address;
    private bool _facingRight = true;
    private Step? _step;

    /// <summary>Why the steps in the queue are there: only its own routine gives way to the mouse.</summary>
    private enum Purpose { Routine, Wake, Treat, Hide, Pet }

    private Purpose _purpose = Purpose.Routine;

    // Watching the pointer: it's above the bunny (periscope), and how long it has been away
    private bool _watchAbove;
    private float _watchAway;

    // The treat: where it lies (window-relative: center x, ground y) and how much is eaten (0..1)
    private PointF? _crumb;
    private float _crumbEaten;
    private readonly TourLayer _crumbLayer = new(topMost: false);
    private Bitmap? _crumbFrame;

    // Patting: the left button held after a press on the bunny (seen by the mouse hook), where and
    // whether on its head, and whether this press laid it down; where the pointer was last tick;
    // how long it has been stroked, since the pointer last moved and since the button was let go;
    // and the hearts
    private bool _pressed;
    private bool _pressOnHead;
    private bool _pressPetted;
    private Point _pressAt;
    private Point _lastCursor = Cursor.Position;
    private float _strokeTime;
    private float _sinceMove;
    private float _sinceStroke;
    private float _heartIn;
    private readonly List<BunnyHeart> _hearts = new();

    // Where the bunny's picture was last shown on screen (for hit testing clicks)
    private Point _frameAt;
    private float _sinceSleep;
    private float _sleepDue = 50 + (float)new Random().NextDouble() * 30; // first nap 50-80 s in

    /// <summary>What it does next on the address bar, drawn without repeats until all were done.</summary>
    private enum Activity { Wander, Groom, Sniff, Periscope, VisitTab, Burrow, Rest }

    private readonly List<Activity> _deck = new();

    private float _blinkIn = 3;
    private float _blink;
    private float _twitch;
    private float _twitchIn = 2;
    private float _clock;

    public BunnyCompanion(Form host, Func<BunnyHabitat> habitat)
    {
        _host = host;
        _habitat = habitat;
        _layer.Owner = host;
        _crumbLayer.Owner = host;
        _hookProc = OnMouseHook;
        _timer.Tick += (_, _) => Tick();
        _timer.Start();
    }

    /// <summary>Device pixels per canvas unit.</summary>
    private float K => _host.DeviceDpi / 96f * SizeFactor;

    private float Width => BunnyArt.CanvasSize * K;

    // ---- the loop ---------------------------------------------------------------------------

    private void Tick()
    {
        if (_host.IsDisposed || !_host.Visible || _host.WindowState == FormWindowState.Minimized)
        {
            HideLayer();
            SetHook(false);
            return;
        }

        BunnyHabitat world = _habitat();
        if (world.Address.IsEmpty)
        {
            HideLayer();
            SetHook(false);
            return;
        }

        // Clicks are watched only while the pointer is over this window
        SetHook(_layer.Visible && Rectangle.Inflate(world.Window, 8, 8).Contains(Cursor.Position));

        const float dt = TickMs / 1000f;
        _clock += dt;
        _sinceSleep += dt;
        UpdateIdleMotions(dt);

        if (float.IsNaN(_pos.X))
        {
            // Starts somewhere on the address bar
            (float minX, float maxX) = AddressRange(world);
            _pos = new PointF(minX + (float)_random.NextDouble() * (maxX - minX), AddressFeet(world));
        }

        UpdateWatch(dt, world);
        UpdatePetting(dt, world);
        UpdateHearts(dt);

        if (_step is null)
        {
            if (_plan.Count == 0)
            {
                PlanNext(world);
            }

            _step = _plan.Dequeue();
        }

        (BunnyPose pose, float clipY, bool done) = Run(_step, dt, world);
        if (done)
        {
            _step = null;
        }

        // Keep it on the address bar if the window was resized under it
        if (_place == Place.Address && _step is null)
        {
            (float minX, float maxX) = AddressRange(world);
            _pos = new PointF(Math.Clamp(_pos.X, minX, maxX), AddressFeet(world));
        }

        PresentCrumb(world);
        if (_place == Place.Hidden)
        {
            HideLayer();
            return;
        }

        Present(pose, clipY, world.Window.Location);
    }

    private void HideLayer()
    {
        if (_layer.Visible)
        {
            _layer.Hide();
        }

        if (_crumbLayer.Visible && (_crumb is null || _host.IsDisposed || !_host.Visible || _host.WindowState == FormWindowState.Minimized))
        {
            _crumbLayer.Hide();
        }
    }

    /// <summary>The treat: a small black crumb on the address bar, smaller as it's eaten.</summary>
    private void PresentCrumb(BunnyHabitat w)
    {
        if (_crumb is not PointF crumb)
        {
            if (_crumbLayer.Visible)
            {
                _crumbLayer.Hide();
            }

            return;
        }

        float s = _host.DeviceDpi / 96f;
        int size = (int)Math.Ceiling(9 * s);
        if (_crumbFrame is null || _crumbFrame.Width != size)
        {
            _crumbFrame?.Dispose();
            _crumbFrame = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        }

        using (Graphics g = Graphics.FromImage(_crumbFrame))
        {
            g.Clear(Color.Transparent);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            float left = 1 - _crumbEaten * 0.75f; // what is left of it
            if (left > 0.05f)
            {
                // A lumpy crumb resting on the ground line, with a speck beside it
                float cx = size / 2f, bottom = size - 1;
                float rx = 3.2f * s * left, ry = 2.4f * s * left;
                using SolidBrush ink = new(Color.FromArgb(28, 22, 18));
                g.FillPolygon(ink, new[]
                {
                    new PointF(cx - rx, bottom), new PointF(cx - rx * 0.8f, bottom - ry * 1.3f), new PointF(cx - rx * 0.1f, bottom - ry * 1.9f),
                    new PointF(cx + rx * 0.7f, bottom - ry * 1.5f), new PointF(cx + rx, bottom - ry * 0.4f), new PointF(cx + rx * 0.4f, bottom)
                });
                using SolidBrush shine = new(Color.FromArgb(110, 255, 255, 255));
                g.FillEllipse(shine, cx - rx * 0.4f, bottom - ry * 1.5f, 1.2f * s, 0.9f * s);
                if (_crumbEaten < 0.6f)
                {
                    g.FillEllipse(ink, cx + rx + 0.8f * s, bottom - 1.2f * s, 1.3f * s, 1.2f * s);
                }
            }
        }

        _crumbLayer.Present(_crumbFrame, new Point(w.Window.X + (int)(crumb.X - size / 2f), w.Window.Y + (int)(crumb.Y - size + 1)));
    }

    private void Present(BunnyPose pose, float clipY, Point window)
    {
        float k = K;
        int size = (int)Math.Ceiling(BunnyArt.CanvasSize * k);
        if (_frame is null || _frame.Width != size)
        {
            _frame?.Dispose();
            _frame = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        }

        float top = _pos.Y - BunnyArt.FeetY * k;
        using (Graphics g = Graphics.FromImage(_frame))
        {
            g.Clear(Color.Transparent);
            if (!float.IsNaN(clipY))
            {
                // Only what is above the burrow's opening shows
                g.SetClip(new RectangleF(0, 0, size, Math.Max(0, clipY - top)));
            }

            g.ScaleTransform(k, k);
            BunnyArt.Draw(g, pose);
            if (_hearts.Count > 0)
            {
                BunnyArt.DrawHearts(g, _hearts);
            }
        }

        _frameAt = new Point(window.X + (int)_pos.X, window.Y + (int)top);
        _layer.Present(_frame, _frameAt);
    }

    // ---- landmarks (window-relative) ---------------------------------------------------------

    private static Rectangle Rel(Rectangle r, BunnyHabitat w) => r with { X = r.X - w.Window.X, Y = r.Y - w.Window.Y };

    private float AddressFeet(BunnyHabitat w) => Rel(w.Address, w).Top + 1;

    private (float Min, float Max) AddressRange(BunnyHabitat w)
    {
        Rectangle a = Rel(w.Address, w);
        return (a.Left + 4, Math.Max(a.Left + 4, a.Right - Width - 4));
    }

    private float BottomFeet(BunnyHabitat w) =>
        (w.StatusBar.IsEmpty ? w.Window.Height : Rel(w.StatusBar, w).Bottom) - 2;

    private bool RoomAboveTabs(BunnyHabitat w) =>
        w.Tabs.Count > 0 && w.Tabs[0].Top - Screen.FromControl(_host).WorkingArea.Top > Width;

    // ---- planning -----------------------------------------------------------------------------

    private void PlanNext(BunnyHabitat w)
    {
        _purpose = Purpose.Routine;
        if (_place != Place.Address)
        {
            // Back to the address bar from wherever it ended up
            ReturnToAddress(w);
            return;
        }

        (float minX, float maxX) = AddressRange(w);

        // A nap every few minutes, on a timer so it reliably happens
        if (_sinceSleep >= _sleepDue)
        {
            _sinceSleep = 0;
            _sleepDue = 120 + (float)_random.NextDouble() * 120;
            Idle(BunnyPoseKind.Sit, 1, 2);
            Idle(BunnyPoseKind.Sleep, 20, 40);
            Idle(BunnyPoseKind.Alert, 1.2f, 1.6f, eyesHalf: true); // stretch on waking
            Idle(BunnyPoseKind.Groom, 2, 3);
            return;
        }

        switch (NextActivity())
        {
            case Activity.Wander:
                RunTo(minX + (float)_random.NextDouble() * (maxX - minX), AddressFeet(w), Place.Address);
                Idle(BunnyPoseKind.Sit, 1, 3);
                break;
            case Activity.Groom:
                Idle(BunnyPoseKind.Groom, 3, 5);
                Idle(BunnyPoseKind.Sit, 1, 2);
                break;
            case Activity.Sniff:
                Idle(BunnyPoseKind.Sniff, 2.5f, 4);
                break;
            case Activity.Periscope:
                // Up on its hind legs, scanning one way then the other
                Idle(BunnyPoseKind.Alert, 2, 3.5f);
                Enqueue(new Step { Kind = "face", Face = !_facingRight });
                Idle(BunnyPoseKind.Alert, 2, 3.5f);
                Idle(BunnyPoseKind.Sit, 1, 2);
                break;
            case Activity.VisitTab when RoomAboveTabs(w):
                VisitTab(w);
                break;
            case Activity.Burrow when !w.Search.IsEmpty:
                BurrowTrip(w);
                break;
            default:
                Idle(BunnyPoseKind.Sit, 2, 5);
                break;
        }
    }

    private Activity NextActivity()
    {
        if (_deck.Count == 0)
        {
            // Wandering comes up twice as often as the rest
            _deck.AddRange(Enum.GetValues<Activity>());
            _deck.Add(Activity.Wander);
        }

        int i = _random.Next(_deck.Count);
        Activity next = _deck[i];
        _deck.RemoveAt(i);
        return next;
    }

    /// <summary>Hops up onto a tab top, looks around, hops back down to the address bar.</summary>
    private void VisitTab(BunnyHabitat w)
    {
        Rectangle tab = Rel(w.Tabs[_random.Next(w.Tabs.Count)], w);
        (float minX, float maxX) = AddressRange(w);
        float onTab = tab.Left + tab.Width / 2f - Width / 2;

        RunTo(Math.Clamp(onTab - Width * 0.6f, minX, maxX), AddressFeet(w), Place.Address);
        Idle(BunnyPoseKind.Alert, 0.6f, 1); // sizing up the jump
        Enqueue(new Step { Kind = "jump", To = new PointF(onTab, tab.Top + 1), ToPlace = Place.Tab, Duration = 0.6f });
        Idle(BunnyPoseKind.Sit, 2, 5);
        Idle(BunnyPoseKind.Sniff, 1, 2);
        Enqueue(new Step
        {
            Kind = "jump",
            To = new PointF(Math.Clamp(onTab + Width * 0.5f, minX, maxX), AddressFeet(w)),
            ToPlace = Place.Address,
            Duration = 0.55f
        });
    }

    /// <summary>
    /// Peers down, dives into the search box, pops up at the window's bottom edge, runs across the
    /// status bar chinning each resize bar, dives out at the far side and climbs out of the search box.
    /// </summary>
    private void BurrowTrip(BunnyHabitat w)
    {
        Rectangle search = Rel(w.Search, w);
        (float minX, float maxX) = AddressRange(w);

        // The search box is right of the address bar: go to that end and peer at it
        RunTo(maxX, AddressFeet(w), Place.Address);
        Enqueue(new Step { Kind = "face", Face = true });
        Idle(BunnyPoseKind.LookDown, 1.2f, 1.8f);
        float onSearch = search.Left + Math.Min(search.Width * 0.3f, 40);
        Enqueue(new Step { Kind = "jump", To = new PointF(onSearch, search.Top + 1), ToPlace = Place.Search, Duration = 0.5f });
        Idle(BunnyPoseKind.Sniff, 0.6f, 1);
        Enqueue(new Step { Kind = "dive", ClipY = search.Top + search.Height * 0.55f, Duration = 0.7f });
        Enqueue(new Step { Kind = "wait", Duration = 1.5f + (float)_random.NextDouble() * 2 });

        // Out at the bottom, on the side away from the search box half the time
        float bottom = BottomFeet(w);
        bool fromLeft = _random.NextDouble() < 0.5;
        float left = 6, right = w.Window.Width - Width - 6;
        float start = fromLeft ? left : right, end = fromLeft ? right : left;
        Enqueue(new Step
        {
            Kind = "emerge",
            To = new PointF(start, bottom),
            ToPlace = Place.Bottom,
            ClipY = w.Window.Height - 1,
            Face = fromLeft,
            Duration = 0.8f
        });
        Idle(BunnyPoseKind.Alert, 0.8f, 1.4f);

        // Across the bottom, chinning each resize bar on the way
        IEnumerable<int> bars = w.ResizeBars.Select(x => x - w.Window.X);
        foreach (int bar in fromLeft ? bars : bars.Reverse())
        {
            float at = fromLeft ? bar - Width * 0.82f : bar - Width * 0.18f;
            if (at > left && at < right)
            {
                RunTo(at, bottom, Place.Bottom);
                Enqueue(new Step { Kind = "face", Face = fromLeft });
                Idle(BunnyPoseKind.Chin, 1.4f, 2.2f);
            }
        }

        RunTo(end, bottom, Place.Bottom);
        Idle(BunnyPoseKind.Sit, 0.6f, 1.2f);
        Enqueue(new Step { Kind = "dive", ClipY = w.Window.Height - 1, Duration = 0.6f });
        Enqueue(new Step { Kind = "wait", Duration = 1.5f + (float)_random.NextDouble() * 2.5f });

        // Climbs back out of the search box and hops onto the address bar
        Enqueue(new Step
        {
            Kind = "emerge",
            To = new PointF(onSearch, search.Top + 1),
            ToPlace = Place.Search,
            ClipY = search.Top + search.Height * 0.55f,
            Face = false,
            Duration = 0.8f
        });
        Idle(BunnyPoseKind.Sit, 0.6f, 1.2f);
        Enqueue(new Step { Kind = "jump", To = new PointF(maxX, AddressFeet(w)), ToPlace = Place.Address, Duration = 0.5f });
    }

    private void ReturnToAddress(BunnyHabitat w)
    {
        (float minX, float maxX) = AddressRange(w);
        float x = Math.Clamp(_pos.X, minX, maxX);
        if (_place == Place.Hidden)
        {
            Enqueue(new Step { Kind = "place", To = new PointF(x, AddressFeet(w)), ToPlace = Place.Address });
        }
        else
        {
            Enqueue(new Step { Kind = "jump", To = new PointF(x, AddressFeet(w)), ToPlace = Place.Address, Duration = 0.55f });
        }
    }

    private void Enqueue(Step step) => _plan.Enqueue(step);

    private void Idle(BunnyPoseKind pose, float min, float max, bool eyesHalf = false) =>
        Enqueue(new Step
        {
            Kind = eyesHalf ? "wake" : "idle",
            Pose = pose,
            Duration = min + (float)_random.NextDouble() * (max - min)
        });

    private void RunTo(float x, float feet, Place place, bool flee = false) =>
        Enqueue(new Step { Kind = "run", To = new PointF(x, feet), ToPlace = place, Flee = flee });

    // ---- running a step -------------------------------------------------------------------------

    /// <summary>EXPLORER2_BUNNY_TRACE=file logs each step (for testing the routine without watching).</summary>
    private static readonly string? TracePath = Environment.GetEnvironmentVariable("EXPLORER2_BUNNY_TRACE");

    private void Trace(Step s, BunnyHabitat w)
    {
        if (TracePath is null)
        {
            return;
        }

        try
        {
            File.AppendAllText(TracePath,
                $"{_clock,7:0.00} {s.Kind,-6} {s.Pose,-8} at {_pos.X:0},{_pos.Y:0} to {s.To.X:0},{s.To.Y:0} {s.ToPlace} " +
                $"clip {s.ClipY:0} | address {Rel(w.Address, w)} search {Rel(w.Search, w)} bars [{string.Join(",", w.ResizeBars.Select(b => b - w.Window.X))}]\n");
        }
        catch
        {
            // Tracing is best effort
        }
    }

    private (BunnyPose Pose, float ClipY, bool Done) Run(Step s, float dt, BunnyHabitat w)
    {
        if (!s.Started)
        {
            Trace(s, w);
            s.Started = true;
            s.From = _pos;
            if (s.Face is bool face)
            {
                _facingRight = face;
            }

            if (s.Kind == "run")
            {
                // Long runs are bounding: longer, quicker hops
                float distance = Math.Abs(s.To.X - _pos.X);
                s.Bounding = s.Flee || distance > 220 * K;
                float hop = (s.Bounding ? 36 : 20) * K;
                int hops = Math.Max(1, (int)Math.Round(distance / hop));
                s.Duration = hops * HopTime(s);
                if (Math.Abs(s.To.X - _pos.X) > 1)
                {
                    _facingRight = s.To.X > _pos.X;
                }
            }
            else if (s.Kind == "jump" && Math.Abs(s.To.X - _pos.X) > 1)
            {
                _facingRight = s.To.X > _pos.X;
            }
        }

        s.Elapsed += dt;
        float t = s.Duration <= 0 ? 1 : Math.Min(1, s.Elapsed / s.Duration);
        bool done = s.Elapsed >= s.Duration;

        switch (s.Kind)
        {
            case "run":
            {
                // A row of hops: each moves while in the air, then a short rest on the ground
                float hopTime = HopTime(s);
                float airTime = hopTime * (s.Bounding ? 0.85f : 0.72f);
                int hops = Math.Max(1, (int)Math.Round(s.Duration / hopTime));
                float local = s.Elapsed - hopTime * Math.Min(hops - 1, (int)(s.Elapsed / hopTime));
                float progress = Math.Min(1, (Math.Min(hops - 1, (int)(s.Elapsed / hopTime)) + Math.Min(1, local / airTime)) / hops);
                _pos = new PointF(Lerp(s.From.X, s.To.X, progress), Lerp(s.From.Y, s.To.Y, progress));
                if (done)
                {
                    _pos = s.To;
                    _place = s.ToPlace;
                }

                if (local < airTime && !done)
                {
                    float p = local / airTime;
                    float arc = (float)Math.Sin(p * Math.PI);
                    return (new BunnyPose(BunnyPoseKind.Hop, _facingRight, Lift: arc * (s.Bounding ? 7 : 9), Stretch: arc, EarTilt: -6, HopPhase: p), float.NaN, done);
                }

                return (SitPose(), float.NaN, done);
            }

            case "jump":
            {
                // One big arc, high enough to clear the higher of the two spots
                float rise = Math.Max(0, s.From.Y - s.To.Y);
                float height = rise + 12 * K;
                float y = Lerp(s.From.Y, s.To.Y, t) - height * 4 * t * (1 - t);
                _pos = new PointF(Lerp(s.From.X, s.To.X, t), y);
                if (done)
                {
                    _pos = s.To;
                    _place = s.ToPlace;
                }

                float stretch = (float)Math.Sin(t * Math.PI);
                return (new BunnyPose(BunnyPoseKind.Hop, _facingRight, Stretch: stretch, EarTilt: -8, Shadow: false, HopPhase: t), float.NaN, done);
            }

            case "dive":
            {
                // Nose first into the opening, sinking out of sight below the clip line
                float depth = BunnyArt.CanvasSize * K * 0.9f;
                _pos = new PointF(s.From.X + 6 * K * t * (_facingRight ? 1 : -1), s.From.Y + depth * t * t);
                if (done)
                {
                    _place = Place.Hidden;
                }

                return (new BunnyPose(BunnyPoseKind.Hop, _facingRight, Stretch: 0.6f, Pitch: 20 + 45 * t, EarTilt: -12, Shadow: false, HopPhase: 0.55f), s.ClipY, done);
            }

            case "emerge":
            {
                // Climbs up out of the opening, head first
                float depth = BunnyArt.CanvasSize * K * 0.9f;
                float e = 1 - (1 - t) * (1 - t);
                _place = s.ToPlace;
                _pos = new PointF(s.To.X, s.To.Y + depth * (1 - e));
                if (done)
                {
                    _pos = s.To;
                }

                BunnyPose pose = t < 0.75f
                    ? new BunnyPose(BunnyPoseKind.Alert, _facingRight, Pitch: -25 * (1 - t), Shadow: false)
                    : SitPose();
                return (pose, s.ClipY, done);
            }

            case "wait":
                _place = Place.Hidden;
                return (SitPose(), float.NaN, done);

            case "place":
                _pos = s.To;
                _place = s.ToPlace;
                return (SitPose(), float.NaN, true);

            case "face":
                return (SitPose(), float.NaN, true);

            case "wake":
                return (new BunnyPose(BunnyPoseKind.Alert, _facingRight, EyesClosed: t < 0.6f), float.NaN, done);

            case "watch":
                // Looking at the pointer (UpdateWatch turns it and ends the step); up on its hind
                // legs, nose going, when the pointer is above it
                return (_watchAbove
                    ? new BunnyPose(BunnyPoseKind.Alert, _facingRight, NoseUp: (int)(_clock * 10) % 2 == 0, EyesClosed: _blink > 0)
                    : new BunnyPose(BunnyPoseKind.Sit, _facingRight, EarTilt: _twitch * 0.5f, EyesClosed: _blink > 0,
                        NoseUp: (int)(_clock * 6) % 3 == 0), float.NaN, false);

            case "pet":
                // Leans into the hand for a moment, then lies down, eyes closed, breathing slowly
                // (UpdatePetting ends the step once the strokes stop)
                return (s.Elapsed < 0.45f
                    ? new BunnyPose(BunnyPoseKind.Sit, _facingRight, EyesClosed: true, HeadBob: 1.2f, EarTilt: -10)
                    : new BunnyPose(BunnyPoseKind.Pet, _facingRight, EyesClosed: true, ZPhase: _clock / 2.4f % 1f), float.NaN, false);

            case "eat":
            {
                // Nibbling the treat: head down, nodding as it chews; the crumb shrinks, then is gone
                _crumbEaten = t;
                if (done)
                {
                    _crumb = null;
                    _crumbEaten = 0;
                }

                return (new BunnyPose(BunnyPoseKind.Sniff, _facingRight,
                    NoseUp: (int)(_clock * 9) % 2 == 0,
                    HeadBob: 1.4f + (float)Math.Abs(Math.Sin(_clock * 8)) * 1.2f,
                    EarTilt: _twitch * 0.5f,
                    EyesClosed: _clock % 1.4f < 0.5f), float.NaN, done);
            }

            default:
                return (IdlePose(s), float.NaN, done);
        }
    }

    private BunnyPose IdlePose(Step s) => s.Pose switch
    {
        BunnyPoseKind.Sleep => new BunnyPose(BunnyPoseKind.Sleep, _facingRight, ZPhase: _clock / 1.8f % 1f),
        BunnyPoseKind.Groom => new BunnyPose(BunnyPoseKind.Groom, _facingRight,
            HeadBob: (float)Math.Abs(Math.Sin(_clock * 7)) * 1.2f,
            PawLift: (float)Math.Abs(Math.Sin(_clock * 7)),
            EyesClosed: _clock % 1.6f < 0.8f,
            EarTilt: _twitch),
        BunnyPoseKind.Sniff => new BunnyPose(BunnyPoseKind.Sniff, _facingRight,
            NoseUp: (int)(_clock * 5) % 2 == 0, // slow enough that the two sniff pictures don't flicker
            HeadBob: (float)Math.Sin(_clock * 3) * 0.8f,
            EarTilt: _twitch,
            EyesClosed: _blink > 0),
        BunnyPoseKind.Chin => new BunnyPose(BunnyPoseKind.Chin, _facingRight,
            HeadBob: (float)Math.Sin(_clock * 9) * 1.6f,
            EyesClosed: true),
        BunnyPoseKind.LookDown => new BunnyPose(BunnyPoseKind.LookDown, _facingRight,
            NoseUp: (int)(_clock * 8) % 2 == 0,
            EarTilt: _twitch,
            EyesClosed: _blink > 0),
        BunnyPoseKind.Alert => new BunnyPose(BunnyPoseKind.Alert, _facingRight,
            NoseUp: (int)(_clock * 10) % 2 == 0,
            EyesClosed: _blink > 0),
        _ => SitPose()
    };

    private BunnyPose SitPose() => new(BunnyPoseKind.Sit, _facingRight,
        EarTilt: _twitch,
        EyesClosed: _blink > 0,
        NoseUp: (int)(_clock * 6) % 4 == 0);

    private static float Lerp(float a, float b, float t) => a + (b - a) * t;

    private static float HopTime(Step s) => s.Flee ? 0.3f : s.Bounding ? 0.36f : 0.5f;

    // ---- the mouse ---------------------------------------------------------------------------

    /// <summary>Logical pixels (96 dpi) to device pixels.</summary>
    private float Px(float logical) => logical * _host.DeviceDpi / 96f;

    /// <summary>Screen center of the bunny's body and the top of its head.</summary>
    private (float X, float Y, float HeadTop) BodyOnScreen(BunnyHabitat w)
    {
        float k = K;
        return (w.Window.X + _pos.X + BunnyArt.CanvasSize * k / 2, w.Window.Y + _pos.Y - 16 * k, w.Window.Y + _pos.Y - 46 * k);
    }

    /// <summary>
    /// The pointer near the bunny, while it's at home on the address bar doing its own thing (not
    /// asleep, not after a treat or hiding): it stops to look at it, turning to the pointer's side,
    /// and stands up (periscope) while the pointer is above it. A moment after the pointer leaves it
    /// goes back to what it does.
    /// </summary>
    private void UpdateWatch(float dt, BunnyHabitat w)
    {
        Point cursor = Cursor.Position;
        (float cx, float cy, float headTop) = BodyOnScreen(w);
        float dx = cursor.X - cx, dy = cursor.Y - cy;
        bool near = Math.Sqrt(dx * dx + dy * dy) < Px(150) && Rectangle.Inflate(w.Window, 4, 4).Contains(cursor);

        if (_step is { Kind: "watch" })
        {
            if (near)
            {
                _watchAway = 0;
                if (Math.Abs(dx) > Px(6))
                {
                    _facingRight = dx > 0; // turns to the pointer (not flickering when it's straight above)
                }

                _watchAbove = cursor.Y < headTop + Px(4) && Math.Abs(dx) < Px(70);
            }
            else if ((_watchAway += dt) > 1.2f)
            {
                _step = null; // back to its routine
                _watchAbove = false;
            }

            return;
        }

        bool interruptible = _purpose == Purpose.Routine && _place == Place.Address &&
                             (_step is null || _step is { Kind: "idle" or "run" or "face", Pose: not BunnyPoseKind.Sleep } && !_step.Flee);
        if (!near || !interruptible)
        {
            return;
        }

        _plan.Clear();
        _watchAway = 0;
        _watchAbove = cursor.Y < headTop + Px(4) && Math.Abs(dx) < Px(70);
        if (Math.Abs(dx) > Px(6))
        {
            _facingRight = dx > 0;
        }

        // Stops where it is (a hop under way lands on the spot)
        _pos = new PointF(_pos.X, AddressFeet(w));
        _step = new Step { Kind = "watch", Duration = float.MaxValue, Started = true, From = _pos };
    }

    // ---- petting ------------------------------------------------------------------------------

    /// <summary>Where hearts start on the canvas (facing right): over the lying bunny's head.</summary>
    private static readonly PointF HeartsFrom = new(50, 49);

    /// <summary>
    /// Patting: the left button pressed on its head and dragged. It lies down at once, eyes closed,
    /// and lets you stroke it; after about two seconds of stroking, hearts start to spatter up from
    /// it while the strokes go on. A few seconds after the button is let go it gets up, stretches
    /// and grooms. Not while it hides or goes for a treat. A press that isn't dragged stays a click.
    /// </summary>
    private void UpdatePetting(float dt, BunnyHabitat w)
    {
        Point cursor = Cursor.Position;
        float moved = Math.Abs(cursor.X - _lastCursor.X) + Math.Abs(cursor.Y - _lastCursor.Y);
        _lastCursor = cursor;

        if (_step is { Kind: "pet" })
        {
            if (_pressed)
            {
                _sinceStroke = 0;
                if (moved > Px(1))
                {
                    _strokeTime += dt;
                    _sinceMove = 0;
                }
                else
                {
                    _sinceMove += dt; // a hand resting on it: it stays down, no hearts
                }
            }
            else
            {
                _sinceStroke += dt;
                _sinceMove += dt;
            }

            if (_strokeTime > 2f && _sinceMove < 0.5f && (_heartIn -= dt) <= 0)
            {
                SpawnHearts();
            }

            if (_sinceStroke > 3.5f)
            {
                // Gets up: a stretch and a quick groom, then back to its routine
                _step = null;
                _plan.Clear();
                _purpose = Purpose.Wake;
                Idle(BunnyPoseKind.Alert, 1, 1.4f, eyesHalf: true);
                Idle(BunnyPoseKind.Groom, 1.5f, 2.5f);
                Idle(BunnyPoseKind.Sit, 1, 2);
            }

            return;
        }

        // Pressed on its head and dragged a few pixels: it lies down right away
        bool dragged = Math.Abs(cursor.X - _pressAt.X) + Math.Abs(cursor.Y - _pressAt.Y) > Px(4);
        bool pettable = _place == Place.Address && _purpose is not (Purpose.Hide or Purpose.Treat) &&
                        (_step is null || _step is { Kind: "idle" or "watch" or "face" or "wake" or "run", Flee: false });
        if (!_pressed || !_pressOnHead || !dragged || !pettable)
        {
            return;
        }

        _pressPetted = true;
        _strokeTime = 0;
        _sinceMove = 0;
        _sinceStroke = 0;
        _heartIn = 0;
        _plan.Clear();
        _purpose = Purpose.Pet;
        _sinceSleep = 0;
        _watchAbove = false;
        _pos = new PointF(_pos.X, AddressFeet(w)); // a hop under way lands on the spot
        _step = new Step { Kind = "pet", Duration = float.MaxValue };
    }

    /// <summary>A little burst of one to three hearts from its head.</summary>
    private void SpawnHearts()
    {
        _heartIn = 0.35f + (float)_random.NextDouble() * 0.4f;
        float side = _facingRight ? 1 : -1;
        float x = _facingRight ? HeartsFrom.X : BunnyArt.CanvasSize - HeartsFrom.X;
        int count = 1 + _random.Next(3);
        for (int i = 0; i < count; i++)
        {
            _hearts.Add(new BunnyHeart
            {
                X = x + (float)(_random.NextDouble() * 6 - 3),
                Y = HeartsFrom.Y + (float)(_random.NextDouble() * 4 - 2),
                Vx = side * (float)(_random.NextDouble() * 22 - 8),
                Vy = -(16 + (float)_random.NextDouble() * 12),
                Life = 1.2f + (float)_random.NextDouble() * 0.7f,
                Size = 4.5f + (float)_random.NextDouble() * 2.5f,
                Tilt = (float)(_random.NextDouble() * 36 - 18)
            });
        }
    }

    private void UpdateHearts(float dt)
    {
        for (int i = _hearts.Count - 1; i >= 0; i--)
        {
            BunnyHeart h = _hearts[i];
            h.Age += dt;
            if (h.Age >= h.Life)
            {
                _hearts.RemoveAt(i);
                continue;
            }

            // Floats up, slowing, swaying a little
            h.X += (h.Vx + MathF.Sin(h.Age * 7 + h.Tilt) * 4) * dt;
            h.Y += h.Vy * dt;
            h.Vx *= 0.97f;
            h.Vy *= 0.985f;
        }
    }

    // ---- clicks (seen by a low-level mouse hook while the pointer is over the window) ----------

    private enum ClickTarget { None, Bunny, Beside }

    private const int WH_MOUSE_LL = 14;
    private const int WM_LBUTTONDOWN = 0x0201;
    private const int WM_LBUTTONUP = 0x0202;

    private delegate IntPtr LowLevelMouseProc(int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelMouseProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandle(string? name);

    [DllImport("user32.dll")]
    private static extern IntPtr WindowFromPoint(Point point);

    [DllImport("user32.dll")]
    private static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);

    private readonly LowLevelMouseProc _hookProc; // kept alive while the hook is set
    private IntPtr _hook;
    private bool _swallowUp;
    private long _lastBunnyClick;
    private Point _lastBunnyClickAt;

    private void SetHook(bool on)
    {
        if (on && _hook == IntPtr.Zero)
        {
            _hook = SetWindowsHookEx(WH_MOUSE_LL, _hookProc, GetModuleHandle(null), 0);
        }
        else if (!on && _hook != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_hook);
            _hook = IntPtr.Zero;
            _swallowUp = false;
            _pressed = false; // the release won't be seen
        }
    }

    /// <summary>
    /// Keeps a left click on the bunny or at its feet beside it (and the button's release) from the
    /// window under it, and acts on it after the hook returns. Every other click goes on as usual.
    /// </summary>
    private IntPtr OnMouseHook(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            int message = wParam.ToInt32();
            if (message == WM_LBUTTONUP && _swallowUp)
            {
                _swallowUp = false;
                if (_pressed)
                {
                    // On the bunny, a click acts on the release, unless the press became a pat
                    _pressed = false;
                    if (!_pressPetted)
                    {
                        Point pressAt = _pressAt;
                        _host.BeginInvoke(() => OnClick(ClickTarget.Bunny, pressAt));
                    }
                }

                return new IntPtr(1);
            }

            if (message == WM_LBUTTONDOWN)
            {
                Point at = new(Marshal.ReadInt32(lParam), Marshal.ReadInt32(lParam, 4));
                ClickTarget target = HitTest(at);
                if (target == ClickTarget.Bunny)
                {
                    _swallowUp = true;
                    _pressed = true;
                    _pressPetted = _step is { Kind: "pet" }; // patting on: never a click (two pats aren't a double-click)
                    _pressAt = at;
                    _pressOnHead = at.Y < _frameAt.Y + (BunnyArt.FeetY - 14) * K; // above its lower body
                    return new IntPtr(1);
                }

                if (target != ClickTarget.None)
                {
                    _swallowUp = true;
                    _host.BeginInvoke(() => OnClick(target, at));
                    return new IntPtr(1);
                }
            }
        }

        return CallNextHookEx(_hook, nCode, wParam, lParam);
    }

    private ClickTarget HitTest(Point at)
    {
        if (_host.IsDisposed || !_layer.Visible || _place is not (Place.Address or Place.Tab) || _frame is null)
        {
            return ClickTarget.None;
        }

        if (!OverOurWindow(at))
        {
            return ClickTarget.None;
        }

        if (OnBunny(at))
        {
            return ClickTarget.Bunny;
        }

        // Beside it, at its feet: a band along the ground line it sits on, left and right of it
        if (_place != Place.Address || _purpose == Purpose.Hide)
        {
            return ClickTarget.None;
        }

        BunnyHabitat w = _habitat();
        float feet = w.Window.Y + AddressFeet(w);
        (float cx, _, _) = BodyOnScreen(w);
        bool band = at.Y >= feet - Px(22) && at.Y <= feet + Px(3);
        bool beside = Math.Abs(at.X - cx) <= Px(170) && at.X >= w.Address.Left + Px(4) && at.X <= w.Address.Right - Px(4);
        return band && beside ? ClickTarget.Beside : ClickTarget.None;
    }

    /// <summary>True when this window is the one under <paramref name="at"/> (not a menu or another window over it).</summary>
    private bool OverOurWindow(Point at)
    {
        IntPtr under = WindowFromPoint(at);
        IntPtr root = under == IntPtr.Zero ? IntPtr.Zero : GetAncestor(under, 2 /* GA_ROOT */);
        return root == _host.Handle || root == _layer.Handle;
    }

    /// <summary>True when <paramref name="at"/> is on the bunny's picture (or within a few pixels of it).</summary>
    private bool OnBunny(Point at)
    {
        if (_frame is null)
        {
            return false;
        }

        int reach = (int)Px(3);
        for (int y = at.Y - _frameAt.Y - reach; y <= at.Y - _frameAt.Y + reach; y += Math.Max(1, reach))
        {
            for (int x = at.X - _frameAt.X - reach; x <= at.X - _frameAt.X + reach; x += Math.Max(1, reach))
            {
                if (x >= 0 && y >= 0 && x < _frame.Width && y < _frame.Height && _frame.GetPixel(x, y).A > 40)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private void OnClick(ClickTarget target, Point at)
    {
        if (_host.IsDisposed)
        {
            return;
        }

        BunnyHabitat w = _habitat();
        if (w.Address.IsEmpty)
        {
            return;
        }

        if (target == ClickTarget.Beside)
        {
            DropTreat(w, at.X - w.Window.X);
            return;
        }

        long now = Environment.TickCount64;
        bool doubleClick = now - _lastBunnyClick <= SystemInformation.DoubleClickTime &&
                           Math.Abs(at.X - _lastBunnyClickAt.X) <= SystemInformation.DoubleClickSize.Width &&
                           Math.Abs(at.Y - _lastBunnyClickAt.Y) <= SystemInformation.DoubleClickSize.Height;
        _lastBunnyClick = doubleClick ? 0 : now;
        _lastBunnyClickAt = at;
        if (doubleClick)
        {
            HideInSearch(w);
        }
        else if (_step is { Pose: BunnyPoseKind.Sleep })
        {
            WakeUp();
        }
    }

    private bool Asleep => _step is { Pose: BunnyPoseKind.Sleep };

    /// <summary>Clicked while asleep: wakes with a stretch and a quick groom.</summary>
    private void WakeUp()
    {
        _step = null;
        _plan.Clear();
        _purpose = Purpose.Wake;
        _sinceSleep = 0;
        Idle(BunnyPoseKind.Alert, 1, 1.4f, eyesHalf: true);
        Idle(BunnyPoseKind.Groom, 1.5f, 2.5f);
    }

    /// <summary>A treat dropped at <paramref name="x"/> (window-relative) on the address bar: it hops over and eats it.</summary>
    private void DropTreat(BunnyHabitat w, float x)
    {
        Rectangle a = Rel(w.Address, w);
        float crumbX = Math.Clamp(x, a.Left + Px(6), a.Right - Px(6));
        float feet = AddressFeet(w);
        _crumb = new PointF(crumbX, feet);
        _crumbEaten = 0;

        bool wasAsleep = Asleep;
        _step = null;
        _plan.Clear();
        _purpose = Purpose.Treat;
        if (wasAsleep)
        {
            _sinceSleep = 0;
            Idle(BunnyPoseKind.Alert, 0.7f, 0.9f, eyesHalf: true);
        }

        // Its mouth (about a third of its width from the middle, on the side it faces) over the crumb
        float center = _pos.X + Width / 2;
        bool right = crumbX > center;
        float left = right ? crumbX - Width * 0.82f : crumbX - Width * 0.18f;
        (float minX, float maxX) = AddressRange(w);
        left = Math.Clamp(left, minX, maxX);
        if (Math.Abs(left - _pos.X) > 2)
        {
            Idle(BunnyPoseKind.Alert, 0.3f, 0.5f); // spots it
            RunTo(left, feet, Place.Address);
        }

        Enqueue(new Step { Kind = "face", Face = right });
        Idle(BunnyPoseKind.Sniff, 0.5f, 0.8f);
        Enqueue(new Step { Kind = "eat", Duration = 2.6f });
        Idle(BunnyPoseKind.Groom, 2, 3); // licks its paws after
        Idle(BunnyPoseKind.Sit, 1, 2);
    }

    /// <summary>Double-clicked: runs to the search box, dives into it and stays hidden for a while.</summary>
    private void HideInSearch(BunnyHabitat w)
    {
        if (w.Search.IsEmpty || _place != Place.Address)
        {
            return;
        }

        _step = null;
        _plan.Clear();
        _crumb = null;
        _purpose = Purpose.Hide;

        Rectangle search = Rel(w.Search, w);
        (float _, float maxX) = AddressRange(w);
        float onSearch = search.Left + Math.Min(search.Width * 0.3f, 40);
        Idle(BunnyPoseKind.Alert, 0.25f, 0.35f); // startled
        RunTo(maxX, AddressFeet(w), Place.Address, flee: true);
        Enqueue(new Step { Kind = "face", Face = true });
        Enqueue(new Step { Kind = "jump", To = new PointF(onSearch, search.Top + 1), ToPlace = Place.Search, Duration = 0.4f });
        Enqueue(new Step { Kind = "dive", ClipY = search.Top + search.Height * 0.55f, Duration = 0.5f });
        Enqueue(new Step { Kind = "wait", Duration = 10 + (float)_random.NextDouble() * 10 });

        // Peeks out, then climbs back onto the address bar
        Enqueue(new Step
        {
            Kind = "emerge",
            To = new PointF(onSearch, search.Top + 1),
            ToPlace = Place.Search,
            ClipY = search.Top + search.Height * 0.55f,
            Face = false,
            Duration = 1.2f
        });
        Idle(BunnyPoseKind.Alert, 1, 1.5f);
        Enqueue(new Step { Kind = "jump", To = new PointF(maxX, AddressFeet(w)), ToPlace = Place.Address, Duration = 0.5f });
    }

    private void UpdateIdleMotions(float dt)
    {
        _blink -= dt;
        _blinkIn -= dt;
        if (_blinkIn <= 0)
        {
            _blink = 0.14f;
            _blinkIn = 2.5f + (float)_random.NextDouble() * 4;
        }

        _twitch *= 0.8f;
        _twitchIn -= dt;
        if (_twitchIn <= 0)
        {
            _twitch = _random.NextDouble() < 0.5 ? -14 : 10;
            _twitchIn = 1.5f + (float)_random.NextDouble() * 5;
        }
    }

    public void Dispose()
    {
        _timer.Stop();
        _timer.Dispose();
        SetHook(false);
        _layer.Dispose();
        _crumbLayer.Dispose();
        _frame?.Dispose();
        _crumbFrame?.Dispose();
    }
}
