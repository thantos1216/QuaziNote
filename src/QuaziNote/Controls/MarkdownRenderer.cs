using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Navigation;
using QuaziNote.Core;

namespace QuaziNote.Controls;

/// <summary>
/// Turns parsed markdown into a WPF FlowDocument for the split preview pane. Colours are attached as
/// resource references so the preview follows a theme change without being rebuilt.
/// </summary>
public static class MarkdownRenderer
{
    private const string CodeFont = "Consolas";

    public static FlowDocument Render(string text, double baseFontSize)
    {
        var document = new FlowDocument
        {
            PagePadding = new Thickness(0),
            FontSize = baseFontSize,
            TextAlignment = TextAlignment.Left,
            ColumnWidth = double.PositiveInfinity,
        };

        document.SetResourceReference(TextElement.ForegroundProperty, "Brush.Text.Primary");

        foreach (MarkdownBlock block in MarkdownParser.Parse(text))
        {
            document.Blocks.Add(RenderBlock(block, baseFontSize));
        }

        if (document.Blocks.Count == 0)
        {
            document.Blocks.Add(new Paragraph { Inlines = { new Run(string.Empty) } });
        }

        return document;
    }

    private static Block RenderBlock(MarkdownBlock block, double baseSize)
    {
        switch (block.Kind)
        {
            case MarkdownBlockKind.Heading:
            {
                var paragraph = new Paragraph
                {
                    FontWeight = FontWeights.Bold,
                    FontSize = HeadingSize(baseSize, block.Level),
                    Margin = new Thickness(0, block.Level <= 2 ? 10 : 6, 0, 4),
                };
                AddInlines(paragraph.Inlines, MarkdownParser.ParseInlines(block.Text));
                if (block.Level == 1)
                {
                    paragraph.SetResourceReference(Block.BorderBrushProperty, "Brush.Border");
                    paragraph.BorderThickness = new Thickness(0, 0, 0, 1);
                    paragraph.Padding = new Thickness(0, 0, 0, 4);
                }

                return paragraph;
            }

            case MarkdownBlockKind.Quote:
            {
                var paragraph = new Paragraph
                {
                    FontStyle = FontStyles.Italic,
                    Margin = new Thickness(0, 4, 0, 4),
                    Padding = new Thickness(10, 0, 0, 0),
                    BorderThickness = new Thickness(3, 0, 0, 0),
                };
                paragraph.SetResourceReference(Block.BorderBrushProperty, "Brush.Accent");
                paragraph.SetResourceReference(TextElement.ForegroundProperty, "Brush.Text.Secondary");
                AddTextOrInlines(paragraph.Inlines, block.Text);
                return paragraph;
            }

            case MarkdownBlockKind.Code:
            {
                var paragraph = new Paragraph
                {
                    FontFamily = new FontFamily(CodeFont),
                    Margin = new Thickness(0, 6, 0, 6),
                    Padding = new Thickness(10, 8, 10, 8),
                    BorderThickness = new Thickness(1),
                };
                paragraph.SetResourceReference(TextElement.BackgroundProperty, "Brush.TabStrip.Background");
                paragraph.SetResourceReference(Block.BorderBrushProperty, "Brush.Border");
                AddRawText(paragraph.Inlines, block.Text);
                return paragraph;
            }

            case MarkdownBlockKind.Rule:
            {
                var paragraph = new Paragraph
                {
                    Margin = new Thickness(0, 10, 0, 10),
                    BorderThickness = new Thickness(0, 1, 0, 0),
                };
                paragraph.SetResourceReference(Block.BorderBrushProperty, "Brush.Border");
                return paragraph;
            }

            case MarkdownBlockKind.BulletList:
            case MarkdownBlockKind.NumberedList:
            {
                var list = new List
                {
                    MarkerStyle = block.Kind == MarkdownBlockKind.BulletList ? TextMarkerStyle.Disc : TextMarkerStyle.Decimal,
                    Margin = new Thickness(0, 4, 0, 4),
                };

                foreach (string item in block.Items)
                {
                    var paragraph = new Paragraph { Margin = new Thickness(0, 1, 0, 1) };
                    string body = item;
                    string? checkbox = TaskListGlyph(ref body);
                    if (checkbox is not null)
                    {
                        paragraph.Inlines.Add(new Run(checkbox + " "));
                    }

                    AddInlines(paragraph.Inlines, MarkdownParser.ParseInlines(body));
                    list.ListItems.Add(new ListItem { Blocks = { paragraph } });
                }

                return list;
            }

            case MarkdownBlockKind.Table:
                return RenderTable(block);

            default:
            {
                var paragraph = new Paragraph { Margin = new Thickness(0, 3, 0, 3) };
                AddTextOrInlines(paragraph.Inlines, block.Text);
                return paragraph;
            }
        }
    }

