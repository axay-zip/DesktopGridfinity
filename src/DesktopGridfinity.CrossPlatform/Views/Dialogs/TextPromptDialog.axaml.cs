using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace DesktopGridfinity.CrossPlatform.Views.Dialogs;

/// <summary>Asks for one line of text. Returns null when cancelled or left blank.</summary>
public partial class TextPromptDialog : Window
{
    public TextPromptDialog() : this("", "", "") { }

    public TextPromptDialog(string title, string prompt, string initial)
    {
        AvaloniaXamlLoader.Load(this);
        Title = title;
        this.FindControl<TextBlock>("PromptText")!.Text = prompt;
        var input = this.FindControl<TextBox>("Input")!;
        input.Text = initial;
        this.FindControl<Button>("OkButton")!.Click += (_, _) =>
            Close(string.IsNullOrWhiteSpace(input.Text) ? null : input.Text.Trim());
        this.FindControl<Button>("CancelButton")!.Click += (_, _) => Close(null);
        Opened += (_, _) => { input.Focus(); input.SelectAll(); };
    }

    public static Task<string?> AskAsync(Window owner, string title, string prompt, string initial) =>
        new TextPromptDialog(title, prompt, initial).ShowDialog<string?>(owner);
}
