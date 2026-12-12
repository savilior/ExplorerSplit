namespace Explorer2.Configuration;

/// <summary>
/// The colors of Explorer2's own parts (title bar and tabs, command bar, address bar, pane strips,
/// status bar, menus). The file list and the navigation tree are Windows' shell views, which only
/// draw light or dark, so each palette also says which of the two they use (<see cref="IsDark"/>).
/// Light and Dark are File Explorer's look; the color themes are an optional extra
/// (Preferences > Theme), chosen with <see cref="AppSettings.ColorTheme"/>.
/// </summary>
internal sealed record ThemePalette
{
    public required string Name { get; init; }
    public required bool IsDark { get; init; }

    public required Color TitleBar { get; init; }
    public required Color TabHover { get; init; }
    public required Color InactiveTab { get; init; }
    public required Color TabCloseHover { get; init; }
    public required Color Surface { get; init; }
    public required Color CommandBar { get; init; }
    public required Color Control { get; init; }
    public required Color ControlHover { get; init; }
    public required Color Text { get; init; }
    public required Color MutedText { get; init; }
    public required Color Border { get; init; }
    public required Color Accent { get; init; }
    public required Color ToggleOn { get; init; }
    public required Color ToggleOnBorder { get; init; }

    public required Color MenuBack { get; init; }
    public required Color MenuBorder { get; init; }
    public required Color MenuHover { get; init; }
    public required Color MenuText { get; init; }
    public required Color MenuDisabledText { get; init; }
    public required Color MenuSeparator { get; init; }
    public required Color MenuIconAccent { get; init; }

    /// <summary>The pattern drawn into the title bar (<see cref="UI.TitleOrnament.Names"/>), or null.</summary>
    public string? Ornament { get; init; }

    /// <summary>A color theme replaces File Explorer's look (not Light or Dark).</summary>
    public bool IsColorTheme => this != Light && this != Dark;

    /// <summary>The six colors a theme is made from (the theme editor's swatches).</summary>
    public ThemeKeys Keys => new(TitleBar, Surface, CommandBar, Control, Text, Accent);

    public static readonly ThemePalette Light = new()
    {
        Name = "Light",
        IsDark = false,
        TitleBar = Color.FromArgb(224, 224, 231),
        TabHover = Color.FromArgb(234, 234, 240),
        InactiveTab = Color.FromArgb(236, 236, 241),
        TabCloseHover = Color.FromArgb(208, 208, 216),
        Surface = Color.FromArgb(243, 243, 246),
        CommandBar = Color.FromArgb(248, 248, 251),
        Control = Color.FromArgb(255, 255, 255),
        ControlHover = Color.FromArgb(230, 230, 236),
        Text = Color.FromArgb(22, 22, 26),
        MutedText = Color.FromArgb(100, 100, 110),
        Border = Color.FromArgb(212, 212, 218),
        Accent = Color.FromArgb(0, 120, 212),
        ToggleOn = Color.FromArgb(217, 236, 255),
        ToggleOnBorder = Color.FromArgb(120, 178, 232),
        MenuBack = Color.FromArgb(249, 249, 252),
        MenuBorder = Color.FromArgb(216, 216, 224),
        MenuHover = Color.FromArgb(232, 232, 239),
        MenuText = Color.FromArgb(24, 24, 28),
        MenuDisabledText = Color.FromArgb(145, 145, 155),
        MenuSeparator = Color.FromArgb(224, 224, 230),
        MenuIconAccent = Color.FromArgb(0, 103, 192)
    };

