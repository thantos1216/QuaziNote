using System.Globalization;
using System.Printing;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Xps;

namespace QuaziNote.Services;

public sealed record PageSetupSettings(bool Landscape, string PaperSize, double MarginLeft, double MarginTop, double MarginRight, double MarginBottom)
{
    /// <summary>Millimetres -> device independent units (1/96 inch), which is what WPF measures in.</summary>
    public static double MmToDip(double mm) => mm * 96.0 / 25.4;

    public static double DipToMm(double dip) => dip * 25.4 / 96.0;

    public static PageSetupSettings Default { get; } = new(
        Landscape: false,
        PaperSize: "Letter",
        MarginLeft: 100,
        MarginTop: 100,
        MarginRight: 100,
        MarginBottom: 100);
}

public sealed record PaperFormat(string Name, double WidthDip, double HeightDip)
{
    public override string ToString() => Name;
}

/// <summary>
/// Plain-text printing: each logical line becomes one printed line (no soft wrap), paginated by the
/// printable height, drawn with the editor typeface through WPF's text stack.
/// </summary>
public static class PrintService
{
    public static IReadOnlyList<PaperFormat> PaperFormats { get; } =
    [
        new PaperFormat("Letter", 816, 1056),
        new PaperFormat("Legal", 816, 1344),
        new PaperFormat("Tabloid", 1056, 1584),
        new PaperFormat("A4", 794, 1123),
        new PaperFormat("A5", 559, 794),
        new PaperFormat("Envelope #10", 936, 468),
    ];

    public static PaperFormat ResolvePaper(string name) =>
        PaperFormats.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)) ?? PaperFormats[0];

    public static double LineHeightFor(FontFamily family, double fontSize, bool bold = false, bool italic = false)
    {
        var typeface = new Typeface(
            family,
            italic ? FontStyles.Italic : FontStyles.Normal,
            bold ? FontWeights.Bold : FontWeights.Normal,
            FontStretches.Normal);
        var sample = new FormattedText(
            "Mpg",
            CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            typeface,
            fontSize,
            Brushes.Black,
            1.0);
        return sample.Height + 1;
    }

    /// <summary>Interactive print: shows the Windows printer dialog, then sends the pages.</summary>
    public static bool PrintInteractively(Window owner, string text, FontFamily family, double fontSize, PageSetupSettings setup, bool bold = false, bool italic = false)
    {
        var dialog = new PrintDialog();
        ApplyPaperSize(dialog, setup);

        if (dialog.ShowDialog() != true)
        {
            return false;
        }

        Size area = new Size(dialog.PrintableAreaWidth, dialog.PrintableAreaHeight);
        double contentWidth = Math.Max(48, area.Width - setup.MarginLeft - setup.MarginRight);
        double contentHeight = Math.Max(48, area.Height - setup.MarginTop - setup.MarginBottom);
        var pages = BuildPages(text, family, fontSize, setup, contentWidth, contentHeight, bold, italic);
        var paginator = new PageDocumentPaginator(
            pages,
            area,
            new Point(setup.MarginLeft, setup.MarginTop));
        dialog.PrintDocument(paginator, "QuaziNote Document");
        return true;
    }

    /// <summary>Headless print (notepad /p and /pt): sends the pages to a queue without UI.</summary>
    public static int PrintSilently(string text, FontFamily family, double fontSize, PageSetupSettings setup, string? printerName, bool bold = false, bool italic = false)
    {
        using var server = new LocalPrintServer();
        using var queue = string.IsNullOrWhiteSpace(printerName)
            ? server.DefaultPrintQueue
            : new PrintQueue(server, printerName!);

        PaperFormat paper = ResolvePaper(setup.PaperSize);
        double width = setup.Landscape ? paper.HeightDip : paper.WidthDip;
        double height = setup.Landscape ? paper.WidthDip : paper.HeightDip;

        var pages = BuildPages(text, family, fontSize, setup, width - setup.MarginLeft - setup.MarginRight, height - setup.MarginTop - setup.MarginBottom, bold, italic);
        var paginator = new PageDocumentPaginator(pages, new Size(width, height), new Point(setup.MarginLeft, setup.MarginTop));
        XpsDocumentWriter writer = PrintQueue.CreateXpsDocumentWriter(queue);
        writer.Write(paginator);
        return pages.Count;
    }

    private static void ApplyPaperSize(PrintDialog dialog, PageSetupSettings setup)
    {
        dialog.PrintTicket.PageOrientation = setup.Landscape ? PageOrientation.Landscape : PageOrientation.Portrait;
    }

    private static List<FrameworkElement> BuildPages(string text, FontFamily family, double fontSize, PageSetupSettings setup, double areaWidth, double areaHeight, bool bold, bool italic)
    {
        areaWidth = Math.Max(24, areaWidth);
        areaHeight = Math.Max(24, areaHeight);

        var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        double lineHeight = LineHeightFor(family, fontSize, bold, italic);
        int perPage = Math.Max(1, (int)Math.Floor(areaHeight / lineHeight));

        var pages = new List<FrameworkElement>();
        for (int start = 0; start < lines.Length; start += perPage)
        {
            int count = Math.Min(perPage, lines.Length - start);
            pages.Add(new TextPageElement(lines, start, count, family, fontSize, bold, italic)
            {
                Width = areaWidth,
                Height = areaHeight,
            });
        }

        if (pages.Count == 0)
        {
            pages.Add(new TextPageElement(new[] { string.Empty }, 0, 1, family, fontSize, bold, italic)
            {
                Width = areaWidth,
                Height = areaHeight,
            });
        }

        return pages;
    }
}

