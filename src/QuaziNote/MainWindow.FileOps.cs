using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using QuaziNote.Controls;
using QuaziNote.Dialogs;
using QuaziNote.Services;

namespace QuaziNote;

/// <summary>New/open/save/close flows, recent files and session restore.</summary>
public partial class MainWindow
{
    private const string AppTitle = "QuaziNote";

    // --------------------------------------------------------------------------------------
    // Startup and session
    // --------------------------------------------------------------------------------------

    private void RestoreStartupTabs(LaunchOptions launch)
    {
        foreach (string file in launch.Files)
        {
            OpenPath(file);
        }

        bool restoredFromSession = false;
        if (Tabs.Items.Count == 0 && _settings.RestoreSession && !launch.NewWindow)
        {
            foreach (TabSession session in _settings.Session)
            {
                AddTab(RestoreTab(session), activate: false);
            }

            restoredFromSession = Tabs.Items.Count > 0;
        }

        if (Tabs.Items.Count == 0)
        {
            AddTab(CreateEditor());
        }
        else if (restoredFromSession)
        {
            Tabs.SelectedIndex = Tabs.Items.Count - 1;
        }
    }

    private EditorView RestoreTab(TabSession session)
    {
        EditorView editor = CreateEditor();
        editor.LineEnding = LineEndings.Parse(session.LineEnding);
        editor.EncodingLabel = session.Encoding;
        editor.Mode = session.ResolveMode();
        editor.Zoom = session.Zoom <= 0 ? 1.0 : session.Zoom;

        if (session.FilePath is not null && FileService.Exists(session.FilePath))
        {
            OpenResult result = FileService.Open(session.FilePath);
            if (result.Outcome == OpenOutcome.Success && result.File is not null)
            {
                editor.LoadDocument(result.File.Text, result.File.Path, result.File.EncodingLabel, result.File.LineEnding);
                return editor;
            }
        }

        editor.LoadDocument(string.Empty, null, session.Encoding, editor.LineEnding);

        if (session.IsDirty && !string.IsNullOrEmpty(session.DraftText))
        {
            editor.ReplaceAllText(session.DraftText);
        }

        return editor;
    }

    private void SaveSessionIntoSettings()
    {
        _settings.Session.Clear();

        if (!_settings.RestoreSession)
        {
            return;
        }

        foreach (TabItem item in Tabs.Items.OfType<TabItem>())
        {
            if (item.Content is not EditorView editor)
            {
                continue;
            }

            _settings.Session.Add(new TabSession
            {
                FilePath = editor.FilePath,
                DraftText = editor.IsDirty ? editor.Text : null,
                Encoding = editor.EncodingLabel,
                LineEnding = LineEndings.Label(editor.LineEnding),
                Zoom = editor.Zoom,
                Markdown = editor.Mode != EditorMode.Notepad,
                Mode = EditorModes.Key(editor.Mode),
                IsDirty = editor.IsDirty,
            });
        }
    }

    // --------------------------------------------------------------------------------------
    // New / open
    // --------------------------------------------------------------------------------------

    private TabItem NewTab(string? path = null)
    {
        EditorView editor = CreateEditor();

        if (path is not null)
        {
            editor.LineEnding = _settings.LineEndingKind;
            editor.EncodingLabel = _settings.DefaultEncoding;
        }

        return AddTab(editor);
    }

    private TabItem NewMarkdownTab()
    {
        EditorView editor = CreateEditor();
        editor.Mode = EditorMode.Markdown;
        editor.EncodingLabel = EncodingLabels.Utf8;
        editor.LineEnding = _settings.LineEndingKind;

        TabItem item = AddTab(editor);
        UpdateMarkdownToolbarVisibility();
        return item;
    }