    public static readonly ThemePalette Dark = new()
    {
        Name = "Dark",
        IsDark = true,
        TitleBar = Color.FromArgb(26, 26, 30),
        TabHover = Color.FromArgb(34, 34, 40),
        InactiveTab = Color.FromArgb(34, 34, 39),
        TabCloseHover = Color.FromArgb(65, 65, 72),
        Surface = Color.FromArgb(40, 40, 46),
        CommandBar = Color.FromArgb(32, 32, 36),
        Control = Color.FromArgb(28, 28, 32),
        ControlHover = Color.FromArgb(54, 54, 62),
        Text = Color.FromArgb(244, 244, 248),
        MutedText = Color.FromArgb(164, 164, 174),
        Border = Color.FromArgb(58, 58, 66),
        Accent = Color.FromArgb(0, 120, 212),
        ToggleOn = Color.FromArgb(26, 62, 98),
        ToggleOnBorder = Color.FromArgb(72, 148, 224),
        MenuBack = Color.FromArgb(44, 44, 50),
        MenuBorder = Color.FromArgb(68, 68, 76),
        MenuHover = Color.FromArgb(62, 62, 70),
        MenuText = Color.FromArgb(244, 244, 248),
        MenuDisabledText = Color.FromArgb(130, 130, 140),
        MenuSeparator = Color.FromArgb(62, 62, 70),
        MenuIconAccent = Color.FromArgb(96, 205, 255)
    };

    /// <summary>The color themes that ship with Explorer2, in menu order, as shipped.</summary>
    public static readonly IReadOnlyList<ThemePalette> BuiltInColorThemes =
    [
        Make("Pastel Pink", false, titleBar: (246, 196, 218), surface: (252, 226, 237), commandBar: (255, 239, 246),
            control: (255, 250, 252), text: (92, 38, 62), accent: (222, 86, 146), ornament: "Floral"),
        Make("Pastel Pistachio", false, titleBar: (192, 222, 170), surface: (222, 239, 209), commandBar: (236, 247, 228),
            control: (250, 254, 246), text: (38, 66, 30), accent: (92, 150, 54), ornament: "Leaves"),
        Make("Pastel Banana", false, titleBar: (249, 224, 120), surface: (255, 241, 182), commandBar: (255, 249, 216),
            control: (255, 253, 240), text: (84, 64, 8), accent: (206, 142, 0)),
        Make("Pastel Lavender", false, titleBar: (210, 198, 240), surface: (231, 224, 249), commandBar: (243, 239, 253),
            control: (252, 250, 255), text: (54, 40, 92), accent: (126, 92, 214)),
        // Each band its own pastel: pink title bar, banana address row and status bar, mint command bar
        Make("Pastel Mix", false, titleBar: (247, 194, 216), surface: (255, 240, 178), commandBar: (212, 240, 214),
            control: (255, 253, 247), text: (88, 44, 74), accent: (236, 110, 128)),
        Make("Slick", true, titleBar: (10, 22, 27), surface: (20, 40, 47), commandBar: (15, 31, 37),
            control: (6, 15, 18), text: (214, 242, 240), accent: (0, 224, 190)),
        Make("80's", true, titleBar: (0, 0, 128), surface: (0, 0, 170), commandBar: (0, 0, 148),
            control: (0, 0, 102), text: (255, 255, 85), accent: (85, 255, 255)),
        Make("Space", true, titleBar: (7, 8, 26), surface: (20, 20, 52), commandBar: (13, 13, 38),
            control: (4, 4, 16), text: (222, 226, 255), accent: (156, 124, 255), ornament: "Stars"),
        Make("Green Screen", true, titleBar: (0, 0, 0), surface: (6, 22, 8), commandBar: (3, 13, 4),
            control: (0, 0, 0), text: (90, 255, 120), accent: (0, 210, 90)),
        Make("Sepia", false, titleBar: (220, 202, 170), surface: (237, 225, 203), commandBar: (246, 238, 222),
            control: (252, 248, 240), text: (72, 50, 28), accent: (152, 94, 40), ornament: "Greek Key")
    ];

    private static List<string> _customCodes = new();
    private static IReadOnlyList<ThemePalette> _colorThemes = BuiltInColorThemes;

    /// <summary>
    /// The color themes in menu order: the built-in ones (with the user's changes, if any), then
    /// the user's own from the theme editor.
    /// </summary>
    public static IReadOnlyList<ThemePalette> ColorThemes => _colorThemes;

