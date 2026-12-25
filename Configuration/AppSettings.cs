using System.Text.Json;
using System.Text.Json.Serialization;
using Explorer2.Interop;

namespace Explorer2.Configuration;

internal enum RightPanePathMode
{
    SameAsLeft,
    Home,
    Custom
}

internal sealed class AppSettings
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private static string SettingsDirectory => AppPaths.DataDirectory;

    private static string SettingsFilePath => Path.Combine(SettingsDirectory, "settings.json");

    // Settings location used before the app was renamed from ExplorerSplit to Explorer2.
    private static string LegacySettingsFilePath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ExplorerSplit", "settings.json");

    private static void MigrateLegacySettingsIfNeeded()
    {
        try
        {
            if (!AppPaths.IsDemo && !File.Exists(SettingsFilePath) && File.Exists(LegacySettingsFilePath))
            {
                Directory.CreateDirectory(SettingsDirectory);
                File.Copy(LegacySettingsFilePath, SettingsFilePath);
            }
        }
        catch
        {
            // Fall back to defaults if the legacy file cannot be copied
        }
    }

    public bool ShowTitleBarButton { get; set; } = true;

    public bool ReplaceDefaultExplorer { get; set; } = false;

    public bool DefaultStartInSplitMode { get; set; } = false;

    public bool EnforceGlobalDetailsAndNoGroup { get; set; } = false;

    internal static bool GlobalDetailsAndNoGroupEnabled { get; set; }

    public uint HotkeyModifiers { get; set; } = NativeMethods.MOD_CONTROL | NativeMethods.MOD_SHIFT;

    public Keys HotkeyKey { get; set; } = Keys.S;

    public RightPanePathMode DefaultRightPaneMode { get; set; } = RightPanePathMode.SameAsLeft;

    public string CustomRightPanePath { get; set; } = string.Empty;

    /// <summary>System (follow Windows), Light or Dark.</summary>
    public ThemeMode Theme { get; set; } = ThemeMode.System;

    /// <summary>A little bunny lives on each window's edge (optional, off by default).</summary>
    public bool BunnyCompanion { get; set; }

    /// <summary>
    /// A color theme's name (Pastel Pink, 80's, ...; see <see cref="ThemePalette.ColorThemes"/>), or
    /// null for File Explorer's Light / Dark look chosen by <see cref="Theme"/>.
    /// </summary>
    public string? ColorTheme { get; set; }

    /// <summary>
    /// The user's themes from the theme editor, as theme codes (see <see cref="ThemePalette.ToCode"/>);
    /// one with a built-in theme's name replaces that theme's colors. Kept in
    /// <see cref="ThemePalette"/>, so every AppSettings object shares them and a save from an older
    /// copy never loses one.
    /// </summary>
    public List<string>? CustomThemes
    {
        get => ThemePalette.CustomThemeCodes is { Count: > 0 } codes ? codes : null;
        set => ThemePalette.SetCustomThemes(value);
    }

    /// <summary>
    /// The navigation pane shows Explorer2's Favorites (with groups) instead of the Quick access
    /// pins. Read when a window opens, so a change applies to new windows.
    /// </summary>
    public bool FavoritesSection { get; set; } = true;

    internal static bool FavoritesSectionEnabled { get; set; } = FavoritesOverride ?? true;

    /// <summary>EXPLORER2_FAVORITES=0|1 overrides the setting (for testing, like EXPLORER2_THEME).</summary>
    private static bool? FavoritesOverride => Environment.GetEnvironmentVariable("EXPLORER2_FAVORITES") switch
    {
        "0" => false,
        "1" => true,
        _ => null
    };

    /// <summary>
    /// F5 Copy / F6 Move ask for the destination first (off: they go straight to the other pane's
    /// folder). Shared by every AppSettings object, so the dialog's "Don't ask" and the tray menu
    /// never overwrite each other.
    /// </summary>
    public bool AskBeforeCopyMove
    {
        get => _askBeforeCopyMove;
        set => _askBeforeCopyMove = value;
    }

    private static bool _askBeforeCopyMove = true;

    /// <summary>
    /// Order of the navigation pane's top rows (ids from <see cref="Core.TopSection"/>; null = the
    /// default order). Shared by every AppSettings object, like <see cref="AskBeforeCopyMove"/>.
    /// </summary>
    public List<string>? TopSectionOrder
    {
        get => StoredTopSectionOrder;
        set => StoredTopSectionOrder = value;
    }

    /// <summary>Top rows turned off in the tray menu's "Navigation Pane Top Section..." dialog.</summary>
    public List<string>? TopSectionHidden
    {
        get => StoredTopSectionHidden;
        set => StoredTopSectionHidden = value;
    }

    /// <summary>
    /// Width of the preview pane, set by dragging its left edge. Shared by every AppSettings object,
    /// like <see cref="AskBeforeCopyMove"/>, so a save from an older copy never undoes a drag.
    /// </summary>
    public int PreviewPaneWidth
    {
        get => _previewPaneWidth;
        set => _previewPaneWidth = value;
    }

    private static int _previewPaneWidth = 290;

    /// <summary>
    /// The guided tour was started on the first run (a settings file from before the tour, without
    /// this value, reads as true). Only a new user's first run gets false, from <see cref="Load"/>
    /// (see <see cref="IsNewUser"/>).
    /// </summary>
    public bool TourOffered { get; set; } = true;

    /// <summary>
    /// Explorer2 comes to the front when an app shows a Windows Open / Save / Select-folder dialog;
    /// OK in Explorer2 hands the folder or file to the dialog (see <see cref="UI.DialogPicker"/>).
    /// Off by default: Ctrl+E in the dialog does it on demand.
    /// </summary>
    public bool UseForFileDialogs { get; set; }

    /// <summary>
    /// Apps (exe names, e.g. "notepad.exe") whose dialogs stay normal: Explorer2 only comes for them
    /// on Ctrl+E in the dialog.
    /// </summary>
    public List<string> FileDialogExcludedApps { get; set; } = [];

    /// <summary>
    /// The folder the My Documents row opens, chosen with its "Change location..." (null = the
    /// default, see <see cref="Core.TopSection.DefaultMyDocumentsFolder"/>). Shared like <see cref="TopSectionOrder"/>.
    /// </summary>
    public string? MyDocumentsFolder
    {
        get => StoredMyDocumentsFolder;
        set => StoredMyDocumentsFolder = value;
    }

    internal static string? StoredMyDocumentsFolder { get; private set; }

    internal static List<string>? StoredTopSectionOrder { get; private set; }

    internal static List<string>? StoredTopSectionHidden { get; private set; }

    public static AppSettings Load()
    {
        MigrateLegacySettingsIfNeeded();

        try
        {
            if (File.Exists(SettingsFilePath))
            {
                string json = File.ReadAllText(SettingsFilePath);
                AppSettings? loaded = JsonSerializer.Deserialize<AppSettings>(json, SerializerOptions);
                if (loaded is not null)
                {
                    if (loaded.HotkeyKey == Keys.None)
                    {
                        loaded.HotkeyKey = Keys.S;
                    }

                    if (loaded.HotkeyModifiers == 0)
                    {
                        loaded.HotkeyModifiers = NativeMethods.MOD_CONTROL | NativeMethods.MOD_SHIFT;
                    }

                    GlobalDetailsAndNoGroupEnabled = loaded.EnforceGlobalDetailsAndNoGroup;
                    FavoritesSectionEnabled = FavoritesOverride ?? loaded.FavoritesSection;
                    return loaded;
                }
            }
        }
        catch
        {
            // Fall back to defaults on corrupt or unreadable config
        }

        AppSettings defaults = new();
        GlobalDetailsAndNoGroupEnabled = defaults.EnforceGlobalDetailsAndNoGroup;
        defaults.TourOffered = !IsNewUser();
        return defaults;
    }

    /// <summary>
    /// Explorer2 never ran for this user: its data folder is missing or empty. (A missing
    /// settings.json alone isn't enough: it is written only when a setting changes, while the
    /// Favorites and the folder history are written from the first run.)
    /// </summary>
    private static bool IsNewUser()
    {
        try
        {
            return !Directory.Exists(SettingsDirectory) || !Directory.EnumerateFileSystemEntries(SettingsDirectory).Any();
        }
        catch
        {
            return false;
        }
    }

    public void Save()
    {
        GlobalDetailsAndNoGroupEnabled = EnforceGlobalDetailsAndNoGroup;
        FavoritesSectionEnabled = FavoritesOverride ?? FavoritesSection;
        try
        {
            Directory.CreateDirectory(SettingsDirectory);
            string json = JsonSerializer.Serialize(this, SerializerOptions);
            File.WriteAllText(SettingsFilePath, json);
        }
        catch
        {
            // Ignore write failures
        }
    }

    public static void SetGlobalDetailsAndNoGroup(bool enabled)
    {
        AppSettings settings = Load();
        settings.EnforceGlobalDetailsAndNoGroup = enabled;
        settings.Save();
    }

    public string FormatHotkey() => FormatHotkey(HotkeyModifiers, HotkeyKey);

    public static string FormatHotkey(uint modifiers, Keys key)
    {
        List<string> parts = new();
        if ((modifiers & NativeMethods.MOD_CONTROL) != 0) parts.Add("Ctrl");
        if ((modifiers & NativeMethods.MOD_ALT) != 0) parts.Add("Alt");
        if ((modifiers & NativeMethods.MOD_SHIFT) != 0) parts.Add("Shift");
        if ((modifiers & NativeMethods.MOD_WIN) != 0) parts.Add("Win");
        parts.Add(FormatKeyName(key));
        return string.Join("+", parts);
    }

    private static string FormatKeyName(Keys key)
    {
        if (key >= Keys.D0 && key <= Keys.D9)
        {
            return ((char)('0' + (key - Keys.D0))).ToString();
        }

        return key.ToString();
    }
}
