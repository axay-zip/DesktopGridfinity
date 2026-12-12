using Avalonia.Input;

namespace DesktopGridfinity.CrossPlatform.Views;

/// <summary>
/// The effect a panel reports back to the drag source. Like the Windows app, it never reports Move: the app makes
/// its own Move/Copy choice, and a source that sees Move may delete its original after a drop that only linked it.
/// </summary>
public static class DropEffectRules
{
    public static DragDropEffects ForSource(DragDropEffects offered, bool canAccept)
    {
        if (!canAccept) return DragDropEffects.None;
        if (offered.HasFlag(DragDropEffects.Copy)) return DragDropEffects.Copy;
        if (offered.HasFlag(DragDropEffects.Link)) return DragDropEffects.Link;
        return DragDropEffects.None;
    }
}