    /// <summary>
    /// The user's themes as theme codes (<see cref="ToCode"/>), stored in the settings. A code with
    /// a built-in theme's name replaces that theme's colors.
    /// </summary>
    public static List<string> CustomThemeCodes => _customCodes.ToList();

    public static void SetCustomThemes(IEnumerable<string>? codes)
    {
        var custom = new List<ThemePalette>();
        _customCodes = new List<string>();
        foreach (string code in codes ?? [])
        {
            if (TryParseCode(code, out ThemePalette? palette) && custom.All(c => c.Name != palette.Name))
            {
                custom.Add(palette);
                _customCodes.Add(palette.ToCode());
            }
        }

        _colorThemes = BuiltInColorThemes
            .Select(b => custom.FirstOrDefault(c => c.Name == b.Name) ?? b)
            .Concat(custom.Where(c => !IsBuiltInName(c.Name)))
            .ToList();
    }

    public static bool IsBuiltInName(string name) => BuiltInColorThemes.Any(t => t.Name == name);

    /// <summary>A built-in theme whose colors the user changed.</summary>
    public static bool IsOverridden(string name) =>
        IsBuiltInName(name) && Find(name) is { } current && current != BuiltInColorThemes.First(t => t.Name == name);

    /// <summary>A theme from its six colors and title bar ornament; the in-between shades are mixed from them.</summary>
    public static ThemePalette FromKeys(string name, bool isDark, ThemeKeys k, string? ornament = null) =>
        Make(name, isDark, Tuple(k.TitleBar), Tuple(k.Surface), Tuple(k.CommandBar), Tuple(k.Control), Tuple(k.Text), Tuple(k.Accent), ornament);

    private static (int, int, int) Tuple(Color c) => (c.R, c.G, c.B);

    // ---- theme codes: one line to copy, paste and store --------------------------------------

    private const string CodePrefix = "Explorer2Theme:1;";

    /// <summary>
    /// The theme as one line of text, e.g.
    /// <c>Explorer2Theme:1;My Theme;dark;0A161B,14282F,0F1F25,060F12,D6F2F0,00E0BE;Stars</c>
    /// (title bar, address row, command bar, boxes, text, accent; then the ornament, if any).
    /// </summary>
    public string ToCode()
    {
        ThemeKeys k = Keys;
        string colors = string.Join(",", new[] { k.TitleBar, k.Surface, k.CommandBar, k.Control, k.Text, k.Accent }
            .Select(c => $"{c.R:X2}{c.G:X2}{c.B:X2}"));
        string ornament = Ornament is null ? "" : $";{Ornament}";
        return $"{CodePrefix}{Name};{(IsDark ? "dark" : "light")};{colors}{ornament}";
    }

