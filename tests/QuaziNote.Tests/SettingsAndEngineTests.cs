using System.IO;
using QuaziNote.Core;
using QuaziNote.Services;
using Xunit;

namespace QuaziNote.Tests;

/// <summary>The configurable web search engine behind the Edit menu's Search and Define commands.</summary>
public class WebSearchEngineTests
{
    [Theory]
    [InlineData("google", "Google", "https://www.google.com/search?q=cats")]
    [InlineData("duckduckgo", "DuckDuckGo", "https://duckduckgo.com/?q=cats")]
    [InlineData("bing", "Bing", "https://www.bing.com/search?q=cats")]
    [InlineData("brave", "Brave", "https://search.brave.com/search?q=cats")]
    [InlineData("startpage", "Startpage", "https://www.startpage.com/sp/search?query=cats")]
    [InlineData("mojeek", "Mojeek", "https://www.mojeek.com/search?q=cats")]
    public void Each_engine_builds_its_own_search_url(string key, string label, string expected)
    {
        WebSearchEngine engine = WebSearchEngines.Find(key);

        Assert.Equal(label, engine.Label);
        Assert.Equal(expected, engine.SearchUrl("cats"));
    }

    [Fact]
    public void Google_is_the_default_engine()
    {
        Assert.Equal("google", WebSearchEngines.DefaultKey);
        Assert.Equal("Google", WebSearchEngines.Default.Label);
        Assert.Equal("Google", WebSearchEngines.Find("no-such-engine").Label);
        Assert.Equal("Google", WebSearchEngines.Find(null).Label);
    }

    [Fact]
    public void Lookup_ignores_case()
    {
        Assert.Equal("DuckDuckGo", WebSearchEngines.Find("DuckDuckGo").Label);
        Assert.Equal("DuckDuckGo", WebSearchEngines.Find("duckduckgo").Label);
    }

    [Fact]
    public void Terms_are_percent_encoded()
    {
        string url = WebSearchEngines.Google.SearchUrl("hello world & more?");

        Assert.Equal("https://www.google.com/search?q=hello%20world%20%26%20more%3F", url);
    }

    [Fact]
    public void Define_uses_the_dictionary_prefix()
    {
        Assert.Equal(
            "https://www.google.com/search?q=define+serendipity",
            WebSearchEngines.Google.DefineUrl("serendipity"));
        Assert.Equal(
            "https://duckduckgo.com/?q=define+serendipity",
            WebSearchEngines.DuckDuckGo.DefineUrl("serendipity"));
    }

    [Fact]
    public void The_engine_list_has_no_duplicate_keys_or_labels()
    {
        Assert.Equal(WebSearchEngines.All.Count, WebSearchEngines.All.Select(engine => engine.Key).Distinct().Count());
        Assert.Equal(WebSearchEngines.All.Count, WebSearchEngines.All.Select(engine => engine.Label).Distinct().Count());
        Assert.Contains("Google", WebSearchEngines.All.Select(engine => engine.Label));
        Assert.Contains("DuckDuckGo", WebSearchEngines.All.Select(engine => engine.Label));
    }

    [Fact]
    public void Settings_remember_the_chosen_engine()
    {
        string path = TempSettingsPath();
        try
        {
            var settings = new AppSettings { SearchEngine = "duckduckgo" };
            Assert.Equal("DuckDuckGo", settings.WebSearch.Label);

            SettingsStore.Save(settings, path);
            AppSettings loaded = SettingsStore.Load(path);

            Assert.Equal("duckduckgo", loaded.SearchEngine);
            Assert.Equal("DuckDuckGo", loaded.WebSearch.Label);
        }
        finally
        {
            DeleteQuietly(path);
        }
    }

    [Fact]
    public void A_missing_or_unknown_stored_engine_falls_back_to_google()
    {
        string path = TempSettingsPath();
        try
        {
            File.WriteAllText(path, "{}");
            Assert.Equal("Google", SettingsStore.Load(path).WebSearch.Label);

            var odd = new AppSettings { SearchEngine = "yahoo" };
            SettingsStore.Save(odd, path);
            Assert.Equal("Google", SettingsStore.Load(path).WebSearch.Label);
        }
        finally
        {
            DeleteQuietly(path);
        }
    }

    private static string TempSettingsPath() =>
        Path.Combine(Path.GetTempPath(), "quazinote-engine-" + Guid.NewGuid().ToString("N") + ".json");

    private static void DeleteQuietly(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (IOException)
        {
            // Best effort: the temp file is not part of the assertion.
        }
    }
}

/// <summary>The four editor styles, how they persist and what they change in the window.</summary>
public class EditorModeTests
{
    [Theory]
    [InlineData("notepad", EditorMode.Notepad)]
    [InlineData("markdown", EditorMode.Markdown)]
    [InlineData("split", EditorMode.Split)]
    [InlineData("page", EditorMode.Page)]
    public void Modes_round_trip_through_their_keys(string key, EditorMode expected)
    {
        Assert.Equal(expected, EditorModes.Parse(key));
        Assert.Equal(key, EditorModes.Key(expected));
    }

    [Theory]
    [InlineData("SPLIT", EditorMode.Split)]
    [InlineData("Markdown", EditorMode.Markdown)]
    [InlineData("PAGE", EditorMode.Page)]
    public void Stored_keys_are_read_case_insensitively(string key, EditorMode expected)
    {
        Assert.Equal(expected, EditorModes.Parse(key));
    }