/// <summary>One printed page of plain text.</summary>
internal sealed class TextPageElement : FrameworkElement
{
    private readonly string[] _lines;
    private readonly int _firstLine;
    private readonly int _lineCount;
    private readonly FontFamily _family;
    private readonly double _fontSize;
    private readonly bool _bold;
    private readonly bool _italic;

    public TextPageElement(string[] lines, int firstLine, int lineCount, FontFamily family, double fontSize, bool bold, bool italic)
    {
        _lines = lines;
        _firstLine = firstLine;
        _lineCount = lineCount;
        _family = family;
        _fontSize = fontSize;
        _bold = bold;
        _italic = italic;
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        var typeface = new Typeface(
            _family,
            _italic ? FontStyles.Italic : FontStyles.Normal,
            _bold ? FontWeights.Bold : FontWeights.Normal,
            FontStretches.Normal);
        double lineHeight = PrintService.LineHeightFor(_family, _fontSize, _bold, _italic);
        double y = 0;

        for (int i = 0; i < _lineCount; i++)
        {
            string line = PrintPaginator.ExpandTabs(_lines[_firstLine + i]);
            if (line.Length == 0)
            {
                y += lineHeight;
                continue;
            }

            var text = new FormattedText(
                line,
                CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight,
                typeface,
                _fontSize,
                Brushes.Black,
                1.0);

            drawingContext.DrawText(text, new Point(0, y));
            y += lineHeight;
        }
    }
}

/// <summary>Serves a fixed list of pre-rendered pages to the print pipeline.</summary>
internal sealed class PageDocumentPaginator : DocumentPaginator
{
    private readonly List<FrameworkElement> _pages;
    private readonly Point _offset;

    public PageDocumentPaginator(List<FrameworkElement> pages, Size pageSize, Point offset)
    {
        _pages = pages;
        _offset = offset;
        PageSize = pageSize;
    }

    public override int PageCount => _pages.Count;

    public override bool IsPageCountValid => true;

    public override Size PageSize { get; set; }

    public override IDocumentPaginatorSource Source => NullSource.Instance;

    public override DocumentPage GetPage(int pageNumber)
    {
        Size size = PageSize;
        FrameworkElement page = _pages[pageNumber];
        page.Measure(size);
        page.Arrange(new Rect(new Point(0, 0), size));
        page.UpdateLayout();

        var full = new Rect(new Point(0, 0), size);
        var content = new Rect(_offset, new Size(Math.Max(1, page.ActualWidth), Math.Max(1, page.ActualHeight)));
        return new DocumentPage(page, size, full, content);
    }
}

/// <summary>These pages have no owning IDocumentPaginatorSource visual.</summary>
internal sealed class NullSource : IDocumentPaginatorSource
{
    public static readonly NullSource Instance = new();

    public DocumentPaginator DocumentPaginator => throw new NotSupportedException();
}