    private void OpenWithDialog()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Open",
            Filter = FileService.TextFilter,
            Multiselect = true,
            CheckFileExists = true,
            InitialDirectory = SuggestedDirectory(),
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        foreach (string path in dialog.FileNames)
        {
            OpenPath(path);
        }
    }

    private void OpenPath(string path)
    {
        string full = FileService.ResolvePath(path, SuggestedDirectory());

        foreach (TabItem item in Tabs.Items.OfType<TabItem>())
        {
            if (item.Content is EditorView existing &&
                string.Equals(existing.FilePath, full, StringComparison.OrdinalIgnoreCase))
            {
                Tabs.SelectedItem = item;
                return;
            }
        }

        OpenResult result = FileService.Open(full);
        if (result.Outcome != OpenOutcome.Success || result.File is null)
        {
            MessageBox.Show(this, result.Message ?? $"Cannot open {full}.", AppTitle, MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        LoadedFile file = result.File;
        EditorView editor = CreateEditor();
        editor.LoadDocument(file.Text, file.Path, file.EncodingLabel, file.LineEnding, isLarge: result.Message == "large-file");

        AddTab(editor);
        NoteOpenedFile(file.Path);

        if (result.Message == "large-file")
        {
            StatusBarFlash($"{file.Name} is large; editing may be slower.");
        }
    }

    private void NoteOpenedFile(string path)
    {
        _settings.PushRecent(path);
        App.SaveSettings();
        RebuildRecentMenu();
    }

    private string SuggestedDirectory()
    {
        string? fromTab = ActiveEditor?.FilePath is string p ? Path.GetDirectoryName(p) : null;
        if (!string.IsNullOrEmpty(fromTab) && Directory.Exists(fromTab))
        {
            return fromTab;
        }

        foreach (string recent in _settings.RecentFiles)
        {
            string? dir = Path.GetDirectoryName(recent);
            if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
            {
                return dir;
            }
        }

        string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        return Directory.Exists(documents) ? documents : AppContext.BaseDirectory;
    }

    // --------------------------------------------------------------------------------------
    // Save
    // --------------------------------------------------------------------------------------

    private void SaveActive()
    {
        EditorView? editor = ActiveEditor;
        if (editor is null)
        {
            return;
        }

        if (editor.FilePath is null)
        {
            SaveActiveAs();
            return;
        }

        SaveToTab(ActiveTabOf(editor), editor, editor.FilePath, editor.EncodingLabel, editor.LineEnding);
    }

    private TabItem? ActiveTabOf(EditorView editor) =>
        Tabs.Items.OfType<TabItem>().FirstOrDefault(item => ReferenceEquals(item.Content, editor));

    private void SaveActiveAs()
    {
        EditorView? editor = ActiveEditor;
        if (editor is null)
        {
            return;
        }

        string directory = editor.FilePath is not null
            ? Path.GetDirectoryName(editor.FilePath) ?? SuggestedDirectory()
            : SuggestedDirectory();

        string extension = FileService.ExtensionFor(editor.Mode);
        string fileName = editor.FilePath is not null
            ? Path.GetFileName(editor.FilePath)
            : "Untitled" + extension;

        var dialog = new SaveAsWindow(directory, fileName, editor.EncodingLabel, extension) { Owner = this };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        if (FileService.Exists(dialog.FilePath) &&
            !string.Equals(dialog.FilePath, editor.FilePath, StringComparison.OrdinalIgnoreCase))
        {
            MessageBoxResult answer = MessageBox.Show(
                this,
                $"Replace {Path.GetFileName(dialog.FilePath)}?\n\n{dialog.FilePath}",
                AppTitle,
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (answer != MessageBoxResult.Yes)
            {
                return;
            }
        }

        if (SaveToTab(ActiveTabOf(editor), editor, dialog.FilePath, dialog.EncodingLabel, editor.LineEnding))
        {
            editor.FilePath = dialog.FilePath;
            NoteOpenedFile(dialog.FilePath);
            UpdateStatusBar();
        }
    }

    private bool SaveToTab(TabItem? item, EditorView editor, string path, string encodingLabel, LineEnding ending)
    {
        try
        {
            FileService.Save(path, editor.Text, encodingLabel, ending);
        }
        catch (UnauthorizedAccessException)
        {
            MessageBox.Show(this, $"You do not have permission to save {Path.GetFileName(path)}.", AppTitle, MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }
        catch (IOException error)
        {
            MessageBox.Show(this, $"Cannot save {Path.GetFileName(path)}.\n\n{error.Message}", AppTitle, MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }

        editor.MarkSaved(editor.Text);

        if (item is not null)
        {
            RefreshTabHeader(item);
        }

        UpdateWindowTitle();
        return true;
    }

    /// <summary>Rewrite a file in place after an encoding or line-ending change.</summary>
    private void SaveCurrentText(EditorView editor, string path, string encodingLabel, LineEnding ending)
    {
        SaveToTab(ActiveTabOf(editor), editor, path, encodingLabel, ending);
    }

    private void SaveAllTabs()
    {
        foreach (TabItem item in Tabs.Items.OfType<TabItem>().ToArray())
        {
            if (item.Content is not EditorView editor || !editor.IsDirty)
            {
                continue;
            }

            if (editor.FilePath is null)
            {
                Tabs.SelectedItem = item;
                SaveActiveAs();
                continue;
            }

            SaveToTab(item, editor, editor.FilePath, editor.EncodingLabel, editor.LineEnding);
        }
    }

    // --------------------------------------------------------------------------------------
    // Close
    // --------------------------------------------------------------------------------------

    private void CloseActiveTab()
    {
        if (Tabs.SelectedItem is TabItem item)
        {
            CloseTab(item);
        }
    }

    private void CloseTab(TabItem item)
    {
        if (item.Content is not EditorView editor)
        {
            return;
        }

        if (!ConfirmDiscard(editor))
        {
            return;
        }

        int index = Tabs.Items.IndexOf(item);
        _chrome.Remove(item);
        Tabs.Items.Remove(item);

        if (Tabs.Items.Count == 0)
        {
            // Notepad closes the window when its last tab closes.
            CloseWindow();
            return;
        }

        Tabs.SelectedIndex = Math.Min(index, Tabs.Items.Count - 1);
        UpdateStatusBar();
    }

    /// <summary>Ask about unsaved changes. Returns false when the user cancels.</summary>
    private bool ConfirmDiscard(EditorView editor)
    {
        if (!editor.IsDirty)
        {
            return true;
        }

        string name = editor.FilePath is null ? "Untitled" : Path.GetFileName(editor.FilePath);
        MessageBoxResult answer = MessageBox.Show(
            this,
            $"Save changes to {name}?",
            AppTitle,
            MessageBoxButton.YesNoCancel,
            MessageBoxImage.Warning);

        switch (answer)
        {
            case MessageBoxResult.Yes:
                TabItem? item = ActiveTabOf(editor);
                Tabs.SelectedItem = item;
                SaveActive();
                return !editor.IsDirty;

            case MessageBoxResult.No:
                return true;

            default:
                return false;
        }
    }

    private bool ConfirmDiscardAllTabs()
    {
        EditorView[] dirty = Tabs.Items.OfType<TabItem>()
            .Select(item => item.Content as EditorView)
            .Where(editor => editor is not null && editor!.IsDirty)
            .Select(editor => editor!)
            .ToArray();

        if (dirty.Length == 0)
        {
            return true;
        }

        string what = dirty.Length == 1 ? Path.GetFileName(dirty[0].FilePath ?? "Untitled") : $"{dirty.Length} tabs";
        MessageBoxResult answer = MessageBox.Show(
            this,
            $"Save changes to {what}?",
            AppTitle,
            MessageBoxButton.YesNoCancel,
            MessageBoxImage.Warning);

        switch (answer)
        {
            case MessageBoxResult.Yes:
                SaveAllTabs();
                if (!dirty.All(editor => !editor.IsDirty))
                {
                    return false;
                }

                _confirmedExit = true;
                return true;

            case MessageBoxResult.No:
                _confirmedExit = true;
                return true;

            default:
                return false;
        }
    }

    private void CloseWindow() => Close();
}
