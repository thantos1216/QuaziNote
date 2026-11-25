using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using QuaziNote.Controls;
using QuaziNote.Services;

namespace QuaziNote;

/// <summary>
/// The QuaziNote shell: menu bar, tab strip, find bar, markdown toolbar and status bar around the
/// text editor. The menu and toolbar are built in code so their check marks and enable states follow
/// the active tab.
/// </summary>
public partial class MainWindow : Window
{
    private readonly AppSettings _settings = App.Settings;

    /// <summary>Page setup for printing; Notepad remembers it per application run.</summary>
    private PageSetupSettings _pageSetup = PageSetupSettings.Default;

    private readonly Dictionary<TabItem, TabChrome> _chrome = [];
    private bool _restoringGeometry;
    private bool _confirmedExit;

    public MainWindow(LaunchOptions? launch = null)
    {
        InitializeComponent();

        BuildMenu();
        BuildMarkdownToolbar();

        _restoringGeometry = true;
        RestoreWindowGeometry();
        RestoreStartupTabs(launch ?? App.Launch);
        _restoringGeometry = false;
        SessionReady = true;

        SyncCheckableMenuItems();
        UpdateMarkdownToolbarVisibility();
        UpdateStatusBar();

        ContentRendered += (_, _) => WindowTheme.ApplyTitleBar(this, App.TitleBarShouldBeDark());
    }

    public bool SessionReady { get; private set; }

    public void OpenRequestedFiles(IEnumerable<string> files)
    {
        foreach (string file in files) OpenPath(file);
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Show();
        Activate();
        App.SaveSettings();
    }

    public EditorView? ActiveEditor => (Tabs.SelectedItem as TabItem)?.Content as EditorView;

    private bool HasTabs => Tabs.Items.Count > 0;

    /// <summary>Small record of the header visuals so titles and dirty dots can be refreshed.</summary>
    private sealed record TabChrome(TextBlock Title, TextBlock Dirty, Button Close, StackPanel Panel);

    // --------------------------------------------------------------------------------------
    // Tabs
    // --------------------------------------------------------------------------------------

    private EditorView CreateEditor()
    {
        var editor = new EditorView
        {
            FontFamilyName = _settings.FontFamily,
            FontSizePoints = _settings.FontSize,
            WordWrap = _settings.WordWrap,
        };

        editor.StateChanged += OnEditorStateChanged;
        editor.FilesDropped += OnFilesDropped;

        // Escape or the Edit source button inside the page view hands the tab back to its text.
        editor.EditSourceRequested += (_, _) => SetEditorMode(editor.PageReturnMode);
        return editor;
    }

    private TabItem AddTab(EditorView editor, bool activate = true)
    {
        var item = new TabItem { Content = editor };

        var title = new TextBlock { Style = (Style)FindResource("TabHeader.Text"), MaxWidth = 150 };
        var dirty = new TextBlock
        {
            Text = "●",
            FontSize = 10,
            Margin = new Thickness(6, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = (System.Windows.Media.Brush)FindResource("Brush.Dirty"),
            Visibility = Visibility.Collapsed,
        };

        var close = new Button
        {
            Content = "✕",
            FontSize = 11,
            MinWidth = 22,
            Height = 20,
            Margin = new Thickness(8, 0, 0, 0),
            Padding = new Thickness(2, 0, 2, 0),
            Style = (Style)FindResource("Button.Tool"),
            ToolTip = "Close tab (Ctrl+W)",
        };
        close.Click += (_, _) => CloseTab(item);

        var header = new Grid();
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(title, 0);
        Grid.SetColumn(dirty, 1);
        header.Children.Add(title);
        header.Children.Add(dirty);

        var headerPanel = new StackPanel { Orientation = Orientation.Horizontal };
        headerPanel.Children.Add(header);
        headerPanel.Children.Add(close);
        item.Header = headerPanel;

        _chrome[item] = new TabChrome(title, dirty, close, headerPanel);
        Tabs.Items.Add(item);

        if (activate)
        {
            Tabs.SelectedItem = item;
        }

        RefreshTabHeader(item);
        App.ScheduleSessionSave();
        UpdateTabVisibility();
        UpdateStatusBar();
        editor.FocusEditor();
        return item;
    }

    private void RefreshTabHeader(TabItem item)
    {
        if (item.Content is not EditorView editor || !_chrome.TryGetValue(item, out TabChrome? chrome) || chrome is null)
        {
            return;
        }

        string name = editor.FilePath is null ? "Untitled" : Path.GetFileName(editor.FilePath);
        chrome.Title.Text = name;
        chrome.Title.ToolTip = editor.FilePath ?? "Untitled";
        chrome.Dirty.Visibility = editor.IsDirty ? Visibility.Visible : Visibility.Collapsed;
        chrome.Close.IsEnabled = true;

        // The header is a panel of TextBlocks, so UIA would otherwise report the TabItem's type
        // name; give the tab and its close button readable automation names instead.
        AutomationProperties.SetName(item, editor.IsDirty ? $"{name}, unsaved changes" : name);
        AutomationProperties.SetName(chrome.Close, $"Close {name}");

        UpdateWindowTitle();
    }

    private void UpdateWindowTitle()
    {
        EditorView? editor = ActiveEditor;
        string name = editor?.FilePath is null ? "Untitled" : Path.GetFileName(editor.FilePath);
        string modified = editor?.IsDirty == true ? " ●" : string.Empty;
        Title = $"{name}{modified} - QuaziNote";
    }

    private void UpdateTabVisibility()
    {
        // Notepad hides the strip when tabs are turned off; with a single tab it still shows one row.
        Tabs.Visibility = _settings.ShowTabs ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnTabSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateMarkdownToolbarVisibility();
        UpdateStatusBar();
        UpdateWindowTitle();
        ActiveEditor?.FocusEditor();

        if (ActiveEditor is not null)
        {
            // A hidden tab has no layout to measure against, so its colours are painted once it is on screen.
            EditorView shown = ActiveEditor;
            Dispatcher.BeginInvoke(new Action(shown.RefreshSyntaxLayer));
        }
    }

    private void OnEditorStateChanged(object? sender, EventArgs e)
    {
        if (sender is EditorView editor)
        {
            foreach (TabItem item in Tabs.Items.OfType<TabItem>())
            {
                if (ReferenceEquals(item.Content, editor))
                {
                    RefreshTabHeader(item);
                }
            }
        }

        UpdateStatusBar();
        App.ScheduleSessionSave();
    }

    private void OnFilesDropped(object? sender, string[] paths)
    {
        foreach (string path in paths)
        {
            OpenPath(path);
        }
    }

    private void OnWindowDrop(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            return;
        }

        e.Handled = true;
        if (e.Data.GetData(DataFormats.FileDrop) is string[] paths)
        {
            OnFilesDropped(this, paths);
        }
    }

