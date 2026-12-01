using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MilX.Desktop.Controls;
using MilX.Desktop.Gamepad;
using MilX.Desktop.ViewModels;
using ShapePath = Avalonia.Controls.Shapes.Path;

namespace MilX.Desktop.Views;

/// <summary>
/// The whole application from the controller, without a mouse or a keyboard.
///
/// The screen is read as a console interface reads one: a handful of named <b>areas</b> (the ion
/// table, the filters, the verdict, the integration strip…), not eighty loose controls. The triggers
/// hop from area to area, each area remembers where focus was, and the D-pad moves inside the area
/// it is in and leaves it only when nothing lies further that way (<see cref="SpatialNavigation"/>
/// decides which control is "that way"). An area is whatever a view marks with <see cref="Pad.Zone"/>,
/// and otherwise every panel and band of the application's own style.
///
/// The D-pad first offers its arrow to the control that has focus — a table moves its selection, a
/// menu its highlight — and moves focus when the control does not use it, or has run out of rows.
/// Cross presses through the same automation interfaces a screen reader uses (invoke, toggle,
/// select, expand), which every standard control implements. Text boxes open an on-screen keyboard.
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
    private Border? _zoneFrame;
    private Border? _zonePill;
    private TextBlock? _zonePillText;
    private double _zoneShown;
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

    private Control? _lastFocused;
    private Control? _contextFor;
    private string _contextLanguage = string.Empty;
    private NavContext _context = NavContext.Empty;
    /// <summary>Where focus was in each area, so coming back lands where one left.</summary>
    private readonly ConditionalWeakTable<Visual, WeakReference<Control>> _remembered = new();

    public GamepadNavigator(MainWindow main, MainWindowViewModel vm)
    {
        _main = main;
        _vm = vm;
        Window.WindowClosedEvent.AddClassHandler<Window>((window, _) => OnWindowClosed(window));
    }

    /// <summary>
    /// A dialog that closes does not always hand the keyboard back to the window under it (macOS
    /// leaves the application with no key window until something is clicked), and with no active
    /// window the controller is ignored. So the window under it is brought forward here, and focus
    /// put back on something that can be seen.
    /// </summary>
    private void OnWindowClosed(Window closed)
    {
        if (ReferenceEquals(closed, _main)) return;
        if (ReferenceEquals(_overlayWindow, closed)) DetachOverlay();
        var under = closed.Owner as Window ?? _main;
        Dispatcher.UIThread.Post(() =>
        {
            if (!_vm.Gamepad.IsConnected) return;
            if (!Windows().Any(w => w.IsActive) && under.IsVisible) under.Activate();
            Dispatcher.UIThread.Post(() =>
            {
                _contextFor = null;
                FocusDefault();
                UpdateHighlight(snap: true);
            }, DispatcherPriority.Background);
        }, DispatcherPriority.Background);
    }

    private string Language => _vm.Gamepad.Language;
    private bool Pt => Language == "pt";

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

    private static Box? BoxOf(Visual c, Visual root)
    {
        var origin = c.TranslatePoint(new Point(0, 0), root);
        if (origin is null) return null;
        return new Box(origin.Value.X, origin.Value.Y, c.Bounds.Width, c.Bounds.Height);
    }

    /// <summary>
    /// The part of a control that is the control to the eye. A tree item's bounds take in all of its
    /// children, so an open sample would be framed with every channel under it and nothing inside
    /// could be told apart: its face is its own line.
    /// </summary>
    private static Visual Face(Control c)
    {
        if (c is not TreeViewItem item) return c;
        foreach (var v in item.GetVisualDescendants())
        {
            if (v is TreeViewItem) break;
            if (v is Control { Name: "PART_LayoutRoot" or "PART_Header" or "PART_HeaderPresenter" } part && ReferenceEquals(part.TemplatedParent, item))
                return part;
        }
        return c;
    }

    /// <summary>What is left of a rectangle once everything that clips the control has cut it.</summary>
    private static Rect Clipped(Visual c, Rect rect, Visual root)
    {
        for (var v = c.GetVisualParent(); v is not null && !ReferenceEquals(v, root); v = v.GetVisualParent())
        {
            if (!v.ClipToBounds && v is not ScrollViewer) continue;
            if (v.TranslatePoint(new Point(0, 0), root) is not { } origin) continue;
            rect = rect.Intersect(new Rect(origin, v.Bounds.Size));
        }
        return rect;
    }

    /// <summary>A control focus can land on, the area it belongs to, and whether it can be seen right now.</summary>
    private sealed record Candidate(Control Control, Box Box, Visual? Zone, bool OnScreen);

    /// <summary>
    /// Every control focus can land on, as the user sees them: tab stops that are visible, enabled,
    /// of some size, and not cut away by anything that clips them. The one exception is what a scroll
    /// viewer has scrolled out of sight while focus is inside that same viewer: those stay reachable,
    /// and moving onto one scrolls it in — which is how a strip wider than the window is walked.
    /// </summary>
    private List<Candidate> Candidates(Visual root, Control? focused)
    {
        var list = new List<Candidate>();
        var rootRect = new Rect(0, 0, root.Bounds.Width, root.Bounds.Height);
        Collect(root, root, rootRect, focused?.FindAncestorOfType<ScrollViewer>(), list);
        return list;
    }

    private void Collect(Visual parent, Visual root, Rect rootRect, ScrollViewer? scrollOfFocus, List<Candidate> list)
    {
        foreach (var child in parent.GetVisualChildren())
        {
            if (!child.IsVisible) continue;
            // a splitter takes keyboard focus, but it is a thing to drag: the touchpad's cursor does that
            if (child is GridSplitter) continue;
            // what sits on a tree item's line (a channel's check box) is pressed through the item: one stop a line
            if (child is Control c && c.Focusable && c.IsEffectivelyEnabled && KeyboardNavigation.GetIsTabStop(c)
                && c.Bounds.Width >= 2 && c.Bounds.Height >= 2 && (c is TreeViewItem || c.FindAncestorOfType<TreeViewItem>() is null)
                && BoxOf(Face(c), root) is { } box)
            {
                var seen = Seen(c, box, root, rootRect, out var scrolledOutOf);
                if (seen || (scrolledOutOf is not null && ReferenceEquals(scrolledOutOf, scrollOfFocus)))
                    list.Add(new Candidate(c, box, ZoneOf(c), seen));
            }
            // a table is one stop: its rows are walked with the arrows, not with focus
            if (child is DataGrid) continue;
            Collect(child, root, rootRect, scrollOfFocus, list);
        }
    }

    /// <summary>
    /// True when enough of the control is inside everything that clips it. When it is not, and what
    /// hides it is a scroll viewer, that viewer is handed back.
    /// </summary>
    private static bool Seen(Control c, Box box, Visual root, Rect rootRect, out ScrollViewer? scrolledOutOf)
    {
        scrolledOutOf = null;
        var full = new Rect(box.X, box.Y, box.Width, box.Height);
        bool Hidden(Rect r) => r.Width < Math.Min(full.Width, 16) * 0.6 || r.Height < Math.Min(full.Height, 16) * 0.6;
        var visible = full.Intersect(rootRect);
        if (Hidden(visible)) return false;
        for (var v = c.GetVisualParent(); v is not null && !ReferenceEquals(v, root); v = v.GetVisualParent())
        {
            if (!v.ClipToBounds && v is not ScrollViewer) continue;
            if (v.TranslatePoint(new Point(0, 0), root) is not { } origin) continue;
            visible = visible.Intersect(new Rect(origin, v.Bounds.Size));
            if (!Hidden(visible)) continue;
            scrolledOutOf = v as ScrollViewer ?? (v is ScrollContentPresenter ? v.FindAncestorOfType<ScrollViewer>() : null);
            return false;
        }
        return true;
    }

    // ------------------------------------------------------------------ areas

    /// <summary>The area a control is in: the nearest ancestor a view named, or the nearest panel or band.</summary>
    private static Visual? ZoneOf(Visual? control)
    {
        for (var v = control; v is not null; v = v.GetVisualParent())
        {
            if (v is Control named && !string.IsNullOrEmpty(Pad.GetZone(named))) return v;
            if (!ReferenceEquals(v, control) && v is Border b && (b.Classes.Contains("panel") || b.Classes.Contains("band"))) return v;
        }
        return null;
    }

    /// <summary>The name a view gave the area; for a panel that gave none, its eyebrow label ("ION TABLE" → "Ion table").</summary>
    private string? ZoneName(Visual? zone)
    {
        if (zone is null) return null;
        if (zone is Control c && Pad.GetZone(c) is { Length: > 0 } name) return Pad.Name(name, Language);
        var eyebrow = zone.GetVisualDescendants().OfType<TextBlock>()
            .FirstOrDefault(t => t.Classes.Contains("eyebrow") && t.IsEffectivelyVisible && !string.IsNullOrWhiteSpace(t.Text))?.Text?.Trim();
        if (!string.IsNullOrEmpty(eyebrow)) return char.ToUpperInvariant(eyebrow[0]) + eyebrow[1..].ToLowerInvariant();
        // a page of a tab control that says nothing of itself is known by its tab
        return (zone.FindAncestorOfType<TabControl>()?.SelectedItem as TabItem)?.Header as string;
    }

    private sealed record Area(Visual? Zone, Box Box, List<Candidate> Members);

    /// <summary>The areas on screen, in reading order.</summary>
    private List<Area> Areas(Visual root, List<Candidate> candidates)
    {
        var areas = new List<Area>();
        foreach (var c in candidates.Where(c => c.OnScreen))
        {
            var area = areas.FirstOrDefault(a => ReferenceEquals(a.Zone, c.Zone));
            if (area is null)
            {
                var box = c.Zone is null ? c.Box : BoxOf(c.Zone, root) ?? c.Box;
                areas.Add(area = new Area(c.Zone, box, new List<Candidate>()));
            }
            area.Members.Add(c);
        }
        var order = SpatialNavigation.ReadingOrder(areas.Select(a => a.Box).ToList());
        return order.Select(i => areas[i]).ToList();
    }

    /// <summary>Where focus lands on entering an area: where it was last time, else its table or list, else its first control.</summary>
    private Control EntryOf(Area area)
    {
        if (area.Zone is not null && _remembered.TryGetValue(area.Zone, out var weak) && weak.TryGetTarget(out var last)
            && area.Members.Any(m => ReferenceEquals(m.Control, last)))
            return last;
        var table = area.Members.FirstOrDefault(m => m.Control is DataGrid);
        if (table is not null) return table.Control;
        return area.Members[SpatialNavigation.First(area.Members.Select(m => m.Box).ToList())].Control;
    }

    private NavOutcome Zone(int step)
    {
        var focused = Focused();
        var root = RootOf(focused);
        var areas = Areas(root, Candidates(root, focused));
        if (areas.Count == 0) return NavOutcome.Nothing;
        if (areas.Count == 1) return Tab(step);
        var zone = ZoneOf(focused);
        var at = focused is null ? -1 : areas.FindIndex(a => ReferenceEquals(a.Zone, zone));
        var next = at < 0 ? (step > 0 ? 0 : areas.Count - 1) : ((at + step) % areas.Count + areas.Count) % areas.Count;
        return FocusOn(EntryOf(areas[next]), frame: true) ? NavOutcome.Moved : NavOutcome.Nothing;
    }

    /// <summary>Moves focus to an area by its element; what the menu's "Go to" entries call.</summary>
    private void GoToZone(Visual zone)
    {
        var window = ActiveWindow;
        var area = Areas(window, Candidates(window, null)).FirstOrDefault(a => ReferenceEquals(a.Zone, zone));
        if (area is not null) FocusOn(EntryOf(area), frame: true);
    }

    /// <summary>Puts focus somewhere sensible when nothing visible has it: the screen's table, else its first control below the menus.</summary>
    private void FocusDefault()
    {
        if (!_active || Focused() is not null) return;
        var window = ActiveWindow;
        var candidates = Candidates(window, null).Where(c => c.OnScreen && !IsChrome(c.Control)).ToList();
        if (candidates.Count == 0) return;
        var pick = candidates.FirstOrDefault(c => c.Control is DataGrid)
                   ?? candidates[SpatialNavigation.First(candidates.Select(c => c.Box).ToList())];
        FocusOn(pick.Control);
    }

    /// <summary>The menu bar and the workspace tabs: reachable, but never where a screen starts.</summary>
    private static bool IsChrome(Control c) =>
        c.FindAncestorOfType<Menu>(includeSelf: true) is not null
        || (c is TabItem && ItemsControl.ItemsControlFromItemContainer(c) is TabControl { Name: "WorkspaceTabs" });

    private bool FocusOn(Control target, bool frame = false)
    {
        var before = Focused();
        // entering a list or a tab strip lands on what is selected in it, not on whatever is nearest
        if (target is ListBoxItem or TabItem && ItemsControl.ItemsControlFromItemContainer(target) is SelectingItemsControl owner
            && (before is null || !ReferenceEquals(ItemsControl.ItemsControlFromItemContainer(before), owner))
            && owner.SelectedIndex >= 0 && owner.ContainerFromIndex(owner.SelectedIndex) is Control { IsEffectivelyVisible: true, Focusable: true } selected)
            target = selected;
        if (!target.Focus(NavigationMethod.Directional)) return false;
        target.BringIntoView();
        var zone = ZoneOf(target);
        if (!ReferenceEquals(zone, ZoneOf(before))) Announce(zone, frame);
        UpdateHighlight();
        return true;
    }

    // ------------------------------------------------------------------ actions

    public NavOutcome Do(GamepadAction action)
    {
        if (_adjusting is not null && Adjust(action) is { } adjusted) return adjusted;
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
            case GamepadAction.PreviousZone: return Zone(-1);
            case GamepadAction.NextZone: return Zone(+1);
            case GamepadAction.Activate: return Activate();
            case GamepadAction.Back: return Back();
            case GamepadAction.Erase: return Erase();
            case GamepadAction.ContextMenu: return OpenContextMenu();
            case GamepadAction.CommandPalette:
            case GamepadAction.OpenMenu: return OpenMenu();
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
        var vertical = direction is NavDirection.Up or NavDirection.Down;
        if (focused is TreeViewItem node && !vertical) return TreeSide(node, direction);
        // a table that can be edited is walked cell by cell; what was open in a cell is put away first
        if (focused?.FindAncestorOfType<DataGrid>(includeSelf: true) is { IsReadOnly: false } editable)
        {
            if (!ReferenceEquals(focused, editable) && focused is ComboBox or ToggleButton or TextBox or Button)
            {
                editable.Focus(NavigationMethod.Directional);
                focused = Focused() ?? editable;
            }
            EnsureCell(editable);
            if (!vertical)
            {
                var column = editable.CurrentColumn;
                SendKey(focused, key);
                if (ReferenceEquals(column, editable.CurrentColumn)) return Move(direction);
                UpdateHighlight();
                return NavOutcome.Moved;
            }
        }
        // only controls that move something inside themselves get the arrow; anything else — a button
        // on a scrolling page, a text box whose caret would eat it — moves focus, as a remote does
        if (focused is not null && UsesArrow(focused, direction))
        {
            var owner = (Control?)focused.FindAncestorOfType<DataGrid>(includeSelf: true)
                        ?? ItemsControl.ItemsControlFromItemContainer(focused) as SelectingItemsControl;
            var before = SelectedIndexOf(owner);
            if (SendKey(focused, key))
            {
                // a table or a list at its last row has nothing more to give: the arrow leaves it
                if (owner is null || before != SelectedIndexOf(owner) || !ReferenceEquals(Focused(), focused))
                {
                    UpdateHighlight();
                    return NavOutcome.Moved;
                }
            }
        }
        return Move(direction);
    }

    private static int SelectedIndexOf(Control? owner) => owner switch
    {
        DataGrid grid => grid.SelectedIndex,
        SelectingItemsControl list => list.SelectedIndex,
        _ => -1,
    };

    /// <summary>
    /// Whether the control moves something inside itself with this arrow. A table uses only up and
    /// down — left and right would walk its cells, which shows nothing and keeps the D-pad from leaving.
    /// A number box and a closed drop-down use none: passing over one must not change its value.
    /// </summary>
    private static bool UsesArrow(Control focused, NavDirection direction)
    {
        var vertical = direction is NavDirection.Up or NavDirection.Down;
        var depth = 0;
        for (Visual? v = focused; v is not null && depth < 6; v = v.GetVisualParent(), depth++)
        {
            switch (v)
            {
                case ScrollViewer when depth > 0 && v.GetVisualParent() is not (ListBox or DataGrid or TreeView or ComboBox):
                    return false;
                case DataGrid or DataGridRow or DataGridCell:
                    return vertical;
                case NumericUpDown or ButtonSpinner:
                    return false;
                case ComboBox combo:
                    return combo.IsDropDownOpen;
                case Slider slider:
                    return vertical == (slider.Orientation == Orientation.Vertical);
                case TreeView or TreeViewItem:
                    // its lines are stops like any other: up and down move focus, and scroll the tree with it
                    return false;
                case ListBox or ListBoxItem or Menu or MenuItem or ComboBoxItem:
                    return true;
            }
        }
        return false;
    }

    private NavOutcome Move(NavDirection direction)
    {
        var focused = Focused();
        var root = RootOf(focused);
        var candidates = Candidates(root, focused);
        if (candidates.Count == 0) return NavOutcome.Nothing;
        if (focused is null || BoxOf(Face(focused), root) is not { } from)
        {
            var seen = candidates.Where(c => c.OnScreen && !IsChrome(c.Control)).ToList();
            if (seen.Count == 0) seen = candidates;
            return FocusOn(seen[SpatialNavigation.First(seen.Select(c => c.Box).ToList())].Control) ? NavOutcome.Moved : NavOutcome.Nothing;
        }
        // inside the area first: the D-pad leaves an area only when nothing in it lies further that way
        var zone = ZoneOf(focused);
        var inside = candidates.Where(c => ReferenceEquals(c.Zone, zone)).ToList();
        var index = SpatialNavigation.Pick(from, inside.Select(c => c.Box).ToList(), direction);
        if (index >= 0) return FocusOn(inside[index].Control) ? NavOutcome.Moved : NavOutcome.Nothing;
        var outside = candidates.Where(c => c.OnScreen && !ReferenceEquals(c.Zone, zone)).ToList();
        index = SpatialNavigation.Pick(from, outside.Select(c => c.Box).ToList(), direction);
        return index >= 0 && FocusOn(outside[index].Control) ? NavOutcome.Moved : NavOutcome.Nothing;
    }

    private NavOutcome Tab(int step)
    {
        var focused = Focused();
        var root = RootOf(focused);
        var candidates = Candidates(root, focused).Where(c => c.OnScreen).ToList();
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
        if (focused.FindAncestorOfType<NumericUpDown>(includeSelf: true) is { IsReadOnly: false } number)
        {
            _adjusting = number;
            _contextFor = null;
            UpdateHighlight(snap: true);
            return NavOutcome.Opened;
        }
        if (focused is TreeViewItem node) return ActivateNode(node);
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
        // Enter in a table would walk down a row: a table that only shows has nothing to press,
        // one that can be edited presses the cell it is on
        if (focused.FindAncestorOfType<DataGrid>(includeSelf: true) is { } grid)
            return grid.IsReadOnly ? NavOutcome.Nothing : ActivateCell(grid);
        if (SendKey(focused, Key.Enter)) return NavOutcome.Activated;
        return Press(focused) ? NavOutcome.Activated : NavOutcome.Nothing;
    }

    // ------------------------------------------------------------------ number boxes

    private NumericUpDown? _adjusting;

    /// <summary>
    /// A number box under Cross: the D-pad changes the value — up and down by one step, right and
    /// left by ten — instead of moving focus, which is why passing over a box never changes it.
    /// Cross again types the number on the keyboard, Circle is done. Anything else ends it and is
    /// then done as usual (null).
    /// </summary>
    private NavOutcome? Adjust(GamepadAction action)
    {
        var box = _adjusting!;
        if (!ReferenceEquals(Focused()?.FindAncestorOfType<NumericUpDown>(includeSelf: true), box))
        {
            EndAdjust();
            return null;
        }
        switch (action)
        {
            case GamepadAction.ArrowUp: case GamepadAction.FocusUp: return Step(box, 1);
            case GamepadAction.ArrowDown: case GamepadAction.FocusDown: return Step(box, -1);
            case GamepadAction.ArrowRight: case GamepadAction.FocusRight: return Step(box, 10);
            case GamepadAction.ArrowLeft: case GamepadAction.FocusLeft: return Step(box, -10);
            case GamepadAction.Back:
                EndAdjust();
                return NavOutcome.Activated;
            case GamepadAction.Activate:
                EndAdjust();
                if (box.GetVisualDescendants().OfType<TextBox>().FirstOrDefault() is not { } text) return NavOutcome.Activated;
                OnScreenKeyboard.Open(ActiveWindow, text);
                return NavOutcome.Opened;
            default:
                EndAdjust();
                return null;
        }
    }

    private void EndAdjust()
    {
        _adjusting = null;
        _contextFor = null;
        UpdateHighlight(snap: true);
    }

    private static NavOutcome Step(NumericUpDown box, int steps)
    {
        var before = box.Value ?? Math.Clamp(0m, box.Minimum, box.Maximum);
        var after = Math.Clamp(before + box.Increment * steps, box.Minimum, box.Maximum);
        if (after == box.Value) return NavOutcome.Nothing;
        box.Value = after;
        return NavOutcome.Moved;
    }

    // ------------------------------------------------------------------ trees

    /// <summary>Right opens a line that has more under it, left closes it or goes up to its parent; past that, focus moves on.</summary>
    private NavOutcome TreeSide(TreeViewItem node, NavDirection direction)
    {
        if (direction == NavDirection.Right)
        {
            if (node.ItemCount == 0 || node.IsExpanded) return Move(direction);
            node.IsExpanded = true;
            return NavOutcome.Moved;
        }
        if (node.ItemCount > 0 && node.IsExpanded)
        {
            node.IsExpanded = false;
            return NavOutcome.Moved;
        }
        if (node.FindAncestorOfType<TreeViewItem>() is { } parent) return FocusOn(parent) ? NavOutcome.Moved : NavOutcome.Nothing;
        return Move(direction);
    }

    /// <summary>Cross on a line of a tree: ticks the box on it when it has one (a channel), else selects it and opens or closes it.</summary>
    private NavOutcome ActivateNode(TreeViewItem node)
    {
        var tick = node.GetVisualDescendants().OfType<ToggleButton>().FirstOrDefault(t =>
            t is CheckBox or RadioButton && t.IsEffectivelyVisible && t.IsEffectivelyEnabled && ReferenceEquals(t.FindAncestorOfType<TreeViewItem>(), node));
        if (tick is not null)
        {
            Press(tick);
            return NavOutcome.Activated;
        }
        if (node.FindAncestorOfType<TreeView>() is { } tree && node.DataContext is { } item) tree.SelectedItem = item;
        if (node.ItemCount > 0) node.IsExpanded = !node.IsExpanded;
        return NavOutcome.Activated;
    }

    // ------------------------------------------------------------------ cells of a table that can be edited

    /// <summary>A table entered with nothing current starts on its first row and first column.</summary>
    private static void EnsureCell(DataGrid grid)
    {
        try
        {
            if (grid.SelectedItem is null && grid.ItemsSource is System.Collections.IEnumerable rows && rows.Cast<object>().Any()) grid.SelectedIndex = 0;
            if (grid.CurrentColumn is null && grid.SelectedItem is not null
                && grid.Columns.Where(c => c.IsVisible).OrderBy(c => c.DisplayIndex).FirstOrDefault() is { } first)
                grid.CurrentColumn = first;
        }
        catch (Exception)
        {
            // no current row yet: the table is then walked by rows only
        }
    }

    /// <summary>The cell the table is on, when it is on screen.</summary>
    private static DataGridCell? CurrentCell(DataGrid grid)
    {
        if (grid.IsReadOnly || grid.CurrentColumn is not { } column || grid.SelectedItem is not { } item) return null;
        try { return column.GetCellContent(item)?.FindAncestorOfType<DataGridCell>(); }
        catch (Exception) { return null; }
    }

    /// <summary>
    /// Cross on a cell: a drop-down in it opens, a check box flips, and a cell of text is typed on the
    /// on-screen keyboard and written to the row when the keyboard is closed with Done.
    /// </summary>
    private NavOutcome ActivateCell(DataGrid grid)
    {
        EnsureCell(grid);
        if (grid.CurrentColumn is not { } column || grid.SelectedItem is not { } item) return NavOutcome.Nothing;
        Control? content;
        try { content = column.GetCellContent(item); }
        catch (Exception) { content = null; }
        var inner = content?.GetSelfAndVisualDescendants().OfType<Control>()
            .FirstOrDefault(c => c is ComboBox or ToggleButton or Button or TextBox && c.IsEffectivelyEnabled && c.IsEffectivelyVisible);
        switch (inner)
        {
            case ComboBox combo:
                combo.Focus(NavigationMethod.Directional);
                combo.IsDropDownOpen = true;
                return NavOutcome.Opened;
            case TextBox { IsReadOnly: false } text:
                OnScreenKeyboard.Open(ActiveWindow, text);
                return NavOutcome.Opened;
            case ToggleButton or Button:
                Press(inner);
                return NavOutcome.Activated;
        }
        if (column.IsReadOnly || column is not DataGridBoundColumn { Binding: Avalonia.Data.Binding { Path: { Length: > 0 } path } }) return NavOutcome.Nothing;
        var property = item.GetType().GetProperty(path);
        if (property is null || !property.CanWrite) return NavOutcome.Nothing;
        var was = Convert.ToString(property.GetValue(item), System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty;
        // typed on a box of its own, not the table's editor: the table drops its editor when the keyboard takes the focus
        var scratch = new TextBox { Text = was };
        var keyboard = OnScreenKeyboard.Open(ActiveWindow, scratch);
        keyboard.Closed += (_, _) =>
        {
            WriteCell(item, property, scratch.Text ?? string.Empty, was);
            grid.Focus(NavigationMethod.Directional);
            UpdateHighlight(snap: true);
        };
        return NavOutcome.Opened;
    }

    /// <summary>Writes what was typed to the row; text that is not a value of the column's type (a word in a number column) changes nothing.</summary>
    public static bool WriteCell(object item, System.Reflection.PropertyInfo property, string text, string was)
    {
        if (text == was) return false;
        try
        {
            var type = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
            var value = type == typeof(string) ? text
                : text.Trim().Length == 0 && Nullable.GetUnderlyingType(property.PropertyType) is not null ? null
                : System.ComponentModel.TypeDescriptor.GetConverter(type).ConvertFromInvariantString(text.Trim().Replace(',', '.'));
            property.SetValue(item, value);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>Presses a control through the automation interfaces a screen reader uses, which the standard controls all speak.</summary>
    private static bool Press(Control control)
    {
        var peer = ControlAutomationPeer.CreatePeerForElement(control);
        if (peer.GetProvider<IInvokeProvider>() is { } invoke) { invoke.Invoke(); return true; }
        if (peer.GetProvider<IToggleProvider>() is { } toggle) { toggle.Toggle(); return true; }
        if (peer.GetProvider<ISelectionItemProvider>() is { } item) { item.Select(); return true; }
        if (peer.GetProvider<IExpandCollapseProvider>() is { } expand)
        {
            if (expand.ExpandCollapseState == Avalonia.Automation.ExpandCollapseState.Expanded) expand.Collapse();
            else expand.Expand();
            return true;
        }
        return false;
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

    private NavOutcome Workspace(int step)
    {
        var window = ActiveWindow;
        if (window is PadMenu menu)
        {
            menu.JumpSection(step);
            return NavOutcome.Moved;
        }
        if (ReferenceEquals(window, _main))
        {
            const int count = 5;
            _vm.SelectedWorkspace = ((_vm.SelectedWorkspace + step) % count + count) % count;
            // focus was in the workspace that has just gone: once the new one is laid out, start in it
            Dispatcher.UIThread.Post(FocusDefault, DispatcherPriority.Background);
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

    // ------------------------------------------------------------------ the menu

    /// <summary>
    /// Options: everything that can be done from here in one list — start or leave the review, jump to
    /// an area, press any button of the screen, change workspace, the controller's own switches, and
    /// the menu bar. Read off the window as it is, so it cannot list what is not there.
    /// </summary>
    private NavOutcome OpenMenu()
    {
        if (Windows().OfType<PadMenu>().FirstOrDefault() is { } open)
        {
            open.Close();
            return NavOutcome.Activated;
        }
        var front = ActiveWindow;
        if (front is not MainWindow && front is not IonTableWindow && front is not ControllerWindow) return NavOutcome.Nothing;
        PadMenu.Open(_main, MenuEntries(), Language);
        return NavOutcome.Opened;
    }

    /// <summary>Runs once the menu has closed and the main window is in front again, where focus can be moved.</summary>
    private Action Later(Action act) => () =>
    {
        _main.Activate();
        Dispatcher.UIThread.Post(act, DispatcherPriority.Background);
    };

    public List<PadMenuEntry> MenuEntries()
    {
        var pad = _vm.Gamepad;
        var entries = new List<PadMenuEntry>();
        var here = Pt ? "Agora" : "Now";
        if (_vm.Analytics.HasResults)
        {
            if (pad.Mode == PadMode.Review)
                entries.Add(new PadMenuEntry(here, Pt ? "Navegar pela tela (sair da revisão)" : "Move around the screen (leave the review)", true, Later(pad.EnterNavigation)));
            else
                entries.Add(new PadMenuEntry(here, Pt ? "Revisar as features" : "Review the features", true, Later(pad.EnterReview)));
        }
        if (_vm.SelectedWorkspace == 1 && _vm.Analytics.HasResults)
        {
            var a = _vm.Analytics;
            entries.Add(new PadMenuEntry(here, Pt ? "Salvar a revisão" : "Save the review", a.CurationDirty || a.PeaksEdited, () => a.SaveCurationCommand.Execute(null)));
            entries.Add(new PadMenuEntry(here, Pt ? "Próxima não revisada" : "Next unreviewed", !a.AllShownReviewed, () => a.NextUnreviewedCommand.Execute(null)));
        }

        var candidates = Candidates(_main, null);
        var goTo = Pt ? "Ir para" : "Go to";
        foreach (var area in Areas(_main, candidates))
        {
            if (area.Zone is not { } zone || ZoneName(zone) is not { } name) continue;
            if (area.Members.All(m => IsChrome(m.Control))) continue;
            entries.Add(new PadMenuEntry(goTo, name, true, Later(() =>
            {
                pad.EnterNavigation();
                GoToZone(zone);
            })));
        }

        entries.AddRange(ScreenEntries());

        var workspaces = new[] { "Explorer", "Analytics", "Method", "Samples", "Statistics" };
        for (var i = 0; i < workspaces.Length; i++)
        {
            var index = i;
            entries.Add(new PadMenuEntry("Workspaces", workspaces[i] + (i == _vm.SelectedWorkspace ? "  ●" : string.Empty), i != _vm.SelectedWorkspace, Later(() =>
            {
                _vm.SelectedWorkspace = index;
                Dispatcher.UIThread.Post(FocusDefault, DispatcherPriority.Background);
            })));
        }

        var controller = Pt ? "Controle" : "Controller";
        entries.Add(new PadMenuEntry(controller, Pt ? "Mapa dos botões" : "Button map", true, () => pad.ToggleWindow?.Invoke()));
        entries.Add(new PadMenuEntry(controller, pad.HapticsEnabled ? (Pt ? "Desligar a vibração" : "Turn vibration off") : (Pt ? "Ligar a vibração" : "Turn vibration on"), true,
            () => pad.HapticsEnabled = !pad.HapticsEnabled));

        entries.AddRange(PadMenu.MenuBar(_main, _vm, Pt ? "Menus" : "Menus"));
        return entries;
    }

    /// <summary>
    /// Every button, switch and field of the screen as a menu entry, under its area's name: the
    /// buttons are pressed from the menu, the fields are jumped to. Template parts (a scroll bar's
    /// arrows, a spinner's) are not the screen's own controls and are left out.
    /// </summary>
    private List<PadMenuEntry> ScreenEntries()
    {
        var section = Pt ? "Nesta tela" : "On this screen";
        var entries = new List<PadMenuEntry>();
        void Walk(Visual parent)
        {
            foreach (var child in parent.GetVisualChildren())
            {
                if (!child.IsVisible || child is Menu or DataGrid or GamepadHintBar) continue;
                if (child is Control { Focusable: true, TemplatedParent: null } c && KeyboardNavigation.GetIsTabStop(c))
                {
                    var area = ZoneName(ZoneOf(c));
                    string Named(string label) => area is null ? label : $"{area}  ·  {label}";
                    switch (c)
                    {
                        case ToggleButton toggle when LabelOf(toggle) is { } label:
                            entries.Add(new PadMenuEntry(section, Named((toggle.IsChecked == true ? "☑ " : "☐ ") + label), c.IsEffectivelyEnabled, () => Press(toggle)));
                            continue;
                        case Button button when LabelOf(button) is { } label:
                            entries.Add(new PadMenuEntry(section, Named(label), c.IsEffectivelyEnabled, () => Press(button)));
                            continue;
                        case TextBox or ComboBox or NumericUpDown when FieldLabel(c) is { } label:
                            entries.Add(new PadMenuEntry(section, Named("→ " + label), c.IsEffectivelyEnabled, Later(() =>
                            {
                                _vm.Gamepad.EnterNavigation();
                                FocusOn(c, frame: true);
                            })));
                            continue;
                    }
                }
                if (child is TabControl { Name: "WorkspaceTabs" }) continue;
                Walk(child);
            }
        }
        Walk(_main);
        return entries;
    }

    /// <summary>What a button says: its text, or for a one-glyph button (▲ ▼ ◀ ▶) the start of its tooltip.</summary>
    private static string? LabelOf(Button button)
    {
        var text = button.Content as string
                   ?? (button.Content as Visual)?.GetSelfAndVisualDescendants().OfType<TextBlock>().FirstOrDefault()?.Text
                   ?? (button.Content as Panel)?.Children.OfType<TextBlock>().FirstOrDefault()?.Text;
        text = text?.Trim();
        if (!string.IsNullOrEmpty(text) && text.Length > 2) return text;
        var tip = Short(ToolTip.GetTip(button) as string);
        return tip ?? (string.IsNullOrEmpty(text) ? null : text);
    }

    /// <summary>What a field is for: the label before it and its watermark, else the start of its tooltip.</summary>
    private static string? FieldLabel(Control field)
    {
        var parts = new List<string>();
        if (field.GetVisualParent() is Panel panel)
        {
            var at = panel.Children.IndexOf(field);
            for (var i = at - 1; i >= 0 && i >= at - 3; i--)
            {
                if (panel.Children[i] is TextBlock { Text: { Length: > 0 } t } block && (block.Classes.Contains("label") || block.Classes.Contains("eyebrow")))
                {
                    parts.Add(t.Trim());
                    break;
                }
                if (panel.Children[i] is not TextBox) break;
            }
        }
        if (field is TextBox { Watermark: { Length: > 0 } watermark }) parts.Add(watermark.TrimEnd('…'));
        if (parts.Count > 0) return string.Join(" ", parts);
        return Short(ToolTip.GetTip(field) as string);
    }

    private static string? Short(string? tip)
    {
        if (string.IsNullOrWhiteSpace(tip)) return null;
        var end = tip.IndexOfAny(new[] { '(', ':', '.', '—' });
        var text = (end > 3 ? tip[..end] : tip).Trim();
        return text.Length > 56 ? text[..55].TrimEnd() + "…" : text;
    }

    // ------------------------------------------------------------------ what has focus, for the hints

    public NavContext Context()
    {
        var focused = Focused();
        if (ReferenceEquals(focused, _contextFor) && _contextLanguage == Language && focused is not null) return _context;
        _contextFor = focused;
        _contextLanguage = Language;
        var dialog = ActiveWindow is not MainWindow;
        if (focused is null) return _context = new NavContext(FocusKind.None, null, dialog);
        FocusKind kind;
        if (focused.FindAncestorOfType<NumericUpDown>(includeSelf: true) is { } number)
            kind = ReferenceEquals(number, _adjusting) ? FocusKind.Adjusting : FocusKind.Number;
        else if (focused.FindAncestorOfType<DataGrid>(includeSelf: true) is { } grid)
            kind = grid.Name == "IonTable" ? FocusKind.ReviewTable : grid.IsReadOnly ? FocusKind.List : FocusKind.Cell;
        else if (focused is TreeViewItem) kind = FocusKind.Tree;
        else if (focused is TextBox { IsReadOnly: false }) kind = FocusKind.Text;
        else if (focused is ComboBox) kind = FocusKind.Choice;
        else if (focused is ListBoxItem or TreeViewItem or MenuItem or ComboBoxItem) kind = FocusKind.List;
        else if (focused is TabItem) kind = FocusKind.Tab;
        else if (focused is ToggleButton) kind = FocusKind.Toggle;
        else if (focused is Button) kind = FocusKind.Button;
        else if (focused is Slider) kind = FocusKind.Slider;
        else if (focused is ChartBase) kind = FocusKind.Chart;
        else kind = FocusKind.Other;
        return _context = new NavContext(kind, ZoneName(ZoneOf(focused)), dialog);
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
        TickZone(dt);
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
            ZIndex = 4,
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
            HideZone();
            return;
        }
        UpdateHighlight();
        // navigation that starts with focus nowhere would start with nothing to see
        Dispatcher.UIThread.Post(FocusDefault, DispatcherPriority.Background);
    }

    private IBrush Accent(Window window) =>
        window.TryFindResource("OdAccent", window.ActualThemeVariant, out var found) && found is IBrush brush
            ? brush
            : new SolidColorBrush(Color.FromRgb(0x4f, 0x8f, 0xe8));

    private static Transitions Glide(params AvaloniaProperty[] properties)
    {
        var transitions = new Transitions();
        foreach (var p in properties)
            transitions.Add(new DoubleTransition { Property = p, Duration = TimeSpan.FromMilliseconds(110), Easing = new CubicEaseOut() });
        return transitions;
    }

    /// <summary>What the frame is drawn around: a table as a whole, a number box rather than the text box inside it.</summary>
    private static Visual HighlightTarget(Control focused)
    {
        if (focused.FindAncestorOfType<DataGrid>(includeSelf: true) is { } grid) return (Visual?)CurrentCell(grid) ?? grid;
        return focused.FindAncestorOfType<NumericUpDown>() ?? Face(focused);
    }

    /// <summary>
    /// A thick accent frame around the control that has focus: on a television, focus is the only
    /// cursor there is. It glides from one control to the next rather than jumping, so the eye
    /// follows where it went.
    /// </summary>
    public void UpdateHighlight() => UpdateHighlight(false);

    private void UpdateHighlight(bool snap)
    {
        if (!_active) return;
        var window = ActiveWindow;
        var focused = Focused();
        if (!ReferenceEquals(focused, _lastFocused))
        {
            _lastFocused = focused;
            if (focused is not null && ZoneOf(focused) is { } zone)
            {
                _remembered.Remove(zone);
                _remembered.Add(zone, new WeakReference<Control>(focused));
            }
        }
        if (_adjusting is not null && !ReferenceEquals(focused?.FindAncestorOfType<NumericUpDown>(includeSelf: true), _adjusting))
        {
            _adjusting = null;
            _contextFor = null;
        }
        var face = focused is null ? null : HighlightTarget(focused);
        // framed as far as it can be seen: a line wider than its panel is not framed across the next panel
        var seen = face is not null && focused!.GetVisualRoot() == window && BoxOf(face, window) is { } whole
            ? Clipped(face, new Rect(whole.X, whole.Y, whole.Width, whole.Height), window).Intersect(new Rect(window.Bounds.Size))
            : default;
        if (seen.Width < 2 || seen.Height < 2)
        {
            if (_highlight is not null) _highlight.IsVisible = false;
            return;
        }
        var b = new Box(seen.X, seen.Y, seen.Width, seen.Height);
        if (!ReferenceEquals(_overlayWindow, window)) DetachOverlay();
        var layer = OverlayLayer.GetOverlayLayer(window);
        if (layer is null) return;
        _overlayWindow = window;
        Follow(window);
        _highlight ??= new Border
        {
            BorderThickness = new Thickness(3),
            CornerRadius = new CornerRadius(7),
            IsHitTestVisible = false,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            ZIndex = 1,
        };
        var appearing = !_highlight.IsVisible || _highlight.Parent is null;
        if (_highlight.Parent is null)
        {
            var accent = Accent(window);
            _highlight.BorderBrush = accent;
            var glow = accent is ISolidColorBrush solid ? solid.Color : Color.FromRgb(0x4f, 0x8f, 0xe8);
            _highlight.BoxShadow = new BoxShadows(new BoxShadow { Blur = 14, Color = Color.FromArgb(150, glow.R, glow.G, glow.B) });
            layer.Children.Add(_highlight);
        }
        // a number box being changed is filled, so that it is plain the D-pad now belongs to it
        var adjusting = _adjusting is not null;
        if (adjusting != _shownAdjusting || _highlight.Background is null)
        {
            _shownAdjusting = adjusting;
            var tint = _highlight.BorderBrush is ISolidColorBrush s ? s.Color : Color.FromRgb(0x4f, 0x8f, 0xe8);
            _highlight.Background = new SolidColorBrush(Color.FromArgb((byte)(adjusting ? 56 : 0), tint.R, tint.G, tint.B));
        }
        // appearing, or following the layout, it is simply there; moving between controls, it glides
        var target = new Rect(b.X - 4, b.Y - 4, b.Width + 8, b.Height + 8);
        if (!appearing && target == _placed) return;
        _placed = target;
        _placing = true;
        _highlight.Transitions = appearing || snap ? null : _glide ??= Glide(Canvas.LeftProperty, Canvas.TopProperty, Layoutable.WidthProperty, Layoutable.HeightProperty);
        _highlight.Width = b.Width + 8;
        _highlight.Height = b.Height + 8;
        Place(_highlight, new Point(b.X - 4, b.Y - 4));
        _highlight.IsVisible = true;
        _placing = false;
    }

    private Transitions? _glide;
    private Rect _placed;
    private bool _shownAdjusting;

    /// <summary>
    /// Names the area focus has just entered, beside it, for a moment; a hop by trigger also outlines
    /// the area, because the hop can cross the whole screen.
    /// </summary>
    private void Announce(Visual? zone, bool frame)
    {
        if (!_active || zone is null) return;
        var window = ActiveWindow;
        if (zone.GetVisualRoot() != window || BoxOf(zone, window) is null) return;
        if (!ReferenceEquals(_overlayWindow, window)) DetachOverlay();
        var layer = OverlayLayer.GetOverlayLayer(window);
        if (layer is null) return;
        _overlayWindow = window;
        Follow(window);
        _announced = zone;
        var accent = Accent(window);
        var name = ZoneName(zone);

        _zoneFrame ??= new Border
        {
            BorderThickness = new Thickness(1.5),
            CornerRadius = new CornerRadius(9),
            IsHitTestVisible = false,
            Opacity = 0.7,
            ZIndex = 0,
        };
        if (_zoneFrame.Parent is null) layer.Children.Add(_zoneFrame);
        _zoneFrame.BorderBrush = accent;
        _zoneFrame.IsVisible = frame;

        if (_zonePill is null)
        {
            _zonePillText = new TextBlock { FontSize = 12, FontWeight = FontWeight.SemiBold, Foreground = Brushes.White };
            _zonePill = new Border
            {
                Child = _zonePillText,
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(10, 3),
                IsHitTestVisible = false,
                // over the focus frame and the outline: both run along the area's top edge, through the name
                ZIndex = 3,
            };
        }
        if (_zonePill.Parent is null) layer.Children.Add(_zonePill);
        _zonePill.Background = accent;
        _zonePillText!.Text = name;
        _zonePill.IsVisible = !string.IsNullOrEmpty(name);
        PlaceZone();
        _zoneShown = 1.3;
        // on a clock of its own: the controller may send no more frames (unplugged, another application in front)
        _zoneTimer ??= new DispatcherTimer(TimeSpan.FromSeconds(1.3), DispatcherPriority.Background, (_, _) => HideZone());
        _zoneTimer.Stop();
        _zoneTimer.Start();
    }

    /// <summary>Takes the area's name away again once it has been read.</summary>
    private void TickZone(double dt)
    {
        if (_zoneShown <= 0) return;
        _zoneShown -= dt;
        if (_zoneShown > 0) return;
        HideZone();
    }

    /// <summary>
    /// The frame is placed in window coordinates, so anything that moves the control under it — the
    /// window resized, a splitter dragged, a list scrolled — has to move the frame as well, at once
    /// and whether or not the controller is sending frames.
    /// </summary>
    private void Follow(Window window)
    {
        if (ReferenceEquals(_followed, window)) return;
        if (_followed is not null) _followed.LayoutUpdated -= OnLayoutUpdated;
        _followed = window;
        window.LayoutUpdated += OnLayoutUpdated;
    }

    private Window? _followed;
    private bool _placing;

    private void OnLayoutUpdated(object? sender, EventArgs e)
    {
        if (!_active || _placing) return;
        if (_highlight is { IsVisible: true }) UpdateHighlight(snap: true);
        if (_zoneFrame is { IsVisible: true } || _zonePill is { IsVisible: true }) PlaceZone();
    }

    private Visual? _announced;

    /// <summary>Puts the area's outline and name where the area is now, inside the window.</summary>
    private void PlaceZone()
    {
        if (_overlayWindow is not { } window || _announced is not { } zone || zone.GetVisualRoot() != window || BoxOf(zone, window) is not { } b)
        {
            HideZone();
            return;
        }
        _placing = true;
        if (_zoneFrame is not null)
        {
            // an area wider than the window (a strip that scrolls) is outlined as far as it can be seen
            var left = Math.Max(2, b.X - 2);
            var top = Math.Max(2, b.Y - 2);
            _zoneFrame.Width = Math.Max(0, Math.Min(b.Right + 2, window.Bounds.Width - 2) - left);
            _zoneFrame.Height = Math.Max(0, Math.Min(b.Bottom + 2, window.Bounds.Height - 2) - top);
            Place(_zoneFrame, new Point(left, top));
        }
        // on the area's top edge, where it covers none of the area's own controls; it is drawn over the frames
        if (_zonePill is not null) Place(_zonePill, new Point(Math.Max(4, b.X + 10), Math.Max(4, b.Y - 11)));
        _placing = false;
    }

    private void HideZone()
    {
        _zoneTimer?.Stop();
        _zoneShown = 0;
        if (_zoneFrame is not null) _zoneFrame.IsVisible = false;
        if (_zonePill is not null) _zonePill.IsVisible = false;
    }

    private DispatcherTimer? _zoneTimer;

    private void DetachOverlay()
    {
        foreach (var c in new Control?[] { _highlight, _cursor, _zoneFrame, _zonePill })
        {
            if (c?.Parent is Panel p) p.Children.Remove(c);
        }
        _overlayWindow = null;
        _cursorVisible = false;
    }
}
