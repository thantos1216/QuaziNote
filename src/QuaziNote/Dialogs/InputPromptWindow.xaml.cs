using System.Windows;
using System.Windows.Input;

namespace QuaziNote.Dialogs;

/// <summary>One-line text prompt (used for link and image URLs).</summary>
public partial class InputPromptWindow : Window
{
    public string Value { get; private set; } = string.Empty;

    public InputPromptWindow(string title, string prompt, string initialValue = "")
    {
        InitializeComponent();

        Title = title;
        PromptText.Text = prompt;
        InputBox.Text = initialValue;
        OkButton.Content = title;

        InputBox.Focus();
        InputBox.SelectAll();
    }

    private void OnOk(object sender, RoutedEventArgs e)
    {
        Value = InputBox.Text.Trim();
        DialogResult = true;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);

        if (e.Key == Key.Enter)
        {
            OnOk(sender: this, e);
        }
    }
}