    [Fact]
    public void Unknown_or_missing_keys_fall_back_to_notepad()
    {
        Assert.Equal(EditorMode.Notepad, EditorModes.Parse(null));
        Assert.Equal(EditorMode.Notepad, EditorModes.Parse(string.Empty));
        Assert.Equal(EditorMode.Notepad, EditorModes.Parse("canvas"));
        Assert.Equal(EditorMode.Markdown, EditorModes.Parse("canvas", EditorMode.Markdown));
    }

    [Fact]
    public void The_legacy_markdown_flag_becomes_markdown_style()
    {
        Assert.Equal(EditorMode.Markdown, EditorModes.FromLegacyFlag(true));
        Assert.Equal(EditorMode.Notepad, EditorModes.FromLegacyFlag(false));
    }

    [Fact]
    public void Split_toggles_between_split_and_markdown()
    {
        Assert.Equal(EditorMode.Split, EditorModes.ToggleSplit(EditorMode.Notepad));
        Assert.Equal(EditorMode.Split, EditorModes.ToggleSplit(EditorMode.Markdown));
        Assert.Equal(EditorMode.Markdown, EditorModes.ToggleSplit(EditorMode.Split));

        // Ctrl+Shift+M from the page view lands on the split view, where the source is reachable.
        Assert.Equal(EditorMode.Split, EditorModes.ToggleSplit(EditorMode.Page));
    }

    [Fact]
    public void The_page_view_returns_to_the_style_the_tab_had()
    {
        Assert.Equal(EditorMode.Page, EditorModes.TogglePage(EditorMode.Markdown, EditorMode.Markdown));
        Assert.Equal(EditorMode.Page, EditorModes.TogglePage(EditorMode.Notepad, EditorMode.Notepad));
        Assert.Equal(EditorMode.Markdown, EditorModes.TogglePage(EditorMode.Page, EditorMode.Markdown));
        Assert.Equal(EditorMode.Notepad, EditorModes.TogglePage(EditorMode.Page, EditorMode.Notepad));

        // A tab restored straight into the page view has no earlier style, and must not stay stuck.
        Assert.Equal(EditorMode.Markdown, EditorModes.TogglePage(EditorMode.Page, EditorMode.Page));
    }

    [Theory]
    [InlineData(EditorMode.Notepad, false)]
    [InlineData(EditorMode.Markdown, true)]
    [InlineData(EditorMode.Split, true)]
    [InlineData(EditorMode.Page, false)]
    public void Only_plain_tabs_hide_the_markdown_toolbar(EditorMode mode, bool showsTools)
    {
        Assert.Equal(showsTools, EditorModes.ShowsMarkdownTools(mode));
    }

    [Fact]
    public void Labels_read_like_the_menu()
    {
        Assert.Equal("Notepad style", EditorModes.Label(EditorMode.Notepad));
        Assert.Equal("Markdown style", EditorModes.Label(EditorMode.Markdown));
        Assert.Equal("Split screen", EditorModes.Label(EditorMode.Split));
        Assert.Equal("Formatted page", EditorModes.Label(EditorMode.Page));
    }

    [Fact]
    public void A_saved_session_prefers_the_mode_and_falls_back_to_the_legacy_flag()
    {
        var withMode = new TabSession { Mode = "split", Markdown = false };
        Assert.Equal(EditorMode.Split, withMode.ResolveMode());

        var legacy = new TabSession { Markdown = true };
        Assert.Equal(EditorMode.Markdown, legacy.ResolveMode());

        var page = new TabSession { Mode = "page", Markdown = true };
        Assert.Equal(EditorMode.Page, page.ResolveMode());

        Assert.Equal(EditorMode.Notepad, new TabSession().ResolveMode());
    }

    [Fact]
    public void A_session_keeps_its_mode_across_a_save_load_round_trip()
    {
        string path = Path.Combine(Path.GetTempPath(), "quazinote-mode-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            var settings = new AppSettings();
            settings.Session.Add(new TabSession
            {
                Mode = EditorModes.Key(EditorMode.Split),
                Markdown = true,
                Zoom = 1.2,
            });

            SettingsStore.Save(settings, path);
            AppSettings loaded = SettingsStore.Load(path);

            Assert.Single(loaded.Session);
            Assert.Equal("split", loaded.Session[0].Mode);
            Assert.Equal(EditorMode.Split, loaded.Session[0].ResolveMode());
        }
        finally
        {
            try
            {
                File.Delete(path);
            }
            catch (IOException)
            {
                // Best effort: the temp file is not part of the assertion.
            }
        }
    }

    [Theory]
    [InlineData(EditorMode.Notepad, ".txt")]
    [InlineData(EditorMode.Markdown, ".md")]
    [InlineData(EditorMode.Split, ".md")]
    [InlineData(EditorMode.Page, ".md")]
    public void Save_as_suggests_the_extension_for_the_style(EditorMode mode, string expected)
    {
        Assert.Equal(expected, FileService.ExtensionFor(mode));
    }

    [Fact]
    public void The_open_filter_offers_both_text_and_markdown()
    {
        string filter = FileService.TextFilter;

        Assert.StartsWith("Text documents (*.txt)|*.txt|", filter, StringComparison.Ordinal);
        Assert.Contains("Markdown documents (*.md)|*.md", filter, StringComparison.Ordinal);
        Assert.EndsWith("All files (*.*)|*.*", filter, StringComparison.Ordinal);
    }
}
