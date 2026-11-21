namespace QuaziNote.Core;

/// <summary>Small helpers shared by the scanners for emitting runs and stopping at line ends.</summary>
internal static class SyntaxScan
{
    public static void Add(List<SyntaxSpan> spans, int start, int length, SyntaxKind kind)
    {
        if (length > 0 && kind != SyntaxKind.Plain)
        {
            spans.Add(new SyntaxSpan(start, length, kind));
        }
    }

    public static int EndOfLine(string s, int i)
    {
        int breakAt = s.IndexOf('\n', i);
        return breakAt < 0 ? s.Length : breakAt;
    }

    /// <summary>True when only spaces and tabs sit between the start of the line and this offset.</summary>
    public static bool OnlySpaceBefore(string s, int lineStart, int i)
    {
        for (int at = Math.Max(0, lineStart); at < i; at++)
        {
            if (!char.IsWhiteSpace(s[at]))
            {
                return false;
            }
        }

        return true;
    }
}

/// <summary>
/// The knobs that turn one scanner into Python, JavaScript or C#: which comments exist, which quotes
/// open a literal, and which words are keywords.
/// </summary>
internal sealed class CodeRules
{
    public required HashSet<string> Keywords { get; init; }
    public required HashSet<string> Control { get; init; }
    public required HashSet<string> Types { get; init; }

    public bool HashComments { get; init; }
    public bool SlashComments { get; init; }
    public bool Preprocessor { get; init; }
    public bool TripleQuoted { get; init; }
    public bool PrefixStrings { get; init; }
    public bool VerbatimStrings { get; init; }
    public bool TemplateLiterals { get; init; }
    public bool RegexLiterals { get; init; }
    public bool AtDecorators { get; init; }
    public bool PascalCaseIsType { get; init; }

    public HashSet<string> StringPrefixes { get; init; } = [];

    private static HashSet<string> Words(params string[] values) => new(values, StringComparer.Ordinal);

    public static CodeRules Python { get; } = new()
    {
        Keywords = Words("def", "class", "import", "from", "as", "pass", "assert", "del", "global", "nonlocal", "lambda", "async", "None", "True", "False", "not", "and", "or", "is", "in", "with"),
        Control = Words("if", "elif", "else", "for", "while", "try", "except", "finally", "return", "break", "continue", "raise", "yield", "await", "match", "case"),
        Types = Words("int", "str", "float", "bool", "list", "dict", "set", "tuple", "bytes", "bytearray", "frozenset", "complex", "object", "type", "super", "self", "cls", "Exception", "BaseException", "ValueError", "TypeError", "KeyError", "IndexError", "AttributeError", "OSError", "RuntimeError", "StopIteration", "print", "len", "range", "enumerate", "zip", "map", "filter", "sorted", "reversed", "open", "input", "isinstance", "abs", "min", "max", "sum", "any", "all", "round", "repr", "format", "getattr", "setattr", "hasattr"),
        StringPrefixes = Words("f", "r", "b", "u", "fr", "rf", "br", "rb", "fb", "bf"),
        HashComments = true,
        TripleQuoted = true,
        PrefixStrings = true,
        AtDecorators = true,
        PascalCaseIsType = true,
    };

    public static CodeRules JavaScript { get; } = new()
    {
        Keywords = Words("const", "let", "var", "function", "class", "extends", "new", "import", "export", "from", "as", "static", "get", "set", "this", "super", "typeof", "instanceof", "delete", "void", "in", "of", "async", "default", "null", "undefined", "true", "false"),
        Control = Words("if", "else", "for", "while", "do", "return", "break", "continue", "switch", "case", "try", "catch", "finally", "throw", "await", "yield"),
        Types = Words("Array", "Object", "String", "Number", "Boolean", "Symbol", "BigInt", "Map", "Set", "WeakMap", "WeakSet", "Promise", "Proxy", "Reflect", "JSON", "Math", "Date", "RegExp", "Error", "TypeError", "console", "window", "document"),
        SlashComments = true,
        TemplateLiterals = true,
        RegexLiterals = true,
        PascalCaseIsType = true,
    };