    private static Table RenderTable(MarkdownBlock block)
    {
        var table = new Table
        {
            CellSpacing = 0,
            Margin = new Thickness(0, 6, 0, 6),
            BorderThickness = new Thickness(1),
        };
        table.SetResourceReference(Block.BorderBrushProperty, "Brush.Border");

        int columns = block.Headers.Count;
        foreach (string _ in block.Headers)
        {
            table.Columns.Add(new TableColumn());
        }

        if (columns > 0)
        {
            var header = new TableRowGroup();
            var headerRow = new TableRow();
            foreach (string cell in block.Headers)
            {
                headerRow.Cells.Add(TableCell(cell, bold: true));
            }

            header.Rows.Add(headerRow);
            table.RowGroups.Add(header);
        }

        var body = new TableRowGroup();
        foreach (List<string> row in block.Rows)
        {
            var tableRow = new TableRow();
            for (int column = 0; column < Math.Max(columns, row.Count); column++)
            {
                tableRow.Cells.Add(TableCell(column < row.Count ? row[column] : string.Empty, bold: false));
            }

            body.Rows.Add(tableRow);
        }

        table.RowGroups.Add(body);
        return table;
    }

    private static TableCell TableCell(string text, bool bold)
    {
        var cell = new TableCell
        {
            Padding = new Thickness(7, 4, 7, 4),
            BorderThickness = new Thickness(1),
        };
        cell.SetResourceReference(Block.BorderBrushProperty, "Brush.Border");
        if (bold)
        {
            cell.FontWeight = FontWeights.Bold;
            cell.SetResourceReference(Block.BackgroundProperty, "Brush.TabStrip.Background");
        }

        cell.Blocks.Add(new Paragraph { Margin = new Thickness(0), Inlines = { new Run(text) } });
        return cell;
    }

    private static void AddTextOrInlines(InlineCollection inlines, string text)
    {
        string[] lines = text.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            if (i > 0)
            {
                inlines.Add(new LineBreak());
            }

            AddInlines(inlines, MarkdownParser.ParseInlines(lines[i]));
        }
    }

    private static void AddRawText(InlineCollection inlines, string text)
    {
        string[] lines = text.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            if (i > 0)
            {
                inlines.Add(new LineBreak());
            }

            inlines.Add(new Run(lines[i]));
        }
    }

    private static void AddInlines(InlineCollection inlines, List<MarkdownInline> parsed)
    {
        foreach (MarkdownInline inline in parsed)
        {
            switch (inline.Kind)
            {
                case MarkdownInlineKind.Strong:
                    inlines.Add(new Run(inline.Text) { FontWeight = FontWeights.Bold });
                    break;
                case MarkdownInlineKind.Emphasis:
                    inlines.Add(new Run(inline.Text) { FontStyle = FontStyles.Italic });
                    break;
                case MarkdownInlineKind.Strike:
                    inlines.Add(new Run(inline.Text) { TextDecorations = TextDecorations.Strikethrough });
                    break;
                case MarkdownInlineKind.Code:
                {
                    var run = new Run(inline.Text) { FontFamily = new FontFamily(CodeFont) };
                    run.SetResourceReference(Run.BackgroundProperty, "Brush.TabStrip.Background");
                    inlines.Add(run);
                    break;
                }

                case MarkdownInlineKind.Link:
                    inlines.Add(LinkFor(inline.Url, inline.Text.Length > 0 ? inline.Text : inline.Url));
                    break;

                case MarkdownInlineKind.Image:
                    // The preview never fetches remote pixels: it names the image instead.
                    inlines.Add(new Run("\u25a4 "));
                    inlines.Add(LinkFor(inline.Url, string.IsNullOrEmpty(inline.Text) ? inline.Url : inline.Text));
                    break;

                default:
                    inlines.Add(new Run(inline.Text));
                    break;
            }
        }
    }

    private static Inline LinkFor(string url, string label)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? target) || !target.Scheme.StartsWith("http", StringComparison.OrdinalIgnoreCase))
        {
            return new Run(label);
        }

        var link = new Hyperlink(new Run(label)) { NavigateUri = target };
        link.RequestNavigate += OnNavigate;
        AutomationProperties.SetName(link, $"Open {url}");
        return link;
    }

    private static void OnNavigate(object sender, RequestNavigateEventArgs e)
    {
        string? url = e.Uri?.AbsoluteUri;
        if (string.IsNullOrEmpty(url))
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            e.Handled = true;
        }
        catch (Exception)
        {
            // A blocked browser launch must not take the editor down with it.
        }
    }

    private static string? TaskListGlyph(ref string item)
    {
        if (item.Length >= 3 && item[0] == '[' && item[2] == ']' && (item[1] == ' ' || item[1] == 'x' || item[1] == 'X') && (item.Length == 3 || item[3] == ' '))
        {
            char mark = item[1];
            item = item[4..].TrimStart();
            return mark == ' ' ? "\u2610" : "\u2611";
        }

        return null;
    }

    private static double HeadingSize(double baseSize, int level) => level switch
    {
        1 => Math.Round(baseSize * 1.9),
        2 => Math.Round(baseSize * 1.55),
        3 => Math.Round(baseSize * 1.3),
        4 => Math.Round(baseSize * 1.15),
        6 => Math.Round(baseSize * 0.95),
        _ => baseSize,
    };
}
