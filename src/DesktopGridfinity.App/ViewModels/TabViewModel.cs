using DesktopGridfinity.Core.Models;

namespace DesktopGridfinity.App.ViewModels;

public sealed record TabViewModel(GridfinityTab Tab, bool IsSelected, string ToolTip)
{
    public string Title => Tab.Title;
}
