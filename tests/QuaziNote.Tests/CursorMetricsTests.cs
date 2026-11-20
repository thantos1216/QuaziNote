using System.Globalization;
using QuaziNote.Core;
using Xunit;

namespace QuaziNote.Tests;

/// <summary>Status-bar metrics ("Ln 3, Col 12", "1,024 characters") and the Go To Line arithmetic.</summary>
public class CursorMetricsTests
{
    [Theory]
    [InlineData('\n', true)]
    [InlineData('\r', true)]
    [InlineData('\u2028', true)]
    [InlineData('\u2029', true)]
    [InlineData(' ', false)]
    [InlineData('\t', false)]
    public void Line_break_recognition_matches_the_text_stack(char c, bool expected)
    {
        Assert.Equal(expected, CursorMetrics.IsLineBreak(c));
    }

    [Fact]
    public void Locate_counts_lines_from_zero_and_columns_from_one()
    {
        const string Text = "abc\ndefg";

        Assert.Equal((0, 1), CursorMetrics.Locate(Text, 0));
        Assert.Equal((0, 4), CursorMetrics.Locate(Text, 3));
        Assert.Equal((1, 1), CursorMetrics.Locate(Text, 4));
        Assert.Equal((1, 4), CursorMetrics.Locate(Text, 7));
    }

    [Fact]
    public void Locate_treats_a_crlf_pair_as_one_break()
    {
        const string Text = "abc\r\ndef";

        (int line, int column) = CursorMetrics.Locate(Text, 5);
        Assert.Equal((1, 1), (line, column));
    }

    [Fact]
    public void Locate_clamps_out_of_range_carets()
    {
        Assert.Equal((0, 4), CursorMetrics.Locate("abc", 99));
        Assert.Equal((0, 1), CursorMetrics.Locate("abc", -5));
    }

    [Fact]
    public void IndexOfLine_finds_the_start_of_each_line()
    {
        const string Text = "abc\ndefg";

        Assert.Equal(0, CursorMetrics.IndexOfLine(Text, 1));
        Assert.Equal(4, CursorMetrics.IndexOfLine(Text, 2));
        Assert.Equal(0, CursorMetrics.IndexOfLine(Text, 0));
        Assert.Equal(Text.Length, CursorMetrics.IndexOfLine(Text, 9));
    }

    [Fact]
    public void MaxLine_reports_the_total_line_count()
    {
        Assert.Equal(1, CursorMetrics.MaxLine(string.Empty));
        Assert.Equal(1, CursorMetrics.MaxLine("single"));
        Assert.Equal(3, CursorMetrics.MaxLine("a\nb\nc"));
        Assert.Equal(3, CursorMetrics.MaxLine("a\r\nb\r\nc"));
    }

    [Fact]
    public void Line_and_column_are_formatted_like_notepad()
    {
        Assert.Equal("Ln 1, Col 1", CursorMetrics.FormatLineColumn(1, 1));
        Assert.Equal("Ln 12, Col 340", CursorMetrics.FormatLineColumn(12, 340));
    }

    [Fact]
    public void Character_count_uses_the_local_grouping_and_plural()
    {
        string grouped = 1234.ToString("N0", CultureInfo.CurrentCulture);

        Assert.Equal($"{grouped} characters", CursorMetrics.FormatCharacterCount(1234));
        Assert.Equal("1 character", CursorMetrics.FormatCharacterCount(1));
        Assert.Equal("0 characters", CursorMetrics.FormatCharacterCount(0));
    }

    [Fact]
    public void Selection_text_only_appears_when_something_is_selected()
    {
        Assert.Equal("1 character selected", CursorMetrics.FormatSelection(1));
        Assert.Equal("9 characters selected", CursorMetrics.FormatSelection(9));
    }

    [Fact]
    public void Status_bar_line_column_tracks_the_caret_through_a_document()
    {
        const string Text = "alpha\nbeta\ngamma";

        (int line, int column) = CursorMetrics.Locate(Text, Text.Length);
        Assert.Equal("Ln 3, Col 6", CursorMetrics.FormatLineColumn(line + 1, column));
    }
}
