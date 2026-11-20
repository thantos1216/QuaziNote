using System.IO;
using QuaziNote.Core;
using QuaziNote.Services;
using Xunit;

namespace QuaziNote.Tests;

/// <summary>
/// The open/save path, checked byte for byte: what QuaziNote writes must be readable by other
/// editors, and what it reads must come back unchanged.
/// </summary>
public class FileServiceTests : IDisposable
{
    private const string Text = "first line\r\nsecond line\nthird line\r\n\r\naccented: \u00E9\u00E8 \u2014 end";

    private readonly string _directory;

    public FileServiceTests()
    {
        _directory = Path.Combine(Path.GetTempPath(), "quazinote-files-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_directory, recursive: true);
        }
        catch (IOException)
        {
            // Best effort cleanup of the scratch directory.
        }
    }

    private string TempPath(string name = "doc.txt") => Path.Combine(_directory, name);

    [Theory]
    [InlineData("UTF-8")]
    [InlineData("UTF-8 BOM")]
    [InlineData("Unicode")]
    [InlineData("ANSI")]
    public void Saving_writes_exactly_the_selected_encoding(string label)
    {
        string path = TempPath($"{label.Replace(' ', '_')}.txt");

        FileService.Save(path, Text, label, LineEnding.Windows);

        byte[] expected = TextEncodingService.Encode(LineEndings.Convert(Text, LineEnding.Windows), EncodingLabels.Parse(label));
        Assert.Equal(expected, File.ReadAllBytes(path));
    }

    [Theory]
    [InlineData("UTF-8", LineEnding.Windows)]
    [InlineData("UTF-8", LineEnding.Unix)]
    [InlineData("UTF-8", LineEnding.Mac)]
    [InlineData("Unicode", LineEnding.Windows)]
    [InlineData("Unicode", LineEnding.Unix)]
    [InlineData("ANSI", LineEnding.Mac)]
    public void Saving_then_opening_returns_the_same_document(string label, LineEnding ending)
    {
        string path = TempPath($"{label.Replace(' ', '_')}_{ending}.txt");

        FileService.Save(path, Text, label, ending);
        OpenResult result = FileService.Open(path);

        Assert.Equal(OpenOutcome.Success, result.Outcome);
        Assert.NotNull(result.File);
        Assert.Equal(LineEndings.ToBuffer(Text), result!.File!.Text);
        Assert.Equal(label, result.File.EncodingLabel);
        Assert.Equal(ending, result.File.LineEnding);
        Assert.Equal(path, result.File.Path);
        Assert.Equal(Path.GetFileName(path), result.File.Name);
        Assert.Null(result.Message);
    }

    [Fact]
    public void An_open_file_reports_lf_lines_but_keeps_the_file_style()
    {
        string path = TempPath("mixed.txt");
        File.WriteAllBytes(path, TextEncodingService.Encode("a\r\nb\r\nc", EncodingKind.Utf8));

        LoadedFile file = FileService.Open(path).File!;

        Assert.Equal("a\nb\nc", file.Text);
        Assert.Equal(LineEnding.Windows, file.LineEnding);
        Assert.Equal("UTF-8", file.EncodingLabel);
    }

    [Fact]
    public void Saving_reuses_the_existing_style_when_the_buffer_changes()
    {
        string path = TempPath("style.txt");
        FileService.Save(path, "a\nb", "UTF-8", LineEnding.Unix);

        byte[] unixBytes = File.ReadAllBytes(path);
        FileService.Save(path, FileService.Open(path).File!.Text + "\nc", "UTF-8", LineEnding.Unix);

        Assert.NotEqual(unixBytes, File.ReadAllBytes(path));
        Assert.Equal("a\nb\nc", LineEndings.ToBuffer(File.ReadAllText(path)));
        Assert.Equal(LineEnding.Unix, FileService.Open(path).File!.LineEnding);
    }

