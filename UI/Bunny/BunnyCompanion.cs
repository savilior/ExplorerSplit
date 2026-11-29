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
/// <item>Its attention comes and goes: when it's paying attention and the mouse comes close it
/// freezes and runs off, stands and stares, or sniffs curiously; asleep, it mostly sleeps on.</item>
/// </list>
/// It is a click-through layered window owned by the Explorer2 window, so it never takes a click or
/// the focus, and hides with the window. Positions are kept relative to the window's top-left
/// corner, so it travels with the window.
/// </summary>
internal sealed class BunnyCompanion : IDisposable
{
    /// <summary>The bunny's size relative to its 64 px drawing canvas.</summary>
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

    private bool _attentive = true;
    private float _attentionLeft = 10;
    private float _reactionCooldown;
    private Point _lastCursor = Cursor.Position;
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
            return;
        }

        BunnyHabitat world = _habitat();
        if (world.Address.IsEmpty)
        {
            HideLayer();
            return;
        }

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

        UpdateAttention(dt, world);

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
        }

        _layer.Present(_frame, new Point(window.X + (int)_pos.X, window.Y + (int)top));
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

    private void UpdateAttention(float dt, BunnyHabitat w)
    {
        _reactionCooldown -= dt;
        _attentionLeft -= dt;
        if (_attentionLeft <= 0)
        {
            _attentive = _random.NextDouble() < 0.6;
            _attentionLeft = 8 + (float)_random.NextDouble() * 14;
        }

        Point cursor = Cursor.Position;
        bool moved = Math.Abs(cursor.X - _lastCursor.X) + Math.Abs(cursor.Y - _lastCursor.Y) > 4;
        _lastCursor = cursor;

        // Only while at home on the address bar, between other things (not mid-trip)
        if (!_attentive || !moved || _reactionCooldown > 0 || _place != Place.Address || _plan.Count > 0 ||
            _step is not { Kind: "idle" or "wake" })
        {
            return;
        }

        float k = K;
        float cx = w.Window.X + _pos.X + BunnyArt.CanvasSize * k / 2;
        float cy = w.Window.Y + _pos.Y - 20 * k;
        double distance = Math.Sqrt(Math.Pow(cursor.X - cx, 2) + Math.Pow(cursor.Y - cy, 2)) / (_host.DeviceDpi / 96f);
        if (distance > 120)
        {
            if (distance < 320 && _step.Pose == BunnyPoseKind.Sit && _random.NextDouble() < 0.05)
            {
                _facingRight = cursor.X > cx; // turns to look
            }

            return;
        }

        _reactionCooldown = 4;
        if (_step.Pose == BunnyPoseKind.Sleep && _random.NextDouble() > 0.3)
        {
            return; // sleeps right through it
        }

        _step = null;
        _plan.Clear();
        _facingRight = cursor.X > cx;
        double roll = _random.NextDouble();
        if (roll < 0.45)
        {
            // Freezes, then runs off away from the mouse
            (float minX, float maxX) = AddressRange(w);
            float away = cursor.X > cx ? -1 : 1;
            float target = Math.Clamp(_pos.X + away * 110 * k, minX, maxX);
            Idle(BunnyPoseKind.Alert, 0.4f, 0.6f);
            RunTo(target, AddressFeet(w), Place.Address, flee: true);
            Idle(BunnyPoseKind.Alert, 0.8f, 1.5f);
        }
        else if (roll < 0.75)
        {
            Idle(BunnyPoseKind.Alert, 1.2f, 2.2f); // stands up and stares
        }
        else
        {
            Idle(BunnyPoseKind.Sniff, 1.2f, 2); // curious
        }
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
        _layer.Dispose();
        _frame?.Dispose();
    }
}