    private void OnWindowDragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    // --------------------------------------------------------------------------------------
    // Status bar
    // --------------------------------------------------------------------------------------

    private void UpdateStatusBar()
    {
        StatusBar.Visibility = _settings.ShowStatusBar ? Visibility.Visible : Visibility.Collapsed;

        EditorView? editor = ActiveEditor;
        FileTypeButton.Content = EditorModes.StatusLabel(editor?.Mode ?? EditorMode.Notepad);
        FileTypeButton.IsEnabled = editor is not null;
        if (editor is null)
        {
            PositionText.Text = "Ln 1, Col 1";
            SelectionText.Text = string.Empty;
            CharacterText.Text = "0 characters";
            ModeText.Text = "INS";
            EncodingButton.Content = EncodingLabels.Get(_settings.EncodingKind);
            LineEndingButton.Content = LineEndings.Label(_settings.LineEndingKind);
            ZoomButton.Content = "100%";
            return;
        }

        (int line, int column) = editor.CaretPosition();
        PositionText.Text = CursorMetrics.FormatLineColumn(line, column);

        int selected = editor.SelectionLength;
        SelectionText.Text = selected > 0 ? CursorMetrics.FormatSelection(selected) : string.Empty;
        CharacterText.Text = CursorMetrics.FormatCharacterCount(editor.Text.Length);
        ModeText.Text = editor.IsOverwrite ? "OVR" : "INS";
        ModeText.ToolTip = editor.IsOverwrite ? "Overtype mode (press Insert to switch)" : "Insert mode (press Insert to switch)";

        EncodingButton.Content = editor.EncodingLabel;
        EncodingButton.IsEnabled = true;
        LineEndingButton.Content = LineEndings.Label(editor.LineEnding);
        LineEndingButton.IsEnabled = true;
        ZoomButton.Content = $"{(int)Math.Round(editor.Zoom * 100)}%";
    }

    private void OnFileTypeClick(object sender, RoutedEventArgs e)
    {
        EditorView? editor = ActiveEditor;
        if (editor is null) return;

        var menu = new ContextMenu { PlacementTarget = FileTypeButton, Placement = PlacementMode.Top };
        foreach (EditorMode mode in Enum.GetValues<EditorMode>())
        {
            var item = new MenuItem
            {
                Header = EditorModes.StatusLabel(mode),
                IsCheckable = true,
                IsChecked = editor.Mode == mode,
            };
            item.Click += (_, _) => SetEditorMode(mode);
            menu.Items.Add(item);
        }
        FileTypeButton.ContextMenu = menu;
        menu.IsOpen = true;
    }

    private void OnResetZoom(object sender, RoutedEventArgs e) => SetZoom(1.0);

