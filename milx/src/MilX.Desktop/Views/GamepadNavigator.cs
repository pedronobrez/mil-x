using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using MilX.Desktop.Gamepad;
using MilX.Desktop.ViewModels;
using ShapePath = Avalonia.Controls.Shapes.Path;

namespace MilX.Desktop.Views;

/// <summary>
/// The whole application from the controller, without a mouse or a keyboard.
///
/// Focus is moved the way a television interface moves it (<see cref="SpatialNavigation"/>): among
/// the controls that can take focus and are on screen, the nearest one in the direction pressed.
/// The D-pad first offers its arrow to the control that has focus — a list moves its selection, a
/// menu its highlight, a text box its caret — and moves focus only when the control does not use
/// it; the left stick always moves focus, which is how one leaves a list. Cross presses: through the
/// same automation interfaces a screen reader uses (invoke, toggle, select, expand), which every
/// standard control implements. Text boxes open an on-screen keyboard.
///
/// What only a mouse could do — click a chart, shift-drag a window across a peak — the touchpad does
/// as a trackpad: a cursor drawn over the window, and pointer events raised on whatever is under it.
/// </summary>
public sealed class GamepadNavigator : IUiNavigator
{
    private readonly MainWindow _main;
    private readonly MainWindowViewModel _vm;
    private readonly Pointer _pointer = new(Avalonia.Input.Pointer.GetNextFreeId(), PointerType.Mouse, true);

    private Border? _highlight;
    private ShapePath? _cursor;
    private Window? _overlayWindow;
    private Point _cursorPos = new(-1, -1);
    private bool _cursorVisible;
    private double _cursorIdle;
    private bool _pressed;
    private bool _wasClickDown;
    private (double X, double Y)? _lastFinger;
    private double _wheelX, _wheelY;
    private ulong _lastPressTime;
    private bool _active;

    public GamepadNavigator(MainWindow main, MainWindowViewModel vm)
    {
        _main = main;
        _vm = vm;
    }

    // ------------------------------------------------------------------ where things are

    private static IEnumerable<Window> Windows() =>
        Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop ? desktop.Windows : Array.Empty<Window>();

    /// <summary>The window in front: the active one, else the main window.</summary>
    public Window ActiveWindow => Windows().FirstOrDefault(w => w.IsActive) ?? _main;

    private Control? Focused()
    {
        var focused = ActiveWindow.FocusManager?.GetFocusedElement() as Control;
        return focused is { IsEffectivelyVisible: true } ? focused : null;
    }

    /// <summary>The root focus moves within: the popup a focused control sits in (an open menu or drop-down), else the window.</summary>
    private Visual RootOf(Control? focused) => focused?.GetVisualRoot() as Visual ?? ActiveWindow;

    private static Box? BoxOf(Control c, Visual root)
    {
        var origin = c.TranslatePoint(new Point(0, 0), root);
        if (origin is null) return null;
        return new Box(origin.Value.X, origin.Value.Y, c.Bounds.Width, c.Bounds.Height);
    }

    /// <summary>
    /// Every control focus can land on, as the user sees them: tab stops that are visible, enabled,
    /// of some size, and not scrolled out of their scroll viewer.
    /// </summary>
    private List<(Control Control, Box Box)> Candidates(Visual root)
    {
        var list = new List<(Control, Box)>();
        var rootBox = root.Bounds;
        foreach (var v in root.GetVisualDescendants())
        {
            if (v is not Control c) continue;
            if (!c.Focusable || !c.IsEffectivelyVisible || !c.IsEffectivelyEnabled || !KeyboardNavigation.GetIsTabStop(c)) continue;
            if (c.Bounds.Width < 2 || c.Bounds.Height < 2) continue;
            var box = BoxOf(c, root);
            if (box is not { } b) continue;
            if (b.Right < 0 || b.Bottom < 0 || b.X > rootBox.Width || b.Y > rootBox.Height) continue;
            var viewer = c.FindAncestorOfType<ScrollViewer>();
            if (viewer is not null && BoxOf(viewer, root) is { } vb && (b.Bottom < vb.Y || b.Y > vb.Bottom || b.Right < vb.X || b.X > vb.Right)) continue;
            list.Add((c, b));
        }
        return list;
    }

    private bool FocusOn(Control target)
    {
        if (!target.Focus(NavigationMethod.Directional)) return false;
        target.BringIntoView();
        UpdateHighlight();
        return true;
    }

