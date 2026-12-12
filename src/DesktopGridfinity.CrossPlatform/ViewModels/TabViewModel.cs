using CommunityToolkit.Mvvm.ComponentModel;
using DesktopGridfinity.Core.Models;

namespace DesktopGridfinity.CrossPlatform.ViewModels;

public sealed partial class TabViewModel : ObservableObject
{
    public TabViewModel(GridfinityTab tab) => Tab = tab;

    public GridfinityTab Tab { get; }

    public string Title => Tab.Title;

    public bool IsPortal => !string.IsNullOrWhiteSpace(Tab.FolderPortalPath);

    public string ToolTip => IsPortal
        ? $"Linked folder: {Tab.FolderPortalPath}\nDouble-click to rename · right-click for options"
        : "Double-click to rename · right-click for options";

    [ObservableProperty]
    private bool isSelected;

    /// <summary>Call after changing the underlying tab's title or folder.</summary>
    public void Refresh()
    {
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(IsPortal));
        OnPropertyChanged(nameof(ToolTip));
    }
}
