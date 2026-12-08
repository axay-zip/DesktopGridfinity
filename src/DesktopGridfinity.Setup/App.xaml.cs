using System.Windows;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace DesktopGridfinity.Setup;

public partial class App : System.Windows.Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ApplicationThemeManager.Apply(ApplicationTheme.Dark, WindowBackdropType.Mica, updateAccent: true);

        var isUninstall = e.Args.Any(a =>
            string.Equals(a, "--uninstall", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(a, "/uninstall", StringComparison.OrdinalIgnoreCase));

        var window = new SetupWindow(isUninstall);
        MainWindow = window;
        window.Show();
    }
}
