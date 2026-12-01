using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;
using MilX.Desktop.Controls;
using MilX.Desktop.ViewModels;

namespace MilX.Desktop.Views;

/// <summary>
/// The controller's own window: the map of the buttons, live, with the confidence behind the light
/// bar and the ruler's reading. It is a separate window rather than an overlay so it can sit on a
/// second screen during a long review; Options on the controller opens and closes it.
///
/// Built in code: it is one picture and two read-outs, and every binding is to a property of
/// <see cref="GamepadViewModel"/>.
/// </summary>
public sealed class ControllerWindow : Window
{
    private readonly GamepadViewModel _vm;
    private readonly Border _swatch;

    public ControllerWindow(GamepadViewModel vm)
    {
        _vm = vm;
        DataContext = vm;
        var pt = vm.Language == "pt";
        Title = pt ? "MIL-X — Controle" : "MIL-X — Controller";
        Width = 1180;
        Height = 820;
        MinWidth = 720;
        MinHeight = 520;
        FontSize = 13;
        this.Bind(BackgroundProperty, this.GetResourceObservable("OdCanvas"));

        // ---- header: status and switches
        var status = new TextBlock { FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap };
        status.Bind(TextBlock.TextProperty, new Binding(nameof(GamepadViewModel.Status)));
        var device = new TextBlock { Opacity = 0.75 };
        device.Bind(TextBlock.TextProperty, new MultiBinding
        {
            Bindings = { new Binding(nameof(GamepadViewModel.DeviceText)), new Binding(nameof(GamepadViewModel.CapabilitiesText)) },
            StringFormat = "{0}   {1}",
        });
        var enabled = new CheckBox { Content = pt ? "Usar o controle" : "Use the controller" };
        enabled.Bind(ToggleButton_IsChecked, new Binding(nameof(GamepadViewModel.Enabled)) { Mode = BindingMode.TwoWay });
        var haptics = new CheckBox { Content = pt ? "Vibração" : "Vibration" };
        haptics.Bind(ToggleButton_IsChecked, new Binding(nameof(GamepadViewModel.HapticsEnabled)) { Mode = BindingMode.TwoWay });
        var strength = new Slider { Minimum = 0.1, Maximum = 1, Width = 140, VerticalAlignment = VerticalAlignment.Center };
        strength.Bind(Slider.ValueProperty, new Binding(nameof(GamepadViewModel.HapticStrength)) { Mode = BindingMode.TwoWay });
        var test = new Button { Content = pt ? "Testar vibração" : "Test vibration" };
        test.Bind(Button.CommandProperty, new Binding(nameof(GamepadViewModel.TestVibrationCommand)));
        var mode = new TextBlock { FontWeight = FontWeight.Bold, VerticalAlignment = VerticalAlignment.Center };
        mode.Bind(TextBlock.TextProperty, new Binding(nameof(GamepadViewModel.ModeText)));
        var switches = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14, Children = { mode, enabled, haptics, strength, test } };
        var header = new StackPanel { Spacing = 4, Margin = new Thickness(18, 14, 18, 6), Children = { status, device, switches } };

        // ---- the controller
        var diagram = new DualSenseDiagram { LabelLanguage = vm.Language };
        diagram.Bind(DualSenseDiagram.StateProperty, new Binding(nameof(GamepadViewModel.State)));
        diagram.Bind(DualSenseDiagram.LightColorProperty, new Binding(nameof(GamepadViewModel.LightColor)));
        diagram.Bind(DualSenseDiagram.TouchModeProperty, new Binding(nameof(GamepadViewModel.TouchModeText)));
        diagram.Bind(DualSenseDiagram.ConnectedProperty, new Binding(nameof(GamepadViewModel.IsConnected)));
        diagram.Bind(DualSenseDiagram.ModeProperty, new Binding(nameof(GamepadViewModel.Mode)));

