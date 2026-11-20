namespace QuaziNote.Core;

/// <summary>
/// How a tab presents its text. Notepad is plain text only, Markdown shows the markdown toolbar over
/// the source, and Split shows the source and the rendered markdown side by side.
/// </summary>
public enum EditorMode
{
    Notepad,
    Markdown,
    Split,
}

/// <summary>Stable keys for the settings file plus the conversion from the 1.0 markdown on/off flag.</summary>
public static class EditorModes
{
    public const string NotepadKey = "notepad";
    public const string MarkdownKey = "markdown";
    public const string SplitKey = "split";

    public static string Key(EditorMode mode) => mode switch
    {
        EditorMode.Markdown => MarkdownKey,
        EditorMode.Split => SplitKey,
        _ => NotepadKey,
    };

    /// <summary>Unknown or missing values fall back so an older settings file still opens.</summary>
    public static EditorMode Parse(string? value, EditorMode fallback = EditorMode.Notepad) => value switch
    {
        null or "" => fallback,
        _ when value.Equals(MarkdownKey, StringComparison.OrdinalIgnoreCase) => EditorMode.Markdown,
        _ when value.Equals(SplitKey, StringComparison.OrdinalIgnoreCase) => EditorMode.Split,
        _ when value.Equals(NotepadKey, StringComparison.OrdinalIgnoreCase) => EditorMode.Notepad,
        _ => fallback,
    };

    /// <summary>1.0 stored one markdown flag per tab; on meant the markdown source view.</summary>
    public static EditorMode FromLegacyFlag(bool markdown) => markdown ? EditorMode.Markdown : EditorMode.Notepad;

    /// <summary>Markdown editing tools apply to both the source-only and the split view.</summary>
    public static bool ShowsMarkdownTools(EditorMode mode) => mode != EditorMode.Notepad;

    /// <summary>Ctrl+Shift+M opens the split view, and closes it again when it is already open.</summary>
    public static EditorMode ToggleSplit(EditorMode mode) => mode == EditorMode.Split ? EditorMode.Markdown : EditorMode.Split;

    public static string Label(EditorMode mode) => mode switch
    {
        EditorMode.Markdown => "Markdown style",
        EditorMode.Split => "Split screen",
        _ => "Notepad style",
    };
}
