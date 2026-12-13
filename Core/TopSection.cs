using Explorer2.Configuration;

namespace Explorer2.Core;

/// <summary>
/// The fixed rows at the top of the navigation pane, above the Favorites list: Home, Gallery, Recycle
/// Bin, Desktop, Downloads and Documents. Each can be hidden (tray menu, "Navigation Pane Top
/// Section...") and the shown rows are reordered by dragging them. Order and hidden rows are kept in
/// settings.json; a change raises <see cref="Changed"/> in every window of this process.
/// </summary>
internal static class TopSection
{
    public const string GalleryPath = "::{e88865ea-0e1c-4e20-9aa6-edcd0212c87c}";

    /// <summary>The shell's Documents junction, used only for the My Documents row's icon.</summary>
    private const string DocumentsIconPath = "::{450D8FBA-AD25-11D0-98A8-0800361B1103}";

    /// <summary>
    /// One row. <see cref="AcceptsDrops"/>: dropped files go into it (only the Recycle Bin, which
    /// deletes them). <see cref="FolderPath"/>: the row's file-system folder when its name is its own
    /// (My Documents), for matching the folder a tab shows and for copying or moving files into it.
    /// <see cref="IconPath"/>: the item whose icon the row shows, when not <see cref="Path"/>.
    /// </summary>
    public sealed record Item(string Id, string Name, string Path, bool AcceptsDrops, string? FolderPath = null, string? IconPath = null);

    private static readonly string[] DefaultOrder = { "Home", "Gallery", "RecycleBin", "Desktop", "Downloads", "Documents" };

    private static Dictionary<string, Item>? _items;
    private static bool _loaded;

    /// <summary>Raised on the UI thread after the order or the hidden rows changed.</summary>
    public static event Action? Changed;

    private static Dictionary<string, Item> Items => _items ??= CreateItems();

