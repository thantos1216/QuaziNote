using System.Text;
using System.Text.RegularExpressions;

namespace QuaziNote.Core;

public sealed record TextEdit(string Text, int SelectionStart, int SelectionLength);

/// <summary>
/// Markdown formatting commands used by the Markdown tab toolbar (View &gt; Markdown).
/// Markers are inserted around the selection, so the document stays plain text that any
/// markdown reader can consume; every command is invertible through <see cref="ClearFormatting"/>.
/// </summary>
public static class MarkdownFormatter
{
    public const string BoldMarker = "**";
    public const string ItalicMarker = "*";
    public const string StrikeMarker = "~~";
    public const string CodeMarker = "`";

    public static TextEdit Wrap(TextEdit doc, string marker)
    {
        string selected = Slice(doc.Text, doc.SelectionStart, doc.SelectionLength);

        if (selected.StartsWith(marker, StringComparison.Ordinal) && selected.EndsWith(marker, StringComparison.Ordinal) && selected.Length >= marker.Length * 2)
        {
            string inner = selected[marker.Length..^marker.Length];
            return Replace(doc, inner, marker.Length, inner.Length);
        }

        if (selected.Length == 0)
        {
            string inserted = marker + marker;
            return Insert(doc, inserted, marker.Length);
        }

        return Replace(doc, marker + selected + marker, marker.Length, selected.Length);
    }

    public static TextEdit ToggleLinePrefix(TextEdit doc, string prefix)
    {
        (int start, int end, string[] lines) = SelectedLines(doc);
        bool allPrefixed = lines.Length > 0 && lines.All(l => l.StartsWith(prefix, StringComparison.Ordinal));

        var builder = new StringBuilder();
        for (int i = 0; i < lines.Length; i++)
        {
            if (i > 0)
            {
                builder.Append('\n');
            }

            builder.Append(allPrefixed ? lines[i][prefix.Length..] : prefix + lines[i]);
        }

        string newText = builder.ToString();
        string before = doc.Text[..start];
        string after = doc.Text[end..];
        return new TextEdit(before + newText + after, before.Length, newText.Length);
    }

    public static TextEdit NumberedList(TextEdit doc)
    {
        (int start, int end, string[] lines) = SelectedLines(doc);
        var builder = new StringBuilder();
        for (int i = 0; i < lines.Length; i++)
        {
            if (i > 0)
            {
                builder.Append('\n');
            }

            string line = lines[i];
            if (RegexHelpers.NumberedItem.IsMatch(line))
            {
                line = RegexHelpers.NumberedItem.Replace(line, string.Empty);
            }
            else
            {
                line = $"{i + 1}. {line}";
            }

            builder.Append(line);
        }

        string newText = builder.ToString();
        string before = doc.Text[..start];
        string after = doc.Text[end..];
        return new TextEdit(before + newText + after, before.Length, newText.Length);
    }

    public static TextEdit Link(TextEdit doc, string url)
    {
        string label = Slice(doc.Text, doc.SelectionStart, doc.SelectionLength);
        if (label.Length == 0)
        {
            // Nothing selected: the address is inserted at the caret and the caret lands after it,
            // so the document around it stays untouched.
            string withAddress = $"[{url}]({url})";
            return Insert(doc, withAddress, withAddress.Length);
        }

        string inserted = $"[{label}]({url})";
        return Replace(doc, inserted, 1, label.Length);
    }

    public static TextEdit Image(TextEdit doc, string url)
    {
        string alt = Slice(doc.Text, doc.SelectionStart, doc.SelectionLength);
        string inserted = $"![{alt}]({url})";
        return Replace(doc, inserted, 0, inserted.Length);
    }

    public const string TableTemplate =
        "| Column | Column |\n" +
        "| ------ | ------ |\n" +
        "| Cell   | Cell   |";

    public static TextEdit Table(TextEdit doc)
    {
        // A markdown table only reads as a table when it sits on its own lines, so pad the insertion
        // point rather than welding the rows onto the surrounding text.
        int caret = Math.Clamp(doc.SelectionStart, 0, doc.Text.Length);
        bool atLineStart = caret == 0 || LineBreak(doc.Text[caret - 1]);
        string inserted = (atLineStart ? string.Empty : "\n") + TableTemplate + "\n";

        return Replace(doc, inserted, inserted.Length, 0);
    }

    public static TextEdit CodeBlock(TextEdit doc)
    {
        string selected = Slice(doc.Text, doc.SelectionStart, doc.SelectionLength);
        string inserted = "```text\n" + selected + "\n```";
        return Replace(doc, inserted, inserted.Length, 0);
    }

