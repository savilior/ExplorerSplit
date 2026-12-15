using System.IO.Pipes;
using Explorer2.Configuration;
using Explorer2.Core;
using Explorer2.UI;

namespace Explorer2;

internal static class Program
{
    internal const string CoordinatorMutexPrefix = @"Local\Explorer2_Coordinator_Mutex";
    internal const string TourArgument = "--tour";
    private static readonly string CoordinatorMutexName = CoordinatorMutexPrefix + AppPaths.InstanceSuffix;

    [STAThread]
    private static void Main(string[] args)
    {
        // --take-tour: what "Take the tour" does (sample folders, then the demo Explorer2 that plays it)
        if (args.Contains("--take-tour", StringComparer.OrdinalIgnoreCase))
        {
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
            TourLauncher.Launch();
            return;
        }

        // --standalone: one window, no tray and no hand-off to a running Explorer2. Lets a test
        // build run next to the installed copy without touching it.
        bool standalone = args.Contains("--standalone", StringComparer.OrdinalIgnoreCase);
        // --tour: play the guided tour. Only in demo mode, since the tour changes Favorites and settings.
        bool tour = AppPaths.IsDemo && args.Contains(TourArgument, StringComparer.OrdinalIgnoreCase);
        args = args.Where(a => !a.Equals("--standalone", StringComparison.OrdinalIgnoreCase) &&
                               !a.Equals(TourArgument, StringComparison.OrdinalIgnoreCase)).ToArray();

        string? startupFolder = args.Length > 0 && !string.IsNullOrWhiteSpace(args[0])
            ? args[0]
            : null;

        // Replace Default File Explorer sends folder opens here, Control Panel pages included
        // (Power Options from Start search, ...). Explorer2 can't show those: File Explorer gets them.
        if (!standalone && ExplorerDetector.IsControlPanelPath(startupFolder) && TryOpenInFileExplorer(startupFolder!))
        {
            return;
        }

        using Mutex coordinatorMutex = new(initiallyOwned: !standalone, CoordinatorMutexName, out bool createdMutex);
        bool isCoordinator = createdMutex && !standalone;

        if (!isCoordinator && !standalone)
        {
            if (TryForwardOpenWindowToCoordinator(startupFolder))
            {
                return;
            }
        }

        AppSettings startSettings = AppSettings.Load();
        AppTheme.Mode = startSettings.Theme;
        AppTheme.ColorTheme = startSettings.ColorTheme;
        AppTheme.ApplyToProcess();
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        // Right-click on the taskbar button: Favorites and recent folders (the installed copy's list,
        // so not in demo mode)
        if (!AppPaths.IsDemo)
        {
            TaskbarJumpList.Start(() => Core.FolderHistory.Paths);
            Core.FolderHistory.Changed += TaskbarJumpList.Schedule;
        }

        Application.ApplicationExit += (_, _) => Core.FolderHistory.Save();

        if (isCoordinator)
        {
            if (SynchronizationContext.Current is null)
            {
                SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
            }

            using TrayApplicationContext context = new(startupFolder);
            if (tour)
            {
                GuidedTour.Start(context);
            }
            else if (!AppPaths.IsDemo && !startSettings.TourOffered)
            {
                StartFirstRunTour();
            }

            Application.Run(context);
        }
        else
        {
            AppSettings settings = AppSettings.Load();
            using DualPaneExplorerForm standaloneForm = new(
                startupFolder,
                startupFolder,
                startInSplit: settings.DefaultStartInSplitMode);

            // The Open / Save dialog picker belongs to the tray; EXPLORER2_DIALOG_PICKER=1 turns it
            // on in a standalone test window (always automatic there, whatever the setting says)
            using DialogPicker? picker = Environment.GetEnvironmentVariable("EXPLORER2_DIALOG_PICKER") == "1"
                ? new DialogPicker(settings, () => [standaloneForm], () => null, forceAutomatic: true)
                : null;
            Application.Run(standaloneForm);
        }
    }

    /// <summary>
    /// A new user's first run: the guided tour starts (in its demo window) once the first window is
    /// up. It is marked as offered first, so it starts only once even if it is closed at once.
    /// </summary>
    private static void StartFirstRunTour()
    {
        AppSettings settings = AppSettings.Load();
        settings.TourOffered = true;
        settings.Save();

        System.Windows.Forms.Timer delay = new() { Interval = 1500 };
        delay.Tick += (_, _) =>
        {
            delay.Stop();
            delay.Dispose();
            TourLauncher.Launch();
        };
        delay.Start();
    }

    /// <summary>
    /// Opens the location in File Explorer. If File Explorer sends the same location straight back
    /// (within a few seconds), it opens in Explorer2 instead, so the two never bounce it forever.
    /// </summary>
    private static bool TryOpenInFileExplorer(string path)
    {
        string marker = Path.Combine(Path.GetTempPath(), "Explorer2-native-handoff.txt");
        try
        {
            if (File.Exists(marker) &&
                DateTime.UtcNow - File.GetLastWriteTimeUtc(marker) < TimeSpan.FromSeconds(5) &&
                string.Equals(File.ReadAllText(marker), path, StringComparison.OrdinalIgnoreCase))
            {
                File.Delete(marker);
                return false;
            }

            File.WriteAllText(marker, path);
            string explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
            using System.Diagnostics.Process? process = System.Diagnostics.Process.Start(
                new System.Diagnostics.ProcessStartInfo(explorer, $"\"{path}\"") { UseShellExecute = false });
            return process is not null;
        }
        catch
        {
            return false;
        }
    }

    private static bool TryForwardOpenWindowToCoordinator(string? folderPath)
    {
        try
        {
            using NamedPipeClientStream client = new(".", TrayApplicationContext.IpcPipeName, PipeDirection.Out);
            client.Connect(1500);
            using StreamWriter writer = new(client);
            writer.WriteLine(folderPath ?? string.Empty);
            writer.Flush();
            return true;
        }
        catch
        {
            return false;
        }
    }
}
