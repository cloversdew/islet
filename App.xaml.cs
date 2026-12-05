using System.Threading;
using System.Windows;

namespace DynamicIsland;

public partial class App : Application
{
    private Mutex? _singleCopy;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _singleCopy = new Mutex(initiallyOwned: true, "Islet.SingleCopy", out bool first);
        if (!first)
        {
            TrayIcon.AskRunningCopyToShowSettings();
            Shutdown();
            return;
        }

        new MainWindow().Show();
    }
}
