using System.Threading;
using System.Windows;

namespace DynamicIsland;

public partial class App : Application
{
    private Mutex? _singleCopy;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // A copy pointed at its own settings folder is a test copy, and may run beside the real one.
        bool testCopy = System.Environment.GetEnvironmentVariable("ISLET_SETTINGS_DIR") is { Length: > 0 };
        _singleCopy = new Mutex(initiallyOwned: true, testCopy ? "Islet.SingleCopy.Test" : "Islet.SingleCopy", out bool first);
        if (!first)
        {
            TrayIcon.AskRunningCopyToShowSettings();
            Shutdown();
            return;
        }

        new MainWindow().Show();
    }
}
