using System.IO;
using QuaziNote.Core;
using Xunit;

namespace QuaziNote.Tests;

/// <summary>Persisted preferences: defaults, the JSON round trip, recent files and damage tolerance.</summary>
public class SettingsTests : IDisposable
{
    private readonly string _directory;
    private readonly string _path;

    public SettingsTests()
    {
        _directory = Path.Combine(Path.GetTempPath(), "quazinote-settings-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
        _path = Path.Combine(_directory, "settings.json");
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_directory, recursive: true);
        }
        catch (IOException)
        {
            // Best effort: the temp directory is not part of the assertion.
        }
    }

    [Fact]
    public void Defaults_match_the_notepad_starting_point()
    {
        var settings = new AppSettings();

        Assert.Equal("System", settings.Theme);
        Assert.True(settings.ShowStatusBar);
        Assert.False(settings.WordWrap);
        Assert.True(settings.AutoIndent);
        Assert.True(settings.ShowTabs);
        Assert.Equal("UTF-8", settings.DefaultEncoding);
        Assert.Equal("Windows (CRLF)", settings.DefaultLineEnding);
        Assert.Equal("Consolas", settings.FontFamily);
        Assert.Equal(11.0, settings.FontSize);
        Assert.Equal("Auto", settings.RenderMode);
        Assert.Equal("google", settings.SearchEngine);
        Assert.Equal("Google", settings.WebSearch.Label);
        Assert.True(settings.RestoreSession);
        Assert.Equal(1024.0, settings.WindowWidth);
        Assert.Equal(640.0, settings.WindowHeight);
        Assert.Null(settings.WindowLeft);
        Assert.Null(settings.WindowTop);
        Assert.Empty(settings.RecentFiles);
        Assert.Empty(settings.Session);
    }

    [Fact]
    public void Saved_settings_load_back_with_every_value()
    {
        var settings = new AppSettings
        {
            Theme = "Dark",
            ShowStatusBar = false,
            WordWrap = true,
            AutoIndent = false,
            ShowTabs = false,
            DefaultEncoding = "Unicode",
            DefaultLineEnding = "Unix (LF)",
            FontFamily = "Cascadia Code",
            FontSize = 14.5,
            RenderMode = "Cpu",
            SearchEngine = "duckduckgo",
            RestoreSession = false,
            WindowLeft = 100,
            WindowTop = 50,
            WindowWidth = 1280,
            WindowHeight = 800,
            WindowMaximized = true,
        };
        settings.Session.Add(new TabSession
        {
            FilePath = @"C:\tmp\a.txt",
            Encoding = "Unicode",
            LineEnding = "Macintosh (CR)",
            Zoom = 1.4,
            Markdown = true,
            IsDirty = true,
        });
        settings.Session.Add(new TabSession { DraftText = "unsaved draft", Encoding = "ANSI" });
        settings.PushRecent(@"C:\tmp\recent.txt");

        SettingsStore.Save(settings, _path);
        AppSettings loaded = SettingsStore.Load(_path);

        Assert.Equal(settings.Theme, loaded.Theme);
        Assert.Equal(settings.ShowStatusBar, loaded.ShowStatusBar);
        Assert.Equal(settings.WordWrap, loaded.WordWrap);
        Assert.Equal(settings.AutoIndent, loaded.AutoIndent);
        Assert.Equal(settings.ShowTabs, loaded.ShowTabs);
        Assert.Equal(settings.DefaultEncoding, loaded.DefaultEncoding);
        Assert.Equal(settings.DefaultLineEnding, loaded.DefaultLineEnding);
        Assert.Equal(settings.FontFamily, loaded.FontFamily);
        Assert.Equal(settings.FontSize, loaded.FontSize);
        Assert.Equal(settings.RenderMode, loaded.RenderMode);
        Assert.Equal("duckduckgo", loaded.SearchEngine);
        Assert.Equal("DuckDuckGo", loaded.WebSearch.Label);
        Assert.Equal(settings.RestoreSession, loaded.RestoreSession);
        Assert.Equal(settings.WindowLeft, loaded.WindowLeft);
        Assert.Equal(settings.WindowTop, loaded.WindowTop);
        Assert.Equal(settings.WindowWidth, loaded.WindowWidth);
        Assert.Equal(settings.WindowHeight, loaded.WindowHeight);
        Assert.Equal(settings.WindowMaximized, loaded.WindowMaximized);
        Assert.Equal(new[] { @"C:\tmp\recent.txt" }, loaded.RecentFiles);

        Assert.Equal(2, loaded.Session.Count);
        Assert.Equal(@"C:\tmp\a.txt", loaded.Session[0].FilePath);
        Assert.Equal("Macintosh (CR)", loaded.Session[0].LineEnding);
        Assert.Equal(1.4, loaded.Session[0].Zoom);
        Assert.True(loaded.Session[0].Markdown);
        Assert.True(loaded.Session[0].IsDirty);
        Assert.Equal("unsaved draft", loaded.Session[1].DraftText);
        Assert.Equal("ANSI", loaded.Session[1].Encoding);
        Assert.Equal("Windows (CRLF)", loaded.Session[1].LineEnding);
    }

    [Fact]
    public void Writing_settings_never_leaves_the_temp_file_behind()
    {
        SettingsStore.Save(new AppSettings { Theme = "Light" }, _path);

        Assert.True(File.Exists(_path));
        Assert.False(File.Exists(_path + ".tmp-quazinote"));
        Assert.Equal("Light", SettingsStore.Load(_path).Theme);
    }

    [Fact]
    public void Saved_json_contains_no_computed_properties()
    {
        SettingsStore.Save(new AppSettings { RenderMode = "Gpu" }, _path);
        string json = File.ReadAllText(_path);

        Assert.Contains("\"RenderMode\"", json);
        Assert.DoesNotContain("ThemeKind", json);
        Assert.DoesNotContain("EncodingKind", json);
        Assert.DoesNotContain("LineEndingKind", json);
        Assert.DoesNotContain("Rendering\"", json);
    }

    [Fact]
    public void Missing_or_damaged_files_fall_back_to_defaults()
    {
        Assert.Equal("Auto", SettingsStore.Load(_path).RenderMode);

        File.WriteAllText(_path, "{ this is not json");
        AppSettings recovered = SettingsStore.Load(_path);

        Assert.Equal("System", recovered.Theme);
        Assert.Equal(11.0, recovered.FontSize);
        Assert.Empty(recovered.Session);
    }

    [Fact]
    public void A_partial_file_keeps_the_values_it_does_have()
    {
        File.WriteAllText(_path, """{ "Theme": "Dark", "FontSize": 18 }""");
        AppSettings loaded = SettingsStore.Load(_path);

        Assert.Equal("Dark", loaded.Theme);
        Assert.Equal(18.0, loaded.FontSize);
        Assert.Equal("Auto", loaded.RenderMode);
    }

    [Fact]
    public void Recent_files_are_unique_most_recent_first_and_capped()
    {
        var settings = new AppSettings();

        settings.PushRecent(@"C:\a.txt");
        settings.PushRecent(@"C:\b.txt");
        settings.PushRecent(@"C:\a.txt");

        Assert.Equal(new[] { @"C:\a.txt", @"C:\b.txt" }, settings.RecentFiles);

        settings.PushRecent(@"C:\A.TXT");
        Assert.Single(settings.RecentFiles, p => p.Equals(@"C:\a.txt", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(@"C:\A.TXT", settings.RecentFiles[0]);

        for (int i = 1; i <= 20; i++)
        {
            settings.PushRecent($@"C\dir{i}.txt");
        }

        Assert.Equal(10, settings.RecentFiles.Count);
        Assert.Equal(@"C\dir20.txt", settings.RecentFiles[0]);
        Assert.Equal(@"C\dir11.txt", settings.RecentFiles[9]);
    }

    [Fact]
    public void Enum_projections_parse_the_stored_strings()
    {
        var settings = new AppSettings { Theme = "Dark", RenderMode = "Cpu", DefaultEncoding = "ANSI", DefaultLineEnding = "Unix (LF)" };

        Assert.Equal(AppTheme.Dark, settings.ThemeKind);
        Assert.Equal(RenderingPreference.Cpu, settings.Rendering);
        Assert.Equal(EncodingKind.Ansi, settings.EncodingKind);
        Assert.Equal(LineEnding.Unix, settings.LineEndingKind);
    }

    [Fact]
    public void Bogus_stored_strings_fall_back_to_the_safe_value()
    {
        File.WriteAllText(_path, """{ "Theme": "hotdog", "RenderMode": "vulkan" }""");
        AppSettings loaded = SettingsStore.Load(_path);

        Assert.Equal(AppTheme.System, loaded.ThemeKind);
        Assert.Equal(RenderingPreference.Auto, loaded.Rendering);
    }

    [Fact]
    public void Clone_produces_an_independent_copy()
    {
        var settings = new AppSettings { FontSize = 20 };
        settings.PushRecent(@"C:\x.txt");

        AppSettings copy = settings.Clone();
        copy.FontSize = 9;
        copy.PushRecent(@"C:\y.txt");

        Assert.Equal(20.0, settings.FontSize);
        Assert.Single(settings.RecentFiles);
        Assert.Equal(2, copy.RecentFiles.Count);
        Assert.False(ReferenceEquals(settings, copy));
    }

    [Fact]
    public void The_store_lives_under_appdata()
    {
        string expected = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "QuaziNote",
            "settings.json");

        Assert.Equal(expected, SettingsStore.FilePath);
    }
}
