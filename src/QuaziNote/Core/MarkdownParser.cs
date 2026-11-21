using System.Text;
using System.Text.RegularExpressions;

namespace QuaziNote.Core;

public enum MarkdownBlockKind
{
    Heading,
    Paragraph,
    BulletList,
    NumberedList,
    Quote,
    Code,
    Table,
    Rule,
}

/// <summary>One block-level element of a parsed markdown document.</summary>
public sealed class MarkdownBlock
{
    public required MarkdownBlockKind Kind { get; init; }

    /// <summary>Heading level (1-6); unused by other blocks.</summary>
    public int Level { get; init; }

    /// <summary>Raw text for headings, paragraphs and quotes; the body of a code block.</summary>
    public string Text { get; init; } = string.Empty;

    /// <summary>Raw text of each list item.</summary>
    public List<string> Items { get; init; } = [];

    /// <summary>Nesting level of each list item, parallel to <see cref="Items"/>; 0 is the outermost.</summary>
    public List<int> Depths { get; init; } = [];

    /// <summary>Table header cells.</summary>
    public List<string> Headers { get; init; } = [];

    /// <summary>Table body rows.</summary>
    public List<List<string>> Rows { get; init; } = [];
}

public enum MarkdownInlineKind
{
    Text,
    Strong,
    Emphasis,
    Strike,
    Code,
    Link,
    Image,
}

/// <summary>
/// One inline run. Text holds the label of a link or image; Url the address. Children carries the
/// parsed runs inside an emphasis run or a link label so formatting nests instead of turning literal.
/// </summary>
public sealed record MarkdownInline(MarkdownInlineKind Kind, string Text, string Url = "")
{
    public List<MarkdownInline> Children { get; init; } = [];
}

/// <summary>
/// A small, deterministic markdown reader: enough of CommonMark to render notes (headings, emphasis,
/// code, links, lists, quotes, tables, fenced code and rules) without a parser generator. Anything it
/// does not understand stays literal text, so a preview never hides what the author wrote.
/// </summary>
public static class MarkdownParser
{
    private static readonly Regex HeadingPattern = new(@"^(#{1,6})\s+(.*?)\s*#*\s*$", RegexOptions.CultureInvariant);
    private static readonly Regex RulePattern = new(@"^\s*(?:-{3,}|\*{3,}|_{3,})\s*$", RegexOptions.CultureInvariant);
    private static readonly Regex QuotePattern = new(@"^\s*>\s?(.*)$", RegexOptions.CultureInvariant);
    private static readonly Regex BulletPattern = new(@"^(\s*)[-*+]\s+(.*)$", RegexOptions.CultureInvariant);
    private static readonly Regex OrderedPattern = new(@"^(\s*)\d+[.)]\s+(.*)$", RegexOptions.CultureInvariant);
    private static readonly Regex FencePattern = new(@"^\s*(?:```|~~~)\s*([A-Za-z0-9_+-]*)\s*$", RegexOptions.CultureInvariant);
    private static readonly Regex TableDividerPattern = new(@"^\s*\|?\s*:?-{1,}:?\s*(?:\|\s*:?-{1,}:?\s*)*\|?\s*$", RegexOptions.CultureInvariant);

