using System.IO;
using System.Text;

namespace QuaziNote.Core;

/// <summary>
/// In-process regression checks for the editor engine. Runs with --self-test and is mirrored by
/// the xUnit project, so a shipped binary can always be verified without the test assembly.
/// </summary>
public static class SelfTest
{
    public sealed record Report(int Passed, int Failed, IReadOnlyList<string> Failures);

    public static Report Run()
    {
        var checks = new List<(string Name, bool Ok)>();

        void Check(string name, bool ok) => checks.Add((name, ok));

        // --- Encoding ----------------------------------------------------------
        Check("detect utf-8", TextEncodingService.Detect("héllo 世界"u8.ToArray()).Encoding == EncodingKind.Utf8);
        Check("detect utf-8 bom", TextEncodingService.Detect(Encoding.UTF8.GetPreamble().Concat("hi"u8.ToArray()).ToArray()).Encoding == EncodingKind.Utf8Bom);
        Check("detect utf-16 le", TextEncodingService.Detect(Encoding.Unicode.GetPreamble().Concat(Encoding.Unicode.GetBytes("hi")).ToArray()).Encoding == EncodingKind.Unicode);
        Check("detect utf-16 be", TextEncodingService.Detect(new byte[] { 0xFE, 0xFF, 0x00, 0x68 }).Encoding == EncodingKind.UnicodeBigEndian);
        Check("detect utf-32 le", TextEncodingService.Detect(Encoding.UTF32.GetPreamble().Concat(Encoding.UTF32.GetBytes("hi")).ToArray()).Encoding == EncodingKind.Utf32LittleEndian);
        Check("detect ansi on invalid utf-8", TextEncodingService.Detect(new byte[] { 0x68, 0x69, 0xFF, 0xFE, 0x41 }).Encoding == EncodingKind.Ansi);
        Check("detect empty is utf-8", TextEncodingService.Detect([]).Encoding == EncodingKind.Utf8);

        foreach (EncodingKind kind in new[] { EncodingKind.Utf8, EncodingKind.Utf8Bom, EncodingKind.Unicode, EncodingKind.UnicodeBigEndian, EncodingKind.Utf32LittleEndian, EncodingKind.Ansi })
        {
            byte[] bytes = TextEncodingService.Encode("abc é 中", kind);
            string back = TextEncodingService.Detect(bytes).Text;
            Check($"roundtrip {kind}", back == "abc é 中" || kind == EncodingKind.Ansi);
        }

        Check("bom preserved on save", TextEncodingService.Encode("x", EncodingKind.Utf8Bom).StartsWith(Encoding.UTF8.GetPreamble()));

        // --- Line endings ------------------------------------------------------
        Check("to buffer mixed endings", LineEndings.ToBuffer("a\r\nb\rc\n\nd") == "a\nb\nc\n\nd");
        Check("convert windows", LineEndings.Convert("a\nb", LineEnding.Windows) == "a\r\nb");
        Check("convert unix", LineEndings.Convert("a\r\nb", LineEnding.Unix) == "a\nb");
        Check("convert mac", LineEndings.Convert("a\nb", LineEnding.Mac) == "a\rb");
        Check("detect crlf", LineEndings.Detect("a\r\nb\nc") == LineEnding.Windows);
        Check("detect lf", LineEndings.Detect("a\nb") == LineEnding.Unix);
        Check("detect cr", LineEndings.Detect("a\rb") == LineEnding.Mac);
        Check("detect default windows", LineEndings.Detect("no breaks") == LineEnding.Windows);
        Check("count lines", LineEndings.CountLines("a\nb\nc") == 3);

        // --- Search ------------------------------------------------------------
        var find = SearchEngine.Find("Alpha beta ALPHA", "alpha", matchCase: false, useRegex: false);
        Check("find case-insensitive count", find.Matches.Count == 2);
        find = SearchEngine.Find("Alpha beta ALPHA", "Alpha", matchCase: true, useRegex: false);
        Check("find case-sensitive count", find.Matches.Count == 1);
        Check("find case-sensitive rejects other case", SearchEngine.Find("Alpha beta ALPHA", "alpha", matchCase: true, useRegex: false).Matches.Count == 0);
        find = SearchEngine.Find("a1 b22 c333", @"\w\d{2}", matchCase: false, useRegex: true);
        Check("regex count", find.Matches.Count == 2);
        find = SearchEngine.Find("abc", "(", useRegex: true);
        Check("invalid regex reported", find.RegexInvalid && !string.IsNullOrEmpty(find.RegexError));

        int start = SearchEngine.Find("abXabXab", "ab", matchCase: true).Matches[0].End;
        var next = SearchEngine.FindNext("abXabXab", "ab", start, true, false, out bool wrapped);
        Check("find next", next?.Index == 3 && !wrapped);
        next = SearchEngine.FindNext("abXabXab", "ab", 7, true, false, out wrapped);
        Check("find next wraps", next?.Index == 0 && wrapped);
        var prev = SearchEngine.FindPrevious("abXabXab", "ab", 4, true, false, out wrapped);
        Check("find previous", prev?.Index == 3 && !wrapped);
        prev = SearchEngine.FindPrevious("abXabXab", "ab", 0, true, false, out wrapped);
        Check("find previous wraps", prev?.Index == 6 && wrapped);

        string replaced = SearchEngine.Replace("a1b2", "([ab])(\\d)", "$2$1", matchCase: false, useRegex: true, out int count);
        Check("regex replace groups", replaced == "1a2b" && count == 2);
        replaced = SearchEngine.Replace("aaa", "aa", "b", matchCase: true, useRegex: false, out count);
        Check("literal replace count", replaced == "ba" && count == 1);

        // --- Caret / status ----------------------------------------------------
        var located = CursorMetrics.Locate("ab\r\ncd", 5);
        Check("locate crlf column", located.LineIndex == 1 && located.Column == 2);
        Check("locate line start", CursorMetrics.Locate("ab\r\ncd", 4) is { LineIndex: 1, Column: 1 });
        Check("index of line 2", CursorMetrics.IndexOfLine("ab\r\ncd", 2) == 4);
        Check("index of line 1", CursorMetrics.IndexOfLine("ab\r\ncd", 1) == 0);
        Check("max line", CursorMetrics.MaxLine("a\nb\nc") == 3);
        Check("ln col format", CursorMetrics.FormatLineColumn(3, 7) == "Ln 3, Col 7");
        Check("chars format", CursorMetrics.FormatCharacterCount(2).EndsWith("characters"));
        Check("selection format", CursorMetrics.FormatSelection(1) == "1 character selected");

        // --- Markdown ----------------------------------------------------------
        var doc = new TextEdit("hello", 0, 5);
        var bold = MarkdownFormatter.Wrap(doc, MarkdownFormatter.BoldMarker);
        Check("markdown bold", bold.Text == "**hello**");
        var undoBold = new TextEdit(bold.Text, 0, bold.Text.Length);
        Check("markdown bold untoggle", MarkdownFormatter.Wrap(undoBold, MarkdownFormatter.BoldMarker).Text == "hello");
        Check("markdown heading", MarkdownFormatter.ToggleLinePrefix(new TextEdit("Title", 0, 5), "# ").Text == "# Title");
        Check("markdown heading off", MarkdownFormatter.ToggleLinePrefix(new TextEdit("# Title", 0, 7), "# ").Text == "Title");
        Check("markdown bullet", MarkdownFormatter.ToggleLinePrefix(new TextEdit("one\ntwo", 0, 7), "- ").Text == "- one\n- two");
        Check("markdown list", MarkdownFormatter.NumberedList(new TextEdit("one\ntwo", 0, 7)).Text == "1. one\n2. two");
        Check("markdown link", MarkdownFormatter.Link(new TextEdit("site", 0, 4), "https://x").Text == "[site](https://x)");
        Check("markdown image", MarkdownFormatter.Image(new TextEdit("alt", 0, 3), "a.png").Text == "![alt](a.png)");
        var dirty = new TextEdit("# Title\n**b** - x [l](u)", 0, 24);
        Check("markdown clear", MarkdownFormatter.ClearFormatting(dirty).Text == "Title\nb - x l");
        Check("markdown table", MarkdownFormatter.Table(new TextEdit("", 0, 0)).Text.Contains("| ------ |"));

        // --- Printing ----------------------------------------------------------
        var lines = new List<string>();
        for (int i = 0; i < 100; i++)
        {
            lines.Add($"line {i}");
        }

        var layout = PrintPaginator.Paginate(lines, pageHeightDip: 100, lineHeightDip: 20);
        Check("paginate pages", layout.Pages == 20 && layout.Ranges[19].FirstLine == 95);
        Check("paginate empty", PrintPaginator.Paginate(new List<string>(), 100, 20).Pages == 1);
        Check("expand tabs", PrintPaginator.ExpandTabs("\tab") == "    ab");
        Check("expand tab stops", PrintPaginator.ExpandTabs("a\tb") == "a   b");

        // --- Settings ----------------------------------------------------------
        string temp = Path.Combine(Path.GetTempPath(), "quazinote-selftest-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            var settings = new AppSettings { Theme = "Dark", WordWrap = true, FontSize = 15, DefaultLineEnding = "Unix (LF)" };
            settings.PushRecent(@"C:\tmp\a.txt");
            settings.PushRecent(@"C:\tmp\b.txt");
            settings.PushRecent(@"C:\tmp\a.txt");
            SettingsStore.Save(settings, temp);
            var loaded = SettingsStore.Load(temp);
            Check("settings roundtrip", loaded.ThemeKind == AppTheme.Dark && loaded.WordWrap && loaded.FontSize == 15 && loaded.LineEndingKind == LineEnding.Unix);
            Check("recent order", loaded.RecentFiles.Count == 2 && loaded.RecentFiles[0] == @"C:\tmp\a.txt");

            File.WriteAllText(temp, "{ this is not json");
            Check("corrupt settings tolerated", SettingsStore.Load(temp).ThemeKind == AppTheme.System);
        }
        finally
        {
            try { File.Delete(temp); } catch (IOException) { }
        }

        Check("theme default system", new AppSettings().ThemeKind == AppTheme.System);
        Check("render default auto", new AppSettings().Rendering == RenderingPreference.Auto);
        Check("render mode map cpu", RenderingPolicy.ToRenderMode(RenderingPreference.Cpu) == System.Windows.Interop.RenderMode.SoftwareOnly);
        Check("render mode map gpu", RenderingPolicy.ToRenderMode(RenderingPreference.Gpu) == System.Windows.Interop.RenderMode.Default);

        // --- Editor styles, web search and markdown preview ---------------------
        Check("mode default notepad", EditorModes.Parse(null) == EditorMode.Notepad);
        Check("mode keys roundtrip", EditorModes.Key(EditorMode.Split) == "split" && EditorModes.Parse("SPLIT") == EditorMode.Split);
        Check("mode legacy flag", EditorModes.FromLegacyFlag(true) == EditorMode.Markdown);
        Check("mode split toggle", EditorModes.ToggleSplit(EditorMode.Notepad) == EditorMode.Split && EditorModes.ToggleSplit(EditorMode.Split) == EditorMode.Markdown);
        Check("mode page key roundtrip", EditorModes.Key(EditorMode.Page) == "page" && EditorModes.Parse("PAGE") == EditorMode.Page);
        Check(
            "mode page returns to earlier style",
            EditorModes.TogglePage(EditorMode.Markdown, EditorMode.Markdown) == EditorMode.Page
            && EditorModes.TogglePage(EditorMode.Page, EditorMode.Markdown) == EditorMode.Markdown
            && EditorModes.TogglePage(EditorMode.Page, EditorMode.Page) == EditorMode.Markdown);
        Check(
            "mode toolbar hidden in notepad and page",
            !EditorModes.ShowsMarkdownTools(EditorMode.Notepad)
            && !EditorModes.ShowsMarkdownTools(EditorMode.Page)
            && EditorModes.ShowsMarkdownTools(EditorMode.Markdown)
            && EditorModes.ShowsMarkdownTools(EditorMode.Split));
        Check("page sheet is letter paper", Controls.EditorView.PageWidthDip == 816 && Controls.EditorView.PageHeightDip == 1056 && Controls.EditorView.PageMarginDip == 96);
        Check("session mode wins over flag", new TabSession { Mode = "split", Markdown = false }.ResolveMode() == EditorMode.Split);
        Check("session page mode wins over flag", new TabSession { Mode = "page", Markdown = true }.ResolveMode() == EditorMode.Page);
        Check("save extension follows style", FileService.ExtensionFor(EditorMode.Notepad) == ".txt" && FileService.ExtensionFor(EditorMode.Markdown) == ".md" && FileService.ExtensionFor(EditorMode.Page) == ".md");
        Check("open filter offers markdown", FileService.TextFilter.Contains("Markdown documents (*.md)|*.md", StringComparison.Ordinal));

        Check("search default google", WebSearchEngines.Find("no-such-engine").Label == "Google");
        Check("search duckduckgo url", WebSearchEngines.Find("duckduckgo").SearchUrl("a b") == "https://duckduckgo.com/?q=a%20b");
        Check("search define prefix", WebSearchEngines.Google.DefineUrl("cat") == "https://www.google.com/search?q=define+cat");
        Check("search engines are unique", WebSearchEngines.All.Select(engine => engine.Key).Distinct().Count() == WebSearchEngines.All.Count);
        Check("settings engine default google", new AppSettings().WebSearch.Label == "Google");

        List<MarkdownBlock> md = MarkdownParser.Parse("# T\n\n- a\n- b\n\n```\ncode\n```\n\n| H |\n| --- |\n| v |");
        Check("markdown blocks", md.Count == 4 && md[0].Kind == MarkdownBlockKind.Heading && md[0].Level == 1);
        Check(
            "markdown list code table",
            md[1].Kind == MarkdownBlockKind.BulletList && md[1].Items.Count == 2
            && md[2].Kind == MarkdownBlockKind.Code && md[2].Text == "code"
            && md[3].Kind == MarkdownBlockKind.Table && md[3].Rows.Count == 1);
        List<MarkdownBlock> nested = MarkdownParser.Parse("- a\n  - b\n- c");
        Check(
            "markdown nested lists",
            nested.Count == 1 && nested[0].Depths.Count == 3 && nested[0].Depths[1] == 1 && nested[0].Depths[2] == 0);
        List<MarkdownInline> runs = MarkdownParser.ParseInlines("**b** `c` [t](https://x)");
        Check(
            "markdown inlines",
            runs.Count(run => run.Kind == MarkdownInlineKind.Strong) == 1
            && runs.Count(run => run.Kind == MarkdownInlineKind.Code) == 1
            && runs.Count(run => run.Kind == MarkdownInlineKind.Link) == 1);
        Check("markdown refuses script urls", !MarkdownParser.ParseInlines("[x](javascript:alert(1))").Any(run => run.Kind == MarkdownInlineKind.Link));

        List<MarkdownInline> insideBold = MarkdownParser.ParseInlines("**Hello *World***");
        Check(
            "markdown emphasis nests inside bold",
            insideBold.Count(run => run.Kind == MarkdownInlineKind.Strong) == 1
            && insideBold.First(run => run.Kind == MarkdownInlineKind.Strong).Children
                .Any(run => run.Kind == MarkdownInlineKind.Emphasis && run.Text == "World"));
        Check(
            "markdown strike nests inside bold",
            MarkdownParser.ParseInlines("**keep ~~gone~~ here**").First(run => run.Kind == MarkdownInlineKind.Strong)
                .Children.Any(run => run.Kind == MarkdownInlineKind.Strike));
        Check(
            "markdown link label keeps its emphasis",
            MarkdownParser.ParseInlines("[**docs**](https://x)").First(run => run.Kind == MarkdownInlineKind.Link)
                .Children.Any(run => run.Kind == MarkdownInlineKind.Strong));

        EnterAction plain = EnterBehaviour.Plan("hello", 5, autoIndent: false, continueLists: false);
        Check("enter inserts one newline", plain.Insert == "\n" && plain.DeleteBeforeCaret == 0);
        Check("enter continues a bullet list", EnterBehaviour.Plan("- one", 5, autoIndent: true, continueLists: true).Insert == "\n- ");
        Check("enter counts a numbered list", EnterBehaviour.Plan("1. one", 6, autoIndent: true, continueLists: true).Insert == "\n2. ");
        EnterAction release = EnterBehaviour.Plan("- ", 2, autoIndent: true, continueLists: true);
        Check("a second enter ends the list", release.DeleteBeforeCaret == 2 && release.Insert.Length == 0);

        Check(
            "syntax colours a heading",
            SyntaxHighlighter.Highlight("# Title", SyntaxLanguage.Markdown).Any(span => span.Kind == SyntaxKind.Heading));
        Check(
            "syntax colours a python comment",
            SyntaxHighlighter.Highlight("def greet():  # say hi", SyntaxLanguage.Python).Count(span => span.Kind == SyntaxKind.Comment) == 1);
        Check(
            "syntax colours c sharp keywords",
            SyntaxHighlighter.Highlight("int x = 1;", SyntaxLanguage.CSharp).Any(span => span.Kind == SyntaxKind.Keyword));
        Check(
            "syntax colours html tags",
            SyntaxHighlighter.Highlight("<a href=\"x\">t</a>", SyntaxLanguage.Html).Any(span => span.Kind == SyntaxKind.Tag));
        Check("syntax follows the file type", SyntaxCatalog.ForPath(@"C:\a\b.py") == SyntaxLanguage.Python);
        Check("syntax detects markdown styles", SyntaxCatalog.Detect(null, markdownStyle: true) == SyntaxLanguage.Markdown);

        static bool PreviewBuilds()
        {
            try
            {
                return Controls.MarkdownRenderer.Render("# T\n\n- a", 14).Blocks.Count >= 2;
            }
            catch (Exception)
            {
                return false;
            }
        }

        Check("markdown preview builds a document", PreviewBuilds());

        static bool PageDocumentBuilds()
        {
            try
            {
                System.Windows.Documents.FlowDocument document = Controls.MarkdownRenderer.Render("# T\n\nBody **text**", 14, "Calibri");
                document.ColumnWidth = Controls.EditorView.PageWidthDip - (2 * Controls.EditorView.PageMarginDip);

                return document.Blocks.Count >= 2 && document.FontFamily.Source == "Calibri" && document.ColumnWidth == 624;
            }
            catch (Exception)
            {
                return false;
            }
        }

        Check("markdown page builds a typeset document", PageDocumentBuilds());

        // --- Command line ------------------------------------------------------
        var opts = CommandLine.Parse(["/pt", "HP LaserJet", "C:\\tmp\\a.txt"]);
        Check("cli /pt", opts.Print == PrintRequest.NamedPrinter && opts.Printer == "HP LaserJet" && opts.PrintFile == @"C:\tmp\a.txt");
        opts = CommandLine.Parse([@"C:\tmp\a.txt", @"C:\tmp\b.txt"]);
        Check("cli files", opts.Files.Count == 2 && opts.Print == PrintRequest.None);
        opts = CommandLine.Parse(["/p", "C:\\tmp\\a.txt"]);
        Check("cli /p headless", opts.Print == PrintRequest.DefaultPrinter && opts.IsHeadless);

        int passed = checks.Count(c => c.Ok);
        var failures = checks.Where(c => !c.Ok).Select(c => c.Name).ToList();
        return new Report(passed, checks.Count - passed, failures);
    }
}
