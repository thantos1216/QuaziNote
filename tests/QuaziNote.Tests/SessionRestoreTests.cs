using System.IO;
using System.Runtime.ExceptionServices;
using System.Threading;
using QuaziNote.Core;
using Xunit;

namespace QuaziNote.Tests;

public class SessionRestoreTests
{
    [Fact]
    public void File_launch_preserves_saved_and_untitled_drafts_and_reuses_open_tabs()
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            string directory = Path.Combine(Path.GetTempPath(), "quazinote-session-" + Guid.NewGuid());
            Directory.CreateDirectory(directory);
            try
            {
                var app = new App();
                app.InitializeComponent();
                string original = Path.Combine(directory, "original.txt");
                string requested = Path.Combine(directory, "requested.txt");
                File.WriteAllText(original, "on disk");
                File.WriteAllText(requested, "new file");
                App.Settings.Session = [
                    new() { FilePath = original, DraftText = "edited draft", IsDirty = true, Mode = "split" },
                    new() { DraftText = "untitled draft", IsDirty = true },
                    new() { FilePath = Path.Combine(directory, "missing.txt"), DraftText = "", IsDirty = true }
                ];
                var launch = new LaunchOptions();
                launch.Files.Add(requested);
                var window = new MainWindow(launch);
                TabSession[] tabs = window.CaptureSession().ToArray();
                Assert.Equal(4, tabs.Length);
                Assert.Equal("edited draft", tabs[0].DraftText);
                Assert.Equal(original, tabs[0].FilePath);
                Assert.Equal("split", tabs[0].Mode);
                Assert.Equal("untitled draft", tabs[1].DraftText);
                Assert.Equal("", tabs[2].DraftText);
                Assert.True(tabs[2].IsDirty);
                Assert.Equal(requested, tabs[3].FilePath);
                window.OpenRequestedFiles([original]);
                Assert.Equal(4, window.CaptureSession().Count());
                Assert.Equal("edited draft", window.ActiveEditor!.Text);
                Assert.True(window.ActiveEditor.IsDirty);
                Assert.Equal("on disk", File.ReadAllText(original));
                window.Close();
                app.Shutdown();
            }
            catch (Exception error) { failure = error; }
            finally { Directory.Delete(directory, true); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(30)), "Session regression did not finish.");
        if (failure is not null) ExceptionDispatchInfo.Capture(failure).Throw();
    }
}