    private static Dictionary<string, Item> CreateItems()
    {
        string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        string documents = MyDocumentsFolder;
        string downloads = ExplorerDetector.GetDownloadsPath() ?? System.IO.Path.Combine(userProfile, "Downloads");

        Item[] items =
        {
            new("Home", "Home", ExplorerDetector.HomeShellGuid, false),
            new("Gallery", "Gallery", GalleryPath, false),
            new("RecycleBin", "Recycle Bin", Favorites.RecycleBinPath, true),
            new("Desktop", "Desktop", string.IsNullOrEmpty(desktop) ? System.IO.Path.Combine(userProfile, "Desktop") : desktop, false),
            new("Downloads", "Downloads", downloads, false),
            new("Documents", "My Documents", documents, false, documents, DocumentsIconPath)
        };

        return items.ToDictionary(i => i.Id, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// The user's own documents folder (the My Documents row, the address bar's "My Documents" root and
    /// the typed name "my documents"): the folder chosen with "Change location..." while it exists,
    /// else <see cref="DefaultMyDocumentsFolder"/>.
    /// </summary>
    public static string MyDocumentsFolder
    {
        get
        {
            EnsureLoaded();
            string? chosen = AppSettings.StoredMyDocumentsFolder;
            return !string.IsNullOrWhiteSpace(chosen) && Directory.Exists(chosen) ? chosen : DefaultMyDocumentsFolder;
        }
    }

    /// <summary>True when the user chose the My Documents folder (and it still exists).</summary>
    public static bool MyDocumentsFolderChosen => !Favorites.SamePath(MyDocumentsFolder, DefaultMyDocumentsFolder);

    /// <summary>
    /// Windows' Documents folder when it was moved (OneDrive's folder backup, or a redirect), since the
    /// user's files then live there. When it wasn't, it is the profile's Documents folder, which apps
    /// fill with their own data; if OneDrive is set up and has a Documents folder (backup turned off
    /// later leaves the files there), that one.
    /// </summary>
    public static string DefaultMyDocumentsFolder
    {
        get
        {
            string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            if (string.IsNullOrEmpty(documents))
            {
                documents = System.IO.Path.Combine(userProfile, "Documents");
            }

            if (!Favorites.SamePath(documents, System.IO.Path.Combine(userProfile, "Documents")))
            {
                return documents; // moved: OneDrive backup or a redirect
            }

            foreach (string variable in new[] { "OneDrive", "OneDriveConsumer", "OneDriveCommercial" })
            {
                string? oneDrive = Environment.GetEnvironmentVariable(variable);
                if (!string.IsNullOrWhiteSpace(oneDrive) && System.IO.Path.Combine(oneDrive, "Documents") is { } inOneDrive &&
                    Directory.Exists(inOneDrive))
                {
                    return inOneDrive;
                }
            }

            return documents;
        }
    }

    /// <summary>Points the My Documents row at <paramref name="folder"/> (null = back to the default).</summary>
    public static void SetMyDocumentsFolder(string? folder)
    {
        EnsureLoaded();
        AppSettings settings = AppSettings.Load();
        settings.MyDocumentsFolder = folder is null || Favorites.SamePath(folder, DefaultMyDocumentsFolder) ? null : folder;
        settings.Save();
        _items = null;
        Changed?.Invoke();
    }

    private static void EnsureLoaded()
    {
        if (!_loaded)
        {
            _loaded = true;
            AppSettings.Load(); // fills AppSettings.TopSectionOrder / TopSectionHidden
        }
    }

    /// <summary>Every row in the current order, shown or not.</summary>
    public static IReadOnlyList<Item> All
    {
        get
        {
            EnsureLoaded();
            List<string> order = new();
            foreach (string id in (AppSettings.StoredTopSectionOrder ?? new List<string>()).Concat(DefaultOrder))
            {
                if (Items.ContainsKey(id) && !order.Contains(id, StringComparer.OrdinalIgnoreCase))
                {
                    order.Add(id);
                }
            }

            return order.Select(id => Items[id]).ToList();
        }
    }

    /// <summary>The rows shown, in order.</summary>
    public static IReadOnlyList<Item> Visible => All.Where(i => !IsHidden(i.Id)).ToList();

    public static bool IsHidden(string id)
    {
        EnsureLoaded();
        return AppSettings.StoredTopSectionHidden?.Contains(id, StringComparer.OrdinalIgnoreCase) == true;
    }

    /// <summary>File-system paths of the folder rows (Desktop, Downloads, Documents), shown or not.</summary>
    public static IEnumerable<string> FolderPaths =>
        new[] { "Desktop", "Downloads", "Documents" }.Select(id => Items[id].FolderPath ?? Items[id].Path);

    /// <summary>True when a shown row points to <paramref name="path"/>.</summary>
    public static bool IsShownPath(string? path) =>
        Visible.Any(i => Favorites.SamePath(i.Path, path) || Favorites.SamePath(i.FolderPath, path));

    /// <summary>True when a shown row points to <paramref name="path"/> and dropped files go into it.</summary>
    public static bool AcceptsDrops(string? path) => Visible.Any(i => i.AcceptsDrops && Favorites.SamePath(i.Path, path));

    /// <summary>Shows only the rows not in <paramref name="hiddenIds"/>.</summary>
    public static void SetHidden(IEnumerable<string> hiddenIds)
    {
        List<string> hidden = hiddenIds.Where(Items.ContainsKey).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        Save(All.Select(i => i.Id).ToList(), hidden);
    }

    /// <summary>
    /// Moves the shown row <paramref name="id"/> before the shown row at <paramref name="visibleIndex"/>
    /// (the count of shown rows = to the end). Hidden rows keep their places.
    /// </summary>
    public static void MoveVisible(string id, int visibleIndex)
    {
        List<string> all = All.Select(i => i.Id).ToList();
        List<string> visible = all.Where(i => !IsHidden(i)).ToList();
        int oldIndex = visible.FindIndex(v => string.Equals(v, id, StringComparison.OrdinalIgnoreCase));
        if (oldIndex < 0)
        {
            return;
        }

        if (visibleIndex > oldIndex)
        {
            visibleIndex--; // the row's own slot goes away first
        }

        visibleIndex = Math.Clamp(visibleIndex, 0, visible.Count - 1);
        if (visibleIndex == oldIndex)
        {
            return;
        }

        visible.RemoveAt(oldIndex);
        visible.Insert(visibleIndex, id);

        // Put the new order of the shown rows back into the slots shown rows had
        int next = 0;
        for (int i = 0; i < all.Count; i++)
        {
            if (!IsHidden(all[i]))
            {
                all[i] = visible[next++];
            }
        }

        Save(all, AppSettings.StoredTopSectionHidden ?? new List<string>());
    }

    private static void Save(List<string> order, List<string> hidden)
    {
        AppSettings settings = AppSettings.Load();
        settings.TopSectionOrder = order;
        settings.TopSectionHidden = hidden;
        settings.Save();
        Changed?.Invoke();
    }
}
