using QuaziNote.Core;
using Xunit;

namespace QuaziNote.Tests;

/// <summary>Find / find-next / find-previous / replace, including the wrap-around Notepad performs.</summary>
public class SearchEngineTests
{
    private const string Haystack = "one two three two ONE";

    [Fact]
    public void Find_is_case_insensitive_by_default()
    {
        FindResult result = SearchEngine.Find(Haystack, "one");

        Assert.True(result.HasMatches);
        Assert.Equal(2, result.Matches.Count);
        Assert.Equal(0, result.Matches[0].Index);
        Assert.Equal(18, result.Matches[1].Index);
        Assert.False(result.RegexInvalid);
    }

    [Fact]
    public void Find_honours_the_match_case_switch()
    {
        FindResult result = SearchEngine.Find(Haystack, "one", matchCase: true);

        Assert.Single(result.Matches);
        Assert.Equal(0, result.Matches[0].Index);
    }

    [Fact]
    public void Match_reports_its_length_and_end()
    {
        SearchMatch match = SearchEngine.Find(Haystack, "three").Matches[0];

        Assert.Equal(8, match.Index);
        Assert.Equal(5, match.Length);
        Assert.Equal(13, match.End);
    }

    [Fact]
    public void Regex_mode_finds_every_digit()
    {
        FindResult result = SearchEngine.Find("a1b2c", @"\d", useRegex: true);

        Assert.Equal(2, result.Matches.Count);
        Assert.Equal(1, result.Matches[0].Index);
        Assert.Equal(3, result.Matches[1].Index);
    }

    [Fact]
    public void Invalid_regex_is_reported_instead_of_throwing()
    {
        FindResult result = SearchEngine.Find("abc", "(", useRegex: true);

        Assert.True(result.RegexInvalid);
        Assert.NotNull(result.RegexError);
        Assert.False(result.HasMatches);
    }

    [Fact]
    public void FindNext_moves_past_the_caret()
    {
        SearchMatch? match = SearchEngine.FindNext(Haystack, "two", caret: 5, matchCase: false, useRegex: false, out bool wrapped);

        Assert.NotNull(match);
        Assert.Equal(14, match!.Index);
        Assert.False(wrapped);
    }

    [Fact]
    public void FindNext_wraps_to_the_first_match_at_the_end()
    {
        SearchMatch? match = SearchEngine.FindNext(Haystack, "two", caret: 15, matchCase: false, useRegex: false, out bool wrapped);

        Assert.NotNull(match);
        Assert.Equal(4, match!.Index);
        Assert.True(wrapped);
    }

    [Fact]
    public void FindPrevious_steps_back_before_the_caret()
    {
        SearchMatch? match = SearchEngine.FindPrevious(Haystack, "two", caret: 15, matchCase: false, useRegex: false, out bool wrapped);

        Assert.NotNull(match);
        Assert.Equal(14, match!.Index);
        Assert.False(wrapped);
    }

    [Fact]
    public void FindPrevious_wraps_to_the_last_match_at_the_start()
    {
        SearchMatch? match = SearchEngine.FindPrevious(Haystack, "two", caret: 4, matchCase: false, useRegex: false, out bool wrapped);

        Assert.NotNull(match);
        Assert.Equal(14, match!.Index);
        Assert.True(wrapped);
    }

    [Fact]
    public void FindNext_returns_null_when_the_query_is_absent()
    {
        SearchMatch? match = SearchEngine.FindNext(Haystack, "nope", caret: 0, matchCase: false, useRegex: false, out bool wrapped);

        Assert.Null(match);
        Assert.False(wrapped);
    }

    [Fact]
    public void Replace_rewrites_every_match()
    {
        string result = SearchEngine.Replace("two two TWO", "two", "2", matchCase: false, useRegex: false, out int replaced);

        Assert.Equal("2 2 2", result);
        Assert.Equal(3, replaced);
    }

    [Fact]
    public void Replace_respects_case_when_asked()
    {
        string result = SearchEngine.Replace("One one", "one", "x", matchCase: true, useRegex: false, out int replaced);

        Assert.Equal("One x", result);
        Assert.Equal(1, replaced);
    }

    [Fact]
    public void Replace_works_with_regex_groups()
    {
        string result = SearchEngine.Replace("a1b2", @"\d", "#", matchCase: false, useRegex: true, out int replaced);

        Assert.Equal("a#b#", result);
        Assert.Equal(2, replaced);
    }

    [Fact]
    public void Replace_reports_zero_when_nothing_matches()
    {
        string result = SearchEngine.Replace(Haystack, "nope", "x", matchCase: false, useRegex: false, out int replaced);

        Assert.Equal(Haystack, result);
        Assert.Equal(0, replaced);
    }
}
