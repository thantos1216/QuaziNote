using System.Text.RegularExpressions;

namespace QuaziNote.Core;

/// <summary>
/// The colouring pass for the editor. It only reports what each range of the buffer means; the text
/// itself is never touched, and the rules stay independent of WPF so they can be tested alone.
/// </summary>
public static class SyntaxHighlighter
{
    /// <summary>Beyond this many characters the buffer is left uncoloured, because typing matters more.</summary>
    public const int MaximumCharacters = 250_000;

    /// <summary>Sorted, non-overlapping runs for the whole buffer, empty when nothing applies.</summary>
    public static List<SyntaxSpan> Highlight(string? text, SyntaxLanguage language)
    {
        if (text is null || text.Length == 0 || language == SyntaxLanguage.None || text.Length > MaximumCharacters)
        {
            return [];
        }

        return language switch
        {
            SyntaxLanguage.Markdown => Markdown(text),
            SyntaxLanguage.Html => HtmlScanner.Scan(text),
            SyntaxLanguage.Python => CodeScanner.Scan(text, CodeRules.Python),
            SyntaxLanguage.JavaScript => CodeScanner.Scan(text, CodeRules.JavaScript),
            SyntaxLanguage.CSharp => CodeScanner.Scan(text, CodeRules.CSharp),
            _ => [],
        };
    }

    // ---------------------------------------------------------------- markdown

    private static readonly Regex FencePattern = new(@"^\s*(?:```|~~~)", RegexOptions.CultureInvariant);
    private static readonly Regex HeadingPattern = new(@"^\s{0,3}#{1,6}(?:\s|$)", RegexOptions.CultureInvariant);
    private static readonly Regex QuotePattern = new(@"^\s*>", RegexOptions.CultureInvariant);
    private static readonly Regex RulePattern = new(@"^\s*(?:-{3,}|\*{3,}|_{3,})\s*$", RegexOptions.CultureInvariant);
    private static readonly Regex BulletMarker = new(@"^\s*[-*+]\s+", RegexOptions.CultureInvariant);
    private static readonly Regex NumberMarker = new(@"^\s*\d+[.)]\s+", RegexOptions.CultureInvariant);

    /// <summary>
    /// Markdown is coloured line by line: a line decides its own shape (heading, quote, list, rule,
    /// fenced code) and only the text left over is scanned for inline marks.
    /// </summary>
    private static List<SyntaxSpan> Markdown(string text)
    {
        List<SyntaxSpan> spans = [];
        int frontMatter = FrontMatterEnd(text);
        if (frontMatter > 0)
        {
            SyntaxScan.Add(spans, 0, frontMatter, SyntaxKind.FrontMatter);
        }

        bool fenced = false;
        int start = 0;
        while (start < text.Length)
        {
            int breakAt = text.IndexOf('\n', start);
            int end = breakAt < 0 ? text.Length : breakAt;

            if (start < frontMatter)
            {
                start = end + 1;
                continue;
            }

            string line = text.Substring(start, end - start);

            if (fenced)
            {
                SyntaxScan.Add(spans, start, end - start, SyntaxKind.Code);
                if (FencePattern.IsMatch(line))
                {
                    fenced = false;
                }
            }
            else if (FencePattern.IsMatch(line))
            {
                SyntaxScan.Add(spans, start, end - start, SyntaxKind.Code);
                fenced = true;
            }
            else if (RulePattern.IsMatch(line))
            {
                SyntaxScan.Add(spans, start, end - start, SyntaxKind.Rule);
            }
            else if (HeadingPattern.IsMatch(line))
            {
                SyntaxScan.Add(spans, start, end - start, SyntaxKind.Heading);
            }
            else if (QuotePattern.IsMatch(line))
            {
                SyntaxScan.Add(spans, start, end - start, SyntaxKind.Quote);
            }
            else
            {
                int marker = MarkerLength(line);
                if (marker > 0)
                {
                    SyntaxScan.Add(spans, start, marker, SyntaxKind.List);
                    Inline(text, start + marker, end, spans);
                }
                else
                {
                    Inline(text, start, end, spans);
                }
            }

            start = end + 1;
        }

        return spans;
    }

