using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using MilX.Desktop.ViewModels;

namespace MilX.Desktop.Views;

/// <summary>
/// The strip a console game keeps at the foot of the screen: what each button does <i>here</i>.
/// It follows the mode, the control that has focus and L1 as it is held, so the second layer is
/// read off the screen instead of remembered. Shown only while a controller is connected.
///
/// Built in code like the rest of the controller's interface; everything it shows is
/// <see cref="GamepadViewModel.Hints"/> and <see cref="GamepadViewModel.HintTitle"/>.
/// </summary>
public sealed class GamepadHintBar : Border
{
    private readonly StackPanel _hints = new() { Orientation = Orientation.Horizontal, Spacing = 16, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _title = new() { FontSize = 11, FontWeight = FontWeight.Bold, LetterSpacing = 0.8, VerticalAlignment = VerticalAlignment.Center };
    private readonly Border _chip;
    private GamepadViewModel? _vm;

    public GamepadHintBar()
    {
        Padding = new Thickness(12, 5);
        BorderThickness = new Thickness(0, 1, 0, 0);
        this.Bind(BackgroundProperty, this.GetResourceObservable("OdSurface"));
        this.Bind(BorderBrushProperty, this.GetResourceObservable("OdLine"));
        _title.Foreground = Brushes.White;
        _chip = new Border { Child = _title, CornerRadius = new CornerRadius(4), Padding = new Thickness(8, 3), Margin = new Thickness(0, 0, 16, 0), VerticalAlignment = VerticalAlignment.Center };
        _chip.Bind(BackgroundProperty, this.GetResourceObservable("OdAccent"));
        var dock = new DockPanel();
        DockPanel.SetDock(_chip, Dock.Left);
        dock.Children.Add(_chip);
        dock.Children.Add(_hints);
        Child = dock;
        ClipToBounds = true;
        IsVisible = false;
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_vm is not null) _vm.PropertyChanged -= OnChanged;
        _vm = DataContext as GamepadViewModel;
        if (_vm is not null) _vm.PropertyChanged += OnChanged;
        Refresh();
    }

    private void OnChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(GamepadViewModel.Hints) or nameof(GamepadViewModel.HintTitle) or nameof(GamepadViewModel.IsConnected) or nameof(GamepadViewModel.Enabled))
            Refresh();
    }

    private void Refresh()
    {
        IsVisible = _vm is { IsConnected: true, Enabled: true };
        if (_vm is null || !IsVisible) return;
        _title.Text = _vm.HintTitle;
        _hints.Children.Clear();
        foreach (var hint in _vm.Hints)
        {
            var glyph = new TextBlock
            {
                Text = hint.Glyph, FontSize = 11, FontWeight = FontWeight.Bold,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            };
            var badge = new Border
            {
                Child = glyph, MinWidth = 22, Height = 22, CornerRadius = new CornerRadius(11),
                BorderThickness = new Thickness(1.5), Padding = new Thickness(6, 0), VerticalAlignment = VerticalAlignment.Center,
            };
            badge.Bind(BorderBrushProperty, this.GetResourceObservable("OdInk"));
            var text = new TextBlock { Text = hint.Text, FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
            _hints.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { badge, text } });
        }
    }
}
