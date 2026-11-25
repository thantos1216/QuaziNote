using System.IO;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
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
                var tabsControl = (TabControl)window.FindName("Tabs");
                window.UpdateLayout();
                var headerPanel = (System.Windows.Controls.Primitives.TabPanel)tabsControl.Template.FindName("HeaderPanel", tabsControl);
                Assert.Same(headerPanel, headerPanel.InputHitTest(new Point(
                    headerPanel.ActualWidth - 2, headerPanel.ActualHeight / 2)));
                var doubleClick = new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left)
                {
                    RoutedEvent = Control.PreviewMouseDoubleClickEvent,
                    Source = headerPanel,
                };
                tabsControl.RaiseEvent(doubleClick);
                Assert.True(doubleClick.Handled);
                Assert.Equal(5, window.CaptureSession().Count());
                Assert.Null(window.ActiveEditor!.FilePath);
                Assert.Equal("", window.ActiveEditor.Text);
                Assert.Equal(EditorMode.Notepad, window.ActiveEditor.Mode);

                // A click reaching the editor content must keep its normal selection meaning.
                tabsControl.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left)
                {
                    RoutedEvent = Control.PreviewMouseDoubleClickEvent,
                    Source = window.ActiveEditor,
                });
                Assert.Equal(5, window.CaptureSession().Count());

                var selector = (Button)window.FindName("FileTypeButton");
                Assert.Equal("Text", selector.Content);
                window.ActiveEditor.ReplaceAllText("# draft");
                foreach (EditorMode mode in Enum.GetValues<EditorMode>())
                {
                    selector.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    var menu = selector.ContextMenu!;
                    var option = menu.Items.OfType<MenuItem>().Single(item =>
                        Equals(item.Header, EditorModes.StatusLabel(mode)));
                    option.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                    menu.IsOpen = false;
                    Assert.Equal(mode, window.ActiveEditor.Mode);
                    Assert.Equal(EditorModes.StatusLabel(mode), selector.Content);
                    Assert.Equal("# draft", window.ActiveEditor.Text);
                    Assert.True(window.ActiveEditor.IsDirty);
                    Assert.Equal(EditorModes.Key(mode), window.CaptureSession().Last().Mode);
                }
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
