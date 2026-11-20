using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using QuaziNote.Controls;
using QuaziNote.Services;

namespace QuaziNote;

public partial class App : Application
{
    public static AppSettings Settings { get; private set; } = new();

    public static LaunchOptions Launch { get; private set; } = new();

    /// <summary>--light / --dark for this process only; the saved preference is untouched.</summary>
    public static AppTheme? ForcedTheme { get; private set; }

    public static void SaveSettings() => SettingsStore.Save(Settings);

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;

        Launch = CommandLine.Parse(e.Args);
        Settings = SettingsStore.Load();

        if (Launch.ShowHelp)
        {
            ConsoleOut.Line(CommandLine.HelpText);
            Shutdown();
            return;
        }

        if (Launch.ShowVersion)
        {
            ConsoleOut.Line($"QuaziNote {CommandLine.Version}");
            Shutdown();
            return;
        }

        if (Launch.SelfTest)
        {
            RunSelfTest();
            Shutdown();
            return;
        }

        ForcedTheme =
            Launch.ForceThemeDark ? AppTheme.Dark :
            Launch.ForceThemeLight ? AppTheme.Light :
            null;

        ApplyTheme();
        RenderingPolicy.Apply(Settings.Rendering);

        if (Launch.RenderDiagnostics)
        {
            double? fps = Launch.FrameProbe ? MeasureFrames() : null;
            if (fps is null)
            {
                PrimeRenderPipeline();
            }

            double raster = RenderProbe.MeasureRasterThroughput();
            ConsoleOut.Line(RenderProbe.BuildReport(Settings.Rendering, fps, raster));
            Shutdown();
            return;
        }

        if (Launch.Print != PrintRequest.None)
        {
            PrintFromCommandLine();
            Shutdown();
            return;
        }

        var window = new MainWindow();
        MainWindow = window;
        window.Show();

