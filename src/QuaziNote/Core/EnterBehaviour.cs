using System.Text.RegularExpressions;

namespace QuaziNote.Core;

/// <summary>
/// The text a plain Enter key should produce at one caret position: a newline, the copied
/// indentation, or the next marker of a list the caret is sitting in.
/// </summary>
/// <param name="DeleteBeforeCaret">Characters immediately before the caret to drop first.</param>
/// <param name="Insert">Text to write at the caret; the caret lands after it.</param>
public sealed record EnterAction(int DeleteBeforeCaret, string Insert)
{
    /// <summary>True when the app has to write the newline itself rather than leave it to the editor.</summary>
    public bool Handled => DeleteBeforeCaret > 0 || Insert.Length > 0;
}

/// <summary>
/// Decides what Enter does. Markdown lists keep going on their own so the next bullet or number
/// is already there, and a second Enter on an empty item drops the marker and leaves the list.
/// </summary>
public static class EnterBehaviour
{
    private static readonly Regex BulletItem =
        new(@"^(\s*)([-*+])\s+(\[[ xX]\]\s*)?$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex BulletHead =
        new(@"^(\s*)([-*+])\s+(\[[ xX]\]\s+)?", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex NumberedItem =
        new(@"^(\s*)(\d+)([.)])\s*$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex NumberedHead =
        new(@"^(\s*)(\d+)([.)])\s+", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static EnterAction Plan(string? text, int caret, bool autoIndent, bool continueLists)
    {
        string buffer = text ?? string.Empty;
        int position = Math.Clamp(caret, 0, buffer.Length);

        int lineStart = position;
        while (lineStart > 0 && !CursorMetrics.IsLineBreak(buffer[lineStart - 1]))
        {
            lineStart--;
        }

        int lineEnd = position;
        while (lineEnd < buffer.Length && !CursorMetrics.IsLineBreak(buffer[lineEnd]))
        {
            lineEnd++;
        }

        string line = buffer[lineStart..lineEnd];

        // The caret has to be at the end of the line for a marker to be continued or dropped;
        // in the middle of a line Enter just splits the text.
        if (continueLists && position == lineEnd)
        {
            Match emptyBullet = BulletItem.Match(line);
            if (emptyBullet.Success)
            {
                return new EnterAction(lineEnd - lineStart, string.Empty);
            }

            Match emptyNumbered = NumberedItem.Match(line);
            if (emptyNumbered.Success)
            {
                return new EnterAction(lineEnd - lineStart, string.Empty);
            }

            Match bullet = BulletHead.Match(line);
            if (bullet.Success)
            {
                string marker = bullet.Groups[1].Value + bullet.Groups[2].Value + " ";
                string checkbox = bullet.Groups[3].Success ? "[ ] " : string.Empty;
                return new EnterAction(0, "\n" + marker + checkbox);
            }

            Match numbered = NumberedHead.Match(line);
            if (numbered.Success)
            {
                int next = int.TryParse(numbered.Groups[2].Value, out int value) ? value + 1 : 1;
                string marker = numbered.Groups[1].Value + next + numbered.Groups[3].Value + " ";
                return new EnterAction(0, "\n" + marker);
            }
        }

        // The newline is written here rather than left to the text box so the buffer keeps its one
        // canonical form (LF), the same one pasted text is normalised to.
        int indent = 0;
        if (autoIndent)
        {
            while (lineStart + indent < position
                && (buffer[lineStart + indent] == ' ' || buffer[lineStart + indent] == '\t'))
            {
                indent++;
            }
        }

        return new EnterAction(0, "\n" + line[..indent]);
    }
}