    private void OnLineEndingClick(object sender, RoutedEventArgs e)
    {
        EditorView? editor = ActiveEditor;
        if (editor is null)
        {
            return;
        }

        var menu = new ContextMenu { PlacementTarget = LineEndingButton, Placement = PlacementMode.Top };
        foreach (LineEnding ending in Enum.GetValues<LineEnding>())
        {
            LineEnding captured = ending;
            var item = new MenuItem
            {
                Header = LineEndings.Label(captured),
                IsChecked = editor.LineEnding == captured,
            };
            item.Click += (_, _) => ConvertLineEnding(captured);
            menu.Items.Add(item);
        }

        LineEndingButton.ContextMenu = menu;
        menu.IsOpen = true;
    }

    private void OnEncodingClick(object sender, RoutedEventArgs e)
    {
        EditorView? editor = ActiveEditor;
        if (editor is null)
        {
            return;
        }

        var menu = new ContextMenu { PlacementTarget = EncodingButton, Placement = PlacementMode.Top };
        foreach (EncodingKind kind in EncodingLabels.SaveAsOptions)
        {
            string captured = EncodingLabels.Get(kind);
            var item = new MenuItem
            {
                Header = captured,
                IsChecked = string.Equals(editor.EncodingLabel, captured, StringComparison.OrdinalIgnoreCase),
            };
            item.Click += (_, _) => ConvertEncoding(captured);
            menu.Items.Add(item);
        }

        menu.Items.Add(new Separator());
        var defaultItem = new MenuItem { Header = "Set as default encoding" };
        defaultItem.Click += (_, _) =>
        {
            _settings.DefaultEncoding = editor.EncodingLabel;
            App.SaveSettings();
            StatusBarFlash($"New files default to {editor.EncodingLabel}.");
        };
        menu.Items.Add(defaultItem);

        EncodingButton.ContextMenu = menu;
        menu.IsOpen = true;
    }

    /// <summary>Notepad converts and rewrites the file in place when you change encoding or line endings.</summary>
    private void ConvertEncoding(string label)
    {
        EditorView? editor = ActiveEditor;
        if (editor is null)
        {
            return;
        }

        editor.EncodingLabel = label;

        if (editor.FilePath is not null && FileService.IsWritable(editor.FilePath))
        {
            SaveCurrentText(editor, editor.FilePath, label, editor.LineEnding);
        }

        UpdateStatusBar();
    }

    private void ConvertLineEnding(LineEnding ending)
    {
        EditorView? editor = ActiveEditor;
        if (editor is null || editor.LineEnding == ending)
        {
            return;
        }

        string converted = LineEndings.Convert(editor.Text, ending);
        editor.LineEnding = ending;
        editor.ReplaceAllText(LineEndings.ToBuffer(converted.Length == 0 ? string.Empty : converted));

        if (editor.FilePath is not null && FileService.IsWritable(editor.FilePath))
        {
            SaveCurrentText(editor, editor.FilePath, editor.EncodingLabel, ending);
        }

        UpdateStatusBar();
    }