    public static List<MarkdownBlock> Parse(string? text)
    {
        List<MarkdownBlock> blocks = [];
        if (string.IsNullOrWhiteSpace(text))
        {
            return blocks;
        }

        string[] lines = Normalize(text!).Split('\n');
        int i = 0;

        while (i < lines.Length)
        {
            string line = lines[i];

            if (line.Trim().Length == 0)
            {
                i++;
                continue;
            }

            Match fence = FencePattern.Match(line);
            if (fence.Success)
            {
                i++;
                StringBuilder body = new();
                while (i < lines.Length && !FencePattern.IsMatch(lines[i]))
                {
                    if (body.Length > 0)
                    {
                        body.Append('\n');
                    }

                    body.Append(lines[i]);
                    i++;
                }

                if (i < lines.Length)
                {
                    i++; // closing fence
                }

                blocks.Add(new MarkdownBlock { Kind = MarkdownBlockKind.Code, Text = body.ToString() });
                continue;
            }

            Match heading = HeadingPattern.Match(line);
            if (heading.Success)
            {
                blocks.Add(new MarkdownBlock { Kind = MarkdownBlockKind.Heading, Level = heading.Groups[1].Value.Length, Text = heading.Groups[2].Value });
                i++;
                continue;
            }

            if (RulePattern.IsMatch(line))
            {
                blocks.Add(new MarkdownBlock { Kind = MarkdownBlockKind.Rule });
                i++;
                continue;
            }

            Match quote = QuotePattern.Match(line);
            if (quote.Success)
            {
                StringBuilder body = new();
                while (i < lines.Length && (quote = QuotePattern.Match(lines[i])).Success)
                {
                    if (body.Length > 0)
                    {
                        body.Append('\n');
                    }

                    body.Append(quote.Groups[1].Value);
                    i++;
                }

                blocks.Add(new MarkdownBlock { Kind = MarkdownBlockKind.Quote, Text = body.ToString() });
                continue;
            }

            if (BulletPattern.IsMatch(line))
            {
                (List<string> items, List<int> depths, int next) = CollectList(lines, i, BulletPattern);
                blocks.Add(new MarkdownBlock { Kind = MarkdownBlockKind.BulletList, Items = items, Depths = depths });
                i = next;
                continue;
            }

            if (OrderedPattern.IsMatch(line))
            {
                (List<string> items, List<int> depths, int next) = CollectList(lines, i, OrderedPattern);
                blocks.Add(new MarkdownBlock { Kind = MarkdownBlockKind.NumberedList, Items = items, Depths = depths });
                i = next;
                continue;
            }

            if (i + 1 < lines.Length && line.Contains('|', StringComparison.Ordinal) && TableDividerPattern.IsMatch(lines[i + 1]))
            {
                MarkdownBlock table = new() { Kind = MarkdownBlockKind.Table, Headers = Cells(line) };
                List<List<string>> rows = table.Rows;
                i += 2;
                while (i < lines.Length && lines[i].Contains('|', StringComparison.Ordinal) && lines[i].Trim().Length > 0)
                {
                    rows.Add(Cells(lines[i]));
                    i++;
                }

                blocks.Add(table);
                continue;
            }

            // Paragraph: consecutive ordinary lines stay one block.
            StringBuilder paragraph = new();
            while (i < lines.Length && lines[i].Trim().Length > 0 && !StartsNewBlock(lines[i]))
            {
                if (paragraph.Length > 0)
                {
                    paragraph.Append('\n');
                }

                paragraph.Append(lines[i].Trim());
                i++;
            }

            blocks.Add(new MarkdownBlock { Kind = MarkdownBlockKind.Paragraph, Text = paragraph.ToString() });
        }

        return blocks;
    }

    public static List<MarkdownInline> ParseInlines(string? text)
    {
        List<MarkdownInline> runs = [];
        if (string.IsNullOrEmpty(text))
        {
            return runs;
        }

        string s = text!;
        StringBuilder plain = new();
        int i = 0;

        void Flush()
        {
            if (plain.Length > 0)
            {
                runs.Add(new MarkdownInline(MarkdownInlineKind.Text, plain.ToString()));
                plain.Clear();
            }
        }

        while (i < s.Length)
        {
            char c = s[i];

            if (c == '\\' && i + 1 < s.Length && IsMarker(s[i + 1]))
            {
                plain.Append(s[i + 1]);
                i += 2;
                continue;
            }

            if (c == '`')
            {
                int end = s.IndexOf('`', i + 1);
                if (end > i)
                {
                    Flush();
                    runs.Add(new MarkdownInline(MarkdownInlineKind.Code, s[(i + 1)..end]));
                    i = end + 1;
                    continue;
                }
            }

            bool image = c == '!' && i + 1 < s.Length && s[i + 1] == '[';
            if (c == '[' || image)
            {
                int open = image ? i + 1 : i;
                int close = s.IndexOf(']', open + 1);
                if (close > open && close + 1 < s.Length && s[close + 1] == '(')
                {
                    int urlEnd = s.IndexOf(')', close + 2);
                    string url = urlEnd > close ? s[(close + 2)..urlEnd].Trim() : string.Empty;
                    if (urlEnd > close && IsSafeUrl(url, image))
                    {
                        Flush();
                        string label = s[(open + 1)..close];
                        bool nest = !image;
                        runs.Add(new MarkdownInline(
                            image ? MarkdownInlineKind.Image : MarkdownInlineKind.Link,
                            label,
                            url)
                        {
                            // The words of a link can themselves be bold or italic.
                            Children = nest ? ParseInlines(label) : [],
                        });
                        i = urlEnd + 1;
                        continue;
                    }
                }
            }

            if (c == '*' && Starts(s, i, "**"))
            {
                int end = FindCloser(s, i + 2, '*', 2);
                if (end > i)
                {
                    Flush();
                    runs.Add(Nested(MarkdownInlineKind.Strong, s[(i + 2)..end]));
                    i = end + 2;
                    continue;
                }
            }

            if (c == '~' && Starts(s, i, "~~"))
            {
                int end = FindCloser(s, i + 2, '~', 2);
                if (end > i)
                {
                    Flush();
                    runs.Add(Nested(MarkdownInlineKind.Strike, s[(i + 2)..end]));
                    i = end + 2;
                    continue;
                }
            }

            if (c == '*' || c == '_')
            {
                // A lone underscore inside snake_case is part of the word, not an emphasis marker.
                bool wordInner = c == '_' && i > 0 && char.IsLetterOrDigit(s[i - 1]);
                int end = wordInner ? -1 : FindCloser(s, i + 1, c, 1);
                if (end > i + 1 && s[end - 1] != ' ' && (end + 1 >= s.Length || !char.IsLetterOrDigit(s[end + 1]) || c == '*'))
                {
                    Flush();
                    runs.Add(Nested(MarkdownInlineKind.Emphasis, s[(i + 1)..end]));
                    i = end + 1;
                    continue;
                }
            }

            plain.Append(c);
            i++;
        }

        Flush();
        return runs;
    }

