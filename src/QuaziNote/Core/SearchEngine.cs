using System.Text.RegularExpressions;

namespace QuaziNote.Core;

public sealed record SearchMatch(int Index, int Length)
{
    public int End => Index + Length;
}

public sealed record FindResult(IReadOnlyList<SearchMatch> Matches, bool RegexInvalid, string? RegexError)
{
    public bool HasMatches => Matches.Count > 0;
}

/// <summary>
/// Find / Find-next / Find-previous / Replace / Replace-all engine shared by the Find bar and the tests.
/// Literals are matched with ordinal comparison; the regex toggle opts into .NET regular expressions.
/// </summary>
public static class SearchEngine
{
    public static FindResult Find(string text, string query, bool matchCase = false, bool useRegex = false)
    {
        if (string.IsNullOrEmpty(query) || text.Length == 0)
        {
            return new FindResult(Array.Empty<SearchMatch>(), false, null);
        }

        if (useRegex)
        {
            try
            {
                RegexOptions options = matchCase ? RegexOptions.None : RegexOptions.IgnoreCase;
                MatchCollection collected = Regex.Matches(text, query, options);
                var list = new List<SearchMatch>(collected.Count);
                foreach (Match m in collected)
                {
                    // Zero-width matches are reported so callers can still step through them.
                    list.Add(new SearchMatch(m.Index, Math.Max(m.Length, 0)));
                }

                return new FindResult(list, false, null);
            }
            catch (ArgumentException ex)
            {
                return new FindResult(Array.Empty<SearchMatch>(), true, ex.Message);
            }
        }
        else
        {
            StringComparison comparison = matchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
            var list = new List<SearchMatch>();
            int start = 0;
            while (start <= text.Length)
            {
                int found = text.IndexOf(query, start, comparison);
                if (found < 0)
                {
                    break;
                }

                list.Add(new SearchMatch(found, query.Length));
                start = found + Math.Max(query.Length, 1);
            }

            return new FindResult(list, false, null);
        }
    }

    /// <summary>Next match at or after <paramref name="caret"/>; wraps to the top when nothing follows.</summary>
    public static SearchMatch? FindNext(string text, string query, int caret, bool matchCase, bool useRegex, out bool wrapped)
    {
        wrapped = false;
        FindResult result = Find(text, query, matchCase, useRegex);
        if (!result.HasMatches)
        {
            return null;
        }

        foreach (SearchMatch match in result.Matches)
        {
            if (match.Index >= caret)
            {
                return match;
            }
        }

        wrapped = true;
        return result.Matches[0];
    }

    /// <summary>Closest match starting before <paramref name="caret"/>; wraps to the bottom when none precede it.</summary>
    public static SearchMatch? FindPrevious(string text, string query, int caret, bool matchCase, bool useRegex, out bool wrapped)
    {
        wrapped = false;
        FindResult result = Find(text, query, matchCase, useRegex);
        if (!result.HasMatches)
        {
            return null;
        }

        for (int i = result.Matches.Count - 1; i >= 0; i--)
        {
            if (result.Matches[i].Index < caret)
            {
                return result.Matches[i];
            }
        }

        wrapped = true;
        return result.Matches[^1];
    }

    public static string Replace(string text, string query, string replacement, bool matchCase, bool useRegex, out int replaced)
    {
        if (string.IsNullOrEmpty(query))
        {
            replaced = 0;
            return text;
        }

        if (useRegex)
        {
            try
            {
                RegexOptions options = matchCase ? RegexOptions.None : RegexOptions.IgnoreCase;
                var regex = new Regex(query, options);
                // Replacement text keeps .NET substitution semantics ($1, $&, $$), like Notepad's regex mode.
                int count = regex.Matches(text).Count;
                replaced = count;
                return count == 0 ? text : regex.Replace(text, replacement);
            }
            catch (ArgumentException)
            {
                replaced = 0;
                return text;
            }
        }

        StringComparison comparison = matchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        var builder = new System.Text.StringBuilder(text.Length);
        int start = 0;
        int hits = 0;
        while (start <= text.Length)
        {
            int found = text.IndexOf(query, start, comparison);
            if (found < 0)
            {
                break;
            }

            builder.Append(text, start, found - start);
            builder.Append(replacement);
            hits++;
            start = found + query.Length;
        }

        builder.Append(text, start, text.Length - start);
        replaced = hits;
        return builder.ToString();
    }
}
