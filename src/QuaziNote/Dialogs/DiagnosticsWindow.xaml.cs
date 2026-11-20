using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace QuaziNote.Dialogs;

/// <summary>Shows how QuaziNote is rendering and lets the user pick GPU / CPU / Auto.</summary>
public partial class DiagnosticsWindow : Window
{
    private readonly MainWindow _owner;

    public DiagnosticsWindow(MainWindow owner)
    {
        InitializeComponent();
        _owner = owner;

        // The combo items are the exact strings stored in settings.json.
        ModeCombo.ItemsSource = new[] { "Auto", "Gpu", "Cpu" };
        ModeCombo.SelectedItem = App.Settings.RenderMode;
        Refresh();
    }

    private void Refresh()
    {
        ReportText.Text = RenderProbe.BuildReport(App.Settings.Rendering, _measuredFps, _measuredRaster);
    }

    private double? _measuredFps;
    private double? _measuredRaster;

    private void OnModeChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ModeCombo.SelectedItem is not string mode)
        {
            return;
        }

        App.Settings.RenderMode = mode;
        App.SaveSettings();
        StatusText.Text = $"{mode} selected — restart QuaziNote to switch the render pipeline.";
        Refresh();
    }

    private async void OnMeasure(object sender, RoutedEventArgs e)
    {
        StatusText.Text = "Measuring...";

        // A render-thread animation keeps WPF compositing for the whole measurement; poking
        // properties from the dispatcher instead lets the render loop go idle between frames.
        var shift = new TranslateTransform();
        SampleDot.RenderTransform = shift;
        double travelX = Math.Max(0, SampleCanvas.ActualWidth - SampleDot.Width);
        double travelY = Math.Max(0, SampleCanvas.ActualHeight - SampleDot.Height);

        shift.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(0, travelX, TimeSpan.FromSeconds(0.8))
        {
            AutoReverse = true,
            RepeatBehavior = RepeatBehavior.Forever,
        });
        shift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, travelY, TimeSpan.FromSeconds(1.1))
        {
            AutoReverse = true,
            RepeatBehavior = RepeatBehavior.Forever,
        });

        double fps = await RenderProbe.MeasureFrameRateAsync(2.0);

        shift.BeginAnimation(TranslateTransform.XProperty, null);
        shift.BeginAnimation(TranslateTransform.YProperty, null);

        _measuredFps = fps;

        // The rasteriser benchmark does not depend on the display, so it is the fair comparison
        // between the Direct3D pipeline and the CPU fallback.
        _measuredRaster = RenderProbe.MeasureRasterThroughput();

        StatusText.Text = $"{fps:N1} fps, {_measuredRaster:N1} renders/s";
        Refresh();
    }

    private void OnCopy(object sender, RoutedEventArgs e)
    {
        Clipboard.SetText(ReportText.Text);
        StatusText.Text = "Report copied.";
    }

    private void OnClose(object sender, RoutedEventArgs e) => Close();
}
