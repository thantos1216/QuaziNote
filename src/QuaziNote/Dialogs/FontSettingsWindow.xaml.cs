using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using QuaziNote.Controls;

namespace QuaziNote.Dialogs;

public sealed record FontChoice(string Family, string Style, double SizePoints)
{
    public bool Bold => Style.Contains("Bold", StringComparison.OrdinalIgnoreCase);

    public bool Italic => Style.Contains("Italic", StringComparison.OrdinalIgnoreCase);

    public override string ToString() => $"{Family}, {Style}, {SizePoints:N0}";
}

/// <summary>
/// Notepad's "Choose font" dialog: family, style (only the styles the family really has) and size in
/// points, with a live sample.
/// </summary>
public partial class FontSettingsWindow : Window
{
    private static readonly double[] CommonSizes = [8, 9, 10, 11, 12, 14, 16, 18, 20, 22, 24, 26, 28, 36, 48, 72];

    private bool _ready;

    public FontChoice Choice { get; private set; }

    public FontSettingsWindow(FontChoice current)
    {
        InitializeComponent();
        Choice = current;

        var families = Fonts.SystemFontFamilies
            .Select(f => new FontEntry(FriendlyName(f), f.Source, f))
            .OrderBy(e => e.Friendly, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        FamilyList.ItemsSource = families;
        FamilyList.SelectedItem = families.FirstOrDefault(e =>
            string.Equals(e.Source, current.Family, StringComparison.OrdinalIgnoreCase)
            || string.Equals(e.Friendly, current.Family, StringComparison.OrdinalIgnoreCase)) ?? families[0];

        PopulateStyles((FamilyList.SelectedItem as FontEntry)?.Family ?? new FontFamily(current.Family), current.Style);

        List<double> sizes = CommonSizes.ToList();
        if (!sizes.Contains(current.SizePoints))
        {
            sizes.Add(current.SizePoints);
            sizes.Sort();
        }

        SizeList.ItemsSource = sizes;
        SizeList.Text = current.SizePoints.ToString("0", CultureInfo.CurrentCulture);

        _ready = true;
        UpdateSample();
    }

    private static string FriendlyName(FontFamily family)
    {
        try
        {
            return family.FamilyNames.TryGetValue(XmlLanguage.GetLanguage("en-us"), out string? name) ? name : family.Source;
        }
        catch (Exception)
        {
            return family.Source;
        }
    }

    private void PopulateStyles(FontFamily family, string preferStyle)
    {
        var styles = new List<string>();

        try
        {
            foreach (FamilyTypeface typeface in family.FamilyTypefaces)
            {
                bool bold = typeface.Weight > FontWeights.Normal;
                bool italic = typeface.Style == FontStyles.Italic || typeface.Style == FontStyles.Oblique;
                string label = (bold, italic) switch
                {
                    (true, true) => "Bold Italic",
                    (true, false) => "Bold",
                    (false, true) => "Italic",
                    _ => "Regular",
                };

                if (!styles.Contains(label))
                {
                    styles.Add(label);
                }
            }
        }
        catch (Exception)
        {
            // Fall through to the default style list below.
        }

        if (styles.Count == 0)
        {
            styles.Add("Regular");
        }

        styles.Sort(StringComparer.CurrentCultureIgnoreCase);
        StyleList.ItemsSource = styles;
        StyleList.SelectedItem = styles.Contains(preferStyle) ? preferStyle : (styles.Contains("Regular") ? "Regular" : styles[0]);
    }

    private void OnFamilyChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_ready || FamilyList.SelectedItem is not FontEntry entry)
        {
            return;
        }

        PopulateStyles(entry.Family, Choice.Style);
        UpdateSample();
    }

    private void OnSizeChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_ready)
        {
            UpdateSample();
        }
    }

    private void OnSizeKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            OnOk(sender, new RoutedEventArgs());
            e.Handled = true;
        }
    }

    private void UpdateSample()
    {
        if (SampleText is null)
        {
            return;
        }

        string family = (FamilyList.SelectedItem as FontEntry)?.Source ?? Choice.Family;
        string style = StyleList.SelectedItem as string ?? Choice.Style;

        SampleText.FontFamily = new FontFamily(family);
        SampleText.FontWeight = style.Contains("Bold", StringComparison.OrdinalIgnoreCase) ? FontWeights.Bold : FontWeights.Normal;
        SampleText.FontStyle = style.Contains("Italic", StringComparison.OrdinalIgnoreCase) ? FontStyles.Italic : FontStyles.Normal;
        SampleText.FontSize = ParseSize() * EditorView.PointsToDip;

        SummaryText.Text = $"{family}, {style}, {ParseSize():N0}";
    }

    private double ParseSize()
    {
        if (double.TryParse(SizeList.Text.Trim(), NumberStyles.Float, CultureInfo.CurrentCulture, out double size) && size > 0)
        {
            return Math.Clamp(size, 1, 400);
        }

        if (SizeList.SelectedItem is double selected)
        {
            return selected;
        }

        return Choice.SizePoints;
    }

    private void OnOk(object sender, RoutedEventArgs e)
    {
        string family = (FamilyList.SelectedItem as FontEntry)?.Source ?? Choice.Family;
        string style = StyleList.SelectedItem as string ?? Choice.Style;
        Choice = new FontChoice(family, style, ParseSize());
        DialogResult = true;
    }

    private sealed record FontEntry(string Friendly, string Source, FontFamily Family)
    {
        public override string ToString() => Friendly;
    }
}
