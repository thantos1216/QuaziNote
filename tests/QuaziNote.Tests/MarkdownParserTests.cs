using QuaziNote.Core;
using Xunit;

namespace QuaziNote.Tests;

/// <summary>The markdown reader that feeds the split preview pane.</summary>
public class MarkdownParserTests
{
    [Fact]
    public void Headings_keep_their_level_and_the_trailing_hashes_are_dropped()
    {
        List<MarkdownBlock> blocks = MarkdownParser.Parse("# One\n### Three ##\nplain line");

        Assert.Collection(
            blocks,
            block =>
            {
                Assert.Equal(MarkdownBlockKind.Heading, block.Kind);
                Assert.Equal(1, block.Level);
                Assert.Equal("One", block.Text);
            },
            block =>
            {
                Assert.Equal(MarkdownBlockKind.Heading, block.Kind);
                Assert.Equal(3, block.Level);
                Assert.Equal("Three", block.Text);
            },
            block =>
            {
                Assert.Equal(MarkdownBlockKind.Paragraph, block.Kind);
                Assert.Equal("plain line", block.Text);
            });
    }

    [Fact]
    public void Lists_and_quotes_become_their_own_blocks()
    {
        List<MarkdownBlock> blocks = MarkdownParser.Parse("- one\n- two\n\n3. three\n4. four\n\n> quoted");

        Assert.Equal(MarkdownBlockKind.BulletList, blocks[0].Kind);
        Assert.Equal(new[] { "one", "two" }, blocks[0].Items);
        Assert.Equal(MarkdownBlockKind.NumberedList, blocks[1].Kind);
        Assert.Equal(new[] { "three", "four" }, blocks[1].Items);
        Assert.Equal(MarkdownBlockKind.Quote, blocks[2].Kind);
        Assert.Equal("quoted", blocks[2].Text);
    }

    [Fact]
    public void Task_list_items_keep_their_checkbox_state()
    {
        List<MarkdownBlock> blocks = MarkdownParser.Parse("- [ ] open\n- [x] done");

        Assert.Equal(MarkdownBlockKind.BulletList, blocks[0].Kind);
        Assert.Equal(new[] { "[ ] open", "[x] done" }, blocks[0].Items);
    }

    [Fact]
    public void Indented_list_items_record_their_depth()
    {
        List<MarkdownBlock> blocks = MarkdownParser.Parse("- one\n  - two\n    - three\n- four");

        Assert.Single(blocks);
        Assert.Equal(new[] { "one", "two", "three", "four" }, blocks[0].Items);
        Assert.Equal(new[] { 0, 1, 2, 0 }, blocks[0].Depths);
    }

    [Fact]
    public void Ordered_lists_record_depth_the_same_way()
    {
        List<MarkdownBlock> blocks = MarkdownParser.Parse("1. one\n   1. two");

        Assert.Equal(new[] { "one", "two" }, blocks[0].Items);
        Assert.Equal(new[] { 0, 1 }, blocks[0].Depths);
    }

    [Fact]
    public void Fenced_code_keeps_its_lines_verbatim()
    {
        List<MarkdownBlock> blocks = MarkdownParser.Parse("```csharp\nvar x = 1;\n// not a heading\n```");

        Assert.Single(blocks);
        Assert.Equal(MarkdownBlockKind.Code, blocks[0].Kind);
        Assert.Equal("var x = 1;\n// not a heading", blocks[0].Text);
    }

    [Fact]
    public void Tables_split_into_headers_and_rows()
    {
        List<MarkdownBlock> blocks = MarkdownParser.Parse("| Name | Note |\n| --- | --- |\n| a | b |\n| c | d |");

        Assert.Single(blocks);
        MarkdownBlock table = blocks[0];
        Assert.Equal(MarkdownBlockKind.Table, table.Kind);
        Assert.Equal(new[] { "Name", "Note" }, table.Headers);
        Assert.Equal(2, table.Rows.Count);
        Assert.Equal(new[] { "a", "b" }, table.Rows[0]);
    }

    [Fact]
    public void A_table_row_count_mismatch_still_reads()
    {
        List<MarkdownBlock> blocks = MarkdownParser.Parse("| Name | Note |\n| --- | --- |\n| only-one |");

        Assert.Single(blocks[0].Rows);
        Assert.Single(blocks[0].Rows[0]);
    }

    [Fact]
    public void A_horizontal_rule_is_not_a_bullet()
    {
        List<MarkdownBlock> blocks = MarkdownParser.Parse("text\n\n---\n\nmore");

        Assert.Equal(3, blocks.Count);
        Assert.Equal(MarkdownBlockKind.Rule, blocks[1].Kind);
    }

    [Fact]
    public void Emphasis_and_links_split_into_runs()
    {
        List<MarkdownInline> runs = MarkdownParser.ParseInlines("a **bold** and *italic* with [text](https://example.com/x)");

        Assert.Contains(runs, run => run.Kind == MarkdownInlineKind.Strong && run.Text == "bold");
        Assert.Contains(runs, run => run.Kind == MarkdownInlineKind.Emphasis && run.Text == "italic");
        Assert.Contains(
            runs,
            run => run.Kind == MarkdownInlineKind.Link
                && run.Text == "text"
                && run.Url == "https://example.com/x");
    }

