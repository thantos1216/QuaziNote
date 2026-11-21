using QuaziNote.Core;
using Xunit;

namespace QuaziNote.Tests;

/// <summary>The Markdown toolbar and menu commands: the formatter works on an LF buffer and returns the new selection.</summary>
public class MarkdownTests
{
    [Fact]
    public void Wrap_adds_markers_around_the_selection()
    {
        TextEdit result = MarkdownFormatter.Wrap(new TextEdit("hello", 0, 5), MarkdownFormatter.BoldMarker);

        Assert.Equal("**hello**", result.Text);
        Assert.Equal(2, result.SelectionStart);
        Assert.Equal(5, result.SelectionLength);
    }

    [Fact]
    public void Wrap_removes_markers_when_already_applied()
    {
        TextEdit result = MarkdownFormatter.Wrap(new TextEdit("**hello**", 0, 9), MarkdownFormatter.BoldMarker);

        Assert.Equal("hello", result.Text);
        Assert.Equal(2, result.SelectionStart);
        Assert.Equal(5, result.SelectionLength);
    }

    [Fact]
    public void Wrap_with_no_selection_inserts_the_markers_and_places_the_caret_inside()
    {
        TextEdit result = MarkdownFormatter.Wrap(new TextEdit("xy", 1, 0), MarkdownFormatter.ItalicMarker);

        // The caret lands between the two markers, ready for typing.
        Assert.Equal("x**y", result.Text);
        Assert.Equal(2, result.SelectionStart);
        Assert.Equal(0, result.SelectionLength);
    }

    [Theory]
    [InlineData(MarkdownFormatter.BoldMarker)]
    [InlineData(MarkdownFormatter.ItalicMarker)]
    [InlineData(MarkdownFormatter.StrikeMarker)]
    [InlineData(MarkdownFormatter.CodeMarker)]
    public void Every_inline_marker_round_trips(string marker)
    {
        TextEdit wrapped = MarkdownFormatter.Wrap(new TextEdit("text", 0, 4), marker);
        Assert.Equal(marker + "text" + marker, wrapped.Text);

        // Selecting the markers as well is what turns the command off again.
        TextEdit unwrapped = MarkdownFormatter.Wrap(new TextEdit(wrapped.Text, 0, wrapped.Text.Length), marker);
        Assert.Equal("text", unwrapped.Text);
    }

    [Fact]
    public void Line_prefixes_toggle_on_and_off()
    {
        var document = new TextEdit("a\nb", 0, 3);

        TextEdit prefixed = MarkdownFormatter.ToggleLinePrefix(document, "- ");
        Assert.Equal("- a\n- b", prefixed.Text);

        TextEdit stripped = MarkdownFormatter.ToggleLinePrefix(prefixed, "- ");
        Assert.Equal("a\nb", stripped.Text);
    }

    [Theory]
    [InlineData("# ")]
    [InlineData("> ")]
    [InlineData("- ")]
    public void Block_prefixes_apply_to_every_touched_line(string prefix)
    {
        TextEdit result = MarkdownFormatter.ToggleLinePrefix(new TextEdit("one\ntwo\nthree", 0, 13), prefix);

        Assert.Equal($"{prefix}one\n{prefix}two\n{prefix}three", result.Text);
    }

    [Fact]
    public void Block_commands_expand_a_partial_selection_to_whole_lines()
    {
        // Caret inside "change me" with a two-character selection.
        TextEdit result = MarkdownFormatter.ToggleLinePrefix(new TextEdit("keep\nchange me\nkeep2", 7, 2), "- ");

        Assert.Equal("keep\n- change me\nkeep2", result.Text);
        Assert.Equal(5, result.SelectionStart);
        Assert.Equal(11, result.SelectionLength);
    }