        if (Launch.FrameProbe)
        {
            double fps = MeasureFrames();
            ConsoleOut.Line($"QuaziNote: {fps:N1} fps with {RenderingPolicy.Describe(Settings.Rendering)}");
        }
    }

    private void RunSelfTest()
    {
        SelfTest.Report report = SelfTest.Run();
        foreach (string failure in report.Failures)
        {
            ConsoleOut.Line($"FAIL  {failure}");
        }

        ConsoleOut.Line($"{report.Passed} checks passed, {report.Failed} failed.");
        Environment.ExitCode = report.Failed == 0 ? 0 : 1;
    }

    /// <summary>
    /// notepad /p &lt;file&gt; and notepad /pt &lt;printer&gt; &lt;file&gt;: send the file to a printer
    /// using the saved page setup, then exit without opening a window.
    /// </summary>
    private void PrintFromCommandLine()
    {
        string? path = Launch.PrintFile ?? (Launch.Files.Count > 0 ? Launch.Files[0] : null);
        if (string.IsNullOrWhiteSpace(path))
        {
            ConsoleOut.Line("QuaziNote: no file specified. Usage: quazinote /p <file>  or  quazinote /pt <printer> <file>");
            return;
        }

        OpenResult loaded = FileService.Open(path);
        if (loaded.Outcome != OpenOutcome.Success || loaded.File is null)
        {
            ConsoleOut.Line($"QuaziNote: cannot print {path} — {loaded.Message}");
            return;
        }

        try
        {
            int pages = PrintService.PrintSilently(
                LineEndings.Convert(loaded.File.Text, LineEnding.Windows),
                new FontFamily(Settings.FontFamily),
                Settings.FontSize * Controls.EditorView.PointsToDip,
                PageSetupSettings.Default,
                Launch.Printer);

            ConsoleOut.Line($"QuaziNote: sent {pages} page(s) from {path} to {Launch.Printer ?? "the default printer"}.");
        }
        catch (Exception error)
        {
            ConsoleOut.Line($"QuaziNote: printing failed — {error.Message}");
        }
    }

    /// <summary>
    /// --render-diag without --fps still has to compose one frame: WPF only brings up the Direct3D
    /// path when the first frame renders, and the report reads the loaded graphics modules.
    /// </summary>
    private void PrimeRenderPipeline()
    {
        var surface = new Border { Background = Brushes.Teal };
        var shift = new TranslateTransform();
        surface.RenderTransform = shift;

        var host = new Window
        {
            Title = "QuaziNote render probe",
            Width = 320,
            Height = 200,
            Topmost = true,
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
            Content = surface,
        };

        host.Show();
        host.UpdateLayout();
        shift.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(0, 60, TimeSpan.FromMilliseconds(600)) { AutoReverse = true });

        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            frame.Continue = false;
        };
        timer.Start();
        Dispatcher.PushFrame(frame);
        host.Close();
    }

    /// <summary>
    /// --fps counts render ticks for two seconds on a throwaway text surface. WPF only ticks the
    /// render loop while something changes, so the surface drifts on a transform for the duration;
    /// the nested dispatcher frame keeps the dispatcher pumping until the measurement finishes.
    /// </summary>
    private double MeasureFrames()
    {
        var probe = new EditorView();
        probe.WordWrap = true;
        probe.LoadDocument(
            string.Concat(Enumerable.Repeat("The quick brown fox jumps over the lazy dog. ", 240)),
            null,
            EncodingLabels.Utf8,
            LineEnding.Windows);

        var shift = new TranslateTransform();
        probe.RenderTransform = shift;

        var host = new Window
        {
            Title = "QuaziNote frame probe",
            Width = 900,
            Height = 600,
            Topmost = true,
            // Pin the probe to the primary monitor: a secondary or virtual display can be idle
            // throttled, which would make the measured cadence meaningless.
            WindowStartupLocation = WindowStartupLocation.Manual,
            Left = SystemParameters.WorkArea.Left + 40,
            Top = SystemParameters.WorkArea.Top + 40,
            Content = probe,
        };

        host.Show();
        host.Activate();
        host.UpdateLayout();

        // Drive the animation on WPF's render thread so the render loop stays busy for the whole
        // measurement; a dispatcher-side property poke alone lets the loop go idle.
        shift.BeginAnimation(
            TranslateTransform.XProperty,
            new DoubleAnimation(0, 24, TimeSpan.FromSeconds(2)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever });
        shift.BeginAnimation(
            TranslateTransform.YProperty,
            new DoubleAnimation(0, 12, TimeSpan.FromSeconds(2)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever });

        Task<double> measure = RenderProbe.MeasureFrameRateAsync(2.0);

        var frame = new DispatcherFrame();
        _ = measure.ContinueWith(
            _ => Dispatcher.BeginInvoke(new Action(() => frame.Continue = false)),
            TaskScheduler.Default);
        Dispatcher.PushFrame(frame);

        shift.BeginAnimation(TranslateTransform.XProperty, null);
        shift.BeginAnimation(TranslateTransform.YProperty, null);
        host.Close();

        return measure.IsCompletedSuccessfully ? measure.Result : 0;
    }

    /// <summary>Swap the theme dictionary (merged dictionary 0) between Light.xaml and Dark.xaml.</summary>
    public static void ApplyTheme()
    {
        if (Current.Resources.MergedDictionaries.Count == 0)
        {
            Current.Resources.MergedDictionaries.Add(new ResourceDictionary());
        }

        Current.Resources.MergedDictionaries[0].Source = new Uri(
            $"pack://application:,,,/QuaziNote;component/{ThemeSource}",
            UriKind.Absolute);
    }

    public static string ThemeSource => TitleBarShouldBeDark() ? "Themes/Dark.xaml" : "Themes/Light.xaml";

    /// <summary>True when the effective theme (including the system setting) is dark.</summary>
    public static bool TitleBarShouldBeDark() =>
        (ForcedTheme ?? Settings.ThemeKind) switch
        {
            AppTheme.Dark => true,
            AppTheme.Light => false,
            _ => WindowTheme.SystemIsDark(),
        };

    protected override void OnExit(ExitEventArgs e)
    {
        try
        {
            SettingsStore.Save(Settings);
        }
        catch (Exception error)
        {
            LogError("saving settings", error);
        }

        base.OnExit(e);
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        LogError("unhandled UI exception", e.Exception);

        MessageBox.Show(
            $"QuaziNote ran into a problem:\n\n{e.Exception.Message}\n\nThe window stays open; unsaved text is still in memory.",
            "QuaziNote",
            MessageBoxButton.OK,
            MessageBoxImage.Warning);

        e.Handled = true;
    }

    private static void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e) =>
        LogError("unhandled exception", e.ExceptionObject as Exception);

    public static void LogError(string context, Exception? error)
    {
        if (error is null)
        {
            return;
        }

        try
        {
            Directory.CreateDirectory(SettingsStore.Directory);
            File.AppendAllText(
                Path.Combine(SettingsStore.Directory, "error.log"),
                $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {context}: {error}\n\n");
        }
        catch (Exception)
        {
            // Logging must never take the editor down with it.
        }
    }
}
