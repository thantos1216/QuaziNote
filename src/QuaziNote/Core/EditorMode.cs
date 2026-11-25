namespace QuaziNote.Core;

/// <summary>
/// How a tab presents its text. Notepad is plain text only, Markdown shows the markdown toolbar over
/// the source, Split shows the source and the rendered markdown side by side, and Page fills the
/// window with the rendered markdown laid out like a sheet of paper.
/// </summary>
public enum EditorMode
{
    Notepad,
    Markdown,
    Split,
    Page,
}

/// <summary>Stable keys for the settings file plus the conversion from the 1.0 markdown on/off flag.</summary>
public static class EditorModes
{
    public const string NotepadKey = "notepad";
    public const string MarkdownKey = "markdown";
    public const string SplitKey = "split";
    public const string PageKey = "page";

    public static string Key(EditorMode mode) => mode switch
    {
        EditorMode.Markdown => MarkdownKey,
        EditorMode.Split => SplitKey,
        EditorMode.Page => PageKey,
        _ => NotepadKey,
    };

    /// <summary>Unknown or missing values fall back so an older settings file still opens.</summary>
    public static EditorMode Parse(string? value, EditorMode fallback = EditorMode.Notepad) => value switch
    {
        null or "" => fallback,
        _ when value.Equals(MarkdownKey, StringComparison.OrdinalIgnoreCase) => EditorMode.Markdown,
        _ when value.Equals(SplitKey, StringComparison.OrdinalIgnoreCase) => EditorMode.Split,
        _ when value.Equals(PageKey, StringComparison.OrdinalIgnoreCase) => EditorMode.Page,
        _ when value.Equals(NotepadKey, StringComparison.OrdinalIgnoreCase) => EditorMode.Notepad,
        _ => fallback,
    };

    /// <summary>1.0 stored one markdown flag per tab; on meant the markdown source view.</summary>
    public static EditorMode FromLegacyFlag(bool markdown) => markdown ? EditorMode.Markdown : EditorMode.Notepad;

    /// <summary>
    /// The markdown editing tools work on the source, so they belong to the source-only and split
    /// views. The page view is a read-out of the same text, and plain tabs have no markdown at all.
    /// </summary>
    public static bool ShowsMarkdownTools(EditorMode mode) => mode is EditorMode.Markdown or EditorMode.Split;

    /// <summary>Ctrl+Shift+M opens the split view, and closes it again when it is already open.</summary>
    public static EditorMode ToggleSplit(EditorMode mode) => mode == EditorMode.Split ? EditorMode.Markdown : EditorMode.Split;

    /// <summary>
    /// The page view borrows the window, so leaving it returns to whichever style the tab used before.
    /// A tab that has no earlier style falls back to the markdown source, never to a plain tab.
    /// </summary>
    public static EditorMode TogglePage(EditorMode mode, EditorMode returnMode) => mode == EditorMode.Page
        ? returnMode == EditorMode.Page ? EditorMode.Markdown : returnMode
        : EditorMode.Page;

    public static string StatusLabel(EditorMode mode) => mode switch
    {
        EditorMode.Markdown => "Markdown",
        EditorMode.Split => "Markdown (Split screen)",
        EditorMode.Page => "Markdown (Formatted page)",
        _ => "Text",
    };

    public static string Label(EditorMode mode) => mode switch
    {
        EditorMode.Markdown => "Markdown style",
        EditorMode.Split => "Split screen",
        EditorMode.Page => "Formatted page",
        _ => "Notepad style",
    };
}
