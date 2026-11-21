using QuaziNote.Core;
using Xunit;

namespace QuaziNote.Tests;

/// <summary>
/// The colouring rules decide what each run of text means. The editor only paints those runs, so the
/// rules are checked here without any window on screen.
/// </summary>
public class SyntaxHighlighterTests
{
    [Fact]
    public void A_heading_line_is_one_run()
    {
        Assert.Equal(SyntaxKind.Heading, KindAt("# Title one", SyntaxLanguage.Markdown, "Title"));
        Assert.Equal(SyntaxKind.Heading, KindAt("# Title one", SyntaxLanguage.Markdown, "#"));
    }

    [Fact]
    public void A_list_marker_is_coloured_apart_from_its_text()
    {
        string text = "- one **two**";

        Assert.Equal(SyntaxKind.List, KindAt(text, SyntaxLanguage.Markdown, "-"));
        Assert.Equal(SyntaxKind.Plain, KindAt(text, SyntaxLanguage.Markdown, "one"));
        Assert.Equal(SyntaxKind.Strong, KindAt(text, SyntaxLanguage.Markdown, "**two**"));
    }

    [Fact]
    public void A_numbered_marker_is_a_list_marker()
    {
        Assert.Equal(SyntaxKind.List, KindAt("12. one", SyntaxLanguage.Markdown, "12."));
    }

    [Fact]
    public void Bold_and_italic_marks_get_their_own_colour()
    {
        string text = "plain **a** then *b*";

        Assert.Equal(SyntaxKind.Plain, KindAt(text, SyntaxLanguage.Markdown, "plain"));
        Assert.Equal(SyntaxKind.Strong, KindAt(text, SyntaxLanguage.Markdown, "**a**"));
        Assert.Equal(SyntaxKind.Emphasis, KindAt(text, SyntaxLanguage.Markdown, "*b*"));
    }

    [Fact]
    public void Strike_marks_are_recognised()
    {
        Assert.Equal(SyntaxKind.Strike, KindAt("a ~~gone~~ b", SyntaxLanguage.Markdown, "~~gone~~"));
    }

    [Fact]
    public void Inline_code_reads_as_code()
    {
        string text = "use `code` here";

        Assert.Equal(SyntaxKind.Code, KindAt(text, SyntaxLanguage.Markdown, "`code`"));
        Assert.Equal(SyntaxKind.Plain, KindAt(text, SyntaxLanguage.Markdown, "use"));
    }

    [Fact]
    public void A_link_is_one_run()
    {
        string text = "see [docs](https://example.com) now";

        Assert.Equal(SyntaxKind.Link, KindAt(text, SyntaxLanguage.Markdown, "[docs](https://example.com)"));
        Assert.Equal(SyntaxKind.Link, KindAt(text, SyntaxLanguage.Markdown, "https://example.com"));
        Assert.Equal(SyntaxKind.Plain, KindAt(text, SyntaxLanguage.Markdown, "see"));
    }

    [Fact]
    public void A_quote_line_and_a_rule_have_their_own_colour()
    {
        Assert.Equal(SyntaxKind.Quote, KindAt("> said someone", SyntaxLanguage.Markdown, "said"));
        Assert.Equal(SyntaxKind.Rule, KindAt("text\n\n---\n\nmore", SyntaxLanguage.Markdown, "---"));
    }

    [Fact]
    public void A_fenced_block_is_code_until_the_fence_closes()
    {
        string text = "```cs\nint x = 1;\n```\n**after**";

        Assert.Equal(SyntaxKind.Code, KindAt(text, SyntaxLanguage.Markdown, "int"));
        Assert.Equal(SyntaxKind.Code, KindAt(text, SyntaxLanguage.Markdown, "```"));
        Assert.Equal(SyntaxKind.Strong, KindAt(text, SyntaxLanguage.Markdown, "**after**"));
    }

    [Fact]
    public void Front_matter_is_marked_and_does_not_leak_into_the_body()
    {
        string text = "---\ntitle: notes\n---\nbody text";

        Assert.Equal(SyntaxKind.FrontMatter, KindAt(text, SyntaxLanguage.Markdown, "title"));
        Assert.Equal(SyntaxKind.Plain, KindAt(text, SyntaxLanguage.Markdown, "body"));
    }

    [Fact]
    public void An_underscore_inside_a_word_is_not_emphasis()
    {
        Assert.Equal(SyntaxKind.Plain, KindAt("snake_case_name", SyntaxLanguage.Markdown, "case"));
    }

    [Fact]
    public void Runs_are_sorted_and_never_overlap()
    {
        string text = "# Head\n\n- item `x` and [a](b)\n\n> quote\n";
        List<SyntaxSpan> spans = SyntaxHighlighter.Highlight(text, SyntaxLanguage.Markdown);

        Assert.NotEmpty(spans);
        int previousEnd = 0;
        foreach (SyntaxSpan span in spans)
        {
            Assert.True(span.Start >= previousEnd, "runs must be sorted and disjoint");
            Assert.True(span.Length > 0);
            Assert.True(span.Start + span.Length <= text.Length);
            previousEnd = span.Start + span.Length;
        }
    }

