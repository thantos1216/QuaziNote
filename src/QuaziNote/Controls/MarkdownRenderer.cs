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

    public static FlowDocument Render(string text, double baseFontSize, string? bodyFontFamily = null)
    {
        var document = new FlowDocument
        {
            PagePadding = new Thickness(0),
            FontSize = baseFontSize,
            TextAlignment = TextAlignment.Left,
            ColumnWidth = double.PositiveInfinity,
        };

        // The split preview follows the editor's mono font; the page view asks for a proportional one so
        // the document reads like typeset text instead of source.
        if (!string.IsNullOrWhiteSpace(bodyFontFamily))
        {
            document.FontFamily = new FontFamily(bodyFontFamily);
        }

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
                TextMarkerStyle marker = block.Kind == MarkdownBlockKind.BulletList ? TextMarkerStyle.Disc : TextMarkerStyle.Decimal;
                var list = new List { MarkerStyle = marker, Margin = new Thickness(0, 4, 0, 4) };

                // Indented items become real nested lists, so the bullet moves in with the text.
                List?[] byDepth = new List?[5];
                ListItem?[] lastItem = new ListItem?[5];
                byDepth[0] = list;
                int previousDepth = 0;

                for (int index = 0; index < block.Items.Count; index++)
                {
                    int depth = index < block.Depths.Count ? block.Depths[index] : 0;
                    depth = Math.Min(depth, previousDepth + 1);

                    // An item only nests when there is an item above it to hang under.
                    while (depth > 0 && lastItem[depth - 1] is null)
                    {
                        depth--;
                    }

                    if (depth < previousDepth)
                    {
                        for (int deeper = depth + 1; deeper < byDepth.Length; deeper++)
                        {
                            byDepth[deeper] = null;
                            lastItem[deeper] = null;
                        }
                    }

                    if (byDepth[depth] is null)
                    {
                        ListItem parent = lastItem[depth - 1]!;
                        var nested = new List { MarkerStyle = marker, Margin = new Thickness(0, 1, 0, 1) };
                        parent.Blocks.Add(nested);
                        byDepth[depth] = nested;
                    }

                    var paragraph = new Paragraph { Margin = new Thickness(0, 1, 0, 1) };
                    string body = block.Items[index];
                    string? checkbox = TaskListGlyph(ref body);
                    if (checkbox is not null)
                    {
                        paragraph.Inlines.Add(new Run(checkbox + " "));
                    }

                    AddInlines(paragraph.Inlines, MarkdownParser.ParseInlines(body));

                    var item = new ListItem { Blocks = { paragraph } };
                    byDepth[depth]!.ListItems.Add(item);
                    lastItem[depth] = item;
                    previousDepth = depth;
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
                    inlines.Add(Styled(inline, new Span { FontWeight = FontWeights.Bold }));
                    break;
                case MarkdownInlineKind.Emphasis:
                    inlines.Add(Styled(inline, new Span { FontStyle = FontStyles.Italic }));
                    break;
                case MarkdownInlineKind.Strike:
                    inlines.Add(Styled(inline, new Span { TextDecorations = TextDecorations.Strikethrough }));
                    break;
                case MarkdownInlineKind.Code:
                {
                    var run = new Run(inline.Text) { FontFamily = new FontFamily(CodeFont) };
                    run.SetResourceReference(Run.BackgroundProperty, "Brush.TabStrip.Background");
                    inlines.Add(run);
                    break;
                }

                case MarkdownInlineKind.Link:
                    inlines.Add(LinkFor(inline.Url, inline.Text, inline.Children));
                    break;

                case MarkdownInlineKind.Image:
                    // The preview never fetches remote pixels: it names the image instead.
                    inlines.Add(new Run("\u25a4 "));
                    inlines.Add(LinkFor(inline.Url, string.IsNullOrEmpty(inline.Text) ? inline.Url : inline.Text, null));
                    break;

                default:
                    inlines.Add(new Run(inline.Text));
                    break;
            }
        }
    }

    /// <summary>A formatting run holding the parsed inner runs, so styles nest instead of turning literal.</summary>
    private static Inline Styled(MarkdownInline inline, Span container)
    {
        List<MarkdownInline> inner = inline.Children.Count > 0
            ? inline.Children
            : [new MarkdownInline(MarkdownInlineKind.Text, inline.Text)];
        AddInlines(container.Inlines, inner);
        return container;
    }

    private static Inline LinkFor(string url, string label, List<MarkdownInline>? children)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? target) || !target.Scheme.StartsWith("http", StringComparison.OrdinalIgnoreCase))
        {
            return new Run(label);
        }

        var link = new Hyperlink { NavigateUri = target };
        if (children is { Count: > 0 })
        {
            AddInlines(link.Inlines, children);
        }
        else
        {
            link.Inlines.Add(new Run(label.Length > 0 ? label : url));
        }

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