    public static CodeRules CSharp { get; } = new()
    {
        Keywords = Words("abstract", "as", "base", "bool", "byte", "char", "class", "const", "decimal", "delegate", "double", "dynamic", "enum", "event", "explicit", "extern", "file", "fixed", "float", "implicit", "int", "interface", "internal", "is", "lock", "long", "namespace", "new", "null", "object", "operator", "out", "override", "params", "partial", "private", "protected", "public", "readonly", "record", "ref", "sbyte", "sealed", "short", "sizeof", "stackalloc", "static", "string", "struct", "switch", "this", "uint", "ulong", "unchecked", "unsafe", "ushort", "using", "var", "virtual", "void", "volatile", "where", "value", "get", "set", "required", "init", "true", "false"),
        Control = Words("if", "else", "for", "foreach", "while", "do", "break", "continue", "return", "case", "default", "try", "catch", "finally", "throw", "yield", "await", "async", "when", "in"),
        Types = Words("int", "string", "bool", "object", "var", "double", "float", "char", "task", "Task", "List", "Dictionary", "IEnumerable", "IReadOnlyList", "IDisposable", "Span", "Memory", "CancellationToken", "Exception", "ArgumentException", "InvalidOperationException"),
        SlashComments = true,
        Preprocessor = true,
        TripleQuoted = true,
        VerbatimStrings = true,
        PascalCaseIsType = true,
    };
}

/// <summary>
/// One scanner for the three C-like/Python rule sets. It walks the buffer once and reports strings,
/// comments, numbers, keywords, decorators and call names; nothing else is coloured.
/// </summary>
internal static class CodeScanner
{
    public static List<SyntaxSpan> Scan(string text, CodeRules rules)
    {
        List<SyntaxSpan> spans = [];
        int i = 0;
        int lineStart = 0;

        while (i < text.Length)
        {
            char c = text[i];

            if (c == '\n')
            {
                lineStart = i + 1;
                i++;
                continue;
            }

            if (char.IsWhiteSpace(c))
            {
                i++;
                continue;
            }

            if (rules.SlashComments && c == '/' && i + 1 < text.Length)
            {
                if (text[i + 1] == '*')
                {
                    int close = text.IndexOf("*/", i + 2, StringComparison.Ordinal);
                    int stop = close < 0 ? text.Length : close + 2;
                    SyntaxScan.Add(spans, i, stop - i, SyntaxKind.Comment);
                    i = stop;
                    lineStart = text.LastIndexOf('\n', stop - 1) + 1;
                    continue;
                }

                if (text[i + 1] == '/')
                {
                    int end = SyntaxScan.EndOfLine(text, i);
                    SyntaxScan.Add(spans, i, end - i, SyntaxKind.Comment);
                    i = end;
                    continue;
                }

                if (rules.RegexLiterals)
                {
                    int stop = RegexLiteralEnd(text, i);
                    if (stop > i)
                    {
                        SyntaxScan.Add(spans, i, stop - i, SyntaxKind.Regex);
                        i = stop;
                        continue;
                    }
                }

                i++;
                continue;
            }

            if (rules.HashComments && c == '#')
            {
                int end = SyntaxScan.EndOfLine(text, i);
                SyntaxScan.Add(spans, i, end - i, SyntaxKind.Comment);
                i = end;
                continue;
            }

            if (rules.Preprocessor && c == '#' && SyntaxScan.OnlySpaceBefore(text, lineStart, i))
            {
                int end = SyntaxScan.EndOfLine(text, i);
                SyntaxScan.Add(spans, i, end - i, SyntaxKind.Preprocessor);
                i = end;
                continue;
            }

            if (rules.AtDecorators && c == '@' && SyntaxScan.OnlySpaceBefore(text, lineStart, i))
            {
                int at = i + 1;
                while (at < text.Length && (char.IsLetterOrDigit(text[at]) || text[at] is '_' or '.'))
                {
                    at++;
                }

                SyntaxScan.Add(spans, i, at - i, SyntaxKind.Decorator);
                i = Math.Max(at, i + 1);
                continue;
            }

            int literal = StringLiteralEnd(text, i, rules);
            if (literal > i)
            {
                SyntaxScan.Add(spans, i, literal - i, SyntaxKind.String);
                i = literal;
                lineStart = text.LastIndexOf('\n', literal - 1) + 1;
                continue;
            }

            if (char.IsAsciiDigit(c) || (c == '.' && i + 1 < text.Length && char.IsAsciiDigit(text[i + 1])))
            {
                int stop = NumberEnd(text, i);
                SyntaxScan.Add(spans, i, stop - i, SyntaxKind.Number);
                i = stop;
                continue;
            }

            if (char.IsLetter(c) || c == '_' || (rules.VerbatimStrings && c == '@' && i + 1 < text.Length && char.IsLetter(text[i + 1])))
            {
                int at = c == '@' ? i + 1 : i;
                while (at < text.Length && (char.IsLetterOrDigit(text[at]) || text[at] == '_'))
                {
                    at++;
                }

                string word = text.Substring(i, at - i);
                SyntaxScan.Add(spans, i, at - i, KindOfWord(word, at < text.Length ? text[at] : '\0', rules));
                i = at;
                continue;
            }

            i++;
        }

        return spans;
    }

