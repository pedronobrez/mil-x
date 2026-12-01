using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using MilX.Desktop.Gamepad;

namespace MilX.Desktop.Views;

/// <summary>
/// The open and save dialogs, inside the application, for when it is driven by the controller.
/// macOS's own panels are separate processes the controller cannot reach; this one is a list.
///
/// Cross on a folder walks into it and on a file chooses it (or, when several may be chosen, marks
/// it); Square goes up a folder; Circle cancels. The buttons at the bottom — Open, Choose this
/// folder, Save — are reached with the left stick. A save asks for its name through the on-screen
/// keyboard: Cross on the name field.
/// </summary>
public sealed class GamepadFileBrowser : Window
{
    private readonly FileBrowserModel _model;
    private readonly bool _multiple;
    private readonly string _extension;
    private readonly ListBox _list = new();
    private readonly TextBlock _where = new() { FontWeight = FontWeight.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly TextBlock _chosenText = new() { Opacity = 0.75, TextWrapping = TextWrapping.Wrap };
    private readonly TextBox _name = new() { MinWidth = 300 };
    private readonly HashSet<string> _chosen = new(StringComparer.Ordinal);

    public static async Task<IReadOnlyList<string>> PickFilesAsync(Window owner, string title, IReadOnlyList<string> patterns, bool allowMultiple, string? startFolder)
    {
        var browser = new GamepadFileBrowser(new FileBrowserModel(BrowserPurpose.OpenFiles, patterns, startFolder), title, allowMultiple, string.Empty, string.Empty);
        var result = await browser.ShowDialog<string[]?>(owner);
        return result ?? Array.Empty<string>();
    }

    public static async Task<string?> PickFolderAsync(Window owner, string title, string? startFolder)
    {
        var browser = new GamepadFileBrowser(new FileBrowserModel(BrowserPurpose.OpenFolder, Array.Empty<string>(), startFolder), title, false, string.Empty, string.Empty);
        var result = await browser.ShowDialog<string[]?>(owner);
        return result?.FirstOrDefault();
    }

    public static async Task<string?> SaveFileAsync(Window owner, string title, string suggestedName, string extension, string? startFolder)
    {
        var browser = new GamepadFileBrowser(new FileBrowserModel(BrowserPurpose.Save, Array.Empty<string>(), startFolder), title, false, suggestedName, extension);
        var result = await browser.ShowDialog<string[]?>(owner);
        return result?.FirstOrDefault();
    }

    private GamepadFileBrowser(FileBrowserModel model, string title, bool multiple, string suggestedName, string extension)
    {
        _model = model;
        _multiple = multiple;
        _extension = extension;
        Title = title;
        Width = 720;
        Height = 620;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        this.Bind(BackgroundProperty, this.GetResourceObservable("OdCanvas"));

        _list.KeyDown += OnListKey;
        _list.DoubleTapped += (_, _) => Act();
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) { Close(null); e.Handled = true; }
            else if (e.Key == Key.Back && !_name.IsFocused) { Up(); e.Handled = true; }
        };

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
        var cancel = new Button { Content = "Cancel" };
        cancel.Click += (_, _) => Close(null);
        buttons.Children.Add(cancel);
        switch (model.Purpose)
        {
            case BrowserPurpose.OpenFiles:
                var open = new Button { Content = "Open", Classes = { "primary" } };
                open.Click += (_, _) => { if (_chosen.Count > 0) Close(_chosen.ToArray()); };
                buttons.Children.Add(open);
                break;
            case BrowserPurpose.OpenFolder:
                var here = new Button { Content = "Choose this folder", Classes = { "primary" } };
                here.Click += (_, _) => Close(new[] { _model.Folder });
                buttons.Children.Add(here);
                break;
            default:
                var save = new Button { Content = "Save", Classes = { "primary" } };
                save.Click += (_, _) => Save();
                buttons.Children.Add(save);
                break;
        }

        var bottom = new StackPanel { Spacing = 8, Margin = new Thickness(14, 8, 14, 14) };
        if (model.Purpose == BrowserPurpose.Save)
        {
            _name.Text = suggestedName;
            bottom.Children.Add(new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                Children = { new TextBlock { Text = "Name", VerticalAlignment = VerticalAlignment.Center }, _name },
            });
        }
        if (multiple) bottom.Children.Add(_chosenText);
        bottom.Children.Add(new TextBlock
        {
            Opacity = 0.6,
            FontSize = 11,
            TextWrapping = TextWrapping.Wrap,
            Text = "✕ enter a folder / choose a file · □ folder up · ◯ cancel · left stick to the buttons · ◆ marks a data folder (.d) chosen as a file",
        });
        bottom.Children.Add(buttons);

        var root = new DockPanel();
        _where.Margin = new Thickness(14, 12, 14, 6);
        DockPanel.SetDock(_where, Dock.Top);
        DockPanel.SetDock(bottom, Dock.Bottom);
        root.Children.Add(_where);
        root.Children.Add(bottom);
        _list.Margin = new Thickness(10, 0);
        root.Children.Add(_list);
        Content = root;

        Reload();
        Opened += (_, _) => FocusList();
    }

    private void Reload(string? select = null)
    {
        _where.Text = _model.Folder;
        var entries = _model.Entries();
        _list.ItemsSource = entries.Select(e => new Row(e, _chosen.Contains(e.Path))).ToList();
        var index = select is null ? 0 : Math.Max(0, entries.ToList().FindIndex(e => e.Path == select));
        _list.SelectedIndex = entries.Count == 0 ? -1 : Math.Min(index, entries.Count - 1);
        _chosenText.Text = _chosen.Count == 0 ? "Nothing chosen yet." : $"{_chosen.Count} chosen: " + string.Join(", ", _chosen.Select(Path.GetFileName));
    }

    private void FocusList()
    {
        _list.Focus(NavigationMethod.Directional);
        if (_list.SelectedIndex >= 0) _list.ContainerFromIndex(_list.SelectedIndex)?.Focus(NavigationMethod.Directional);
    }

    private sealed record Row(BrowserEntry Entry, bool Chosen)
    {
        public override string ToString() => (Chosen ? "✓ " : string.Empty) + Entry.Display;
    }

    private void OnListKey(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) { Act(); e.Handled = true; }
        else if (e.Key == Key.Back) { Up(); e.Handled = true; }
    }

    private void Act()
    {
        if (_list.SelectedItem is not Row { Entry: var entry }) return;
        if (_model.Enter(entry))
        {
            Reload();
            FocusList();
            return;
        }
        if (!entry.Selectable) return;
        if (_model.Purpose == BrowserPurpose.Save)
        {
            _name.Text = Path.GetFileName(entry.Path);
            return;
        }
        if (!_multiple)
        {
            Close(new[] { entry.Path });
            return;
        }
        if (!_chosen.Add(entry.Path)) _chosen.Remove(entry.Path);
        Reload(entry.Path);
        FocusList();
    }

    private void Up()
    {
        var from = _model.Folder;
        if (_model.Up())
        {
            Reload(from);
            FocusList();
        }
    }

    private void Save()
    {
        var name = _name.Text?.Trim() ?? string.Empty;
        if (name.Length == 0) return;
        Close(new[] { _model.SavePath(name, _extension) });
    }
}