    private void StatusBarFlash(string message)
    {
        string previous = PositionText.Text;
        PositionText.Text = message;
        PositionText.ToolTip = message;

        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            UpdateStatusBar();
        };
        timer.Start();
    }

    // --------------------------------------------------------------------------------------
    // Window geometry, keyboard and closing
    // --------------------------------------------------------------------------------------

    private void RestoreWindowGeometry()
    {
        if (_settings.WindowWidth > 0 && _settings.WindowHeight > 0)
        {
            Width = _settings.WindowWidth;
            Height = _settings.WindowHeight;
        }

        if (_settings.WindowLeft is double left && _settings.WindowTop is double top && left > -20000 && top > -20000)
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = left;
            Top = top;
        }

        WindowState = _settings.WindowMaximized ? WindowState.Maximized : WindowState.Normal;
    }

    private void OnWindowMoved(object? sender, EventArgs e) => CaptureGeometry();

    private void OnWindowSizeChanged(object? sender, SizeChangedEventArgs e) => CaptureGeometry();

    private void OnWindowStateChanged(object? sender, EventArgs e)
    {
        CaptureGeometry();

        if (WindowState == WindowState.Minimized)
        {
            return;
        }

        WindowTheme.ApplyTitleBar(this, App.TitleBarShouldBeDark());
    }

    private void CaptureGeometry()
    {
        if (_restoringGeometry || WindowState == WindowState.Minimized)
        {
            return;
        }

        _settings.WindowMaximized = WindowState == WindowState.Maximized;

        if (WindowState == WindowState.Normal)
        {
            _settings.WindowLeft = Left;
            _settings.WindowTop = Top;
            _settings.WindowWidth = Width;
            _settings.WindowHeight = Height;
        }

        App.SaveSettings();
    }

    private void OnWindowPreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (Keyboard.Modifiers != ModifierKeys.Control)
        {
            return;
        }

        e.Handled = true;
        ZoomBy(e.Delta > 0 ? 0.1 : -0.1);
    }

    private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
    {
        ModifierKeys modifiers = Keyboard.Modifiers;

        // Ctrl-only editing keys already belong to the text box; only the shell commands are handled here.
        switch (modifiers)
        {
            case ModifierKeys.Control:
                switch (e.Key)
                {
                    case Key.OemPlus or Key.Add or Key.Up:
                        ZoomBy(0.1);
                        e.Handled = true;
                        return;
                    case Key.OemMinus or Key.Subtract or Key.Down:
                        ZoomBy(-0.1);
                        e.Handled = true;
                        return;
                    case Key.D0 or Key.NumPad0:
                        SetZoom(1.0);
                        e.Handled = true;
                        return;
                    case Key.O:
                        OpenWithDialog();
                        e.Handled = true;
                        return;
                    case Key.S:
                        SaveActive();
                        e.Handled = true;
                        return;
                    case Key.P:
                        PrintActive();
                        e.Handled = true;
                        return;
                    case Key.W:
                        CloseActiveTab();
                        e.Handled = true;
                        return;
                    case Key.N:
                        NewTab();
                        e.Handled = true;
                        return;
                    case Key.F:
                        ShowFindBar(false);
                        e.Handled = true;
                        return;
                    case Key.H:
                        ShowFindBar(true);
                        e.Handled = true;
                        return;
                    case Key.G:
                        ShowGoToLine();
                        e.Handled = true;
                        return;
                }

                return;

            case ModifierKeys.Control | ModifierKeys.Shift:
                switch (e.Key)
                {
                    case Key.T:
                        NewTab();
                        e.Handled = true;
                        return;
                    case Key.N:
                        NewWindow();
                        e.Handled = true;
                        return;
                    case Key.M:
                        OpenSplitPreview();
                        e.Handled = true;
                        return;
                    case Key.S:
                        SaveActiveAs();
                        e.Handled = true;
                        return;
                    case Key.A:
                        SaveAllTabs();
                        e.Handled = true;
                        return;
                    case Key.P:
                        ShowPageSetup();
                        e.Handled = true;
                        return;
                    case Key.B:
                        SearchWithEngine();
                        e.Handled = true;
                        return;
                    case Key.W:
                        CloseWindow();
                        e.Handled = true;
                        return;
                }

                return;

            case ModifierKeys.Control | ModifierKeys.Alt:
                switch (e.Key)
                {
                    case Key.S:
                        SaveAllTabs();
                        e.Handled = true;
                        return;
                    case Key.P:
                        TogglePageView();
                        e.Handled = true;
                        return;
                }

                return;

            case ModifierKeys.Shift when e.Key == Key.F3:
                FindPrevious();
                e.Handled = true;
                return;
        }

        if (e.Key == Key.F3 && modifiers == ModifierKeys.None)
        {
            FindNext();
            e.Handled = true;
        }
        else if (e.Key == Key.F5 && modifiers == ModifierKeys.None)
        {
            InsertTimeDate();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && FindBarHost.Visibility == Visibility.Visible)
        {
            HideFindBar();
            e.Handled = true;
        }
    }

    private void OnWindowClosing(object sender, System.ComponentModel.CancelEventArgs e)
    {
        if (!_settings.RestoreSession && !_confirmedExit && !ConfirmDiscardAllTabs())
        {
            e.Cancel = true;
            return;
        }

        CaptureGeometry();
        App.SaveSettings();
        SessionReady = false;
    }

    /// <summary>Empty tab-strip space creates a text tab; existing tab chrome opens a window.</summary>
    private void OnTabBarDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left) return;

        if (e.OriginalSource is TabPanel panel && ItemsControl.GetItemsOwner(panel) == Tabs)
        {
            NewTab();
            e.Handled = true;
        }
        else if (e.OriginalSource is FrameworkElement source && ClickReachedTabChrome(source))
        {
            NewWindow();
            e.Handled = true;
        }
    }

    /// <summary>
    /// A double click counts for this gesture when it lands on a tab's own chrome: its name, the unsaved
    /// changes dot, or the panel around them. A double click inside the open document hits the text editor
    /// instead, so word selection keeps working, and the close button keeps its own meaning.
    /// </summary>
    private bool ClickReachedTabChrome(FrameworkElement source)
    {
        return _chrome.Values.Any(chrome => chrome.Title == source || chrome.Dirty == source || chrome.Panel == source);
    }

    /// <summary>Notepad's single-instance switch: a new process opens its own window.</summary>
    private static void NewWindow() => ((App)Application.Current).OpenWindow(new LaunchOptions { NewWindow = true });
}
