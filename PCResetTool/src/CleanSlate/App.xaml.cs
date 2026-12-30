using System.Windows;
using CleanSlate.Core;
using CleanSlate.Logging;

namespace CleanSlate;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        if (!ElevationHelper.IsElevated())
        {
            // The manifest requests administrator rights, so this only runs if the
            // elevation request was bypassed. Exit instead of letting the checklist
            // start actions that would silently fail.
            MessageBox.Show(
                "CleanSlate requires administrator privileges to modify system settings. " +
                "Please re-launch as administrator.",
                AppContextInfo.AppName,
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            Shutdown(1);
            return;
        }

        RunLogger.PruneOldLogs();
        ThemeManager.Initialize();

        var window = new MainWindow();
        MainWindow = window;
        window.Show();
    }
}