    [Fact]
    public void Python_comments_strings_and_keywords_are_found()
    {
        string text = "# note\ndef greet(name):\n    print(name)  # say it\n";

        Assert.Equal(SyntaxKind.Comment, KindAt(text, SyntaxLanguage.Python, "# note"));
        Assert.Equal(SyntaxKind.Keyword, KindAt(text, SyntaxLanguage.Python, "def"));
        Assert.Equal(SyntaxKind.Function, KindAt(text, SyntaxLanguage.Python, "greet"));
        Assert.Equal(SyntaxKind.Type, KindAt(text, SyntaxLanguage.Python, "print"));
        Assert.Equal(SyntaxKind.Comment, KindAt(text, SyntaxLanguage.Python, "# say it"));
    }

    [Fact]
    public void Python_docstrings_and_prefixed_strings_cover_the_whole_literal()
    {
        string doc = "\"\"\"line one\nline two\"\"\"\n";
        Assert.Equal(SyntaxKind.String, KindAt(doc, SyntaxLanguage.Python, "line two"));

        string formatted = "msg = f\"hi {name}\"\n";
        Assert.Equal(SyntaxKind.String, KindAt(formatted, SyntaxLanguage.Python, "f\"hi"));
        Assert.Equal(SyntaxKind.String, KindAt(formatted, SyntaxLanguage.Python, "name"));
    }

    [Fact]
    public void Python_numbers_and_decorators_are_found()
    {
        Assert.Equal(SyntaxKind.Number, KindAt("x = 4_200\n", SyntaxLanguage.Python, "4_200"));
        Assert.Equal(SyntaxKind.Decorator, KindAt("@app.route('/x')\ndef f():\n    pass\n", SyntaxLanguage.Python, "@app"));
        Assert.Equal(SyntaxKind.Keyword, KindAt("@app.route('/x')\ndef f():\n    pass\n", SyntaxLanguage.Python, "pass"));
    }

    [Fact]
    public void JavaScript_block_comments_and_template_literals_are_found()
    {
        string text = "/* a */ const t = `x ${y}`;\n";

        Assert.Equal(SyntaxKind.Comment, KindAt(text, SyntaxLanguage.JavaScript, "/* a */"));
        Assert.Equal(SyntaxKind.Keyword, KindAt(text, SyntaxLanguage.JavaScript, "const"));
        Assert.Equal(SyntaxKind.String, KindAt(text, SyntaxLanguage.JavaScript, "`x"));
    }

    [Fact]
    public void JavaScript_slashes_are_only_regex_where_a_value_can_start()
    {
        string text = "const re = /a\"b/g;\nconst half = (1 + 2) / 3;\n";

        Assert.Equal(SyntaxKind.Regex, KindAt(text, SyntaxLanguage.JavaScript, "/a\"b/g"));
        Assert.Equal(SyntaxKind.Plain, KindAt(text, SyntaxLanguage.JavaScript, "/ 3;"));
    }

    [Fact]
    public void JavaScript_classes_and_control_words_are_found()
    {
        string text = "class Widget {\n  build() { return new Widget(); }\n}\n";

        Assert.Equal(SyntaxKind.Keyword, KindAt(text, SyntaxLanguage.JavaScript, "class"));
        Assert.Equal(SyntaxKind.Type, KindAt(text, SyntaxLanguage.JavaScript, "Widget"));
        Assert.Equal(SyntaxKind.Control, KindAt(text, SyntaxLanguage.JavaScript, "return"));
    }

    [Fact]
    public void Html_tags_attributes_and_values_are_found()
    {
        string text = "<a href=\"https://example.com\" class=\"b\">text</a>";

        Assert.Equal(SyntaxKind.Tag, KindAt(text, SyntaxLanguage.Html, "<a"));
        Assert.Equal(SyntaxKind.Attribute, KindAt(text, SyntaxLanguage.Html, "href"));
        Assert.Equal(SyntaxKind.String, KindAt(text, SyntaxLanguage.Html, "https://example.com"));
        Assert.Equal(SyntaxKind.Tag, KindAt(text, SyntaxLanguage.Html, "</a"));
        Assert.Equal(SyntaxKind.Plain, KindAt(text, SyntaxLanguage.Html, "text"));
    }

    [Fact]
    public void Html_comments_and_declarations_span_their_whole_run()
    {
        string text = "<!DOCTYPE html>\n<!-- a\nb -->\n<p>x</p>";

        Assert.Equal(SyntaxKind.Preprocessor, KindAt(text, SyntaxLanguage.Html, "DOCTYPE"));
        Assert.Equal(SyntaxKind.Comment, KindAt(text, SyntaxLanguage.Html, "b -->"));
        Assert.Equal(SyntaxKind.Tag, KindAt(text, SyntaxLanguage.Html, "<p>"));
    }

