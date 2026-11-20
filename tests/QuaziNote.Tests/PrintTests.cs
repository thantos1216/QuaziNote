using System.Windows.Media;
using QuaziNote.Core;
using QuaziNote.Services;
using Xunit;

namespace QuaziNote.Tests;

/// <summary>
/// The print pipeline maths: pagination, tab expansion, paper sizes and unit conversion.
/// These run off the UI thread on purpose, which is how the silent /pt path calls them.
/// </summary>
public class PrintTests
{
    private static IReadOnlyList<string> Lines(int count)
    {
        var lines = new string[count];
        for (int i = 0; i < count; i++)
        {
            lines[i] = $"line {i + 1}";
        }

        return lines;
    }

    [Fact]
    public void Pagination_splits_the_document_at_the_printable_height()
    {
        PrintLayout layout = PrintPaginator.Paginate(Lines(100), pageHeightDip: 900, lineHeightDip: 20);

        // 900 / 20 = 45 lines per page -> 45 + 45 + 10.
        Assert.Equal(3, layout.Pages);
        Assert.Equal(3, layout.Ranges.Count);
        Assert.Equal(new PageRange(0, 45), layout.Ranges[0]);
        Assert.Equal(new PageRange(45, 45), layout.Ranges[1]);
        Assert.Equal(new PageRange(90, 10), layout.Ranges[2]);
        Assert.Equal(20.0, layout.LineHeight);
        Assert.False(layout.IsEmpty);
    }

    [Fact]
    public void Page_ranges_cover_every_line_exactly_once()
    {
        PrintLayout layout = PrintPaginator.Paginate(Lines(517), pageHeightDip: 612, lineHeightDip: 14.4);

        int total = layout.Ranges.Sum(r => r.LineCount);
        Assert.Equal(517, total);
        Assert.Equal(0, layout.Ranges[0].FirstLine);

        for (int i = 1; i < layout.Ranges.Count; i++)
        {
            Assert.Equal(layout.Ranges[i].FirstLine, layout.Ranges[i - 1].FirstLine + layout.Ranges[i - 1].LineCount);
        }

        Assert.Equal(517, layout.Ranges[^1].FirstLine + layout.Ranges[^1].LineCount);
    }

    [Fact]
    public void An_empty_document_still_prints_one_page()
    {
        PrintLayout layout = PrintPaginator.Paginate([], pageHeightDip: 900, lineHeightDip: 20);

        Assert.Equal(PrintPaginator.MinPages, layout.Pages);
        Assert.False(layout.IsEmpty);
        Assert.Single(layout.Ranges);
        Assert.Equal(0, layout.Ranges[0].LineCount);
    }

    [Fact]
    public void Every_line_gets_its_own_page_when_the_paper_is_too_short()
    {
        PrintLayout layout = PrintPaginator.Paginate(Lines(4), pageHeightDip: 10, lineHeightDip: 20);

        Assert.Equal(4, layout.Pages);
        Assert.All(layout.Ranges, range => Assert.Equal(1, range.LineCount));
    }

    [Fact]
    public void The_line_cap_keeps_a_huge_document_printable()
    {
        PrintLayout layout = PrintPaginator.Paginate(Lines(1000), pageHeightDip: 900, lineHeightDip: 20, maxLines: 10);

        Assert.Single(layout.Ranges);
        Assert.Equal(10, layout.Ranges[0].LineCount);
    }

    [Fact]
    public void A_zero_line_height_is_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => PrintPaginator.Paginate(Lines(3), 900, 0));
    }

    [Theory]
    [InlineData("\ta", "    a")]
    [InlineData("a\tb", "a   b")]
    [InlineData("ab\tc", "ab  c")]
    [InlineData("abc\t", "abc ")]
    [InlineData("no tabs here", "no tabs here")]
    public void Tabs_expand_to_the_print_tab_stop(string input, string expected)
    {
        Assert.Equal(expected, PrintPaginator.ExpandTabs(input));
    }

    [Fact]
    public void Tab_stops_follow_the_requested_width()
    {
        Assert.Equal("        x", PrintPaginator.ExpandTabs("\tx", tabWidth: 8));
        Assert.Equal("a\tb".Replace('\t', ' '), PrintPaginator.ExpandTabs("a\tb", tabWidth: 1));
    }

    [Fact]
    public void Default_page_setup_is_portrait_letter_with_one_inch_margins()
    {
        PageSetupSettings setup = PageSetupSettings.Default;

        Assert.False(setup.Landscape);
        Assert.Equal("Letter", setup.PaperSize);
        Assert.Equal(100.0, setup.MarginLeft);
        Assert.Equal(100.0, setup.MarginTop);
        Assert.Equal(100.0, setup.MarginRight);
        Assert.Equal(100.0, setup.MarginBottom);
    }

    [Fact]
    public void Millimetre_conversion_uses_the_96_dip_inch()
    {
        Assert.Equal(96.0, PageSetupSettings.MmToDip(25.4), 6);
        Assert.Equal(25.4, PageSetupSettings.DipToMm(96.0), 6);
        Assert.Equal(100.0, PageSetupSettings.DipToMm(PageSetupSettings.MmToDip(100.0)), 4);
    }

    [Fact]
    public void The_paper_list_matches_the_page_setup_dialog()
    {
        Assert.Equal(
            new[] { "Letter", "Legal", "Tabloid", "A4", "A5", "Envelope #10" },
            PrintService.PaperFormats.Select(p => p.Name));

        Assert.Equal(794.0, PrintService.ResolvePaper("A4").WidthDip);
        Assert.Equal(1123.0, PrintService.ResolvePaper("A4").HeightDip);
        Assert.Equal("Letter", PrintService.ResolvePaper("a4 is unknown").Name);
        Assert.Equal("A4", PrintService.ResolvePaper("a4").Name);
    }

    [Fact]
    public void Landscape_only_flips_the_orientation()
    {
        PageSetupSettings portrait = PageSetupSettings.Default;
        PageSetupSettings landscape = portrait with { Landscape = true };

        Assert.True(landscape.Landscape);
        Assert.Equal(portrait.PaperSize, landscape.PaperSize);
        Assert.NotEqual(portrait, landscape);
    }

    [Fact]
    public void Line_height_grows_with_the_font_size_and_weight()
    {
        var family = new FontFamily("Consolas");

        double regular = PrintService.LineHeightFor(family, 14);
        double larger = PrintService.LineHeightFor(family, 20);
        double bold = PrintService.LineHeightFor(family, 14, bold: true);

        bool positive = regular > 0;
        bool growsWithSize = larger > regular;
        bool boldNotSmaller = bold >= regular;

        Assert.True(positive);
        Assert.True(growsWithSize);
        Assert.True(boldNotSmaller);
    }

    [Fact]
    public void Time_and_date_uses_the_short_locale_patterns()
    {
        string stamp = TimeStamp.Now(System.Globalization.CultureInfo.InvariantCulture);

        Assert.False(string.IsNullOrWhiteSpace(stamp));
        Assert.True(DateTime.TryParseExact(stamp, "g", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out _));
    }
}