    /// <summary>Yaml style front matter is only front matter when the very first line opens it.</summary>
    private static int FrontMatterEnd(string text)
    {
        int firstBreak = text.IndexOf('\n');
        if (firstBreak < 0 || text.Substring(0, firstBreak).Trim() != "---")
        {
            return 0;
        }

        int at = firstBreak + 1;
        while (at < text.Length)
        {
            int next = text.IndexOf('\n', at);
            int end = next < 0 ? text.Length : next;
            if (text.Substring(at, end - at).Trim() == "---")
            {
                return end;
            }

            at = end + 1;
        }

        return 0;
    }

    /// <summary>Length of a list marker (indent, bullet or number, and the space after it), or zero.</summary>
    private static int MarkerLength(string line)
    {
        Match bullet = BulletMarker.Match(line);
        if (bullet.Success)
        {
            return bullet.Length;
        }

        Match number = NumberMarker.Match(line);
        return number.Success ? number.Length : 0;
    }

    /// <summary>Inline marks inside one line. Each run covers its own markers so the marks stand out.</summary>
    private static void Inline(string s, int from, int to, List<SyntaxSpan> spans)
    {
        int i = from;
        while (i < to)
        {
            char c = s[i];

            if (c == '\\' && i + 1 < to)
            {
                i += 2;
                continue;
            }

            if (c == '`')
            {
                int close = s.IndexOf('`', i + 1, to - i - 1);
                if (close > 0)
                {
                    SyntaxScan.Add(spans, i, close + 1 - i, SyntaxKind.Code);
                    i = close + 1;
                    continue;
                }
            }

            if (c == '*' && Starts(s, i, 2, to))
            {
                int close = s.IndexOf("**", i + 2, to - i - 2, StringComparison.Ordinal);
                if (close > 0)
                {
                    SyntaxScan.Add(spans, i, close + 2 - i, SyntaxKind.Strong);
                    i = close + 2;
                    continue;
                }
            }

            if (c == '~' && Starts(s, i, 2, to))
            {
                int close = s.IndexOf("~~", i + 2, to - i - 2, StringComparison.Ordinal);
                if (close > 0)
                {
                    SyntaxScan.Add(spans, i, close + 2 - i, SyntaxKind.Strike);
                    i = close + 2;
                    continue;
                }
            }

            bool snake = c == '_' && i > from && char.IsLetterOrDigit(s[i - 1]);
            if (c is '*' or '_' && !snake && i + 1 < to && s[i + 1] != ' ' && s[i + 1] != c)
            {
                int close = s.IndexOf(c, i + 1, to - i - 1);
                if (close > 0)
                {
                    SyntaxScan.Add(spans, i, close + 1 - i, SyntaxKind.Emphasis);
                    i = close + 1;
                    continue;
                }
            }

            if (c == '[' || c == '!')
            {
                int link = LinkLength(s, i, to);
                if (link > 0)
                {
                    SyntaxScan.Add(spans, i, link, SyntaxKind.Link);
                    i += link;
                    continue;
                }
            }

            i++;
        }
    }

    private static bool Starts(string s, int i, int count, int to) => i + count <= to;

    /// <summary>Length of a whole [label](url) or ![alt](url) run, or zero when it is not a link.</summary>
    private static int LinkLength(string s, int i, int to)
    {
        int open = s[i] == '!' ? i + 1 : i;
        if (open >= to || s[open] != '[')
        {
            return 0;
        }

        int close = s.IndexOf(']', open + 1, to - open - 1);
        if (close < 0 || close + 1 >= to || s[close + 1] != '(')
        {
            return 0;
        }

        int end = s.IndexOf(')', close + 2, Math.Max(0, to - close - 2));
        return end < 0 ? 0 : end + 1 - i;
    }
}