    [Fact]
    public void Numbered_lists_count_from_one_and_strip_on_the_second_press()
    {
        TextEdit numbered = MarkdownFormatter.NumberedList(new TextEdit("one\ntwo\nthree", 0, 13));

        Assert.Equal("1. one\n2. two\n3. three", numbered.Text);
        Assert.Equal("one\ntwo\nthree", MarkdownFormatter.NumberedList(numbered).Text);
    }

    [Fact]
    public void Link_uses_the_selection_as_the_label()
    {
        TextEdit result = MarkdownFormatter.Link(new TextEdit("docs", 0, 4), "https://example.com");

        Assert.Equal("[docs](https://example.com)", result.Text);
    }

    [Fact]
    public void Link_falls_back_to_the_url_as_the_label()
    {
        TextEdit result = MarkdownFormatter.Link(new TextEdit("see ", 4, 0), "https://example.com");

        Assert.Equal("see [https://example.com](https://example.com)", result.Text);
    }

    [Fact]
    public void Link_without_a_selection_keeps_the_document_and_ends_at_the_caret()
    {
        TextEdit result = MarkdownFormatter.Link(new TextEdit("before  after", 7, 0), "https://example.com");

        Assert.Equal("before [https://example.com](https://example.com) after", result.Text);
        Assert.Equal(result.Text.Length - " after".Length, result.SelectionStart);
        Assert.Equal(0, result.SelectionLength);
    }

    [Fact]
    public void Link_with_a_selection_leaves_the_label_ready_to_retype()
    {
        TextEdit result = MarkdownFormatter.Link(new TextEdit("see docs now", 4, 4), "https://example.com");

        Assert.Equal("see [docs](https://example.com) now", result.Text);
        Assert.Equal(5, result.SelectionStart);
        Assert.Equal(4, result.SelectionLength);
    }

    [Fact]
    public void Image_keeps_the_alt_text()
    {
        TextEdit result = MarkdownFormatter.Image(new TextEdit("cat", 0, 3), "pic.png");

        Assert.Equal("![cat](pic.png)", result.Text);
    }

    [Fact]
    public void Table_inserts_the_three_row_template()
    {
        TextEdit result = MarkdownFormatter.Table(new TextEdit(string.Empty, 0, 0));

        Assert.Equal(MarkdownFormatter.TableTemplate + "\n", result.Text);
        Assert.Equal(result.Text.Length, result.SelectionStart);
    }

    [Fact]
    public void Table_is_inserted_at_the_caret_without_eating_the_document()
    {
        TextEdit result = MarkdownFormatter.Table(new TextEdit("before\nafter", 7, 0));

        Assert.StartsWith("before\n| Column | Column |", result.Text);
        Assert.EndsWith("| Cell   | Cell   |\nafter", result.Text);
    }

    [Fact]
    public void Table_always_starts_on_its_own_line()
    {
        TextEdit result = MarkdownFormatter.Table(new TextEdit("intro", 5, 0));

        Assert.Equal("intro\n" + MarkdownFormatter.TableTemplate + "\n", result.Text);
    }

    [Fact]
    public void Code_block_fences_the_selection()
    {
        TextEdit result = MarkdownFormatter.CodeBlock(new TextEdit("x = 1", 0, 5));

        Assert.Equal("```text\nx = 1\n```", result.Text);
    }

    [Fact]
    public void Clear_formatting_strips_markers_but_keeps_the_text()
    {
        const string Document = "# Heading\n> quote\n- item\n1. num\n**bold** ~~gone~~ `code`";
        TextEdit result = MarkdownFormatter.ClearFormatting(new TextEdit(Document, 0, Document.Length));

        Assert.Equal("Heading\nquote\nitem\nnum\nbold gone code", result.Text);
    }

    [Fact]
    public void Clear_formatting_unwraps_links_and_images()
    {
        const string Document = "[label](https://example.com) and ![alt](pic.png)";
        TextEdit result = MarkdownFormatter.ClearFormatting(new TextEdit(Document, 0, Document.Length));

        Assert.Equal("label and alt", result.Text);
    }
}
