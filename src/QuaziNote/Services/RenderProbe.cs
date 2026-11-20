using System.Diagnostics;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace QuaziNote.Services;

/// <summary>
/// Measures how the app is actually rendering: the render mode WPF applied, the hardware tier, the
/// observed compositor cadence and a rasteriser throughput benchmark.
/// </summary>
public static class RenderProbe
{
    public static IReadOnlyList<string> LoadedGraphicsModules()
    {
        var names = new List<string>();
        try
        {
            foreach (ProcessModule module in Process.GetCurrentProcess().Modules)
            {
                try
                {
                    string name = module.ModuleName;
                    if (name.Equals("d3d9.dll", StringComparison.OrdinalIgnoreCase)
                        || name.Equals("d3d11.dll", StringComparison.OrdinalIgnoreCase)
                        || name.Equals("dwrite.dll", StringComparison.OrdinalIgnoreCase)
                        || name.Equals("dcomp.dll", StringComparison.OrdinalIgnoreCase)
                        || name.Equals("d2d1.dll", StringComparison.OrdinalIgnoreCase))
                    {
                        names.Add(name);
                    }
                }
                catch (Exception)
                {
                    // A module can disappear while the snapshot is taken.
                }
            }
        }
        catch (Exception)
        {
            // Access to the module list can be denied; report what is known.
        }

        return names;
    }

    /// <summary>
    /// Counts compositor callbacks for the requested window of time. WPF only ticks the render loop
    /// when something changes, so <paramref name="perFrame"/> should move or redraw a visual; frames
    /// before the warm-up deadline are ignored.
    /// </summary>
    public static Task<double> MeasureFrameRateAsync(double seconds = 1.5, Action? perFrame = null, double warmupSeconds = 0.3)
    {
        var completion = new TaskCompletionSource<double>();
        var clock = Stopwatch.StartNew();
        int frames = 0;
        double measuredFrom = -1;

        void OnRendering(object? sender, EventArgs e)
        {
            perFrame?.Invoke();

            double now = clock.Elapsed.TotalSeconds;
            if (now < warmupSeconds)
            {
                return;
            }

            if (measuredFrom < 0)
            {
                measuredFrom = now;
            }

            frames++;
        }

        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(seconds) };
        timer.Tick += (_, _) =>
        {
            CompositionTarget.Rendering -= OnRendering;
            timer.Stop();

            double span = clock.Elapsed.TotalSeconds - Math.Max(0, measuredFrom);
            completion.TrySetResult(frames / Math.Max(0.001, span));
        };

        CompositionTarget.Rendering += OnRendering;
        timer.Start();
        return completion.Task;
    }

    /// <summary>
    /// Presentation-independent benchmark: rasterise one busy frame into a bitmap repeatedly. This
    /// goes through the same rasteriser the window uses, without depending on the display's present
    /// cadence, so it compares the Direct3D pipeline against the software fallback fairly.
    /// </summary>
    public static double MeasureRasterThroughput(int iterations = 20, int width = 1280, int height = 720)
    {
        DrawingVisual scene = BuildHeavyVisual(width, height);
        var watch = Stopwatch.StartNew();

        for (int i = 0; i < iterations; i++)
        {
            var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(scene);
        }

        watch.Stop();
        return iterations / Math.Max(0.001, watch.Elapsed.TotalSeconds);
    }

    private static DrawingVisual BuildHeavyVisual(int width, int height)
    {
        var visual = new DrawingVisual();
        var typeface = new Typeface(new FontFamily("Consolas"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

        using (DrawingContext dc = visual.RenderOpen())
        {
            dc.DrawRectangle(new LinearGradientBrush(Color.FromRgb(32, 60, 96), Color.FromRgb(12, 24, 40), 45), null, new Rect(0, 0, width, height));

            for (int y = 10; y < height - 20; y += 20)
            {
                var text = new FormattedText(
                    $"The quick brown fox jumps over the lazy dog - row {y:D4}",
                    System.Globalization.CultureInfo.InvariantCulture,
                    FlowDirection.LeftToRight,
                    typeface,
                    14,
                    Brushes.White,
                    1.0);
                dc.DrawText(text, new Point(6, y));
            }

            for (int y = 30; y < height; y += 60)
            {
                dc.DrawEllipse(
                    new RadialGradientBrush(Color.FromArgb(140, 120, 220, 255), Colors.Transparent),
                    null,
                    new Point(width / 2.0, y),
                    180,
                    40);
            }
        }

        return visual;
    }

    public static string BuildReport(RenderingPreference preference, double? measuredFps = null, double? rasterRendersPerSecond = null)
    {
        IReadOnlyList<string> modules = LoadedGraphicsModules();
        RenderMode applied = RenderingPolicy.CurrentProcessRenderMode;
        int tier = RenderingPolicy.Tier;

        string gpuUse = applied == RenderMode.SoftwareOnly
            ? "no, the software rasteriser was forced (CPU fallback)"
            : tier >= 2 ? "yes, Direct3D tier 2 rendering"
            : tier == 1 ? "partly, Direct3D tier 1 rendering"
            : "no, this machine has no hardware tier, WPF uses the software rasteriser";

        var lines = new List<string>
        {
            $"Requested mode : {preference}",
            $"Applied mode   : {applied} (read back from WPF in this process)",
            $"GPU rendering  : {gpuUse}",
            $"WPF render tier: {tier} ({RenderingPolicy.TierDescription()})",
            $"Graphics modules loaded (informational): {(modules.Count == 0 ? "none" : string.Join(", ", modules))}",
            string.Empty,
            "Display adapters:",
        };

        foreach (GraphicsAdapter adapter in RenderingPolicy.EnumerateAdapters())
        {
            lines.Add($"  {adapter.Name} - driver {adapter.DriverVersion} ({adapter.DriverDate})");
        }

        if (rasterRendersPerSecond is double raster)
        {
            lines.Add(string.Empty);
            lines.Add($"Rasteriser throughput: {raster:N1} editor-sized frames/s (1280x720 of text, gradients, ellipses)");
            lines.Add("  (building the visual costs the same in both modes; this measures drawing, not presenting)");
        }

        if (measuredFps is double fps)
        {
            lines.Add(string.Empty);
            lines.Add($"Render-loop rate: {fps:N1} frames/s while animating");
            lines.Add("  (Direct3D frames are paced by the display's present cadence; software frames are not)");
        }

        return string.Join(Environment.NewLine, lines);
    }
}
