using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using MilX.Desktop.Gamepad;

namespace MilX.Desktop.Views;

/// <summary>
/// Typing with the controller: a keyboard of buttons under the text box being edited. Each key is an
/// ordinary button, so the controller reaches it the way it reaches any other: the D-pad moves
/// between keys and Cross types. Square erases, Circle cancels (the text goes back to what it was),
/// and Done or Enter close it.
///
/// It edits the text box directly, at its caret, so whatever the box is bound to — a filter, a
/// tolerance, a file name — follows as it would from the real keyboard.
/// </summary>
public sealed class OnScreenKeyboard : Window
{
    private static readonly string[] Letters =
    {
        "1234567890-_",
        "qwertyuiop./",
        "asdfghjkl:;,",
        "zxcvbnm()+=*",
        "çáéíóúãõâêô%",
    };

    private readonly TextBox _target;
    private readonly string _original;
    private readonly TextBlock _preview = new() { FontSize = 16, TextWrapping = TextWrapping.Wrap };
    private readonly List<Button> _letterKeys = new();
    private bool _shift;
    private bool _accepted;

    /// <summary>Opens a keyboard for a text box, owned by the window it sits in.</summary>
    public static OnScreenKeyboard Open(Window owner, TextBox target)
    {
        var keyboard = new OnScreenKeyboard(target);
        keyboard.Show(owner);
        return keyboard;
    }

    public OnScreenKeyboard(TextBox target)
    {
        _target = target;
        _original = target.Text ?? string.Empty;
        Title = "Keyboard";
        SizeToContent = SizeToContent.WidthAndHeight;
        CanResize = false;
        Topmost = true;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        this.Bind(BackgroundProperty, this.GetResourceObservable("OdCanvas"));

        var rows = new StackPanel { Spacing = 6, Margin = new Thickness(16) };
        var previewFrame = new Border
        {
            BorderThickness = new Thickness(1),
            BorderBrush = Brushes.Gray,
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(10, 6),
            MinWidth = 560,
            Child = _preview,
        };
        rows.Children.Add(previewFrame);
        foreach (var row in Letters)
        {
            var panel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, HorizontalAlignment = HorizontalAlignment.Center };
            foreach (var ch in row)
            {
                var key = Key(ch.ToString(), () => Type(_shift ? char.ToUpperInvariant(ch).ToString() : ch.ToString()));
                key.Tag = ch;
                if (char.IsLetter(ch)) _letterKeys.Add(key);
                panel.Children.Add(key);
            }
            rows.Children.Add(panel);
        }
        var bottom = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, HorizontalAlignment = HorizontalAlignment.Center };
        bottom.Children.Add(Key("⇧ Shift", ToggleShift, 90));
        bottom.Children.Add(Key("Space", () => Type(" "), 200));
        bottom.Children.Add(Key("⌫", Erase, 70));
        bottom.Children.Add(Key("Clear", Clear, 80));
        bottom.Children.Add(Key("↵ Enter", Enter, 90));
        bottom.Children.Add(Key("Done", Done, 90));
        rows.Children.Add(bottom);
        rows.Children.Add(new TextBlock
        {
            Opacity = 0.6,
            FontSize = 11,
            Text = "✕ type · □ erase · ◯ cancel · Done keeps the text",
            HorizontalAlignment = HorizontalAlignment.Center,
        });
        Content = rows;
        Refresh();

        KeyDown += OnKey;
        Opened += (_, _) => (_letterKeys.FirstOrDefault() as Control ?? this).Focus(NavigationMethod.Directional);
        Closed += (_, _) =>
        {
            if (!_accepted)
            {
                _target.Text = _original;
                _target.CaretIndex = _original.Length;
            }
            _target.Focus(NavigationMethod.Directional);
        };
    }

    private Button Key(string label, Action press, double width = 40)
    {
        var b = new Button
        {
            Content = label,
            MinWidth = width,
            Height = 38,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            FontSize = 15,
        };
        b.Click += (_, _) => press();
        return b;
    }

    private void OnKey(object? sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Avalonia.Input.Key.Back: Erase(); e.Handled = true; break;
            case Avalonia.Input.Key.Escape: Close(); e.Handled = true; break;
        }
    }

    private void Type(string text)
    {
        var (value, caret) = TextEditing.Insert(_target.Text, _target.CaretIndex, text);
        _target.Text = value;
        _target.CaretIndex = caret;
        if (_shift) ToggleShift();
        Refresh();
    }

    private void Erase()
    {
        var (value, caret) = TextEditing.Backspace(_target.Text, _target.CaretIndex);
        _target.Text = value;
        _target.CaretIndex = caret;
        Refresh();
    }

    private void Clear()
    {
        _target.Text = string.Empty;
        _target.CaretIndex = 0;
        Refresh();
    }

    private void ToggleShift()
    {
        _shift = !_shift;
        foreach (var k in _letterKeys)
        {
            if (k.Tag is char c) k.Content = (_shift ? char.ToUpperInvariant(c) : c).ToString();
        }
    }

    private void Done()
    {
        _accepted = true;
        Close();
    }

    /// <summary>Keeps the text and presses Enter in the box, for the fields that act on it (a search, a filter).</summary>
    private void Enter()
    {
        _accepted = true;
        Close();
        _target.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Avalonia.Input.Key.Enter, Source = _target });
    }

    private void Refresh()
    {
        var text = _target.Text ?? string.Empty;
        var caret = Math.Clamp(_target.CaretIndex, 0, text.Length);
        _preview.Text = text.Insert(caret, "│");
    }
}
