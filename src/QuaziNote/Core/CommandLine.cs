namespace QuaziNote.Core;

public enum PrintRequest
{
    None,

    /// <summary>notepad /p &lt;file&gt; — print using the default printer, then exit.</summary>
    DefaultPrinter,

    /// <summary>notepad /pt &lt;printer&gt; &lt;file&gt; — print using a named printer, then exit.</summary>
    NamedPrinter,
}

public sealed class LaunchOptions
{
    public List<string> Files { get; } = [];
    public PrintRequest Print { get; set; } = PrintRequest.None;
    public string? Printer { get; set; }
    public string? PrintFile { get; set; }
    public bool ShowHelp { get; set; }
    public bool ShowVersion { get; set; }
    public bool RenderDiagnostics { get; set; }
    public bool FrameProbe { get; set; }
    public bool SelfTest { get; set; }
    public bool NewWindow { get; set; }
    public bool ForceThemeLight { get; set; }
    public bool ForceThemeDark { get; set; }

    public bool IsHeadless =>
        ShowHelp || ShowVersion || SelfTest || Print != PrintRequest.None;
}

public static class CommandLine
{
    public const string Version = "1.1.0";

    public static LaunchOptions Parse(string[] args)
    {
        var options = new LaunchOptions();

        for (int i = 0; i < args.Length; i++)
        {
            string arg = args[i];
            string lower = arg.ToLowerInvariant();

            switch (lower)
            {
                case "-h" or "--help" or "/?":
                    options.ShowHelp = true;
                    continue;
                case "-v" or "--version":
                    options.ShowVersion = true;
                    continue;
                case "--render-diag":
                    options.RenderDiagnostics = true;
                    continue;
                case "--fps":
                    options.FrameProbe = true;
                    options.RenderDiagnostics = true;
                    continue;
                case "--self-test":
                    options.SelfTest = true;
                    continue;
                case "-n" or "--new-window":
                    options.NewWindow = true;
                    continue;
                case "--light":
                    options.ForceThemeLight = true;
                    continue;
                case "--dark":
                    options.ForceThemeDark = true;
                    continue;
                case "/p":
                    options.Print = PrintRequest.DefaultPrinter;
                    options.PrintFile = NextFile(args, ref i);
                    continue;
                case "/pt":
                    options.Print = PrintRequest.NamedPrinter;
                    options.Printer = i + 1 < args.Length ? args[++i] : null;
                    options.PrintFile = NextFile(args, ref i);
                    continue;
            }

            if (arg.StartsWith('-') || arg.StartsWith('/'))
            {
                // Unknown switch: treat it as a path candidate rather than dropping it silently.
                options.Files.Add(arg);
                continue;
            }

            options.Files.Add(arg);
        }

        return options;
    }

    private static string? NextFile(string[] args, ref int index)
    {
        // Only consume the next token when it can actually be a file; a following switch such as
        // "/p --version" stays available for its own verb instead of being swallowed here.
        if (index + 1 < args.Length && !args[index + 1].StartsWith('-') && !args[index + 1].StartsWith('/'))
        {
            return args[++index];
        }

        return null;
    }

    public static string HelpText => $$"""
        QuaziNote {{Version}}
        A Windows text editor (Notepad-compatible reconstruction).

        Usage:
          quazinote [file ...]              Open one or more files as tabs.
          quazinote /p <file>               Print a file with the default printer, then exit.
          quazinote /pt <printer> <file>    Print a file on a named printer, then exit.
          quazinote -n, --new-window        Start a separate window instead of restoring the session.
          quazinote --light / --dark        Start with the light or dark theme.
          quazinote --render-diag           Report the rendering backend (GPU/CPU) as JSON and exit.
          quazinote --fps                   Measure rendering frames per second, then exit.
          quazinote --self-test             Run the built-in editor engine checks, then exit.
          quazinote --version               Print the version and exit.
          quazinote --help                  Show this message.
        """;
}
