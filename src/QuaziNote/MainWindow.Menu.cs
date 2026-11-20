using System.IO;
using System.Windows;
using System.Windows.Controls;
using QuaziNote.Controls;

namespace QuaziNote;

/// <summary>Menu bar and markdown toolbar construction (mirrors Notepad 11's File / Edit / View menus).</summary>
public partial class MainWindow
{
    private MenuItem? _statusBarItem;
    private MenuItem? _wordWrapItem;
    private MenuItem? _markdownItem;
    private MenuItem? _clearFormattingItem;
    private MenuItem? _recentMenu;
    private readonly List<MenuItem> _themeItems = [];
    private readonly List<MenuItem> _renderItems = [];

    private MenuItem Item(string header, string gesture, Action action)
    {
        var item = new MenuItem { Header = header, InputGestureText = gesture };
        item.Click += (_, _) => action();
        return item;
    }

    private void BuildMenu()
    {
        MainMenu.Items.Add(BuildFileMenu());
        MainMenu.Items.Add(BuildEditMenu());
        MainMenu.Items.Add(BuildViewMenu());
    }

    private MenuItem BuildFileMenu()
    {
        var file = new MenuItem { Header = "_File" };

        file.Items.Add(Item("_New tab", "Ctrl+Shift+T", () => NewTab()));
        file.Items.Add(Item("New _window", "Ctrl+Shift+N", NewWindow));
        file.Items.Add(Item("New _Markdown tab", string.Empty, () => NewMarkdownTab()));
        file.Items.Add(Item("_Open...", "Ctrl+O", OpenWithDialog));

        _recentMenu = new MenuItem { Header = "_Recent" };
        RebuildRecentMenu();
        file.Items.Add(_recentMenu);

        file.Items.Add(new Separator());
        file.Items.Add(Item("_Save", "Ctrl+S", SaveActive));
        file.Items.Add(Item("Save _as...", "Ctrl+Shift+S", SaveActiveAs));
        file.Items.Add(Item("Save _all", "Ctrl+Alt+S", SaveAllTabs));

        file.Items.Add(new Separator());
        file.Items.Add(Item("_Page setup...", "Ctrl+Shift+P", ShowPageSetup));
        file.Items.Add(Item("_Print...", "Ctrl+P", PrintActive));

        file.Items.Add(new Separator());
        file.Items.Add(Item("_Close tab", "Ctrl+W", CloseActiveTab));
        file.Items.Add(Item("Close _window", "Ctrl+Shift+W", CloseWindow));
        file.Items.Add(Item("E_xit", string.Empty, CloseWindow));

        return file;
    }