    // ------------------------------------------------------------------ actions

    public NavOutcome Do(GamepadAction action)
    {
        switch (action)
        {
            case GamepadAction.ArrowUp: return Arrow(Key.Up, NavDirection.Up);
            case GamepadAction.ArrowDown: return Arrow(Key.Down, NavDirection.Down);
            case GamepadAction.ArrowLeft: return Arrow(Key.Left, NavDirection.Left);
            case GamepadAction.ArrowRight: return Arrow(Key.Right, NavDirection.Right);
            case GamepadAction.FocusUp: return Move(NavDirection.Up);
            case GamepadAction.FocusDown: return Move(NavDirection.Down);
            case GamepadAction.FocusLeft: return Move(NavDirection.Left);
            case GamepadAction.FocusRight: return Move(NavDirection.Right);
            case GamepadAction.FocusNext: return Tab(+1);
            case GamepadAction.FocusPrevious: return Tab(-1);
            case GamepadAction.Activate: return Activate();
            case GamepadAction.Back: return Back();
            case GamepadAction.Erase: return Erase();
            case GamepadAction.ContextMenu: return OpenContextMenu();
            case GamepadAction.CommandPalette: return OpenPalette();
            case GamepadAction.PreviousWorkspace: return Workspace(-1);
            case GamepadAction.NextWorkspace: return Workspace(+1);
            default: return NavOutcome.Nothing;
        }
    }

