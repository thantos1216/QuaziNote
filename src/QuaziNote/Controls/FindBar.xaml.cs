using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace QuaziNote.Controls;

/// <summary>
/// The inline Find / Replace bar (F3, Ctrl+F, Ctrl+H). Live search selects the next occurrence as you
/// type; Enter steps forward, Shift+Enter steps back, and both wrap like Notepad does.
/// </summary>
public partial class FindBar : UserControl
{
    private EditorView? _editor;

    public event EventHandler? CloseRequested;

    public FindBar()
    {
        InitializeComponent();
        ReplaceRow.Visibility = Visibility.Collapsed;
    }

    public bool IsOpen { get; private set; }

    public void ShowFor(EditorView editor, bool showReplace, string? prefill = null)
    {
        _editor = editor;
        ReplaceRow.Visibility = showReplace ? Visibility.Visible : Visibility.Collapsed;
        IsOpen = true;

        string seed = prefill ?? (editor.SelectionLength > 0 && editor.SelectionLength < 512 ? editor.SelectedText() : QueryBox.Text);
        if (!string.IsNullOrEmpty(seed))
        {
            QueryBox.Text = seed;
        }

        QueryBox.Focus();
        QueryBox.SelectAll();
        RunSearch(step: false);
    }

    public void Close()
    {
        IsOpen = false;
        _editor = null;
        CloseRequested?.Invoke(this, EventArgs.Empty);
    }

    public void SearchNext() => RunSearch(step: true, forward: true);

    public void SearchPrevious() => RunSearch(step: true, forward: false);

    private bool MatchCase => CaseToggle.IsChecked == true;

    private bool UseRegex => RegexToggle.IsChecked == true;

    private void OnToggle(object sender, RoutedEventArgs e) => RunSearch(step: false);

    private void OnQueryChanged(object sender, TextChangedEventArgs e) => RunSearch(step: false);

    private void OnQueryKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            RunSearch(step: true, forward: !Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            Close();
            e.Handled = true;
        }
        else if (e.Key == Key.F3)
        {
            RunSearch(step: true, forward: !Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));
            e.Handled = true;
        }
    }

    private void OnReplaceKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Close();
            e.Handled = true;
        }
    }

    private void OnNext(object sender, RoutedEventArgs e) => SearchNext();

    private void OnPrevious(object sender, RoutedEventArgs e) => SearchPrevious();

    private void OnClose(object sender, RoutedEventArgs e)
    {
        Close();
        _editor?.FocusEditor();
    }

    private void OnReplace(object sender, RoutedEventArgs e)
    {
        if (_editor is null)
        {
            return;
        }

        string query = QueryBox.Text;
        if (query.Length == 0)
        {
            return;
        }

        // Replace the live selection when it is the current match, then step to the next one.
        if (_editor.SelectionLength > 0 && string.Equals(_editor.SelectedText(), query, MatchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase))
        {
            _editor.SelectedReplacement(ReplaceBox.Text);
            ReplacedCount++;
        }

        CountText.Text = ReplacedCount == 1 ? "1 replaced" : $"{ReplacedCount:N0} replaced";
        RunSearch(step: true);
    }

    private void OnReplaceAll(object sender, RoutedEventArgs e)
    {
        if (_editor is null)
        {
            return;
        }

        string query = QueryBox.Text;
        if (query.Length == 0)
        {
            return;
        }

        string updated = SearchEngine.Replace(_editor.Text, query, ReplaceBox.Text, MatchCase, UseRegex, out int replaced);
        if (replaced > 0)
        {
            _editor.ReplaceAllText(updated);
        }

        ReplacedCount += replaced;
        CountText.Text = replaced == 0 ? "No matches" : replaced == 1 ? "1 replaced" : $"{replaced:N0} replaced";
    }

    private int ReplacedCount;

    private void RunSearch(bool step, bool forward = true)
    {
        if (_editor is null)
        {
            return;
        }

        ReplacedCount = 0;
        string query = QueryBox.Text;
        if (query.Length == 0)
        {
            CountText.Text = string.Empty;
            QueryBox.BorderBrush = (Brush)FindResource("Brush.Border");
            return;
        }

        string text = _editor.Text;
        FindResult result = SearchEngine.Find(text, query, MatchCase, UseRegex);

        if (result.RegexInvalid)
        {
            CountText.Text = "Invalid regex";
            QueryBox.BorderBrush = (Brush)FindResource("Brush.Dirty");
            QueryBox.ToolTip = result.RegexError;
            return;
        }

        QueryBox.BorderBrush = (Brush)FindResource("Brush.Border");

        if (result.Matches.Count == 0)
        {
            CountText.Text = "0 of 0";
            return;
        }

        int caret = _editor.CaretIndex;
        SearchMatch? match;

        if (!step)
        {
            // Live search: highlight the first occurrence at or after the caret, else the first overall.
            match = result.Matches.FirstOrDefault(m => m.Index >= caret) ?? result.Matches[0];
        }
        else if (forward)
        {
            // Step from the end of the current selection so repeated F3 walks forward.
            int from = _editor.SelectionLength > 0 && _editor.SelectionStart >= caret ? _editor.SelectionEnd : caret;
            match = SearchEngine.FindNext(text, query, from, MatchCase, UseRegex, out _);
        }
        else
        {
            int from = _editor.SelectionLength > 0 ? _editor.SelectionStart : caret;
            match = SearchEngine.FindPrevious(text, query, from, MatchCase, UseRegex, out _);
        }

        if (match is null)
        {
            CountText.Text = "0 of 0";
            return;
        }

        _editor.SelectMatch(match.Index, match.Length);
        int ordinal = 0;
        for (int i = 0; i < result.Matches.Count; i++)
        {
            if (result.Matches[i].Index == match.Index)
            {
                ordinal = i + 1;
                break;
            }
        }

        CountText.Text = $"{ordinal:N0} of {result.Matches.Count:N0}";
    }
}
