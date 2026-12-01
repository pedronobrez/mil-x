using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.VisualTree;
using MilX.Desktop.ViewModels;

namespace MilX.Desktop.Views;

/// <summary>One line of the controller's menu: the section it is listed under, what it says, and what Cross does on it.</summary>
public sealed record PadMenuEntry(string Section, string Label, bool Enabled, Action Run);

/// <summary>
/// The controller's menu, on Options: what a pause menu is to a game. One list, in sections — what
/// can be done right now, the areas of the screen to jump to, every button of the screen, the
/// workspaces, the controller's own switches, and every command of the menu bar with its path
/// ("File ▸ Open project…"). A menu bar and a toolbar are built for a pointer; a list is built for a
/// D-pad. Cross runs the line, Circle closes, L1 and R1 jump from section to section; what cannot be
/// done at the moment is shown and stepped over.
/// </summary>
public sealed class PadMenu : Window
{
    private readonly ListBox _list = new();
    private readonly List<PadMenuEntry?> _rows = new();   // null: a section header

    public static void Open(Window owner, IReadOnlyList<PadMenuEntry> entries, string language)
    {
        var menu = new PadMenu(entries, language);
        menu.Show(owner);
    }

    private PadMenu(IReadOnlyList<PadMenuEntry> entries, string language)
    {
        var pt = language == "pt";
        Title = "MIL-X — Menu";
        Width = 600;
        Height = 700;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
        this.Bind(BackgroundProperty, this.GetResourceObservable("OdCanvas"));

        string? section = null;
        foreach (var entry in entries)
        {
            if (entry.Section != section)
            {
                section = entry.Section;
                _rows.Add(null);
                _list.Items.Add(new ListBoxItem
                {
                    Content = new TextBlock { Text = section.ToUpperInvariant(), FontSize = 11, FontWeight = FontWeight.SemiBold, Opacity = 0.6, LetterSpacing = 1.2 },
                    Focusable = false,
                    IsHitTestVisible = false,
                    MinHeight = 30,
                    Padding = new Thickness(14, 12, 14, 2),
                });
            }
            _rows.Add(entry);
            _list.Items.Add(new ListBoxItem
            {
                Content = new TextBlock { Text = entry.Label, FontSize = 14, Opacity = entry.Enabled ? 1 : 0.4, TextTrimming = TextTrimming.CharacterEllipsis },
                MinHeight = 34,
                Padding = new Thickness(22, 6, 14, 6),
            });
        }
        _list.SelectedIndex = _rows.FindIndex(r => r is { Enabled: true });
        // the list's own arrow keys would stop on headers and on what cannot be run
        _list.AddHandler(KeyDownEvent, OnListKey, RoutingStrategies.Tunnel);
        _list.DoubleTapped += (_, _) => Run();
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) { Close(); e.Handled = true; }
        };

        var hint = new TextBlock
        {
            Opacity = 0.65,
            FontSize = 12,
            Margin = new Thickness(16, 8, 16, 12),
            Text = pt ? "✕ executa   ○ fecha   ↑ ↓ percorre   L1 / R1 seção" : "✕ runs   ○ closes   ↑ ↓ moves   L1 / R1 section",
        };
        var dock = new DockPanel();
        DockPanel.SetDock(hint, Dock.Bottom);
        dock.Children.Add(hint);
        dock.Children.Add(_list);
        Content = dock;
        Opened += (_, _) => Select(_list.SelectedIndex);
    }

    private bool Selectable(int index) => index >= 0 && index < _rows.Count && _rows[index] is { Enabled: true };

    private void OnListKey(object? sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Down: Step(+1); e.Handled = true; break;
            case Key.Up: Step(-1); e.Handled = true; break;
            case Key.Enter: Run(); e.Handled = true; break;
        }
    }

    /// <summary>The next line that can be run, wrapping at the ends.</summary>
    private void Step(int step)
    {
        if (_rows.Count == 0) return;
        var i = _list.SelectedIndex;
        for (var n = 0; n < _rows.Count; n++)
        {
            i = ((i + step) % _rows.Count + _rows.Count) % _rows.Count;
            if (Selectable(i)) { Select(i); return; }
        }
    }

    /// <summary>L1 / R1: the first line that can be run of the previous or the next section.</summary>
    public void JumpSection(int step)
    {
        var headers = Enumerable.Range(0, _rows.Count).Where(i => _rows[i] is null).ToList();
        if (headers.Count == 0) return;
        var current = headers.FindLastIndex(h => h <= _list.SelectedIndex);
        for (var n = 0; n < headers.Count; n++)
        {
            current = ((current + step) % headers.Count + headers.Count) % headers.Count;
            var end = current + 1 < headers.Count ? headers[current + 1] : _rows.Count;
            for (var i = headers[current] + 1; i < end; i++)
            {
                if (!Selectable(i)) continue;
                Select(i);
                // the header comes into view with it, so the section is read as well as reached
                (_list.Items[headers[current]] as Control)?.BringIntoView();
                (_list.Items[i] as Control)?.BringIntoView();
                return;
            }
        }
    }

    private void Select(int index)
    {
        if (index < 0 || index >= _list.ItemCount) return;
        _list.SelectedIndex = index;
        _list.ScrollIntoView(index);
        (_list.Items[index] as Control)?.Focus(NavigationMethod.Directional);
    }

    private void Run()
    {
        if (!Selectable(_list.SelectedIndex)) return;
        var entry = _rows[_list.SelectedIndex]!;
        Close();
        entry.Run();
    }

    // ------------------------------------------------------------------ the menu bar as entries

    /// <summary>The menu bar's commands, walked from the window's own menu so the list is never out of date.</summary>
    public static List<PadMenuEntry> MenuBar(Window main, MainWindowViewModel vm, string section)
    {
        var entries = new List<PadMenuEntry>();
        var menu = main.GetVisualDescendants().OfType<Menu>().FirstOrDefault() ?? main.GetLogicalDescendants().OfType<Menu>().FirstOrDefault();
        if (menu is null) return entries;
        foreach (var top in menu.Items.OfType<MenuItem>()) Walk(top, Clean(top.Header), entries, vm, section);
        return entries;
    }

    private static void Walk(MenuItem item, string path, List<PadMenuEntry> entries, MainWindowViewModel vm, string section)
    {
        if (!item.IsVisible) return;
        var children = item.Items.OfType<MenuItem>().ToList();
        if (children.Count > 0)
        {
            foreach (var child in children) Walk(child, path + " ▸ " + Clean(child.Header), entries, vm, section);
            return;
        }
        if (item.ItemsSource is not null)
        {
            // a submenu filled from data (the recent projects): its entries come from the data
            if (path.EndsWith("Recent projects", StringComparison.Ordinal))
            {
                foreach (var recent in vm.RecentProjects.ToList())
                {
                    var p = recent.Path;
                    entries.Add(new PadMenuEntry(section, $"{path} ▸ {recent.Name}", true, () => vm.OpenRecentCommand.Execute(p)));
                }
            }
            return;
        }
        var command = item.Command;
        var parameter = item.CommandParameter;
        var enabled = item.IsEffectivelyEnabled && (command?.CanExecute(parameter) ?? true);
        entries.Add(new PadMenuEntry(section, path, enabled, () => Invoke(item, command, parameter)));
    }

    private static void Invoke(MenuItem item, ICommand? command, object? parameter)
    {
        if (command is not null)
        {
            if (command.CanExecute(parameter)) command.Execute(parameter);
            return;
        }
        // items wired to a Click handler (Quit) rather than a command
        item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
    }

    private static string Clean(object? header) => (header?.ToString() ?? string.Empty).Replace("_", string.Empty);
}