    private MenuItem BuildEditMenu()
    {
        var edit = new MenuItem { Header = "_Edit" };

        edit.Items.Add(Item("_Undo", "Ctrl+Z", () => ActiveEditor?.Undo()));
        edit.Items.Add(Item("_Redo", "Ctrl+Y", () => ActiveEditor?.Redo()));
        edit.Items.Add(Item("Cu_t", "Ctrl+X", () => ActiveEditor?.Cut()));
        edit.Items.Add(Item("_Copy", "Ctrl+C", () => ActiveEditor?.Copy()));
        edit.Items.Add(Item("_Paste", "Ctrl+V", () => ActiveEditor?.Paste()));
        edit.Items.Add(Item("_Delete", "Del", () => ActiveEditor?.DeleteSelection()));

        _clearFormattingItem = Item("Clear form_atting", @"Ctrl+\", ClearMarkdownFormatting);
        edit.Items.Add(_clearFormattingItem);

        edit.Items.Add(new Separator());
        edit.Items.Add(Item("_Search with Bing", "Ctrl+Shift+B", SearchWithBing));
        edit.Items.Add(Item("_Define with Bing", string.Empty, DefineWithBing));

        edit.Items.Add(new Separator());
        edit.Items.Add(Item("_Find...", "Ctrl+F", () => ShowFindBar(false)));
        edit.Items.Add(Item("Find _next", "F3", FindNext));
        edit.Items.Add(Item("Find _previous", "Shift+F3", FindPrevious));
        edit.Items.Add(Item("_Replace...", "Ctrl+H", () => ShowFindBar(true)));
        edit.Items.Add(Item("_Go to", "Ctrl+G", ShowGoToLine));
        edit.Items.Add(Item("Select _all", "Ctrl+A", () => ActiveEditor?.SelectAll()));

        edit.Items.Add(new Separator());
        edit.Items.Add(Item("_Time/Date", "F5", InsertTimeDate));
        edit.Items.Add(Item("_Font...", string.Empty, ShowFontDialog));

        return edit;
    }

    private MenuItem BuildViewMenu()
    {
        var view = new MenuItem { Header = "_View" };

        var zoom = new MenuItem { Header = "_Zoom" };
        zoom.Items.Add(Item("Zoom _in", "Ctrl+Plus", () => ZoomBy(0.1)));
        zoom.Items.Add(Item("Zoom _out", "Ctrl+-", () => ZoomBy(-0.1)));
        zoom.Items.Add(Item("_Restore default zoom", "Ctrl+0", () => SetZoom(1.0)));
        view.Items.Add(zoom);

        _statusBarItem = Item("_Status bar", string.Empty, ToggleStatusBar);
        _statusBarItem.IsCheckable = true;
        view.Items.Add(_statusBarItem);

        _wordWrapItem = Item("_Word wrap", string.Empty, ToggleWordWrap);
        _wordWrapItem.IsCheckable = true;
        view.Items.Add(_wordWrapItem);

        _markdownItem = Item("_Markdown", "Ctrl+Shift+M", ToggleMarkdown);
        _markdownItem.IsCheckable = true;
        view.Items.Add(_markdownItem);

        view.Items.Add(new Separator());

        var theme = new MenuItem { Header = "_Theme" };
        foreach ((string header, AppTheme value) in new[]
                 {
                     ("Follow system", AppTheme.System),
                     ("Light", AppTheme.Light),
                     ("Dark", AppTheme.Dark),
                 })
        {
            AppTheme captured = value;
            var item = new MenuItem { Header = header, IsCheckable = true };
            item.Click += (_, _) => SetTheme(captured);
            _themeItems.Add(item);
            theme.Items.Add(item);
        }

        view.Items.Add(theme);

        var rendering = new MenuItem { Header = "Rende_ring" };
        foreach ((string header, string value) in new[]
                 {
                     ("Automatic (GPU with CPU fallback)", "Auto"),
                     ("GPU (Direct3D)", "Gpu"),
                     ("CPU (software rasteriser)", "Cpu"),
                 })
        {
            string captured = value;
            var item = new MenuItem { Header = header, IsCheckable = true };
            item.Click += (_, _) => SetRenderMode(captured);
            _renderItems.Add(item);
            rendering.Items.Add(item);
        }

        view.Items.Add(rendering);
        view.Items.Add(Item("Rendering diag_nostics...", string.Empty, ShowDiagnostics));

        return view;
    }

    private void RebuildRecentMenu()
    {
        if (_recentMenu is null)
        {
            return;
        }

        _recentMenu.Items.Clear();

        foreach (string path in _settings.RecentFiles)
        {
            string captured = path;
            var item = new MenuItem
            {
                Header = Path.GetFileNameWithoutExtension(path),
                ToolTip = path,
            };
            item.Click += (_, _) => OpenPath(captured);
            _recentMenu.Items.Add(item);
        }

        if (_settings.RecentFiles.Count > 0)
        {
            _recentMenu.Items.Add(new Separator());
            _recentMenu.Items.Add(Item("Clear recent files", string.Empty, ClearRecentFiles));
        }
        else
        {
            _recentMenu.Items.Add(new MenuItem { Header = "(none)", IsEnabled = false });
        }
    }

    private void ClearRecentFiles()
    {
        _settings.RecentFiles.Clear();
        App.SaveSettings();
        RebuildRecentMenu();
    }

    private void SyncCheckableMenuItems()
    {
        EditorView? editor = ActiveEditor;

        if (_statusBarItem is not null)
        {
            _statusBarItem.IsChecked = _settings.ShowStatusBar;
        }

        if (_wordWrapItem is not null)
        {
            _wordWrapItem.IsChecked = editor?.WordWrap ?? _settings.WordWrap;
        }

        if (_markdownItem is not null)
        {
            _markdownItem.IsChecked = editor?.Markdown ?? false;
        }

        if (_clearFormattingItem is not null)
        {
            _clearFormattingItem.IsEnabled = editor?.Markdown == true;
        }

        foreach (MenuItem item in _themeItems)
        {
            item.IsChecked = item.Header switch
            {
                "Light" => _settings.ThemeKind == AppTheme.Light,
                "Dark" => _settings.ThemeKind == AppTheme.Dark,
                _ => _settings.ThemeKind == AppTheme.System,
            };
        }

        foreach (MenuItem item in _renderItems)
        {
            item.IsChecked = item.Header switch
            {
                "GPU (Direct3D)" => _settings.RenderMode.Equals("Gpu", StringComparison.OrdinalIgnoreCase),
                "CPU (software rasteriser)" => _settings.RenderMode.Equals("Cpu", StringComparison.OrdinalIgnoreCase),
                _ => _settings.RenderMode.Equals("Auto", StringComparison.OrdinalIgnoreCase),
            };
        }
    }

    // --------------------------------------------------------------------------------------
    // Markdown toolbar (shown when the active tab has Markdown on)
    // --------------------------------------------------------------------------------------

    private readonly List<Button> _markdownButtons = [];

    private void BuildMarkdownToolbar()
    {
        AddMarkdownButton("H1", "Heading 1", () => ApplyLinePrefix("# "));
        AddMarkdownButton("H2", "Heading 2", () => ApplyLinePrefix("## "));
        AddMarkdownButton("H3", "Heading 3", () => ApplyLinePrefix("### "));
        AddMarkdownSeparator();
        AddMarkdownButton("B", "Bold", () => ApplyWrap("**"), FontStyles.Normal, FontWeights.Bold);
        AddMarkdownButton("I", "Italic", () => ApplyWrap("*"), FontStyles.Italic);
        AddMarkdownButton("S", "Strikethrough", () => ApplyWrap("~~"), strike: true);
        AddMarkdownButton("`", "Inline code", () => ApplyWrap("`"));
        AddMarkdownSeparator();
        AddMarkdownButton("\u201C", "Quote", () => ApplyLinePrefix("> "));
        AddMarkdownButton("\u2022", "Bulleted list", () => ApplyLinePrefix("- "));
        AddMarkdownButton("1.", "Numbered list", ApplyNumberedList);
        AddMarkdownSeparator();
        AddMarkdownButton("Link", "Insert link", InsertLink);
        AddMarkdownButton("Image", "Insert image", InsertImage);
        AddMarkdownButton("Table", "Insert table", InsertTable);
        AddMarkdownButton("Code", "Insert code block", InsertCodeBlock);
        AddMarkdownSeparator();
        AddMarkdownButton("Clear", "Clear formatting", ClearMarkdownFormatting);
    }

    private void AddMarkdownButton(
        string text,
        string toolTip,
        Action action,
        FontStyle? style = null,
        FontWeight? weight = null,
        bool strike = false)
    {
        var label = new TextBlock
        {
            Text = text,
            FontStyle = style ?? FontStyles.Normal,
            TextDecorations = strike ? TextDecorations.Strikethrough : null,
        };

        if (weight is not null)
        {
            label.FontWeight = weight.Value;
        }

        var button = new Button
        {
            Content = label,
            ToolTip = toolTip,
            Style = (Style)FindResource("Button.Tool"),
            MinWidth = 34,
            Height = 26,
        };

        button.Click += (_, _) => action();
        MarkdownToolbarPanel.Children.Add(button);
        _markdownButtons.Add(button);
    }

    private void AddMarkdownSeparator()
    {
        MarkdownToolbarPanel.Children.Add(new Border
        {
            Width = 1,
            Margin = new Thickness(4, 2, 4, 2),
            Background = (System.Windows.Media.Brush)FindResource("Brush.Border"),
        });
    }

    private void UpdateMarkdownToolbarVisibility()
    {
        bool markdown = ActiveEditor?.Markdown == true;
        MarkdownToolbar.Visibility = markdown ? Visibility.Visible : Visibility.Collapsed;
        SyncCheckableMenuItems();
    }
}
