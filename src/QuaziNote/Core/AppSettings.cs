using System.Text.Json;
using System.Text.Json.Serialization;

namespace QuaziNote.Core;

public enum AppTheme
{
    System,
    Light,
    Dark,
}

public enum InsertionMode
{
    Insert,
    Overwrite,
}

public sealed class TabSession
{
    public string? FilePath { get; set; }
    public string? DraftText { get; set; }
    public string Encoding { get; set; } = EncodingLabels.Utf8;
    public string LineEnding { get; set; } = "Windows (CRLF)";
    public double Zoom { get; set; } = 1.0;

    /// <summary>1.0 wrote a single markdown flag; 1.1 writes Mode and keeps this for older files.</summary>
    public bool Markdown { get; set; }

    public string? Mode { get; set; }
    public bool IsDirty { get; set; }

    public EditorMode ResolveMode() => EditorModes.Parse(Mode, EditorModes.FromLegacyFlag(Markdown));
}

/// <summary>Persisted preferences, stored as %APPDATA%\QuaziNote\settings.json.</summary>
public sealed class AppSettings
{
    public string Theme { get; set; } = "System";
    public bool ShowStatusBar { get; set; } = true;
    public bool WordWrap { get; set; } = false;
    public bool AutoIndent { get; set; } = true;

    /// <summary>Colour markdown and code in the editor. Text is never changed, only painted.</summary>
    public bool SyntaxColours { get; set; } = true;
    public bool ShowTabs { get; set; } = true;
    public string DefaultEncoding { get; set; } = EncodingLabels.Utf8;
    public string DefaultLineEnding { get; set; } = "Windows (CRLF)";
    public string FontFamily { get; set; } = "Consolas";
    public double FontSize { get; set; } = 11.0;
    public string RenderMode { get; set; } = "Auto";
    public string SearchEngine { get; set; } = WebSearchEngines.DefaultKey;
    public bool RestoreSession { get; set; } = true;
    public List<string> RecentFiles { get; set; } = [];
    public List<TabSession> Session { get; set; } = [];
    public double? WindowLeft { get; set; }
    public double? WindowTop { get; set; }
    public double WindowWidth { get; set; } = 1024;
    public double WindowHeight { get; set; } = 640;
    public bool WindowMaximized { get; set; }

    [JsonIgnore]
    public AppTheme ThemeKind
    {
        get => Enum.TryParse(Theme, true, out AppTheme t) ? t : AppTheme.System;
        set => Theme = value.ToString();
    }

    [JsonIgnore]
    public RenderingPreference Rendering
    {
        get => Enum.TryParse(RenderMode, true, out RenderingPreference p) ? p : RenderingPreference.Auto;
        set => RenderMode = value.ToString();
    }

    /// <summary>The engine behind the Edit menu's Search/Define items.</summary>
    [JsonIgnore]
    public WebSearchEngine WebSearch
    {
        get => WebSearchEngines.Find(SearchEngine);
        set => SearchEngine = value.Key;
    }

    // Convenience projections of the label strings; not part of the persisted format.
    [JsonIgnore]
    public EncodingKind EncodingKind => EncodingLabels.Parse(DefaultEncoding);

    [JsonIgnore]
    public LineEnding LineEndingKind => LineEndings.Parse(DefaultLineEnding);

    public void PushRecent(string path)
    {
        RecentFiles.RemoveAll(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase));
        RecentFiles.Insert(0, path);
        if (RecentFiles.Count > 10)
        {
            RecentFiles.RemoveRange(10, RecentFiles.Count - 10);
        }
    }

    public AppSettings Clone()
    {
        string json = JsonSerializer.Serialize(this, SettingsStore.WriteOptions);
        return JsonSerializer.Deserialize<AppSettings>(json, SettingsStore.ReadOptions) ?? new AppSettings();
    }
}

public static class SettingsStore
{
    internal static readonly JsonSerializerOptions WriteOptions = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    internal static readonly JsonSerializerOptions ReadOptions = new()
    {
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        PropertyNameCaseInsensitive = true,
    };

    public static string Directory =>
        System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "QuaziNote");

    public static string FilePath => System.IO.Path.Combine(Directory, "settings.json");

    public static AppSettings Load(string? path = null)
    {
        string file = path ?? FilePath;
        try
        {
            if (!System.IO.File.Exists(file))
            {
                return new AppSettings();
            }

            string json = System.IO.File.ReadAllText(file);
            return JsonSerializer.Deserialize<AppSettings>(json, ReadOptions) ?? new AppSettings();
        }
        catch (Exception)
        {
            // A corrupt settings file must never block the editor from starting.
            return new AppSettings();
        }
    }

    /// <summary>Atomic write (temp file + replace) so a crash cannot leave a truncated settings file.</summary>
    public static void Save(AppSettings settings, string? path = null)
    {
        string file = path ?? FilePath;
        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(file)!);
        string temp = file + ".tmp";
        System.IO.File.WriteAllText(temp, JsonSerializer.Serialize(settings, WriteOptions));
        System.IO.File.Move(temp, file, overwrite: true);
    }
}