    public static TextEdit ClearFormatting(TextEdit doc)
    {
        (int start, int end, string[] lines) = SelectedLines(doc);
        var cleaned = new string[lines.Length];
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            line = RegexHelpers.Heading.Replace(line, string.Empty);
            line = RegexHelpers.Quote.Replace(line, string.Empty);
            line = RegexHelpers.Bullet.Replace(line, string.Empty);
            line = RegexHelpers.NumberedItem.Replace(line, string.Empty);
            line = line.Replace(BoldMarker, string.Empty, StringComparison.Ordinal);
            line = line.Replace(StrikeMarker, string.Empty, StringComparison.Ordinal);
            line = line.Replace(CodeMarker, string.Empty, StringComparison.Ordinal);
            line = line.Replace(ItalicMarker, string.Empty, StringComparison.Ordinal);
            // The image form has to be unwrapped first: the plain link pattern also matches the
            // "[alt](url)" tail of "![alt](url)" and would leave a stray "!" behind.
            line = RegexHelpers.Image.Replace(line, "$1");
            line = RegexHelpers.Link.Replace(line, "$1");
            cleaned[i] = line;
        }

        string newText = string.Join("\n", cleaned);
        string before = doc.Text[..start];
        string after = doc.Text[end..];
        return new TextEdit(before + newText + after, before.Length, newText.Length);
    }

    private static string Slice(string text, int start, int length)
    {
        start = Math.Clamp(start, 0, text.Length);
        length = Math.Clamp(length, 0, text.Length - start);
        return text.Substring(start, length);
    }

    /// <summary>Expand the selection to whole lines, mirroring how markdown block commands behave.</summary>
    private static (int Start, int End, string[] Lines) SelectedLines(TextEdit doc)
    {
        int start = Math.Clamp(doc.SelectionStart, 0, doc.Text.Length);
        int end = Math.Clamp(start + doc.SelectionLength, 0, doc.Text.Length);

        int lineStart = start;
        while (lineStart > 0 && !LineBreak(doc.Text[lineStart - 1]))
        {
            lineStart--;
        }

        int lineEnd = end;
        while (lineEnd < doc.Text.Length && !LineBreak(doc.Text[lineEnd]))
        {
            lineEnd++;
        }

        string block = doc.Text[lineStart..lineEnd];
        string[] lines = block.Split('\n');
        return (lineStart, lineEnd, lines);
    }

    private static bool LineBreak(char c) => c is '\n' or '\r' or '\u2028' or '\u2029';

    private static TextEdit Replace(TextEdit doc, string newText, int newSelectionStart, int newSelectionLength)
    {
        int start = Math.Clamp(doc.SelectionStart, 0, doc.Text.Length);
        int end = Math.Clamp(start + doc.SelectionLength, 0, doc.Text.Length);
        string result = doc.Text[..start] + newText + doc.Text[end..];
        return new TextEdit(result, start + newSelectionStart, newSelectionLength);
    }

    private static TextEdit Insert(TextEdit doc, string newText, int caretOffset)
    {
        int start = Math.Clamp(doc.SelectionStart, 0, doc.Text.Length);
        string result = doc.Text[..start] + newText + doc.Text[(start + doc.SelectionLength)..];
        return new TextEdit(result, start + caretOffset, 0);
    }
}

internal static class RegexHelpers
{
    public static readonly System.Text.RegularExpressions.Regex Heading =
        new(@"^\s{0,3}#{1,6}\s+", RegexOptions.Multiline | RegexOptions.Compiled);

    public static readonly System.Text.RegularExpressions.Regex Quote =
        new(@"^\s{0,3}>\s?", RegexOptions.Multiline | RegexOptions.Compiled);

    public static readonly System.Text.RegularExpressions.Regex Bullet =
        new(@"^\s{0,3}[-*+]\s+", RegexOptions.Multiline | RegexOptions.Compiled);

    public static readonly System.Text.RegularExpressions.Regex NumberedItem =
        new(@"^\s*\d+\.\s+", RegexOptions.Multiline | RegexOptions.Compiled);

    public static readonly System.Text.RegularExpressions.Regex Link =
        new(@"\[([^\]]*)\]\([^)]*\)", RegexOptions.Compiled);

    public static readonly System.Text.RegularExpressions.Regex Image =
        new(@"!\[([^\]]*)\]\([^)]*\)", RegexOptions.Compiled);
}
