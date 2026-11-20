namespace QuaziNote.Core;

public sealed record PageRange(int FirstLine, int LineCount);

public sealed record PrintLayout(int Pages, double LineHeight, IReadOnlyList<PageRange> Ranges)
{
    public bool IsEmpty => Pages == 0;
}

/// <summary>
/// Plain-text print pagination (Notepad semantics: no soft wrapping, one physical line per
/// logical line, vertical fill of the printable area).
/// </summary>
public static class PrintPaginator
{
    public const int MinPages = 1;

    public static PrintLayout Paginate(IReadOnlyList<string> lines, double pageHeightDip, double lineHeightDip, int maxLines = int.MaxValue)
    {
        if (lineHeightDip <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(lineHeightDip));
        }

        int usable = Math.Max(1, (int)Math.Floor(pageHeightDip / lineHeightDip));
        if (lines.Count == 0)
        {
            return new PrintLayout(MinPages, lineHeightDip, [new PageRange(0, 0)]);
        }

        int total = Math.Min(lines.Count, maxLines);
        var ranges = new List<PageRange>();
        int index = 0;
        while (index < total)
        {
            int count = Math.Min(usable, total - index);
            ranges.Add(new PageRange(index, count));
            index += count;
        }

        return new PrintLayout(ranges.Count, lineHeightDip, ranges);
    }

    /// <summary>Trim a hard tab stop expansion (Notepad prints tabs as 4 columns).</summary>
    public static string ExpandTabs(string line, int tabWidth = 4)
    {
        if (line.IndexOf('\t') < 0)
        {
            return line;
        }

        var builder = new System.Text.StringBuilder(line.Length + 8);
        int column = 0;
        foreach (char c in line)
        {
            if (c == '\t')
            {
                int pad = tabWidth - (column % tabWidth);
                builder.Append(' ', pad);
                column += pad;
            }
            else
            {
                builder.Append(c);
                column++;
            }
        }

        return builder.ToString();
    }
}

public static class TimeStamp
{
    /// <summary>The F5 / Time-Date insertion: current locale short date + short time.</summary>
    public static string Now(IFormatProvider? provider = null) =>
        DateTime.Now.ToString("g", provider ?? System.Globalization.CultureInfo.CurrentCulture);
}
