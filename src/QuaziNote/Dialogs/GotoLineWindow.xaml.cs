using System.Globalization;
using System.Windows;
using System.Windows.Input;

namespace QuaziNote.Dialogs;

/// <summary>Notepad's "Go to" dialog: jump to a one-based line number.</summary>
public partial class GotoLineWindow : Window
{
    public int SelectedLine { get; private set; } = 1;

    public GotoLineWindow(int maxLine, int currentLine)
    {
        InitializeComponent();

        PromptText.Text = $"Enter a line number (1 - {maxLine:N0})";
        LineBox.Text = currentLine.ToString(CultureInfo.CurrentCulture);
        LineBox.SelectAll();
        LineBox.Focus();
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            OnOk(sender, new RoutedEventArgs());
            e.Handled = true;
        }
    }

    private void OnOk(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(LineBox.Text.Trim(), NumberStyles.Integer, CultureInfo.CurrentCulture, out int line))
        {
            LineBox.Focus();
            return;
        }

        SelectedLine = line;
        DialogResult = true;
    }
}