    /// <summary>Reads a theme code, also from inside other text (a pasted chat message).</summary>
    public static bool TryParseCode(string? text, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out ThemePalette? palette)
    {
        palette = null;
        int start = text?.IndexOf(CodePrefix, StringComparison.OrdinalIgnoreCase) ?? -1;
        if (start < 0)
        {
            return false;
        }

        string line = text![(start + CodePrefix.Length)..].Split('\r', '\n')[0].Trim();
        string[] parts = line.Split(';');
        if (parts.Length < 3 || !IsValidName(parts[0].Trim()))
        {
            return false;
        }

        bool? isDark = parts[1].Trim().ToLowerInvariant() switch { "dark" => true, "light" => false, _ => null };
        string[] hex = parts[2].Split(',').Select(h => h.Trim().TrimStart('#')).ToArray();
        if (isDark is null || hex.Length != 6)
        {
            return false;
        }

        var colors = new Color[6];
        for (int i = 0; i < 6; i++)
        {
            if (hex[i].Length != 6 || !int.TryParse(hex[i], System.Globalization.NumberStyles.HexNumber, null, out int rgb))
            {
                return false;
            }

            colors[i] = Color.FromArgb((rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255);
        }

        // The ornament is optional (codes from before it existed have none); an unknown one is dropped
        string? ornament = parts.Length > 3 ? UI.TitleOrnament.Normalize(parts[3].Trim()) : null;
        palette = FromKeys(parts[0].Trim(), isDark.Value,
            new ThemeKeys(colors[0], colors[1], colors[2], colors[3], colors[4], colors[5]), ornament);
        return true;
    }

    /// <summary>A name for a user's theme: not empty, one line, no ';', and not Light or Dark.</summary>
    public static bool IsValidName(string name) =>
        name.Length is > 0 and <= 40 && name.IndexOfAny([';', '\r', '\n']) < 0 &&
        !name.Equals(Light.Name, StringComparison.OrdinalIgnoreCase) &&
        !name.Equals(Dark.Name, StringComparison.OrdinalIgnoreCase);

    /// <summary>The palette for the current theme (Light or Dark when no color theme is chosen).</summary>
    public static ThemePalette Current =>
        Find(AppTheme.ColorTheme) ?? (AppTheme.IsDark ? Dark : Light);

    /// <summary>
    /// The palette for a window drawn light or dark: the color theme when it matches
    /// <paramref name="isDark"/>, otherwise Light or Dark.
    /// </summary>
    public static ThemePalette For(bool isDark) =>
        Current is { } current && current.IsDark == isDark ? current : (isDark ? Dark : Light);

    public static ThemePalette? Find(string? name) =>
        string.IsNullOrEmpty(name) ? null : ColorThemes.FirstOrDefault(t => t.Name == name);

    /// <summary>A color theme from its main colors; the in-between shades are mixed from them.</summary>
    private static ThemePalette Make(
        string name,
        bool isDark,
        (int R, int G, int B) titleBar,
        (int R, int G, int B) surface,
        (int R, int G, int B) commandBar,
        (int R, int G, int B) control,
        (int R, int G, int B) text,
        (int R, int G, int B) accent,
        string? ornament = null)
    {
        Color tb = Rgb(titleBar), sf = Rgb(surface), cb = Rgb(commandBar), ct = Rgb(control), tx = Rgb(text), ac = Rgb(accent);
        Color menu = Mix(cb, ct, 0.4);
        return new ThemePalette
        {
            Name = name,
            IsDark = isDark,
            TitleBar = tb,
            TabHover = Mix(tb, sf, 0.5),
            InactiveTab = Mix(tb, sf, 0.65),
            TabCloseHover = Mix(tb, tx, 0.2),
            Surface = sf,
            CommandBar = cb,
            Control = ct,
            ControlHover = Mix(sf, tx, 0.12),
            Text = tx,
            MutedText = Mix(tx, sf, 0.35),
            Border = Mix(sf, tx, 0.22),
            Accent = ac,
            ToggleOn = Mix(ct, ac, 0.28),
            ToggleOnBorder = Mix(ct, ac, 0.75),
            MenuBack = menu,
            MenuBorder = Mix(menu, tx, 0.22),
            MenuHover = Mix(menu, tx, 0.1),
            MenuText = tx,
            MenuDisabledText = Mix(tx, menu, 0.5),
            MenuSeparator = Mix(menu, tx, 0.14),
            MenuIconAccent = ac,
            Ornament = UI.TitleOrnament.Normalize(ornament)
        };
    }

    private static Color Rgb((int R, int G, int B) c) => Color.FromArgb(c.R, c.G, c.B);

    /// <summary>Mixes <paramref name="amount"/> (0..1) of <paramref name="b"/> into <paramref name="a"/>.</summary>
    public static Color Mix(Color a, Color b, double amount) => Color.FromArgb(
        (int)Math.Round(a.R + (b.R - a.R) * amount),
        (int)Math.Round(a.G + (b.G - a.G) * amount),
        (int)Math.Round(a.B + (b.B - a.B) * amount));
}

/// <summary>
/// The six colors a theme is made from: title bar and tabs, address row and status bar (and the
/// selected tab), command bar, boxes (address and search), text, and accent.
/// </summary>
internal readonly record struct ThemeKeys(Color TitleBar, Color Surface, Color CommandBar, Color Control, Color Text, Color Accent);
