using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using DesktopGridfinity.Core.Theming;
using DesktopGridfinity.CrossPlatform.Services;
using DesktopGridfinity.CrossPlatform.ViewModels;

namespace DesktopGridfinity.CrossPlatform.Views;

/// <summary>Settings: sections the platform cannot honour are hidden (see <see cref="SettingsViewModel"/>).</summary>
public partial class SettingsWindow : Window
{
    public SettingsWindow() : this(null!) { } // designer only

    public SettingsWindow(AppCoordinator coordinator)
    {
        AvaloniaXamlLoader.Load(this);
        if (coordinator is not null)
            DataContext = new SettingsViewModel(coordinator);
    }

    private void OnPresetClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: ThemePreset preset } && DataContext is SettingsViewModel vm)
            vm.ApplyPreset(preset);
    }
}
