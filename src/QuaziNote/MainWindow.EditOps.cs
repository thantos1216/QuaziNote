using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using QuaziNote.Controls;
using QuaziNote.Dialogs;
using QuaziNote.Services;

namespace QuaziNote;

/// <summary>Edit and View commands: find, replace, go to, markdown, zoom, theme, rendering and printing.</summary>
public partial class MainWindow
{
    // --------------------------------------------------------------------------------------
    // Find and replace
    // --------------------------------------------------------------------------------------

    private void ShowFindBar(bool showReplace, string? prefill = null)
    {
        EditorView? editor = ActiveEditor;
        if (editor is null)
        {
            return;
        }

        FindBarHost.Visibility = Visibility.Visible;
        FindBar.ShowFor(editor, showReplace, prefill ?? editor.SelectedText());
    }

    private void HideFindBar()
    {
        FindBar.Close();
        FindBarHost.Visibility = Visibility.Collapsed;
        ActiveEditor?.FocusEditor();
    }

    private void OnFindBarClosed(object? sender, EventArgs e) => HideFindBar();

    private void FindNext()
    {
        if (!FindBar.IsOpen)
        {
            ShowFindBar(false);
            return;
        }

        FindBar.SearchNext();
    }

    private void FindPrevious()
    {
        if (!FindBar.IsOpen)
        {
            ShowFindBar(false);
            return;
        }

        FindBar.SearchPrevious();
    }

    private void ShowGoToLine()
    {
        EditorView? editor = ActiveEditor;
        if (editor is null)
        {
            return;
        }

        (int currentLine, _) = editor.CaretPosition();
        int maxLine = LineEndings.CountLines(editor.Text) + 1;

        var dialog = new GotoLineWindow(maxLine, currentLine) { Owner = this };
        if (dialog.ShowDialog() == true)
        {
            editor.SelectLine(dialog.SelectedLine);
            editor.FocusEditor();
            UpdateStatusBar();
        }
    }

    // --------------------------------------------------------------------------------------
    // Insertions
    // --------------------------------------------------------------------------------------

    private void InsertTimeDate() => ActiveEditor?.InsertAtCaret(TimeStamp.Now());

    /// <summary>Search the configured engine (Settings ▸ Search engine) for the selection.</summary>
    private void SearchWithEngine()
    {
        EditorView? editor = ActiveEditor;
        if (editor is null)
        {
            return;
        }

        string term = editor.SelectedText().Trim();
        if (term.Length == 0)
        {
            StatusBarFlash($"Select the text to search for on {_settings.WebSearch.Label}.");
            return;
        }

        OpenBrowser(_settings.WebSearch.SearchUrl(term));
    }

    private void DefineWithEngine()
    {
        string term = ActiveEditor?.SelectedText().Trim() ?? string.Empty;
        if (term.Length == 0)
        {
            StatusBarFlash("Select a word to define.");
            return;
        }

        OpenBrowser(_settings.WebSearch.DefineUrl(term));
    }

    private void SetSearchEngine(WebSearchEngine engine)
    {
        _settings.WebSearch = engine;
        App.SaveSettings();
        SyncCheckableMenuItems();
        StatusBarFlash($"Search engine set to {engine.Label}.");
    }

    /// <summary>Turn the markdown and code colours on or off for every open tab.</summary>
    private void SetSyntaxColours(bool enabled)
    {
        _settings.SyntaxColours = enabled;
        App.SaveSettings();

        foreach (EditorView editor in OpenEditors())
        {
            editor.RefreshSyntaxLayer();
        }

        SyncCheckableMenuItems();
        StatusBarFlash(enabled ? "Syntax colours on." : "Syntax colours off.");
    }

    private IEnumerable<EditorView> OpenEditors() =>
        Tabs.Items.OfType<TabItem>().Select(item => item.Content).OfType<EditorView>();