    [Fact]
    public void C_sharp_keywords_strings_and_numbers_are_found()
    {
        string text = "// note\nstring s = \"a\\\"b\";\nint i = 3;\n";

        Assert.Equal(SyntaxKind.Comment, KindAt(text, SyntaxLanguage.CSharp, "// note"));
        Assert.Equal(SyntaxKind.Keyword, KindAt(text, SyntaxLanguage.CSharp, "string"));
        Assert.Equal(SyntaxKind.String, KindAt(text, SyntaxLanguage.CSharp, "\"a\\\"b\""));
        Assert.Equal(SyntaxKind.Keyword, KindAt(text, SyntaxLanguage.CSharp, "int"));
        Assert.Equal(SyntaxKind.Number, KindAt(text, SyntaxLanguage.CSharp, "3;"));
    }

    [Fact]
    public void C_sharp_verbatim_and_interpolated_strings_cover_the_whole_literal()
    {
        string text = "var v = @\"a\"\"b\";\nvar w = $\"x {y}\";\n";

        Assert.Equal(SyntaxKind.String, KindAt(text, SyntaxLanguage.CSharp, "@\"a\"\"b\""));
        Assert.Equal(SyntaxKind.String, KindAt(text, SyntaxLanguage.CSharp, "$\"x"));
    }

    [Fact]
    public void C_sharp_preprocessor_and_type_names_are_found()
    {
        string text = "#region Setup\nclass Widget\n{\n    Widget w = new Widget();\n}\n#endregion\n";

        Assert.Equal(SyntaxKind.Preprocessor, KindAt(text, SyntaxLanguage.CSharp, "#region Setup"));
        Assert.Equal(SyntaxKind.Keyword, KindAt(text, SyntaxLanguage.CSharp, "class"));
        Assert.Equal(SyntaxKind.Type, KindAt(text, SyntaxLanguage.CSharp, "Widget"));
        Assert.Equal(SyntaxKind.Keyword, KindAt(text, SyntaxLanguage.CSharp, "new Widget("));
        Assert.Equal(SyntaxKind.Function, KindAt(text, SyntaxLanguage.CSharp, "Widget();"));
        Assert.Equal(SyntaxKind.Preprocessor, KindAt(text, SyntaxLanguage.CSharp, "#endregion"));
    }

    [Fact]
    public void The_catalog_picks_the_rules_from_the_file_name()
    {
        Assert.Equal(SyntaxLanguage.Markdown, SyntaxCatalog.ForPath("notes.md"));
        Assert.Equal(SyntaxLanguage.Python, SyntaxCatalog.ForPath(@"C:\work\Tools\script.PY"));
        Assert.Equal(SyntaxLanguage.JavaScript, SyntaxCatalog.ForPath("app.js"));
        Assert.Equal(SyntaxLanguage.Html, SyntaxCatalog.ForPath("page.html"));
        Assert.Equal(SyntaxLanguage.CSharp, SyntaxCatalog.ForPath("Program.cs"));
        Assert.Equal(SyntaxLanguage.None, SyntaxCatalog.ForPath("notes.txt"));
        Assert.Equal(SyntaxLanguage.None, SyntaxCatalog.ForPath(null));
    }

    [Fact]
    public void A_markdown_style_colours_an_unsaved_document()
    {
        Assert.Equal(SyntaxLanguage.Markdown, SyntaxCatalog.Detect(null, true));
        Assert.Equal(SyntaxLanguage.Markdown, SyntaxCatalog.Detect("untitled.txt", true));
        Assert.Equal(SyntaxLanguage.Python, SyntaxCatalog.Detect("script.py", true));
        Assert.Equal(SyntaxLanguage.None, SyntaxCatalog.Detect("notes.txt", false));
    }

    [Fact]
    public void Nothing_is_colour_for_empty_or_huge_buffers()
    {
        Assert.Empty(SyntaxHighlighter.Highlight(null, SyntaxLanguage.Markdown));
        Assert.Empty(SyntaxHighlighter.Highlight(string.Empty, SyntaxLanguage.Markdown));
        Assert.Empty(SyntaxHighlighter.Highlight("text", SyntaxLanguage.None));
        Assert.Empty(SyntaxHighlighter.Highlight(new string('a', SyntaxHighlighter.MaximumCharacters + 1), SyntaxLanguage.Markdown));
    }

    private static SyntaxKind KindAt(string text, SyntaxLanguage language, string needle)
    {
        int offset = text.IndexOf(needle, StringComparison.Ordinal);
        Assert.True(offset >= 0, $"the sample does not contain {needle}");

        foreach (SyntaxSpan span in SyntaxHighlighter.Highlight(text, language))
        {
            if (offset >= span.Start && offset < span.Start + span.Length)
            {
                return span.Kind;
            }
        }

        return SyntaxKind.Plain;
    }
}
