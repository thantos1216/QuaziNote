namespace QuaziNote.Core;

/// <summary>
/// Caret / selection metrics for the status bar, plus the line + column maths used by Go To Line.
/// Line breaks recognised match the WPF text stack: CRLF, LF, lone CR, U+2028 and U+2029.
/// </summary>
public static class CursorMetrics
{
    public static bool IsLineBreak(char c) => c is '\n' or '\r' or '\u2028' or '\u2029';

    /// <summary>Zero-based line index and one-based column for a character index.</summary>
    public static (int LineIndex, int Column) Locate(string text, int caretIndex)
    {
        caretIndex = Math.Clamp(caretIndex, 0, text.Length);

        int line = 0;
        int lineStart = 0;
        for (int i = 0; i < caretIndex; i++)
        {
            if (IsLineBreak(text[i]))
            {
                line++;
                int next = i + 1;
                if (text[i] == '\r' && next < caretIndex && text[next] == '\n')
                {
                    i = next;
                }

                lineStart = i + 1;
            }
        }

        return (line, caretIndex - lineStart + 1);
    }

    /// <summary>Character index of the first character on a one-based line number.</summary>
    public static int IndexOfLine(string text, int oneBasedLine)
    {
        if (oneBasedLine <= 1)
        {
            return 0;
        }

        int targetLine = oneBasedLine - 1;
        int current = 0;
        for (int i = 0; i < text.Length; i++)
        {
            if (!IsLineBreak(text[i]))
            {
                continue;
            }

            int next = i + 1;
            if (text[i] == '\r' && next < text.Length && text[next] == '\n')
            {
                i = next;
            }

            current++;
            if (current == targetLine)
            {
                return i + 1;
            }
        }

        return text.Length;
    }

    public static int MaxLine(string text) => Locate(text, text.Length).LineIndex + 1;

    public static string FormatLineColumn(int oneBasedLine, int oneBasedColumn) =>
        $"Ln {oneBasedLine}, Col {oneBasedColumn}";

    /// <summary>Notepad shows "N characters" normally and "N characters selected" with a selection.</summary>
    public static string FormatSelection(int selectedCount)
    {
        string count = selectedCount.ToString("N0", System.Globalization.CultureInfo.CurrentCulture);
        return selectedCount == 1 ? $"{count} character selected" : $"{count} characters selected";
    }

    public static string FormatCharacterCount(int totalChars)
    {
        string count = totalChars.ToString("N0", System.Globalization.CultureInfo.CurrentCulture);
        return totalChars == 1 ? $"{count} character" : $"{count} characters";
    }
}
