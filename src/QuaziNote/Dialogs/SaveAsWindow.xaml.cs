using System.IO;
using System.Windows;
using System.Windows.Input;
using Microsoft.Win32;

namespace QuaziNote.Dialogs;

/// <summary>
/// Notepad's Save As sheet: file name, save-as type and encoding. The common file dialog has no
/// encoding selector, so the shell uses this and hands the choice to the file writer.
/// </summary>
public partial class SaveAsWindow : Window
{
    private static readonly (string Label, string Pattern)[] FileTypes =
    [
        ("Text documents (*.txt)", "*.txt"),
        ("Markdown document (*.md)", "*.md"),
        ("All files (*.*)", "*.*"),
    ];

    public string FilePath { get; private set; } = string.Empty;

    public string EncodingLabel { get; private set; } = EncodingLabels.Utf8;

    private string _directory;
    private bool _ready;

    /// <param name="suggestedExtension">Extension matching the tab's view, so a markdown tab starts on *.md.</param>
    public SaveAsWindow(string directory, string fileName, string encodingLabel, string? suggestedExtension = null)
    {
        InitializeComponent();

        _directory = directory;
        FolderBox.Text = directory;
        NameBox.Text = fileName;

        TypeCombo.ItemsSource = FileTypes.Select(t => t.Label).ToList();
        TypeCombo.SelectedIndex = IndexForExtension(suggestedExtension);

        EncodingCombo.ItemsSource = EncodingLabels.SaveAsOptions.Select(EncodingLabels.Get).ToList();
        EncodingCombo.SelectedItem = encodingLabel;
        if (EncodingCombo.SelectedItem is null)
        {
            EncodingCombo.SelectedItem = EncodingLabels.Utf8;
        }

        HintText.Text = $"Saving to {directory}";
        _ready = true;

        NameBox.Focus();
        NameBox.SelectAll();
    }

    private void OnTypeChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (!_ready)
        {
            return;
        }

        UpdateHint();
    }

    private void OnBrowse(object sender, RoutedEventArgs e)
    {
        var picker = new OpenFolderDialog
        {
            Title = "Choose a folder",
            InitialDirectory = Directory.Exists(_directory) ? _directory : null,
            Multiselect = false,
        };

        if (picker.ShowDialog(this) == true)
        {
            _directory = picker.FolderName;
            FolderBox.Text = _directory;
            UpdateHint();
        }
    }

    private void OnNameKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            OnSave(sender, e);
        }
    }

    private void OnSave(object sender, RoutedEventArgs e)
    {
        string name = NameBox.Text.Trim();
        if (name.Length == 0)
        {
            HintText.Text = "Enter a file name.";
            return;
        }

        string directory = string.IsNullOrWhiteSpace(FolderBox.Text) ? _directory : FolderBox.Text.Trim().Trim('"');
        string path = Path.IsPathRooted(name) ? name : Path.Combine(directory, name);

        (string label, string pattern) = FileTypeAt(TypeCombo.SelectedIndex);
        if (string.IsNullOrEmpty(Path.GetExtension(path)) && pattern != "*.*")
        {
            path += Path.GetExtension(pattern);
        }

        EncodingLabel = EncodingCombo.SelectedItem as string ?? EncodingLabels.Utf8;
        FilePath = Path.GetFullPath(path);
        DialogResult = true;
    }

    private (string Label, string Pattern) FileTypeAt(int index) =>
        index >= 0 && index < FileTypes.Length ? FileTypes[index] : FileTypes[0];

    private static int IndexForExtension(string? extension)
    {
        if (string.IsNullOrEmpty(extension))
        {
            return 0;
        }

        string wanted = "." + extension.TrimStart('.');
        for (int i = 0; i < FileTypes.Length; i++)
        {
            if (string.Equals(FileTypes[i].Pattern.TrimStart('*'), wanted, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return 0;
    }

    private void UpdateHint()
    {
        string name = NameBox.Text.Trim();
        string path = Path.IsPathRooted(name) ? name : Path.Combine(string.IsNullOrWhiteSpace(FolderBox.Text) ? _directory : FolderBox.Text.Trim(), name);

        try
        {
            HintText.Text = File.Exists(path) ? $"{path} already exists and will be replaced." : $"Saving to {path}";
        }
        catch (Exception)
        {
            HintText.Text = $"Saving to {path}";
        }
    }
}