    private static SyntaxKind KindOfWord(string word, char next, CodeRules rules)
    {
        if (rules.Control.Contains(word))
        {
            return SyntaxKind.Control;
        }

        if (rules.Keywords.Contains(word))
        {
            return SyntaxKind.Keyword;
        }

        if (rules.Types.Contains(word))
        {
            return SyntaxKind.Type;
        }

        if (next == '(')
        {
            return SyntaxKind.Function;
        }

        return rules.PascalCaseIsType && char.IsUpper(word, 0) ? SyntaxKind.Type : SyntaxKind.Plain;
    }

    private static int NumberEnd(string s, int i)
    {
        int at = i;

        if (s[at] == '0' && at + 1 < s.Length && s[at + 1] is 'x' or 'X' or 'b' or 'B' or 'o' or 'O')
        {
            at += 2;
            while (at < s.Length && (char.IsAsciiHexDigit(s[at]) || s[at] == '_'))
            {
                at++;
            }

            return at;
        }

        while (at < s.Length && (char.IsAsciiDigit(s[at]) || s[at] == '_'))
        {
            at++;
        }

        if (at + 1 < s.Length && s[at] == '.' && char.IsAsciiDigit(s[at + 1]))
        {
            at++;
            while (at < s.Length && (char.IsAsciiDigit(s[at]) || s[at] == '_'))
            {
                at++;
            }
        }

        if (at + 1 < s.Length && (s[at] == 'e' || s[at] == 'E'))
        {
            int exponent = at + 1;
            if (s[exponent] is '+' or '-')
            {
                exponent++;
            }

            if (exponent < s.Length && char.IsAsciiDigit(s[exponent]))
            {
                at = exponent;
                while (at < s.Length && (char.IsAsciiDigit(s[at]) || s[at] == '_'))
                {
                    at++;
                }
            }
        }

        while (at < s.Length && s[at] is 'f' or 'F' or 'd' or 'D' or 'm' or 'M' or 'u' or 'U' or 'l' or 'L')
        {
            at++;
        }

        return at;
    }

    /// <summary>End offset of a whole string literal, including any prefix, or -1 when none starts here.</summary>
    private static int StringLiteralEnd(string s, int i, CodeRules rules)
    {
        int at = i;

        if (rules.PrefixStrings)
        {
            for (int length = 2; length >= 1; length--)
            {
                if (at + length < s.Length
                    && rules.StringPrefixes.Contains(s.Substring(at, length).ToLowerInvariant())
                    && s[at + length] is '"' or '\'')
                {
                    at += length;
                    break;
                }
            }
        }

        if (rules.VerbatimStrings && at < s.Length && (s[at] == '@' || s[at] == '$'))
        {
            int after = at + 1;
            if (after < s.Length && (s[after] == '@' || s[after] == '$'))
            {
                after++;
            }

            if (after < s.Length && s[after] == '"')
            {
                at = after;
            }
        }

        if (at >= s.Length)
        {
            return -1;
        }

        char quote = s[at];
        if (quote is not ('"' or '\'' or '`'))
        {
            return -1;
        }

        bool tripleQuotes = rules.TripleQuoted
            && at + 2 < s.Length
            && s[at + 1] == quote
            && s[at + 2] == quote
            && (quote == '"' || rules.HashComments);

        if (tripleQuotes)
        {
            string closer = new(quote, 3);
            int close = s.IndexOf(closer, at + 3, StringComparison.Ordinal);
            return close < 0 ? s.Length : close + 3;
        }

        if (quote == '`' && !rules.TemplateLiterals)
        {
            return -1;
        }

        bool verbatim = rules.VerbatimStrings && at > i && s[at - 1] == '@';
        for (int j = at + 1; j < s.Length; j++)
        {
            char ch = s[j];

            if (verbatim)
            {
                if (ch == '"')
                {
                    if (j + 1 < s.Length && s[j + 1] == '"')
                    {
                        j++;
                        continue;
                    }

                    return j + 1;
                }

                continue;
            }

            if (ch == '\\' && j + 1 < s.Length)
            {
                j++;
                continue;
            }

            if (ch == quote)
            {
                return j + 1;
            }

            if (ch == '\n' && quote != '`')
            {
                return -1;
            }
        }

        return -1;
    }

