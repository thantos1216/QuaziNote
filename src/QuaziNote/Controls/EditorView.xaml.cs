using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;

namespace QuaziNote.Controls;

/// <summary>
/// One document tab: the text surface plus its document state (path, encoding, line ending, zoom,
/// markdown mode) and the editor behaviours Notepad has (auto-indent, overwrite, paste normalisation).
/// The in-memory buffer always stores LF; conversions happen on load and save.
/// </summary>
public partial class EditorView : UserControl
{
    private string _savedText = string.Empty;
    private bool _loading;

    /// <summary>Notepad measures the editor font in points; WPF lays out in DIPs (1pt = 1.333 DIP).</summary>
    public const double PointsToDip = 96.0 / 72.0;

    public event EventHandler? StateChanged;

    public string? FilePath { get; set; }

    public string EncodingLabel { get; set; } = EncodingLabels.Utf8;

    public LineEnding LineEnding { get; set; } = LineEnding.Windows;

    private EditorMode _mode = EditorMode.Notepad;

    /// <summary>How the tab shows its text: plain notepad, markdown source, source beside a live preview,
    /// or the rendered markdown filling the window as a sheet of paper.</summary>
    public EditorMode Mode
    {
        get => _mode;
        set
        {
            if (_mode == value)
            {
                return;
            }

            if (value == EditorMode.Page && _mode != EditorMode.Page)
            {
                PageReturnMode = _mode;
            }

            _mode = value;
            ApplyModeLayout();
            StateChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public bool IsSplit => _mode == EditorMode.Split;

    public bool IsPage => _mode == EditorMode.Page;

    /// <summary>The style the tab used before the formatted page view borrowed the window.</summary>
    public EditorMode PageReturnMode { get; private set; } = EditorMode.Markdown;

    /// <summary>A tab that is showing the formatted page can be asked to go back to its source.</summary>
    public event EventHandler? EditSourceRequested;

    /// <summary>Sheet geometry in DIPs at 100%: US Letter paper with one inch margins.</summary>
    public const double PageWidthDip = 816;

    public const double PageHeightDip = 1056;

    public const double PageMarginDip = 96;

    /// <summary>Typing rebuilds the rendered markdown; the timer coalesces bursts of keystrokes into one rebuild.</summary>
    private readonly System.Windows.Threading.DispatcherTimer _previewTimer = new()
    {
        Interval = TimeSpan.FromMilliseconds(220),
    };

    private readonly System.Windows.Media.ScaleTransform _pageScale = new();

    public bool IsOverwrite { get; set; }

    public bool IsLargeDocument { get; set; }

    public double Zoom
    {
        get => _zoom;
        set
        {
            _zoom = Math.Clamp(value, 0.2, 5.0);
            Editor.FontSize = _fontSizePoints * PointsToDip * _zoom;
            _pageScale.ScaleX = _zoom;
            _pageScale.ScaleY = _zoom;
            SchedulePreviewRefresh();
            StateChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private double _zoom = 1.0;

    public double FontSizePoints
    {
        get => _fontSizePoints;
        set
        {
            _fontSizePoints = Math.Clamp(value, 1, 400);
            Editor.FontSize = _fontSizePoints * PointsToDip * _zoom;
            SchedulePreviewRefresh();
        }
    }

    private double _fontSizePoints = 11;

    public string FontFamilyName
    {
        get => Editor.FontFamily.Source;
        set
        {
            Editor.FontFamily = new System.Windows.Media.FontFamily(value);
            ApplyFont();
        }
    }

    public bool FontBold { get; set; }

    public bool FontItalic { get; set; }

    public void SetStyle(bool bold, bool italic)
    {
        FontBold = bold;
        FontItalic = italic;
        ApplyFont();
    }

    private void ApplyFont()
    {
        Editor.FontWeight = FontBold ? FontWeights.Bold : FontWeights.Normal;
        Editor.FontStyle = FontItalic ? FontStyles.Italic : FontStyles.Normal;
        Editor.FontSize = _fontSizePoints * PointsToDip * _zoom;
        SchedulePreviewRefresh();
    }

    public string FontDisplay => $"{FontFamilyName}, {FontStyleDisplay()}, {FontSizePoints:N0}";

    public string FontStyleDisplay() => (FontBold, FontItalic) switch
    {
        (true, true) => "Bold Italic",
        (true, false) => "Bold",
        (false, true) => "Italic",
        _ => "Regular",
    };

    public string Text => Editor.Text;

    public string SavedText => _savedText;

    public bool IsDirty => !_loading && !string.Equals(Editor.Text, _savedText, StringComparison.Ordinal);

    public int CaretIndex => Editor.CaretIndex;

    public int SelectionStart => Editor.SelectionStart;

    public int SelectionEnd => Editor.SelectionStart + Editor.SelectionLength;

    public int SelectionLength => Editor.SelectionLength;

    public EditorView()
    {
        InitializeComponent();
        Editor.UndoLimit = 5000;

        // Page zoom scales the sheet itself, so the paper, its margins and the text grow together.
        PageFrame.LayoutTransform = _pageScale;
        _previewTimer.Tick += (_, _) =>
        {
            _previewTimer.Stop();
            RenderPreview();
        };
    }

    public void LoadDocument(string text, string? path, string encodingLabel, LineEnding ending, bool isLarge = false)
    {
        _loading = true;
        FilePath = path;
        EncodingLabel = encodingLabel;
        LineEnding = ending;
        IsLargeDocument = isLarge;
        Editor.Text = text;
        Editor.CaretIndex = 0;
        Editor.ScrollToHome();
        _loading = false;
        _savedText = text;
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void MarkSaved(string text)
    {
        _savedText = text;
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public bool WordWrap
    {
        get => Editor.TextWrapping == TextWrapping.Wrap;
        set
        {
            Editor.TextWrapping = value ? TextWrapping.Wrap : TextWrapping.NoWrap;
            Editor.HorizontalScrollBarVisibility = value ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Auto;
        }
    }

    public void SetOverwrite(bool overwrite)
    {
        IsOverwrite = overwrite;
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Insert plain text at the caret (used for the Time/Date command).</summary>
    public void InsertAtCaret(string text)
    {
        Editor.Focus();
        int caret = Editor.CaretIndex;
        if (Editor.SelectionLength == 0)
        {
            Editor.Select(caret, 0);
            Editor.SelectedText = text;
        }
        else
        {
            Editor.SelectedText = text;
        }

        Editor.CaretIndex = caret + text.Length;
    }

    /// <summary>Apply a text edit produced by the markdown engine while keeping the undo stack intact.</summary>
    public void ApplyEdit(TextEdit result)
    {
        string old = Editor.Text;
        string updated = result.Text;

        int start = 0;
        int limit = Math.Min(old.Length, updated.Length);
        while (start < limit && old[start] == updated[start])
        {
            start++;
        }

        int endOld = old.Length;
        int endNew = updated.Length;
        while (endOld > start && endNew > start && old[endOld - 1] == updated[endNew - 1])
        {
            endOld--;
            endNew--;
        }

        Editor.SelectionStart = start;
        Editor.SelectionLength = endOld - start;
        Editor.SelectedText = updated.Substring(start, endNew - start);

        Editor.SelectionStart = Math.Min(result.SelectionStart, updated.Length);
        Editor.SelectionLength = Math.Min(result.SelectionLength, updated.Length - Editor.SelectionStart);
        Editor.Focus();
    }

    public TextEdit CurrentEdit() => new(Editor.Text, Editor.SelectionStart, Editor.SelectionLength);

    public (int Line, int Column) CaretPosition()
    {
        int caret = Math.Min(Editor.CaretIndex, Editor.Text.Length);
        int line = Editor.GetLineIndexFromCharacterIndex(caret);
        if (line < 0)
        {
            return CursorMetrics.Locate(Editor.Text, caret) is (int l, int c) ? (l + 1, c) : (1, 1);
        }

        int lineStart = CursorMetrics.IndexOfLine(Editor.Text, line + 1);
        return (line + 1, caret - lineStart + 1);
    }

    public void SelectLine(int oneBasedLine)
    {
        int caret = CursorMetrics.IndexOfLine(Editor.Text, oneBasedLine);
        Editor.CaretIndex = Math.Min(caret, Editor.Text.Length);
        Editor.Focus();
        Editor.Select(caret, 0);
        int line = Editor.GetLineIndexFromCharacterIndex(caret);
        if (line >= 0)
        {
            Editor.ScrollToLine(line);
        }
    }

    public void SelectAll() => Editor.SelectAll();

    public void Undo() => Editor.Undo();

    public void Redo() => Editor.Redo();

    public void Cut() => Editor.Cut();

    public void Copy() => Editor.Copy();

    public void Paste() => Editor.Paste();

    public void DeleteSelection()
    {
        if (Editor.SelectionLength > 0)
        {
            Editor.SelectedText = string.Empty;
        }
    }

    public string SelectedText() => Editor.SelectedText;

    public void SelectedReplacement(string replacement)
    {
        Editor.SelectedText = replacement;
    }

    /// <summary>Swap the whole buffer (replace all) while keeping the operation undoable.</summary>
    public void ReplaceAllText(string updated)
    {
        Editor.SelectAll();
        Editor.SelectedText = updated;
        Editor.CaretIndex = 0;
        Editor.ScrollToHome();
    }

    public void SelectMatch(int index, int length)
    {
        Editor.Select(index, length);
        int line = Editor.GetLineIndexFromCharacterIndex(index);
        if (line >= 0)
        {
            Editor.ScrollToLine(line);
        }

        Editor.Focus();
    }

    public void FocusEditor() => Editor.Focus();

    public bool CanUndo => Editor.CanUndo;

    public bool CanRedo => Editor.CanRedo;

    private void OnTextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
    {
        SchedulePreviewRefresh();
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnSelectionChanged(object sender, RoutedEventArgs e)
    {
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnPreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        if (!IsOverwrite || Editor.SelectionLength > 0 || e.Text.Length == 0)
        {
            return;
        }

        // Overwrite: consume the character under the caret (Notepad's OVR behaviour).
        int caret = Editor.CaretIndex;
        if (caret < Editor.Text.Length && !CursorMetrics.IsLineBreak(Editor.Text[caret]))
        {
            Editor.Select(caret, 1);
        }
    }

    private void OnEditorPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Insert && (Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Shift)) == 0)
        {
            SetOverwrite(!IsOverwrite);
            e.Handled = true;
            return;
        }

        if (e.Key != Key.Enter || (Keyboard.Modifiers & ModifierKeys.Control) != 0)
        {
            return;
        }

        string text = Editor.Text;
        int caret = Editor.CaretIndex;

        if (IsOverwrite && Editor.SelectionLength == 0)
        {
            int end = caret;
            while (end < text.Length && !CursorMetrics.IsLineBreak(text[end]))
            {
                end++;
            }

            if (end > caret)
            {
                Editor.Select(caret, end - caret);
            }
        }

        if (!App.Settings.AutoIndent)
        {
            return;
        }

        int lineStart = caret;
        while (lineStart > 0 && !CursorMetrics.IsLineBreak(text[lineStart - 1]))
        {
            lineStart--;
        }

        int indent = 0;
        while (lineStart + indent < caret && (text[lineStart + indent] == ' ' || text[lineStart + indent] == '\t'))
        {
            indent++;
        }

        string insertion = "\n" + text.Substring(lineStart, indent);
        Editor.SelectedText = insertion;
        e.Handled = true;
    }

    private void OnPasting(object sender, DataObjectPastingEventArgs e)
    {
        // Keep the buffer canonical: any pasted text is normalised to LF line endings.
        if (e.DataObject.GetDataPresent(DataFormats.UnicodeText))
        {
            if (e.DataObject.GetData(DataFormats.UnicodeText) is string pasted)
            {
                string normalised = LineEndings.ToBuffer(pasted);
                if (!ReferenceEquals(normalised, pasted))
                {
                    var fresh = new DataObject(DataFormats.UnicodeText, normalised);
                    e.DataObject = fresh;
                }
            }
        }
    }

    private void OnDragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void OnFileDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] paths)
        {
            FilesDropped?.Invoke(this, paths);
        }
    }

    public event EventHandler<string[]>? FilesDropped;

    private void ApplyModeLayout()
    {
        bool split = IsSplit;
        bool page = IsPage;

        // A collapsed column still keeps its minimum width, so the styles that do not use a column
        // release it instead of relying on Visibility alone.
        EditorColumn.MinWidth = page ? 0 : 120;
        EditorColumn.Width = page ? new GridLength(0) : new GridLength(1, GridUnitType.Star);
        Editor.Visibility = page ? Visibility.Collapsed : Visibility.Visible;

        Splitter.Visibility = split ? Visibility.Visible : Visibility.Collapsed;
        PreviewHost.Visibility = split ? Visibility.Visible : Visibility.Collapsed;
        PreviewColumn.MinWidth = split ? 120 : 0;
        PreviewColumn.Width = split ? new GridLength(1, GridUnitType.Star) : new GridLength(0);

        PageHost.Visibility = page ? Visibility.Visible : Visibility.Collapsed;
        PageColumn.Width = page ? new GridLength(1, GridUnitType.Star) : new GridLength(0);

        if (split || page)
        {
            RenderPreview();
        }

        if (page)
        {
            // The scroller takes the caret so the arrow and page keys move through the document.
            PageScroller.Focus();
        }
        else
        {
            Editor.Focus();
        }
    }

    private void SchedulePreviewRefresh()
    {
        if (!IsSplit && !IsPage)
        {
            return;
        }

        _previewTimer.Stop();
        _previewTimer.Start();
    }

    /// <summary>Rebuild the rendered markdown. Colours come from theme resources, so a theme change
    /// needs no rebuild; only the text, the font size and the zoom do.</summary>
    private void RenderPreview()
    {
        if (IsSplit)
        {
            double size = Math.Round(_fontSizePoints * PointsToDip * _zoom);
            Preview.FontSize = size;
            Preview.Document = MarkdownRenderer.Render(Editor.Text, size);
        }

        if (IsPage)
        {
            // The sheet itself is scaled by a layout transform, so the document always lays out at the
            // unzoomed size and keeps the same line breaks at every zoom level.
            double size = Math.Round(_fontSizePoints * PointsToDip);
            FlowDocument document = MarkdownRenderer.Render(Editor.Text, size, PageFont);
            document.ColumnWidth = PageWidthDip - (2 * PageMarginDip);
            PageView.Document = document;
        }
    }

    /// <summary>The page view reads like a document, so it uses a proportional font, not the editor's.</summary>
    private const string PageFont = "Calibri";

    private void OnEditSourceClicked(object sender, RoutedEventArgs e) => RequestSourceView();

    private void OnPageHostPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            RequestSourceView();
            e.Handled = true;
        }
    }

    private void RequestSourceView() => EditSourceRequested?.Invoke(this, EventArgs.Empty);
}