    private static void OpenBrowser(string uri)
    {
        try
        {
            Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true });
        }
        catch (Exception error)
        {
            MessageBox.Show($"QuaziNote could not open the browser.\n\n{error.Message}", AppTitle, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    // --------------------------------------------------------------------------------------
    // Markdown
    // --------------------------------------------------------------------------------------

    private void ApplyWrap(string marker)
    {
        EditorView? editor = ActiveEditor;
        if (editor is not null)
        {
            editor.ApplyEdit(MarkdownFormatter.Wrap(editor.CurrentEdit(), marker));
        }
    }

    private void ApplyLinePrefix(string prefix)
    {
        EditorView? editor = ActiveEditor;
        if (editor is not null)
        {
            editor.ApplyEdit(MarkdownFormatter.ToggleLinePrefix(editor.CurrentEdit(), prefix));
        }
    }

    private void ApplyNumberedList()
    {
        EditorView? editor = ActiveEditor;
        if (editor is not null)
        {
            editor.ApplyEdit(MarkdownFormatter.NumberedList(editor.CurrentEdit()));
        }
    }

    private void InsertLink()
    {
        EditorView? editor = ActiveEditor;
        if (editor is null)
        {
            return;
        }

        string label = editor.SelectedText().Trim();
        var prompt = new InputPromptWindow("Insert link", "Web address (https://...)", "https://") { Owner = this };
        if (prompt.ShowDialog() != true || prompt.Value.Length == 0)
        {
            return;
        }

        // The link is spliced into the live document: selected words become the label, and with
        // nothing selected the address goes at the caret.
        editor.ApplyEdit(MarkdownFormatter.Link(editor.CurrentEdit(), prompt.Value));
        if (label.Length == 0)
        {
            StatusBarFlash("Link inserted at the caret.");
        }
    }

    private void InsertImage()
    {
        EditorView? editor = ActiveEditor;
        if (editor is null)
        {
            return;
        }

        var prompt = new InputPromptWindow("Insert image", "Image address (https://...)", "https://") { Owner = this };
        if (prompt.ShowDialog() != true || prompt.Value.Length == 0)
        {
            return;
        }

        TextEdit doc = editor.CurrentEdit();
        int selectionEnd = doc.SelectionStart + doc.SelectionLength;
        string alt = doc.Text.Substring(doc.SelectionStart, doc.SelectionLength);
        if (alt.Length == 0)
        {
            alt = "image";
        }

        string markdown = $"![{alt}]({prompt.Value})";
        editor.ApplyEdit(new TextEdit(doc.Text[..doc.SelectionStart] + markdown + doc.Text[selectionEnd..], doc.SelectionStart + markdown.Length, 0));
    }

    private void InsertTable()
    {
        EditorView? editor = ActiveEditor;
        if (editor is not null)
        {
            editor.ApplyEdit(MarkdownFormatter.Table(editor.CurrentEdit()));
        }
    }

    private void InsertCodeBlock()
    {
        EditorView? editor = ActiveEditor;
        if (editor is not null)
        {
            editor.ApplyEdit(MarkdownFormatter.CodeBlock(editor.CurrentEdit()));
        }
    }

    private void ClearMarkdownFormatting()
    {
        EditorView? editor = ActiveEditor;
        if (editor is not null)
        {
            editor.ApplyEdit(MarkdownFormatter.ClearFormatting(editor.CurrentEdit()));
        }
    }

    private void ToggleMarkdown()
    {
        EditorView? editor = ActiveEditor;
        if (editor is null)
        {
            return;
        }

        // The shortcut switches between the markdown source view and the split view; it never drops
        // a tab back to plain notepad, which the style submenu does.
        SetEditorMode(EditorModes.ToggleSplit(editor.Mode));
    }

    /// <summary>Menu command for the split view: a plain or markdown tab opens split, a split tab closes it.</summary>
    private void OpenSplitPreview()
    {
        EditorView? editor = ActiveEditor;
        if (editor is null)
        {
            return;
        }

        SetEditorMode(EditorModes.ToggleSplit(editor.Mode));
    }

    private void SetEditorMode(EditorMode mode)
    {
        EditorView? editor = ActiveEditor;
        if (editor is null)
        {
            return;
        }

        editor.Mode = mode;
        UpdateMarkdownToolbarVisibility();
        string hint = mode == EditorMode.Page ? " Escape, or Edit source, returns to the text." : string.Empty;
        StatusBarFlash($"View: {EditorModes.Label(mode)}.{hint}");
    }

    /// <summary>
    /// Ctrl+Alt+P shows the rendered markdown as a full window page. The view borrows the window, so
    /// leaving it returns to whichever style the tab was using.
    /// </summary>
    private void TogglePageView()
    {
        EditorView? editor = ActiveEditor;
        if (editor is null)
        {
            return;
        }

        SetEditorMode(EditorModes.TogglePage(editor.Mode, editor.PageReturnMode));
    }

    // --------------------------------------------------------------------------------------
    // Zoom, word wrap, status bar
    // --------------------------------------------------------------------------------------

    private void ZoomBy(double delta) => SetZoom((ActiveEditor?.Zoom ?? 1.0) + delta);

    private void SetZoom(double factor)
    {
        EditorView? editor = ActiveEditor;
        if (editor is null)
        {
            return;
        }

        editor.Zoom = factor;
        UpdateStatusBar();
    }

    private void ToggleWordWrap()
    {
        EditorView? editor = ActiveEditor;
        if (editor is not null)
        {
            editor.WordWrap = !editor.WordWrap;
        }

        _settings.WordWrap = editor?.WordWrap ?? !_settings.WordWrap;
        App.SaveSettings();
        SyncCheckableMenuItems();
    }

    private void ToggleStatusBar()
    {
        _settings.ShowStatusBar = !_settings.ShowStatusBar;
        App.SaveSettings();
        UpdateStatusBar();
        SyncCheckableMenuItems();
    }

    // --------------------------------------------------------------------------------------
    // Font
    // --------------------------------------------------------------------------------------

    private void ShowFontDialog()
    {
        EditorView? editor = ActiveEditor;
        if (editor is null)
        {
            return;
        }

        var current = new FontChoice(editor.FontFamilyName, editor.FontStyleDisplay(), editor.FontSizePoints);
        var dialog = new FontSettingsWindow(current) { Owner = this };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        FontChoice choice = dialog.Choice;
        foreach (TabItem item in Tabs.Items.OfType<TabItem>())
        {
            if (item.Content is EditorView other)
            {
                other.FontFamilyName = choice.Family;
                other.FontSizePoints = choice.SizePoints;
                other.SetStyle(choice.Bold, choice.Italic);
            }
        }

        _settings.FontFamily = choice.Family;
        _settings.FontSize = choice.SizePoints;
        App.SaveSettings();
    }

    // --------------------------------------------------------------------------------------
    // Theme and rendering
    // --------------------------------------------------------------------------------------

    private void SetTheme(AppTheme theme)
    {
        _settings.ThemeKind = theme;
        App.SaveSettings();
        App.ApplyTheme();

        WindowTheme.ApplyTitleBar(this, App.TitleBarShouldBeDark());
        SyncCheckableMenuItems();
    }

    private void SetRenderMode(string mode)
    {
        _settings.RenderMode = mode;
        App.SaveSettings();
        SyncCheckableMenuItems();
        StatusBarFlash($"Rendering set to {mode}. Restart QuaziNote to apply it.");
    }

    private void ShowDiagnostics() => new DiagnosticsWindow(this) { Owner = this }.ShowDialog();

    // --------------------------------------------------------------------------------------
    // Printing
    // --------------------------------------------------------------------------------------

    private void ShowPageSetup()
    {
        var dialog = new PageSetupWindow(_pageSetup) { Owner = this };
        if (dialog.ShowDialog() == true)
        {
            _pageSetup = dialog.Result;
        }
    }

    private void PrintActive()
    {
        EditorView? editor = ActiveEditor;
        if (editor is null)
        {
            return;
        }

        try
        {
            PrintService.PrintInteractively(
                this,
                LineEndings.Convert(editor.Text, LineEnding.Windows),
                new System.Windows.Media.FontFamily(editor.FontFamilyName),
                editor.FontSizePoints * EditorView.PointsToDip,
                _pageSetup,
                editor.FontBold,
                editor.FontItalic);
        }
        catch (Exception error)
        {
            MessageBox.Show(this, $"Cannot print.\n\n{error.Message}", AppTitle, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}
