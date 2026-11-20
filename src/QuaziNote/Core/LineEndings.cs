namespace QuaziNote.Core;

/// <summary>Line-ending styles as Notepad labels them in the status bar and Save dialog.</summary>
public enum LineEnding
{
    Windows, // CRLF
    Unix,    // LF
    Mac,     // lone CR (legacy Classic Macintosh)
}

public static class LineEndings
{
    public const string CrLf = "\r\n";
    public const string Cr = "\r";
    public const string Lf = "\n";

    public static string Sequence(LineEnding ending) => ending switch
    {
        LineEnding.Unix => Lf,
        LineEnding.Mac => Cr,
        _ => CrLf,
    };

    public static string Label(LineEnding ending) => ending switch
    {
        LineEnding.Unix => "Unix (LF)",
        LineEnding.Mac => "Macintosh (CR)",
        _ => "Windows (CRLF)",
    };

    public static LineEnding Parse(string label) => label switch
    {
        "Unix (LF)" => LineEnding.Unix,
        "Macintosh (CR)" => LineEnding.Mac,
        _ => LineEnding.Windows,
    };

    /// <summary>
    /// Normalise every break to a single LF so the editor buffer has one canonical form;
    /// the requested style is applied again when the file is written.
    /// </summary>
    public static string ToBuffer(string text)
    {
        if (text.Length == 0 || text.IndexOf('\r') < 0)
        {
            return text;
        }

        var builder = new System.Text.StringBuilder(text.Length);
        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] == '\r')
            {
                builder.Append('\n');
                if (i + 1 < text.Length && text[i + 1] == '\n')
                {
                    i++;
                }
            }
            else
            {
                builder.Append(text[i]);
            }
        }

        return builder.ToString();
    }

    /// <summary>Convert the buffer (LF canonical) into the requested line ending for saving.</summary>
    public static string Convert(string bufferText, LineEnding ending)
    {
        string normalized = ToBuffer(bufferText);
        string sequence = Sequence(ending);
        if (sequence == Lf)
        {
            return normalized;
        }

        return normalized.Replace(Lf, sequence);
    }

    /// <summary>Detect the dominant style of raw text; CRLF wins ties, LF wins over lone CR.</summary>
    public static LineEnding Detect(string text)
    {
        int crlf = 0;
        int lf = 0;
        int cr = 0;

        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c == '\r')
            {
                if (i + 1 < text.Length && text[i + 1] == '\n')
                {
                    crlf++;
                    i++;
                }
                else
                {
                    cr++;
                }
            }
            else if (c == '\n')
            {
                lf++;
            }
        }

        if (crlf == 0 && lf == 0 && cr == 0)
        {
            return LineEnding.Windows; // empty or single-line document: keep the Notepad default
        }

        if (crlf >= lf && crlf >= cr)
        {
            return LineEnding.Windows;
        }

        return lf >= cr ? LineEnding.Unix : LineEnding.Mac;
    }

    /// <summary>Count logical lines (an empty document counts as one line).</summary>
    public static int CountLines(string text)
    {
        if (text.Length == 0)
        {
            return 1;
        }

        int lines = 1;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c == '\n')
            {
                lines++;
            }
            else if (c == '\r')
            {
                lines++;
                if (i + 1 < text.Length && text[i + 1] == '\n')
                {
                    i++;
                }
            }
        }

        return lines;
    }
}