    [Fact]
    public void Strikethrough_and_inline_code_are_recognised()
    {
        List<MarkdownInline> runs = MarkdownParser.ParseInlines("~~gone~~ and `keep literal`");

        Assert.Contains(runs, run => run.Kind == MarkdownInlineKind.Strike && run.Text == "gone");
        Assert.Contains(runs, run => run.Kind == MarkdownInlineKind.Code && run.Text == "keep literal");
    }

    [Fact]
    public void Snake_case_underscores_stay_plain_text()
    {
        List<MarkdownInline> runs = MarkdownParser.ParseInlines("some_variable_name");

        Assert.Single(runs);
        Assert.Equal(MarkdownInlineKind.Text, runs[0].Kind);
        Assert.Equal("some_variable_name", runs[0].Text);
    }

    [Fact]
    public void Escaped_markers_are_literal()
    {
        List<MarkdownInline> runs = MarkdownParser.ParseInlines(@"not \*\*bold\*\* here");

        Assert.Equal("not **bold** here", string.Concat(runs.Select(run => run.Text)));
        Assert.DoesNotContain(runs, run => run.Kind == MarkdownInlineKind.Strong);
    }

    [Fact]
    public void Unmatched_markers_stay_literal()
    {
        List<MarkdownInline> runs = MarkdownParser.ParseInlines("2 * 3 and 4 * 5");

        Assert.Equal("2 * 3 and 4 * 5", string.Concat(runs.Select(run => run.Text)));
    }

    [Fact]
    public void Italic_inside_bold_keeps_both_styles()
    {
        List<MarkdownInline> runs = MarkdownParser.ParseInlines("**Hello *World* there**");

        MarkdownInline strong = runs.Single(run => run.Kind == MarkdownInlineKind.Strong);
        Assert.Equal("Hello *World* there", strong.Text);
        Assert.Contains(strong.Children, run => run.Kind == MarkdownInlineKind.Emphasis && run.Text == "World");
    }

    [Fact]
    public void Strikethrough_inside_bold_keeps_both_styles()
    {
        List<MarkdownInline> runs = MarkdownParser.ParseInlines("**keep ~~gone~~ here**");

        MarkdownInline strong = runs.Single(run => run.Kind == MarkdownInlineKind.Strong);
        Assert.Contains(strong.Children, run => run.Kind == MarkdownInlineKind.Strike && run.Text == "gone");
    }

    [Fact]
    public void The_three_star_tail_closes_the_inner_italic()
    {
        List<MarkdownInline> runs = MarkdownParser.ParseInlines("**Hello *World***");

        MarkdownInline strong = runs.Single(run => run.Kind == MarkdownInlineKind.Strong);
        Assert.Contains(strong.Children, run => run.Kind == MarkdownInlineKind.Emphasis && run.Text == "World");

        // No asterisk of the sentence is left behind as literal text.
        Assert.DoesNotContain(runs, run => run.Kind == MarkdownInlineKind.Text && run.Text.Contains('*'));
    }

    [Fact]
    public void Three_stars_around_one_word_are_bold_and_italic()
    {
        List<MarkdownInline> runs = MarkdownParser.ParseInlines("***both***");

        MarkdownInline strong = runs.Single(run => run.Kind == MarkdownInlineKind.Strong);
        MarkdownInline italic = strong.Children.Single(run => run.Kind == MarkdownInlineKind.Emphasis);
        Assert.Equal("both", italic.Text);
    }

    [Fact]
    public void Link_labels_can_be_emphasised()
    {
        List<MarkdownInline> runs = MarkdownParser.ParseInlines("[**docs**](https://example.com)");

        MarkdownInline link = runs.Single(run => run.Kind == MarkdownInlineKind.Link);
        Assert.Equal("**docs**", link.Text);
        Assert.Contains(link.Children, run => run.Kind == MarkdownInlineKind.Strong && run.Text == "docs");
    }

    [Fact]
    public void A_single_column_table_reads()
    {
        List<MarkdownBlock> blocks = MarkdownParser.Parse("| H |\n| --- |\n| v |");

        Assert.Single(blocks);
        Assert.Equal(MarkdownBlockKind.Table, blocks[0].Kind);
        Assert.Equal(new[] { "H" }, blocks[0].Headers);
        Assert.Equal(new[] { "v" }, blocks[0].Rows[0]);
    }

    [Fact]
    public void Links_only_take_http_https_and_mailto()
    {
        const string scripted = "[bad](javascript:alert(1))";
        List<MarkdownInline> runs = MarkdownParser.ParseInlines(scripted);

        Assert.DoesNotContain(runs, run => run.Kind == MarkdownInlineKind.Link);
        Assert.Equal(scripted, string.Concat(runs.Select(run => run.Text)));

        Assert.Contains(
            MarkdownParser.ParseInlines("[mail](mailto:someone@example.com)"),
            run => run.Kind == MarkdownInlineKind.Link && run.Url == "mailto:someone@example.com");
    }

    [Fact]
    public void Empty_and_null_input_produce_no_blocks()
    {
        Assert.Empty(MarkdownParser.Parse(null));
        Assert.Empty(MarkdownParser.Parse("   \n\n  "));
    }

    [Fact]
    public void Carriage_returns_do_not_create_phantom_blocks()
    {
        List<MarkdownBlock> blocks = MarkdownParser.Parse("# Title\r\n\r\nbody\r\n");

        Assert.Equal(2, blocks.Count);
        Assert.Equal("Title", blocks[0].Text);
        Assert.Equal("body", blocks[1].Text);
    }
}
