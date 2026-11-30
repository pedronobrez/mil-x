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

/// <summary>
/// Every command of the menu bar in one list, for the controller. A menu bar is built for a pointer —
/// short hops across a strip, submenus that open on hover — and a list is built for a D-pad, so
/// Triangle opens this instead: the menus read off the window as they are, each command with its
/// path ("File ▸ Open project…"), the disabled ones shown and skipped, the recent projects included.
/// Cross runs the command, Circle closes.
/// </summary>
public sealed class CommandPalette : Window
{
    private sealed record Entry(string Path, bool Enabled, Action Run)
    {
        public override string ToString() => Enabled ? Path : Path + "   (unavailable now)";
    }

    private readonly ListBox _list = new();
    private readonly List<Entry> _entries;

    public static void Open(MainWindow main, MainWindowViewModel vm)
    {
        var palette = new CommandPalette(main, vm);
        palette.Show(main);
    }

    private CommandPalette(MainWindow main, MainWindowViewModel vm)
    {
        Title = vm.Gamepad.Language == "pt" ? "Comandos" : "Commands";
        Width = 560;
        Height = 640;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        this.Bind(BackgroundProperty, this.GetResourceObservable("OdCanvas"));

        _entries = Collect(main, vm);
        _list.ItemsSource = _entries;
        _list.SelectedIndex = _entries.FindIndex(e => e.Enabled);
        _list.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter) { Run(); e.Handled = true; }
        };
        _list.DoubleTapped += (_, _) => Run();
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) { Close(); e.Handled = true; }
        };

        var hint = new TextBlock
        {
            Opacity = 0.65,
            FontSize = 11,
            Margin = new Thickness(12, 6, 12, 10),
            Text = vm.Gamepad.Language == "pt" ? "✕ executa · ◯ fecha · ↑↓ percorre" : "✕ runs · ◯ closes · ↑↓ moves",
        };
        var dock = new DockPanel();
        DockPanel.SetDock(hint, Dock.Bottom);
        dock.Children.Add(hint);
        dock.Children.Add(_list);
        Content = dock;
        Opened += (_, _) =>
        {
            _list.Focus(NavigationMethod.Directional);
            if (_list.SelectedIndex >= 0) _list.ContainerFromIndex(_list.SelectedIndex)?.Focus(NavigationMethod.Directional);
        };
    }

    private void Run()
    {
        if (_list.SelectedItem is not Entry { Enabled: true } entry) return;
        Close();
        entry.Run();
    }

    /// <summary>The menu bar's commands, walked from the window's own menu so the list is never out of date.</summary>
    private static List<Entry> Collect(MainWindow main, MainWindowViewModel vm)
    {
        var entries = new List<Entry>();
        var menu = main.GetVisualDescendants().OfType<Menu>().FirstOrDefault() ?? main.GetLogicalDescendants().OfType<Menu>().FirstOrDefault();
        if (menu is null) return entries;
        foreach (var top in menu.Items.OfType<MenuItem>()) Walk(top, Clean(top.Header), entries, vm);
        return entries;
    }

    private static void Walk(MenuItem item, string path, List<Entry> entries, MainWindowViewModel vm)
    {
        if (!item.IsVisible) return;
        var children = item.Items.OfType<MenuItem>().ToList();
        if (children.Count > 0)
        {
            foreach (var child in children) Walk(child, path + " ▸ " + Clean(child.Header), entries, vm);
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
                    entries.Add(new Entry($"{path} ▸ {recent.Name}", true, () => vm.OpenRecentCommand.Execute(p)));
                }
            }
            return;
        }
        var command = item.Command;
        var parameter = item.CommandParameter;
        var enabled = item.IsEffectivelyEnabled && (command?.CanExecute(parameter) ?? true);
        entries.Add(new Entry(path, enabled, () => Invoke(item, command, parameter)));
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