    /// <summary>
    /// An emphasis run keeps its inner text for plain consumers and the parsed inner runs so the
    /// preview can nest, for example italic inside bold or struck text inside bold.
    /// </summary>
    private static MarkdownInline Nested(MarkdownInlineKind kind, string inner)
        => new(kind, inner) { Children = ParseInlines(inner) };

    /// <summary>
    /// Index of the delimiter that closes a run of <paramref name="marker"/> markers, or -1. A
    /// candidate in the middle of a longer run is skipped so the run tail closes the emphasis,
    /// which is what makes the third asterisk of "Hello *World***" belong to the inner italic.
    /// </summary>
    private static int FindCloser(string s, int from, char markerChar, int marker)
    {
        for (int j = Math.Max(from, 1); j + marker <= s.Length; j++)
        {
            if (s[j] != markerChar || !Starts(s, j, new string(markerChar, marker)))
            {
                continue;
            }

            if (j + marker < s.Length && s[j + marker] == markerChar)
            {
                continue;
            }

            if (s[j - 1] is ' ' or '\t')
            {
                continue;
            }

            return j;
        }

        return -1;
    }

    private static (List<string> Items, List<int> Depths, int Next) CollectList(string[] lines, int start, Regex pattern)
    {
        List<string> items = [];
        List<int> depths = [];
        int i = start;
        while (i < lines.Length)
        {
            Match match = pattern.Match(lines[i]);
            if (!match.Success)
            {
                break;
            }

            items.Add(match.Groups[2].Value);

            // Two spaces of indentation read as one nesting level, the common markdown style.
            int leading = match.Groups[1].Value.Replace('\t', ' ').Length;
            depths.Add(leading >= 2 ? Math.Min(4, leading / 2) : 0);
            i++;
        }

        return (items, depths, i);
    }

    private static List<string> Cells(string line)
    {
        string trimmed = line.Trim();
        if (trimmed.StartsWith('|'))
        {
            trimmed = trimmed[1..];
        }

        if (trimmed.Length > 0 && trimmed.EndsWith('|'))
        {
            trimmed = trimmed[..^1];
        }

        return trimmed.Split('|').Select(cell => cell.Trim()).ToList();
    }

    private static bool StartsNewBlock(string line) =>
        FencePattern.IsMatch(line)
        || HeadingPattern.IsMatch(line)
        || RulePattern.IsMatch(line)
        || QuotePattern.IsMatch(line)
        || BulletPattern.IsMatch(line)
        || OrderedPattern.IsMatch(line);

    private static bool Starts(string value, int index, string marker) =>
        index + marker.Length <= value.Length && value.AsSpan(index, marker.Length).SequenceEqual(marker.AsSpan());

    /// <summary>
    /// Only web and mail addresses become links. A hand-written document therefore cannot offer a
    /// script, a local file or a relative path for the preview to hand to the shell.
    /// </summary>
    private static bool IsSafeUrl(string url, bool image) =>
        url.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
        || url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
        || (!image && url.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase));

    private static bool IsMarker(char c) => c is '*' or '_' or '`' or '~' or '[' or '!' or '#' or '>' or '|';

    private static string Normalize(string text) => text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
}
