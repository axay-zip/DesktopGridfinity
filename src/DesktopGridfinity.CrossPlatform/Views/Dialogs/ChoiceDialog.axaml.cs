using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace DesktopGridfinity.CrossPlatform.Views.Dialogs;

/// <summary>A message with a row of buttons. Returns the index of the chosen button, or null when closed.</summary>
public partial class ChoiceDialog : Window
{
    public ChoiceDialog() : this("", "", ["OK"]) { }

    public ChoiceDialog(string title, string message, IReadOnlyList<string> buttons, int defaultIndex = 0)
    {
        AvaloniaXamlLoader.Load(this);
        Title = title;
        this.FindControl<TextBlock>("MessageText")!.Text = message;
        var panel = this.FindControl<StackPanel>("Buttons")!;
        for (var i = 0; i < buttons.Count; i++)
        {
            var index = i;
            var button = new Button { Content = buttons[i], MinWidth = 80, IsDefault = i == defaultIndex, IsCancel = i == buttons.Count - 1 };
            if (i == defaultIndex) button.Classes.Add("accent");
            button.Click += (_, _) => Close(index);
            panel.Children.Add(button);
        }
    }

    public static Task<int?> AskAsync(Window owner, string title, string message, IReadOnlyList<string> buttons, int defaultIndex = 0) =>
        new ChoiceDialog(title, message, buttons, defaultIndex).ShowDialog<int?>(owner);

    /// <summary>Items dropped from the Desktop: true = move, false = copy (link), null = cancel.</summary>
    public static async Task<bool?> AskMoveOrCopyAsync(Window owner, int desktopCount)
    {
        var what = desktopCount == 1 ? "This item is" : $"These {desktopCount} items are";
        var choice = await AskAsync(owner, "Add from Desktop",
            $"{what} on your Desktop.\n\nMove keeps your Desktop tidy (you can restore it later). Copy leaves it where it is.",
            ["Move", "Copy", "Cancel"]);
        return choice switch { 0 => true, 1 => false, _ => null };
    }
}