    [Fact]
    public void An_empty_file_reads_as_empty_utf8()
    {
        string path = TempPath("empty.txt");
        File.WriteAllBytes(path, []);

        LoadedFile file = FileService.Open(path).File!;

        Assert.Equal(string.Empty, file.Text);
        Assert.Equal("UTF-8", file.EncodingLabel);
        Assert.Equal(LineEnding.Windows, file.LineEnding);
    }

    [Fact]
    public void A_utf16_file_with_a_bom_is_reported_as_unicode()
    {
        string path = TempPath("utf16.txt");
        File.WriteAllBytes(path, TextEncodingService.Encode("one\r\ntwo", EncodingKind.Unicode));

        LoadedFile file = FileService.Open(path).File!;

        Assert.Equal("Unicode", file.EncodingLabel);
        Assert.Equal("one\ntwo", file.Text);
    }

    [Fact]
    public void A_non_utf8_file_is_reported_as_ansi()
    {
        string path = TempPath("ansi.txt");
        File.WriteAllBytes(path, new byte[] { 0x63, 0x61, 0x66, 0xE9 });

        LoadedFile file = FileService.Open(path).File!;

        Assert.Equal("ANSI", file.EncodingLabel);
        Assert.Equal("caf\u00E9", file.Text);
    }

    [Fact]
    public void Opening_a_missing_file_reports_it_without_throwing()
    {
        OpenResult result = FileService.Open(Path.Combine(_directory, "does-not-exist.txt"));

        Assert.Equal(OpenOutcome.NotFound, result.Outcome);
        Assert.Null(result.File);
        Assert.NotNull(result.Message);
    }

    [Fact]
    public void Saving_creates_missing_directories()
    {
        string path = Path.Combine(_directory, "nested", "deeper", "note.txt");

        FileService.Save(path, "content", "UTF-8", LineEnding.Windows);

        Assert.True(FileService.Exists(path));
        Assert.Equal("content", FileService.Open(path).File!.Text);
    }

    [Fact]
    public void Saving_leaves_no_temporary_file_behind()
    {
        string path = TempPath("atomic.txt");

        FileService.Save(path, "first", "UTF-8", LineEnding.Windows);
        Assert.False(File.Exists(path + ".tmp-quazinote"));

        FileService.Save(path, "second", "UTF-8", LineEnding.Windows);
        Assert.False(File.Exists(path + ".tmp-quazinote"));
        Assert.Equal("second", FileService.Open(path).File!.Text);
    }

    [Fact]
    public void A_read_only_file_is_reported_as_not_writable()
    {
        string path = TempPath("readonly.txt");
        FileService.Save(path, "locked", "UTF-8", LineEnding.Windows);

        Assert.True(FileService.IsWritable(path));

        new FileInfo(path).IsReadOnly = true;
        try
        {
            Assert.False(FileService.IsWritable(path));
        }
        finally
        {
            new FileInfo(path).IsReadOnly = false;
        }
    }

    [Fact]
    public void A_new_file_is_writable_when_its_folder_exists()
    {
        Assert.True(FileService.IsWritable(Path.Combine(_directory, "brand-new.txt")));
        Assert.False(FileService.IsWritable(Path.Combine(_directory, "no-such-folder", "x.txt")));
    }

    [Fact]
    public void Typed_paths_are_cleaned_up_before_use()
    {
        string expected = Path.GetFullPath(Path.Combine(_directory, "notes.txt"));

        Assert.Equal(expected, FileService.ResolvePath("notes.txt", _directory));
        Assert.Equal(expected, FileService.ResolvePath("\"notes.txt\"", _directory));
        Assert.Equal(expected, FileService.ResolvePath($"\"{expected}\""));
        Assert.Equal(expected, FileService.ResolvePath(Path.Combine(_directory, "sub", "..", "notes.txt")));
    }

    [Fact]
    public void The_default_extension_is_txt()
    {
        Assert.Equal(".txt", FileService.DefaultExtension);
    }
}
