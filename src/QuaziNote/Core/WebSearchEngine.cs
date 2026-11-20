namespace QuaziNote.Core;

/// <summary>
/// A web search engine QuaziNote can hand the selected text to. The templates carry a {query}
/// placeholder that is filled with the URL-escaped selection. Named apart from the in-document
/// find/replace <see cref="SearchEngine"/> so the two never collide.
/// </summary>
public sealed record WebSearchEngine(string Key, string Label, string SearchUrlTemplate, string DefineUrlTemplate)
{
    private const string QueryPlaceholder = "{query}";

    public string SearchUrl(string term) => Build(SearchUrlTemplate, term);

    public string DefineUrl(string term) => Build(DefineUrlTemplate, term);

    private static string Build(string template, string term) =>
        template.Replace(QueryPlaceholder, Uri.EscapeDataString(term), StringComparison.Ordinal);
}

/// <summary>The engines offered in the Settings menu, plus the lookup used when loading settings.</summary>
public static class WebSearchEngines
{
    public static readonly WebSearchEngine Google = new(
        "google",
        "Google",
        "https://www.google.com/search?q={query}",
        "https://www.google.com/search?q=define+{query}");

    public static readonly WebSearchEngine DuckDuckGo = new(
        "duckduckgo",
        "DuckDuckGo",
        "https://duckduckgo.com/?q={query}",
        "https://duckduckgo.com/?q=define+{query}");

    public static readonly WebSearchEngine Bing = new(
        "bing",
        "Bing",
        "https://www.bing.com/search?q={query}",
        "https://www.bing.com/search?q=define+{query}");

    public static readonly WebSearchEngine Brave = new(
        "brave",
        "Brave",
        "https://search.brave.com/search?q={query}",
        "https://search.brave.com/search?q=define+{query}");

    public static readonly WebSearchEngine Startpage = new(
        "startpage",
        "Startpage",
        "https://www.startpage.com/sp/search?query={query}",
        "https://www.startpage.com/sp/search?query=define+{query}");

    public static readonly WebSearchEngine Mojeek = new(
        "mojeek",
        "Mojeek",
        "https://www.mojeek.com/search?q={query}",
        "https://www.mojeek.com/search?q=define+{query}");

    /// <summary>Menu order. Bing stays listed because 1.0 only knew Bing.</summary>
    public static IReadOnlyList<WebSearchEngine> All { get; } = [Google, DuckDuckGo, Bing, Brave, Startpage, Mojeek];

    public const string DefaultKey = "google";

    public static WebSearchEngine Default { get; } = Google;

    public static WebSearchEngine Find(string? key) =>
        All.FirstOrDefault(engine => engine.Key.Equals(key ?? string.Empty, StringComparison.OrdinalIgnoreCase))
        ?? Default;
}