        // ---- confidence read-out
        _swatch = new Border { Width = 22, Height = 22, CornerRadius = new CornerRadius(5), VerticalAlignment = VerticalAlignment.Top };
        var confidence = new TextBlock { FontWeight = FontWeight.SemiBold };
        confidence.Bind(TextBlock.TextProperty, new Binding(nameof(GamepadViewModel.ConfidenceText)));
        var factors = new TextBlock { Opacity = 0.8, TextWrapping = TextWrapping.Wrap, FontSize = 12 };
        factors.Bind(TextBlock.TextProperty, new Binding(nameof(GamepadViewModel.ConfidenceFactors)));
        var note = new TextBlock
        {
            Opacity = 0.6, FontSize = 11, TextWrapping = TextWrapping.Wrap,
            Text = pt ? "Índice de triagem para orientar a atenção, não uma probabilidade calibrada."
                      : "A triage index to direct attention, not a calibrated probability.",
        };
        var confidencePanel = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(_swatch, Dock.Left);
        _swatch.Margin = new Thickness(0, 0, 10, 0);
        confidencePanel.Children.Add(_swatch);
        confidencePanel.Children.Add(new StackPanel { Spacing = 3, Children = { confidence, factors, note } });

        // ---- ruler read-out
        var rulerTitle = new TextBlock { FontWeight = FontWeight.SemiBold };
        rulerTitle.Bind(TextBlock.TextProperty, new Binding(nameof(GamepadViewModel.RulerLabel)) { StringFormat = pt ? "Régua Δm/z · {0}" : "Δm/z ruler · {0}", TargetNullValue = "Δm/z" });
        var strip = new RulerStrip { Height = 110 };
        strip.Bind(RulerStrip.PeaksProperty, new Binding(nameof(GamepadViewModel.RulerPeaks)));
        strip.Bind(RulerStrip.MarkAProperty, new Binding(nameof(GamepadViewModel.RulerA)));
        strip.Bind(RulerStrip.MarkBProperty, new Binding(nameof(GamepadViewModel.RulerB)));
        var reading = new TextBlock { TextWrapping = TextWrapping.Wrap };
        reading.Bind(TextBlock.FontFamilyProperty, reading.GetResourceObservable("OdMonoFont"));
        reading.Bind(TextBlock.TextProperty, new Binding(nameof(GamepadViewModel.RulerText)));
        var rulerPanel = new StackPanel { Spacing = 4, Children = { rulerTitle, strip, reading } };

        var last = new TextBlock { Opacity = 0.7 };
        last.Bind(TextBlock.TextProperty, new Binding(nameof(GamepadViewModel.LastAction)) { StringFormat = pt ? "Última ação: {0}" : "Last action: {0}" });

        var bottom = new Grid { ColumnDefinitions = new ColumnDefinitions("*,24,*"), Margin = new Thickness(18, 6, 18, 6) };
        Grid.SetColumn(confidencePanel, 0);
        Grid.SetColumn(rulerPanel, 2);
        bottom.Children.Add(confidencePanel);
        bottom.Children.Add(rulerPanel);

        var root = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto,Auto") };
        Grid.SetRow(header, 0);
        Grid.SetRow(diagram, 1);
        Grid.SetRow(bottom, 2);
        last.Margin = new Thickness(18, 0, 18, 12);
        Grid.SetRow(last, 3);
        root.Children.Add(header);
        root.Children.Add(diagram);
        root.Children.Add(bottom);
        root.Children.Add(last);
        Content = root;

        UpdateSwatch();
        vm.PropertyChanged += OnVmChanged;
        Opened += (_, _) => vm.WindowOpen = true;
        Closed += (_, _) =>
        {
            vm.WindowOpen = false;
            vm.PropertyChanged -= OnVmChanged;
        };
    }

    private static readonly AvaloniaProperty<bool?> ToggleButton_IsChecked = Avalonia.Controls.Primitives.ToggleButton.IsCheckedProperty;

    private void OnVmChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(GamepadViewModel.LightColor) || e.PropertyName == nameof(GamepadViewModel.IsConnected)) UpdateSwatch();
    }

    private void UpdateSwatch()
    {
        var c = _vm.IsConnected ? _vm.LightColor : Color.FromRgb(90, 90, 100);
        _swatch.Background = new SolidColorBrush(c);
    }
}
