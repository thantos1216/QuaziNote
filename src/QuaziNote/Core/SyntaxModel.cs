namespace QuaziNote.Core;

/// <summary>The colouring rule sets the editor knows how to apply.</summary>
public enum SyntaxLanguage
{
    None,
    Markdown,
    Python,
    JavaScript,
    Html,
    CSharp,
}

/// <summary>What a run of text means, so the view can look up a colour for it.</summary>
public enum SyntaxKind
{
    Plain,
    Keyword,
    Control,
    Type,
    Function,
    String,
    Comment,
    Number,
    Regex,
    Preprocessor,
    Decorator,
    Tag,
    Attribute,
    Heading,
    Strong,
    Emphasis,
    Strike,
    Code,
    Link,
    List,
    Quote,
    Rule,
    FrontMatter,
}

/// <summary>
/// One coloured run of the buffer. Offsets are buffer offsets (LF canonical), the runs are sorted
/// and never overlap, so the view can walk them in step with the lines it draws.
/// </summary>
public sealed record SyntaxSpan(int Start, int Length, SyntaxKind Kind);

/// <summary>Decides which rule set applies to a document, and what that set is called in the UI.</summary>
public static class SyntaxCatalog
{
    /// <summary>Rule set for a file name or path, by extension. Unknown extensions mean no colouring.</summary>
    public static SyntaxLanguage ForPath(string? path)
    {
        string extension = System.IO.Path.GetExtension(path ?? string.Empty).ToLowerInvariant();
        return extension switch
        {
            ".md" or ".markdown" or ".mdown" or ".mkd" => SyntaxLanguage.Markdown,
            ".py" or ".pyw" => SyntaxLanguage.Python,
            ".js" or ".mjs" or ".cjs" or ".jsx" => SyntaxLanguage.JavaScript,
            ".html" or ".htm" or ".xhtml" => SyntaxLanguage.Html,
            ".cs" => SyntaxLanguage.CSharp,
            _ => SyntaxLanguage.None,
        };
    }

    /// <summary>
    /// The rule set for a document: the file name wins, otherwise a markdown style colours the text
    /// as markdown so a new document is coloured before its first save.
    /// </summary>
    public static SyntaxLanguage Detect(string? path, bool markdownStyle)
        => ForPath(path) != SyntaxLanguage.None ? ForPath(path) : markdownStyle ? SyntaxLanguage.Markdown : SyntaxLanguage.None;

    public static string Label(SyntaxLanguage language) => language switch
    {
        SyntaxLanguage.Markdown => "Markdown",
        SyntaxLanguage.Python => "Python",
        SyntaxLanguage.JavaScript => "JavaScript",
        SyntaxLanguage.Html => "HTML",
        SyntaxLanguage.CSharp => "C#",
        _ => "Plain text",
    };
}
