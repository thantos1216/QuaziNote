using System.Globalization;
using System.Windows;

namespace QuaziNote.Dialogs;

/// <summary>Notepad's Page setup: orientation, paper size and margins.</summary>
public partial class PageSetupWindow : Window
{
    public PageSetupSettings Result { get; private set; }

    public PageSetupWindow(PageSetupSettings current)
    {
        InitializeComponent();
        Result = current;

        PortraitButton.IsChecked = !current.Landscape;
        LandscapeButton.IsChecked = current.Landscape;

        PaperCombo.ItemsSource = PrintService.PaperFormats;
        PaperCombo.SelectedItem = PrintService.ResolvePaper(current.PaperSize);

        LeftBox.Text = Mm(current.MarginLeft);
        TopBox.Text = Mm(current.MarginTop);
        RightBox.Text = Mm(current.MarginRight);
        BottomBox.Text = Mm(current.MarginBottom);
    }

    private static string Mm(double dip) => Math.Round(PageSetupSettings.DipToMm(dip), 1).ToString("0.#", CultureInfo.CurrentCulture);

    private static double ParseMm(string text, double fallbackDip) =>
        double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.CurrentCulture, out double mm) && mm >= 0
            ? PageSetupSettings.MmToDip(mm)
            : fallbackDip;

    private void OnOk(object sender, RoutedEventArgs e)
    {
        var paper = PaperCombo.SelectedItem as PaperFormat ?? PrintService.ResolvePaper(Result.PaperSize);

        Result = new PageSetupSettings(
            Landscape: LandscapeButton.IsChecked == true,
            PaperSize: paper.Name,
            MarginLeft: ParseMm(LeftBox.Text, Result.MarginLeft),
            MarginTop: ParseMm(TopBox.Text, Result.MarginTop),
            MarginRight: ParseMm(RightBox.Text, Result.MarginRight),
            MarginBottom: ParseMm(BottomBox.Text, Result.MarginBottom));

        DialogResult = true;
    }
}
