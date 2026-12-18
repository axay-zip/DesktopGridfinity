using System.Windows;
using Wpf.Ui.Controls;
using Forms = System.Windows.Forms;
using MessageBox = System.Windows.MessageBox;
using MessageBoxButton = System.Windows.MessageBoxButton;

namespace DesktopGridfinity.Setup;

public partial class SetupWindow : FluentWindow
{
    private readonly bool _isUninstallMode;
    private bool _isBusy;

    public SetupWindow(bool isUninstallMode)
    {
        _isUninstallMode = isUninstallMode;
        InitializeComponent();

        InstallPathBox.Text = SetupEngine.DefaultInstallDirectory;

        if (_isUninstallMode)
        {
            SetupTitleBar.Title = $"DesktopGridfinity v{SetupEngine.AppVersion} Uninstall";
            HeaderTitle.Text = "Uninstall DesktopGridfinity";
            HeaderSubtitle.Text = "Remove DesktopGridfinity from this PC";
            InstallPane.Visibility = Visibility.Collapsed;
            UninstallPane.Visibility = Visibility.Visible;
            PrimaryActionButton.Content = "Uninstall";
            PrimaryActionButton.Appearance = ControlAppearance.Danger;

            var storedCount = SetupEngine.CountStoredDesktopItems();
            if (storedCount > 0)
            {
                StoredItemsWarningText.Visibility = Visibility.Visible;
                StoredItemsWarningText.Text =
                    $"Warning: {storedCount} moved item entries exist in %APPDATA%\\DesktopGridfinity\\Items. Keep 'Restore any moved Desktop items' checked before deleting AppData.";
            }
        }
        else
        {
            SetupTitleBar.Title = $"DesktopGridfinity v{SetupEngine.AppVersion} Setup";
            HeaderTitle.Text = $"Install DesktopGridfinity v{SetupEngine.AppVersion}";

            var hasRuntime = SetupEngine.IsDotNet8DesktopRuntimeInstalled();
            RuntimeStatusText.Text = hasRuntime
                ? "Dependency check: .NET 8 Desktop Runtime is installed."
                : "Dependency check: .NET 8 Desktop Runtime was not detected.";
            InstallRuntimeCheck.IsChecked = !hasRuntime;
            InstallRuntimeCheck.IsEnabled = !hasRuntime;

            if (!SetupEngine.HasEmbeddedPayload())
                ProgressStatusText.Text = "Warning: Embedded app payload not bundled in this dev build.";
        }
    }

    private void OnBrowseClick(object sender, RoutedEventArgs e)
    {
        using var dlg = new Forms.FolderBrowserDialog
        {
            Description = "Select DesktopGridfinity install directory",
            SelectedPath = InstallPathBox.Text
        };
        if (dlg.ShowDialog() == Forms.DialogResult.OK)
            InstallPathBox.Text = dlg.SelectedPath;
    }

    private async void OnPrimaryActionClick(object sender, RoutedEventArgs e)
    {
        if (_isBusy)
            return;

        if (_isUninstallMode &&
            RemoveUserDataCheck.IsChecked == true &&
            RestoreMovedItemsCheck.IsChecked != true &&
            SetupEngine.CountStoredDesktopItems() > 0)
        {
            var confirm = MessageBox.Show(
                this,
                "You chose to delete AppData WITHOUT restoring moved Desktop items. Any files/folders moved into Gridfinity will be permanently deleted.\n\nContinue anyway?",
                "Confirm Permanent Data Deletion",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            if (confirm != System.Windows.MessageBoxResult.Yes)
                return;
        }

        _isBusy = true;
        PrimaryActionButton.IsEnabled = false;
        CloseButton.IsEnabled = false;

        var progress = new Progress<(int Percent, string Status)>(p =>
        {
            SetupProgressBar.Value = p.Percent;
            ProgressStatusText.Text = p.Status;
        });

        try
        {
            if (_isUninstallMode)
            {
                var dirToClean = await SetupEngine.UninstallAsync(
                    RestoreMovedItemsCheck.IsChecked == true,
                    RemoveUserDataCheck.IsChecked == true,
                    progress);

                MessageBox.Show(
                    this,
                    "DesktopGridfinity has been uninstalled.",
                    "Uninstall Complete",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);

                SetupEngine.ScheduleFolderCleanupAfterExit(dirToClean);
                Close();
            }
            else
            {
                var options = new InstallOptions(
                    InstallPathBox.Text.Trim(),
                    InstallRuntimeCheck.IsChecked == true,
                    StartWithWindowsCheck.IsChecked == true,
                    CreateShortcutCheck.IsChecked == true,
                    LaunchAfterInstallCheck.IsChecked == true);

                var note = await SetupEngine.InstallAsync(options, progress, CancellationToken.None);
                MessageBox.Show(
                    this,
                    $"DesktopGridfinity v{SetupEngine.AppVersion} has been installed to:\n{options.InstallDirectory}"
                    + (note is null ? string.Empty : $"\n\nNote: {note}"),
                    "Installation Complete",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                Close();
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Setup Error", MessageBoxButton.OK, MessageBoxImage.Error);
            PrimaryActionButton.IsEnabled = true;
            CloseButton.IsEnabled = true;
            _isBusy = false;
        }
    }

    private void OnCloseClick(object sender, RoutedEventArgs e)
    {
        if (!_isBusy)
            Close();
    }
}