    /// <summary>Raises a key press on a control, as the keyboard would; true when the control used it.</summary>
    private static bool SendKey(Control target, Key key, KeyModifiers modifiers = KeyModifiers.None)
    {
        var down = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = key, KeyModifiers = modifiers, Source = target };
        target.RaiseEvent(down);
        var up = new KeyEventArgs { RoutedEvent = InputElement.KeyUpEvent, Key = key, KeyModifiers = modifiers, Source = target };
        target.RaiseEvent(up);
        return down.Handled;
    }

    private NavOutcome Arrow(Key key, NavDirection direction)
    {
        var focused = Focused();
        // only controls that move something inside themselves get the arrow; anything else — a button
        // on a scrolling page, a text box whose caret would eat it — moves focus, as a remote does
        if (focused is not null && ConsumesArrows(focused) && SendKey(focused, key))
        {
            UpdateHighlight();
            return NavOutcome.Moved;
        }
        return Move(direction);
    }

    /// <summary>Lists, grids, trees, menus, drop-downs, sliders and spinners: the controls an arrow moves inside.</summary>
    private static bool ConsumesArrows(Control focused)
    {
        var depth = 0;
        for (Visual? v = focused; v is not null && depth < 6; v = v.GetVisualParent(), depth++)
        {
            switch (v)
            {
                case ScrollViewer when depth > 0 && v.GetVisualParent() is not (ListBox or DataGrid or TreeView or ComboBox):
                    return false;
                case ListBox or ListBoxItem or DataGrid or TreeView or TreeViewItem or Menu or MenuItem or ComboBox or ComboBoxItem
                    or Slider or NumericUpDown or ButtonSpinner or DataGridRow or DataGridCell:
                    return true;
            }
        }
        return false;
    }

    private NavOutcome Move(NavDirection direction)
    {
        var focused = Focused();
        var root = RootOf(focused);
        var candidates = Candidates(root);
        if (candidates.Count == 0) return NavOutcome.Nothing;
        var boxes = candidates.Select(c => c.Box).ToList();
        int index;
        if (focused is null || BoxOf(focused, root) is not { } from)
        {
            index = SpatialNavigation.First(boxes);
        }
        else
        {
            index = SpatialNavigation.Pick(from, boxes, direction);
        }
        return index >= 0 && FocusOn(candidates[index].Control) ? NavOutcome.Moved : NavOutcome.Nothing;
    }

    private NavOutcome Tab(int step)
    {
        var focused = Focused();
        var root = RootOf(focused);
        var candidates = Candidates(root);
        if (candidates.Count == 0) return NavOutcome.Nothing;
        var order = SpatialNavigation.ReadingOrder(candidates.Select(c => c.Box).ToList());
        var at = focused is null ? -1 : order.ToList().FindIndex(i => ReferenceEquals(candidates[i].Control, focused));
        var next = at < 0 ? (step > 0 ? 0 : order.Count - 1) : ((at + step) % order.Count + order.Count) % order.Count;
        return FocusOn(candidates[order[next]].Control) ? NavOutcome.Moved : NavOutcome.Nothing;
    }

    private NavOutcome Activate()
    {
        var focused = Focused();
        if (focused is null) return Move(NavDirection.Down);
        if (focused is TextBox { IsReadOnly: false } box)
        {
            OnScreenKeyboard.Open(ActiveWindow, box);
            return NavOutcome.Opened;
        }
        if (focused is ComboBox { IsDropDownOpen: false } combo)
        {
            combo.IsDropDownOpen = true;
            return NavOutcome.Opened;
        }
        if (SendKey(focused, Key.Enter)) return NavOutcome.Activated;

        // the standard controls all speak the automation interfaces a screen reader uses
        var peer = ControlAutomationPeer.CreatePeerForElement(focused);
        if (peer.GetProvider<IInvokeProvider>() is { } invoke) { invoke.Invoke(); return NavOutcome.Activated; }
        if (peer.GetProvider<IToggleProvider>() is { } toggle) { toggle.Toggle(); return NavOutcome.Activated; }
        if (peer.GetProvider<ISelectionItemProvider>() is { } item) { item.Select(); return NavOutcome.Activated; }
        if (peer.GetProvider<IExpandCollapseProvider>() is { } expand)
        {
            if (expand.ExpandCollapseState == Avalonia.Automation.ExpandCollapseState.Expanded) expand.Collapse();
            else expand.Expand();
            return NavOutcome.Activated;
        }
        return NavOutcome.Nothing;
    }

    private NavOutcome Back()
    {
        var focused = Focused();
        if (focused is not null && SendKey(focused, Key.Escape)) return NavOutcome.Activated;
        var combo = focused?.FindAncestorOfType<ComboBox>(includeSelf: true);
        if (combo is { IsDropDownOpen: true }) { combo.IsDropDownOpen = false; return NavOutcome.Activated; }
        var window = ActiveWindow;
        if (!ReferenceEquals(window, _main))
        {
            window.Close();
            return NavOutcome.Activated;
        }
        if (_vm.Analytics.MagnifiedPanel is not null)
        {
            _vm.Analytics.MagnifiedPanel = null;
            return NavOutcome.Activated;
        }
        return NavOutcome.Nothing;
    }

    private NavOutcome Erase()
    {
        var focused = Focused();
        if (focused is TextBox { IsReadOnly: false } box)
        {
            var (text, caret) = TextEditing.Backspace(box.Text, box.CaretIndex);
            box.Text = text;
            box.CaretIndex = caret;
            return NavOutcome.Activated;
        }
        return focused is not null && SendKey(focused, Key.Back) ? NavOutcome.Activated : NavOutcome.Nothing;
    }

    private NavOutcome OpenContextMenu()
    {
        Control? start = _cursorVisible ? HitControl(_cursorPos) : Focused();
        for (var c = start; c is not null; c = c.GetVisualParent() as Control)
        {
            if (c.ContextMenu is { } menu)
            {
                menu.Open(c);
                return NavOutcome.Opened;
            }
            if (c.ContextFlyout is { } flyout)
            {
                flyout.ShowAt(c);
                return NavOutcome.Opened;
            }
        }
        return NavOutcome.Nothing;
    }

    private NavOutcome OpenPalette()
    {
        CommandPalette.Open(_main, _vm);
        return NavOutcome.Opened;
    }

    private NavOutcome Workspace(int step)
    {
        var window = ActiveWindow;
        if (ReferenceEquals(window, _main))
        {
            const int count = 5;
            _vm.SelectedWorkspace = ((_vm.SelectedWorkspace + step) % count + count) % count;
            return NavOutcome.Moved;
        }
        // in another window: the tabs nearest the focus, else the next control
        var tabs = Focused()?.FindAncestorOfType<TabControl>(includeSelf: true)
                   ?? window.GetVisualDescendants().OfType<TabControl>().FirstOrDefault(t => t.IsEffectivelyVisible);
        if (tabs is not null && tabs.ItemCount > 0)
        {
            tabs.SelectedIndex = ((tabs.SelectedIndex + step) % tabs.ItemCount + tabs.ItemCount) % tabs.ItemCount;
            return NavOutcome.Moved;
        }
        return Tab(step);
    }

    // ------------------------------------------------------------------ scrolling

    /// <summary>
    /// Scrolls by raising mouse-wheel events where the user is looking — under the cursor when it is
    /// shown, else at the focused control — so whatever scrolls there (a scroll viewer, a data grid,
    /// a chart that zooms on the wheel) answers as it would to a mouse.
    /// </summary>
    public void Scroll(double x, double y, double dt)
    {
        if (x == 0 && y == 0) return;
        // up to twelve wheel notches a second at full deflection
        _wheelX += x * 12 * dt;
        _wheelY += y * 12 * dt;
        var dx = Math.Truncate(_wheelX * 4) / 4;
        var dy = Math.Truncate(_wheelY * 4) / 4;
        if (dx == 0 && dy == 0) return;
        _wheelX -= dx;
        _wheelY -= dy;

        var window = ActiveWindow;
        Point at;
        if (_cursorVisible && ReferenceEquals(_overlayWindow, window)) at = _cursorPos;
        else if (Focused() is { } f && f.GetVisualRoot() == window && BoxOf(f, window) is { } b) at = new Point(b.CenterX, b.CenterY);
        else at = new Point(window.Bounds.Width / 2, window.Bounds.Height / 2);
        var target = HitControl(at, window);
        if (target is null) return;
        var args = new PointerWheelEventArgs(target, _pointer, window, at, Timestamp(), Properties(PointerUpdateKind.Other), Modifiers(false), new Vector(-dx, -dy));
        target.RaiseEvent(args);
    }

    // ------------------------------------------------------------------ cursor

    public void Pointer(GamepadState state, double dt)
    {
        var window = ActiveWindow;
        var finger = state.Finger1.Down ? (state.Finger1.X, state.Finger1.Y) : ((double, double)?)null;
        var clickDown = state.IsDown(PadButton.TouchpadClick);
        var shift = state.IsDown(PadButton.L1);

        if (finger is { } f)
        {
            if (_lastFinger is { } last)
            {
                // the touchpad's width crosses about two thirds of the window; the gain is a trackpad's
                var gain = Math.Max(window.Bounds.Width, 600) * 0.65;
                var dx = (f.Item1 - last.X) * gain;
                var dy = (f.Item2 - last.Y) * gain * 0.6;
                if (!_cursorVisible) ShowCursor(window);
                MoveCursor(window, new Point(_cursorPos.X + dx, _cursorPos.Y + dy), shift);
            }
            _lastFinger = (f.Item1, f.Item2);
            _cursorIdle = 0;
        }
        else
        {
            _lastFinger = null;
            if (_cursorVisible && !_pressed)
            {
                _cursorIdle += dt;
                if (_cursorIdle > 4) HideCursor();
            }
        }

        if (clickDown && !_wasClickDown)
        {
            if (!_cursorVisible) ShowCursor(window);
            Press(window, shift);
        }
        else if (!clickDown && _wasClickDown && _pressed)
        {
            Release(window, shift);
        }
        _wasClickDown = clickDown;
        // focus also moves by mouse, by a dialog closing, by a list scrolling: the frame follows it
        UpdateHighlight();
    }

    private void ShowCursor(Window window)
    {
        if (!ReferenceEquals(_overlayWindow, window)) DetachOverlay();
        var layer = OverlayLayer.GetOverlayLayer(window);
        if (layer is null) return;
        _overlayWindow = window;
        _cursor ??= new ShapePath
        {
            Data = Geometry.Parse("M0,0 L0,18 L5,13.5 L8.5,21 L11.5,19.8 L8,12.5 L14,12.5 Z"),
            Fill = Brushes.White,
            Stroke = new SolidColorBrush(Color.FromRgb(0, 120, 215)),
            StrokeThickness = 1.6,
            IsHitTestVisible = false,
        };
        if (_cursor.Parent is null) layer.Children.Add(_cursor);
        if (_cursorPos.X < 0) _cursorPos = new Point(window.Bounds.Width / 2, window.Bounds.Height / 2);
        _cursor.IsVisible = true;
        _cursorVisible = true;
        Place(_cursor, _cursorPos);
    }

    private void HideCursor()
    {
        if (_cursor is not null) _cursor.IsVisible = false;
        _cursorVisible = false;
    }

    private static void Place(Control c, Point p)
    {
        Canvas.SetLeft(c, p.X);
        Canvas.SetTop(c, p.Y);
    }

    private void MoveCursor(Window window, Point to, bool shift)
    {
        to = new Point(Math.Clamp(to.X, 0, window.Bounds.Width - 2), Math.Clamp(to.Y, 0, window.Bounds.Height - 2));
        if (to == _cursorPos) return;
        _cursorPos = to;
        if (_cursor is not null) Place(_cursor, to);
        var target = _pointer.Captured as Interactive ?? HitControl(to, window);
        if (target is null) return;
        var kind = PointerUpdateKind.Other;
        var args = new PointerEventArgs(InputElement.PointerMovedEvent, target, _pointer, window, to, Timestamp(), Properties(kind), Modifiers(shift));
        target.RaiseEvent(args);
    }

    private void Press(Window window, bool shift)
    {
        var target = HitControl(_cursorPos, window);
        if (target is null) return;
        var now = Timestamp();
        var clicks = now - _lastPressTime < 450 ? 2 : 1;
        _lastPressTime = now;
        _pressed = true;
        // a click also moves focus there, as a mouse click does
        var focusable = target.FindAncestorOfType<Control>(includeSelf: true);
        while (focusable is not null && !focusable.Focusable) focusable = focusable.GetVisualParent() as Control;
        focusable?.Focus(NavigationMethod.Pointer);
        var args = new PointerPressedEventArgs(target, _pointer, window, _cursorPos, now, Properties(PointerUpdateKind.LeftButtonPressed), Modifiers(shift), clicks);
        target.RaiseEvent(args);
    }

    private void Release(Window window, bool shift)
    {
        _pressed = false;
        var target = _pointer.Captured as Interactive ?? HitControl(_cursorPos, window);
        if (target is not null)
        {
            var args = new PointerReleasedEventArgs(target, _pointer, window, _cursorPos, Timestamp(), Properties(PointerUpdateKind.LeftButtonReleased), Modifiers(shift), MouseButton.Left);
            target.RaiseEvent(args);
        }
        _pointer.Capture(null);
        UpdateHighlight();
    }

    private PointerPointProperties Properties(PointerUpdateKind kind)
    {
        var buttons = _pressed || kind == PointerUpdateKind.LeftButtonPressed ? RawInputModifiers.LeftMouseButton : RawInputModifiers.None;
        if (kind == PointerUpdateKind.LeftButtonReleased) buttons = RawInputModifiers.None;
        return new PointerPointProperties(buttons, kind);
    }

    private static KeyModifiers Modifiers(bool shift) => shift ? KeyModifiers.Shift : KeyModifiers.None;

    private static ulong Timestamp() => (ulong)Environment.TickCount64;

    private Control? HitControl(Point at, Window? window = null)
    {
        window ??= ActiveWindow;
        var hit = window.InputHitTest(at) as Visual;
        for (var v = hit; v is not null; v = v.GetVisualParent())
        {
            if (v is Control c && !ReferenceEquals(c, _cursor) && !ReferenceEquals(c, _highlight)) return c;
        }
        return null;
    }

    // ------------------------------------------------------------------ the focus highlight

    public void SetActive(bool active)
    {
        _active = active;
        if (!active)
        {
            HideCursor();
            if (_highlight is not null) _highlight.IsVisible = false;
            return;
        }
        UpdateHighlight();
    }

    /// <summary>A thick accent frame around the control that has focus: on a television, focus is the only cursor there is.</summary>
    public void UpdateHighlight()
    {
        if (!_active) return;
        var window = ActiveWindow;
        var focused = Focused();
        if (focused is null || focused.GetVisualRoot() != window || BoxOf(focused, window) is not { } b)
        {
            if (_highlight is not null) _highlight.IsVisible = false;
            return;
        }
        if (!ReferenceEquals(_overlayWindow, window)) DetachOverlay();
        var layer = OverlayLayer.GetOverlayLayer(window);
        if (layer is null) return;
        _overlayWindow = window;
        _highlight ??= new Border
        {
            BorderBrush = new SolidColorBrush(Color.FromRgb(0, 120, 215)),
            BorderThickness = new Thickness(3),
            CornerRadius = new CornerRadius(6),
            IsHitTestVisible = false,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
        };
        if (_highlight.Parent is null) layer.Children.Add(_highlight);
        _highlight.Width = b.Width + 8;
        _highlight.Height = b.Height + 8;
        Place(_highlight, new Point(b.X - 4, b.Y - 4));
        _highlight.IsVisible = true;
    }

    private void DetachOverlay()
    {
        foreach (var c in new Control?[] { _highlight, _cursor })
        {
            if (c?.Parent is Panel p) p.Children.Remove(c);
        }
        _overlayWindow = null;
        _cursorVisible = false;
    }
}