    /// <summary>
    /// A slash starts a regular expression only where a value can begin. After a name, number or
    /// closing bracket it is division, so the buffer is left alone there.
    /// </summary>
    private static int RegexLiteralEnd(string s, int i)
    {
        if (!ValueCanStart(s, i))
        {
            return -1;
        }

        bool insideClass = false;
        for (int j = i + 1; j < s.Length; j++)
        {
            char ch = s[j];

            if (ch == '\\')
            {
                j++;
                continue;
            }

            if (ch == '\n')
            {
                return -1;
            }

            if (ch == '[')
            {
                insideClass = true;
            }
            else if (ch == ']')
            {
                insideClass = false;
            }
            else if (ch == '/' && !insideClass)
            {
                j++;
                while (j < s.Length && char.IsLetter(s[j]))
                {
                    j++;
                }

                return j;
            }
        }

        return -1;
    }

    private static bool ValueCanStart(string s, int i)
    {
        int at = i - 1;
        while (at >= 0 && (s[at] == ' ' || s[at] == '\t'))
        {
            at--;
        }

        if (at < 0)
        {
            return true;
        }

        char c = s[at];
        if (c == ']')
        {
            return false;
        }

        if (char.IsAsciiLetterOrDigit(c) || c == '_' || c == ')')
        {
            if (c == ')')
            {
                return false;
            }

            int wordStart = at;
            while (wordStart >= 0 && (char.IsLetterOrDigit(s[wordStart]) || s[wordStart] == '_'))
            {
                wordStart--;
            }

            return s[(wordStart + 1)..(at + 1)] is "return" or "typeof" or "instanceof" or "in" or "of" or "new" or "delete" or "void" or "case" or "do" or "else" or "yield";
        }

        return true;
    }
}

/// <summary>
/// Colouring for html and friends: comments, the tag name, attribute names and quoted values. The
/// text between tags, and the body of script and style elements, is left plain.
/// </summary>
internal static class HtmlScanner
{
    public static List<SyntaxSpan> Scan(string text)
    {
        List<SyntaxSpan> spans = [];
        int i = 0;

        while (i < text.Length)
        {
            if (text[i] != '<' || i + 1 >= text.Length)
            {
                i++;
                continue;
            }

            char after = text[i + 1];

            if (after == '!' && i + 3 < text.Length && text[i + 2] == '-' && text[i + 3] == '-')
            {
                int close = text.IndexOf("-->", i + 4, StringComparison.Ordinal);
                int stop = close < 0 ? text.Length : close + 3;
                SyntaxScan.Add(spans, i, stop - i, SyntaxKind.Comment);
                i = stop;
                continue;
            }

            if (after == '!')
            {
                int close = text.IndexOf('>', i + 2);
                int stop = close < 0 ? SyntaxScan.EndOfLine(text, i) : close + 1;
                SyntaxScan.Add(spans, i, stop - i, SyntaxKind.Preprocessor);
                i = stop;
                continue;
            }

            if (char.IsLetter(after) || after == '/')
            {
                i = Tag(text, i, spans);
                continue;
            }

            i++;
        }

        return spans;
    }

    private static int Tag(string s, int i, List<SyntaxSpan> spans)
    {
        int j = i + 1;
        if (s[j] == '/')
        {
            j++;
        }

        int nameEnd = j;
        while (nameEnd < s.Length && (char.IsLetterOrDigit(s[nameEnd]) || s[nameEnd] is '-' or ':' or '_'))
        {
            nameEnd++;
        }

        SyntaxScan.Add(spans, i, nameEnd - i, SyntaxKind.Tag);
        j = nameEnd;

        bool expectValue = false;
        while (j < s.Length && s[j] != '>')
        {
            char c = s[j];

            if (char.IsWhiteSpace(c))
            {
                j++;
                continue;
            }

            if (c == '=')
            {
                expectValue = true;
                j++;
                continue;
            }

            if (c is '"' or '\'')
            {
                int close = s.IndexOf(c, j + 1);
                int stop = close < 0 ? s.Length : close + 1;
                if (expectValue)
                {
                    SyntaxScan.Add(spans, j, stop - j, SyntaxKind.String);
                }

                j = stop;
                expectValue = false;
                continue;
            }

            if (char.IsLetter(c) || c is '_' or '@' or ':')
            {
                int at = j;
                while (at < s.Length && (char.IsLetterOrDigit(s[at]) || s[at] is '-' or '_' or ':' or '@' or '.'))
                {
                    at++;
                }

                SyntaxScan.Add(spans, j, at - j, SyntaxKind.Attribute);
                j = at;
                expectValue = false;
                continue;
            }

            j++;
            expectValue = false;
        }

        return j < s.Length ? j + 1 : j;
    }
}
