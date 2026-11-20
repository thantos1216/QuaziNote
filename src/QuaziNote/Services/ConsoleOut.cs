using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace QuaziNote.Services;

/// <summary>
/// QuaziNote is a windowed (GUI subsystem) executable, so it starts without a console. These helpers
/// attach to the calling terminal so the command line verbs (--help, --self-test, --render-diag) can
/// write to standard output like other console tools.
/// </summary>
public static class ConsoleOut
{
    private const int ATTACH_PARENT_PROCESS = -1;

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool AttachConsole(int dwProcessId);

    [DllImport("kernel32.dll")]
    private static extern bool FreeConsole();

    [DllImport("kernel32.dll")]
    private static extern bool SetConsoleOutputCP(uint wCodePageID);

    private static bool _attached;

    public static void AttachToParent()
    {
        if (_attached)
        {
            return;
        }

        _attached = AttachConsole(ATTACH_PARENT_PROCESS);
        if (_attached)
        {
            // The terminal is usually on OEM code page 437/850; switch it so report text with
            // dashes and degree signs survives instead of turning into question marks.
            SetConsoleOutputCP(65001);
            Console.SetOut(new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)) { AutoFlush = true });
            Console.SetError(new StreamWriter(Console.OpenStandardError(), new UTF8Encoding(false)) { AutoFlush = true });
        }
    }

    public static void Line(string? text = null)
    {
        AttachToParent();
        Console.Out.WriteLine(text ?? string.Empty);
        Console.Out.Flush();
    }

    public static void Detach()
    {
        if (_attached)
        {
            FreeConsole();
            _attached = false;
        }
    }
}
