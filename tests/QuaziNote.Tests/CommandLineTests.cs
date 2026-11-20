using QuaziNote.Core;
using Xunit;

namespace QuaziNote.Tests;

/// <summary>Command-line verbs, including the Notepad-compatible /p and /pt print switches.</summary>
public class CommandLineTests
{
    [Fact]
    public void No_arguments_means_a_plain_editor_start()
    {
        LaunchOptions options = CommandLine.Parse([]);

        Assert.Empty(options.Files);
        Assert.Equal(PrintRequest.None, options.Print);
        Assert.False(options.IsHeadless);
        Assert.False(options.NewWindow);
    }

    [Theory]
    [InlineData("-h")]
    [InlineData("--help")]
    [InlineData("/?")]
    public void Help_switches_are_recognised(string switchName)
    {
        LaunchOptions options = CommandLine.Parse([switchName]);

        Assert.True(options.ShowHelp);
        Assert.True(options.IsHeadless);
    }

    [Theory]
    [InlineData("-v")]
    [InlineData("--version")]
    public void Version_switches_are_recognised(string switchName)
    {
        Assert.True(CommandLine.Parse([switchName]).ShowVersion);
    }

    [Fact]
    public void Version_constant_matches_the_assembly_version()
    {
        string assemblyVersion = typeof(CommandLine).Assembly.GetName().Version?.ToString(3) ?? string.Empty;

        Assert.Equal(CommandLine.Version, assemblyVersion);
        Assert.Contains(CommandLine.Version, CommandLine.HelpText);
    }

    [Fact]
    public void Frame_probe_implies_the_render_report()
    {
        LaunchOptions options = CommandLine.Parse(["--fps"]);

        Assert.True(options.FrameProbe);
        Assert.True(options.RenderDiagnostics);
    }

    [Fact]
    public void Render_report_switch_is_recorded_on_its_own()
    {
        Assert.True(CommandLine.Parse(["--render-diag"]).RenderDiagnostics);
    }

    [Fact]
    public void Self_test_switch_is_recorded()
    {
        LaunchOptions options = CommandLine.Parse(["--self-test"]);

        Assert.True(options.SelfTest);
        Assert.True(options.IsHeadless);
    }

    [Theory]
    [InlineData("-n")]
    [InlineData("--new-window")]
    public void New_window_switch_is_recognised(string switchName)
    {
        Assert.True(CommandLine.Parse([switchName]).NewWindow);
    }

    [Fact]
    public void Theme_overrides_are_separate()
    {
        LaunchOptions options = CommandLine.Parse(["--dark"]);

        Assert.True(options.ForceThemeDark);
        Assert.False(options.ForceThemeLight);

        options = CommandLine.Parse(["--light"]);
        Assert.True(options.ForceThemeLight);
        Assert.False(options.ForceThemeDark);
    }

    [Fact]
    public void Plain_arguments_become_files_in_order()
    {
        LaunchOptions options = CommandLine.Parse(["a.txt", @"C:\tmp\b.txt", "c.md"]);

        Assert.Equal(3, options.Files.Count);
        Assert.Equal("a.txt", options.Files[0]);
        Assert.Equal(@"C:\tmp\b.txt", options.Files[1]);
        Assert.Equal("c.md", options.Files[2]);
    }

    [Fact]
    public void Unknown_switches_are_treated_as_paths_rather_than_dropped()
    {
        LaunchOptions options = CommandLine.Parse(["--mystery"]);

        Assert.Single(options.Files);
        Assert.Equal("--mystery", options.Files[0]);
    }

    [Fact]
    public void Print_switch_prints_the_next_file_on_the_default_printer()
    {
        LaunchOptions options = CommandLine.Parse(["/p", "report.txt"]);

        Assert.Equal(PrintRequest.DefaultPrinter, options.Print);
        Assert.Equal("report.txt", options.PrintFile);
        Assert.True(options.IsHeadless);
        Assert.Empty(options.Files);
    }

    [Fact]
    public void Print_with_a_named_printer_takes_two_arguments()
    {
        LaunchOptions options = CommandLine.Parse(["/pt", "Microsoft Print to PDF", "report.txt"]);

        Assert.Equal(PrintRequest.NamedPrinter, options.Print);
        Assert.Equal("Microsoft Print to PDF", options.Printer);
        Assert.Equal("report.txt", options.PrintFile);
    }

    [Fact]
    public void Print_switch_without_a_file_stays_headless_but_names_nothing()
    {
        LaunchOptions options = CommandLine.Parse(["/p"]);

        Assert.Equal(PrintRequest.DefaultPrinter, options.Print);
        Assert.Null(options.PrintFile);
    }

    [Fact]
    public void Print_switch_does_not_swallow_a_following_flag()
    {
        LaunchOptions options = CommandLine.Parse(["/p", "--version"]);

        Assert.Equal(PrintRequest.DefaultPrinter, options.Print);
        Assert.Null(options.PrintFile);
        Assert.True(options.ShowVersion);
    }

    [Fact]
    public void Verbs_and_files_combine()
    {
        LaunchOptions options = CommandLine.Parse(["--new-window", "notes.txt"]);

        Assert.True(options.NewWindow);
        Assert.Equal(new[] { "notes.txt" }, options.Files);
        Assert.False(options.IsHeadless);
    }
}
