using QuaziNote.Core;
using Xunit;

namespace QuaziNote.Tests;

/// <summary>Line-ending detection, the LF internal buffer, and the conversion used when saving.</summary>
public class LineEndingTests
{
    [Theory]
    [InlineData(LineEnding.Windows, "\r\n")]
    [InlineData(LineEnding.Unix, "\n")]
    [InlineData(LineEnding.Mac, "\r")]
    public void Sequence_matches_the_enum(LineEnding ending, string sequence)
    {
        Assert.Equal(sequence, LineEndings.Sequence(ending));
    }

    [Theory]
    [InlineData(LineEnding.Windows, "Windows (CRLF)")]
    [InlineData(LineEnding.Unix, "Unix (LF)")]
    [InlineData(LineEnding.Mac, "Macintosh (CR)")]
    public void Label_matches_the_notepad_status_bar(LineEnding ending, string label)
    {
        Assert.Equal(label, LineEndings.Label(ending));
        Assert.Equal(ending, LineEndings.Parse(label));
    }

    [Fact]
    public void Detect_prefers_crlf_when_the_document_mixes_styles()
    {
        Assert.Equal(LineEnding.Windows, LineEndings.Detect("a\r\nb\r\nc"));
        Assert.Equal(LineEnding.Windows, LineEndings.Detect("a\r\nb\nc"));
        Assert.Equal(LineEnding.Unix, LineEndings.Detect("a\nb\nc"));
        Assert.Equal(LineEnding.Mac, LineEndings.Detect("a\rb\rc"));
    }

    [Fact]
    public void Detect_keeps_the_default_for_a_single_line_document()
    {
        Assert.Equal(LineEnding.Windows, LineEndings.Detect(string.Empty));
        Assert.Equal(LineEnding.Windows, LineEndings.Detect("only one line"));
    }

    [Fact]
    public void ToBuffer_normalizes_every_break_to_lf()
    {
        Assert.Equal("a\nb\nc\n\nd", LineEndings.ToBuffer("a\r\nb\rc\n\nd"));
        Assert.Equal("no breaks here", LineEndings.ToBuffer("no breaks here"));
        Assert.Equal(string.Empty, LineEndings.ToBuffer(string.Empty));
    }

    [Theory]
    [InlineData(LineEnding.Windows, "a\r\nb")]
    [InlineData(LineEnding.Unix, "a\nb")]
    [InlineData(LineEnding.Mac, "a\rb")]
    public void Convert_writes_the_requested_break(LineEnding ending, string expected)
    {
        Assert.Equal(expected, LineEndings.Convert("a\nb", ending));
    }

    [Theory]
    [InlineData("", 1)]
    [InlineData("one line", 1)]
    [InlineData("a\nb\nc", 3)]
    [InlineData("trailing break\n", 2)]
    [InlineData("a\r\nb\r\nc", 3)]
    public void CountLines_counts_logical_lines(string text, int expected)
    {
        Assert.Equal(expected, LineEndings.CountLines(text));
    }

    [Fact]
    public void Saving_and_reopening_preserves_the_detected_style()
    {
        string unix = LineEndings.Convert("first\nsecond\nthird", LineEnding.Unix);

        Assert.Equal(LineEnding.Unix, LineEndings.Detect(unix));
        Assert.Equal("first\nsecond\nthird", LineEndings.ToBuffer(unix));
    }
}
