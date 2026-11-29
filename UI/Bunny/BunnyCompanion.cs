namespace Explorer2.UI.Bunny;

/// <summary>
/// A small bunny that lives on an Explorer2 window's edge (Preferences > Bunny Companion). It sits
/// on top of the title bar, or along the bottom when there's no room above (a maximized window).
/// It hops about, grooms, sniffs and naps; sometimes it notices the mouse (stands up, runs off, or
/// turns to look) and sometimes it ignores it. It is a click-through layered window owned by the
/// Explorer2 window, so it never takes a click or the focus and hides with the window.
/// </summary>
internal sealed class BunnyCompanion : IDisposable
{
    private enum Activity
    {
        Sit,
        Hops,
        Groom,
        Sniff,
        Alert,
        Flee,
        Sleep,
        Wake
    }

    private const int TickMs = 50;
    private const float HopSeconds = 0.42f;
    private const float FleeHopSeconds = 0.28f;
    private const float PauseSeconds = 0.18f;

    private readonly Form _host;
    private readonly TourLayer _layer = new(topMost: false);
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = TickMs };
    private readonly Random _random = new();
    private Bitmap? _frame;

    private Activity _activity = Activity.Sit;
    private float _time;          // seconds in the current activity
    private float _duration;      // seconds the activity lasts
    private float _x = -1;        // left of the bunny, in window coordinates (logical px)
    private bool _facingRight = true;
    private int _hopsLeft;
    private float _hopDirection = 1;
    private Activity _afterAlert = Activity.Sit;

    private bool _attentive = true;     // notices the mouse at the moment
    private float _attentionLeft = 10;  // seconds until it changes its mind
    private float _reactionCooldown;
    private Point _lastCursor = Cursor.Position;
    private float _sinceSleep;

    private float _blinkIn = 3;
    private float _blink;
    private float _twitch;
    private float _twitchIn = 2;
    private float _clock;

    public BunnyCompanion(Form host)
    {
        _host = host;
        _layer.Owner = host;
        _timer.Tick += (_, _) => Tick();
        StartSit();
        _timer.Start();
    }

    private float Scale => _host.DeviceDpi / 96f;

    private void Tick()
    {
        if (_host.IsDisposed || !_host.Visible || _host.WindowState == FormWindowState.Minimized)
        {
            if (_layer.Visible)
            {
                _layer.Hide();
            }

            return;
        }

        const float dt = TickMs / 1000f;
        _clock += dt;
        _time += dt;
        _sinceSleep += dt;
        UpdateIdleMotions(dt);
        UpdateAttention(dt);

        (int minX, int maxX) = Track();
        if (_x < 0)
        {
            _x = minX + (float)_random.NextDouble() * Math.Max(1, maxX - minX);
        }

        BunnyPose pose = Advance(dt, minX, maxX);
        _x = Math.Clamp(_x, minX, Math.Max(minX, maxX));
        Present(pose);
    }

    // ---- where it walks ---------------------------------------------------------------------

    /// <summary>True while it walks on top of the window, false along the bottom edge.</summary>
    private bool OnTop
    {
        get
        {
            Rectangle work = Screen.FromControl(_host).WorkingArea;
            return _host.WindowState != FormWindowState.Maximized &&
                   _host.Top - work.Top >= BunnyArt.CanvasSize * Scale;
        }
    }

    /// <summary>The range of <see cref="_x"/> (logical px from the window's left).</summary>
    private (int Min, int Max) Track()
    {
        int width = (int)(_host.Width / Scale);
        return (16, Math.Max(16, width - BunnyArt.CanvasSize - 16));
    }

    private void Present(BunnyPose pose)
    {
        float scale = Scale;
        int size = (int)Math.Ceiling(BunnyArt.CanvasSize * scale);
        if (_frame is null || _frame.Width != size)
        {
            _frame?.Dispose();
            _frame = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        }

        using (Graphics g = Graphics.FromImage(_frame))
        {
            g.Clear(Color.Transparent);
            g.ScaleTransform(scale, scale);
            BunnyArt.Draw(g, pose);
        }

        int left = _host.Left + (int)(_x * scale);
        // Feet on the window's top edge, or just above its bottom edge (on the status bar)
        int top = OnTop ? _host.Top - size + (int)(2 * scale) : _host.Bottom - size - (int)(2 * scale);
        _layer.Present(_frame, new Point(left, top));
    }

    // ---- behavior ---------------------------------------------------------------------------

    private BunnyPose Advance(float dt, int minX, int maxX)
    {
        switch (_activity)
        {
            case Activity.Hops:
            case Activity.Flee:
            {
                bool flee = _activity == Activity.Flee;
                float hop = flee ? FleeHopSeconds : HopSeconds;
                float cycle = hop + (flee ? 0.05f : PauseSeconds);
                float t = _time % cycle;
                float distance = (flee ? 26 : 17) * dt / hop;

                if (_time >= cycle * _hopsLeft)
                {
                    StartSit();
                    return SitPose();
                }

                if (t < hop)
                {
                    // Turn around at the ends of the track
                    if ((_hopDirection > 0 && _x + distance > maxX) || (_hopDirection < 0 && _x - distance < minX))
                    {
                        _hopDirection = -_hopDirection;
                    }

                    _facingRight = _hopDirection > 0;
                    _x += distance * _hopDirection;
                    float p = t / hop;
                    return new BunnyPose(BunnyPoseKind.Hop, _facingRight,
                        Lift: (float)Math.Sin(p * Math.PI) * (flee ? 7 : 9),
                        Stretch: (float)Math.Sin(p * Math.PI),
                        EarTilt: -6);
                }

                return SitPose();
            }

            case Activity.Groom:
                if (_time >= _duration)
                {
                    StartSit();
                }

                return new BunnyPose(BunnyPoseKind.Groom, _facingRight,
                    HeadBob: (float)Math.Abs(Math.Sin(_clock * 7)) * 1.5f,
                    PawLift: (float)Math.Abs(Math.Sin(_clock * 7)),
                    EyesClosed: _time % 1.6f < 0.8f,
                    EarTilt: _twitch);

            case Activity.Sniff:
                if (_time >= _duration)
                {
                    StartSit();
                }

                return new BunnyPose(BunnyPoseKind.Sniff, _facingRight,
                    NoseUp: (int)(_clock * 12) % 2 == 0,
                    HeadBob: (float)Math.Sin(_clock * 3) * 0.8f,
                    EarTilt: _twitch,
                    EyesClosed: _blink > 0);

            case Activity.Alert:
                if (_time >= _duration)
                {
                    if (_afterAlert == Activity.Flee)
                    {
                        StartHops(flee: true, AwayFromCursor());
                    }
                    else
                    {
                        StartSit();
                    }
                }

                return new BunnyPose(BunnyPoseKind.Alert, _facingRight, NoseUp: (int)(_clock * 10) % 2 == 0);

            case Activity.Sleep:
                if (_time >= _duration)
                {
                    StartWake();
                }

                return new BunnyPose(BunnyPoseKind.Sleep, _facingRight, ZPhase: _clock / 1.8f % 1f);

            case Activity.Wake:
                if (_time >= _duration)
                {
                    StartSit();
                }

                // A stretch: up on the hind legs, eyes still sleepy
                return new BunnyPose(BunnyPoseKind.Alert, _facingRight, EyesClosed: _time < _duration * 0.6f);

            default:
                if (_time >= _duration)
                {
                    ChooseNext(minX, maxX);
                }

                return SitPose();
        }
    }

    private BunnyPose SitPose() => new(BunnyPoseKind.Sit, _facingRight,
        EarTilt: _twitch,
        EyesClosed: _blink > 0,
        NoseUp: (int)(_clock * 6) % 4 == 0);

    private void ChooseNext(int minX, int maxX)
    {
        double roll = _random.NextDouble();
        // Awake for at least 45 s after a nap, then sleepier the longer it has been up
        double sleepChance = _sinceSleep < 45 ? 0 : Math.Min(0.35, 0.03 + (_sinceSleep - 45) / 500);

        if (roll < sleepChance)
        {
            StartSleep();
        }
        else if (roll < sleepChance + 0.45)
        {
            // Mostly hop toward the roomier side
            float room = (_x - minX) / Math.Max(1, maxX - minX);
            float direction = _random.NextDouble() < room ? -1 : 1;
            StartHops(flee: false, direction);
        }
        else if (roll < sleepChance + 0.6)
        {
            Start(Activity.Groom, 2 + (float)_random.NextDouble() * 2.5f);
        }
        else if (roll < sleepChance + 0.75)
        {
            Start(Activity.Sniff, 1.5f + (float)_random.NextDouble() * 2);
        }
        else if (roll < sleepChance + 0.82)
        {
            _afterAlert = Activity.Sit;
            Start(Activity.Alert, 1 + (float)_random.NextDouble() * 1.5f);
        }
        else
        {
            StartSit();
        }
    }

    private void Start(Activity activity, float duration)
    {
        _activity = activity;
        _time = 0;
        _duration = duration;
    }

    private void StartSit()
    {
        if (_random.NextDouble() < 0.25)
        {
            _facingRight = !_facingRight; // looks the other way now and then
        }

        Start(Activity.Sit, 1.5f + (float)_random.NextDouble() * 4.5f);
    }

    private void StartHops(bool flee, float direction)
    {
        _hopDirection = direction;
        _facingRight = direction > 0;
        _hopsLeft = flee ? 3 + _random.Next(3) : 1 + _random.Next(5);
        Start(flee ? Activity.Flee : Activity.Hops, 0);
    }

    private void StartSleep()
    {
        _sinceSleep = 0;
        Start(Activity.Sleep, 15 + (float)_random.NextDouble() * 35);
    }

    private void StartWake() => Start(Activity.Wake, 1.4f);

    // ---- the mouse ---------------------------------------------------------------------------

    private void UpdateAttention(float dt)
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
        if (!_attentive || !moved || _reactionCooldown > 0)
        {
            return;
        }

        float scale = Scale;
        PointF center = BunnyCenter();
        double distance = Math.Sqrt(Math.Pow(cursor.X - center.X, 2) + Math.Pow(cursor.Y - center.Y, 2)) / scale;

        if (distance < 130)
        {
            React();
            _reactionCooldown = 4;
        }
        else if (distance < 320 && _activity == Activity.Sit && _random.NextDouble() < 0.05)
        {
            _facingRight = cursor.X > center.X; // turns to look
        }
    }

    private void React()
    {
        if (_activity == Activity.Sleep)
        {
            if (_random.NextDouble() < 0.3)
            {
                StartWake(); // otherwise sleeps right through it
            }

            return;
        }

        if (_activity is Activity.Flee or Activity.Wake)
        {
            return;
        }

        double roll = _random.NextDouble();
        _facingRight = Cursor.Position.X > BunnyCenter().X;
        if (roll < 0.45)
        {
            _afterAlert = Activity.Flee; // freeze, then run
            Start(Activity.Alert, 0.5f);
        }
        else if (roll < 0.75)
        {
            _afterAlert = Activity.Sit; // stands up and stares
            Start(Activity.Alert, 1.2f + (float)_random.NextDouble());
        }
        else
        {
            Start(Activity.Sniff, 1.5f); // curious
        }
    }

    private float AwayFromCursor() => Cursor.Position.X > BunnyCenter().X ? -1 : 1;

    private PointF BunnyCenter()
    {
        float scale = Scale;
        float size = BunnyArt.CanvasSize * scale;
        float top = OnTop ? _host.Top - size : _host.Bottom - size;
        return new PointF(_host.Left + _x * scale + size / 2, top + size * 0.65f);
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
