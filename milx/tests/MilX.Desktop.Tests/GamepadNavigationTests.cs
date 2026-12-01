using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Avalonia;
using MilX.Desktop.Gamepad;
using MilX.Desktop.Services;
using MilX.Desktop.ViewModels;
using MilX.Desktop.Views;
using Xunit;

namespace MilX.Desktop.Tests;

/// <summary>
/// The controller on the real Analytics screen: the areas the triggers hop between, a D-pad that
/// leaves the table, the menu that reaches every button, and the hints under the window.
/// </summary>
public class GamepadNavigationTests
{
    private static (MainWindowViewModel Vm, MainWindow Window, GamepadNavigator Nav, string Folder) Open()
    {
        var vm = new MainWindowViewModel(new SettingsService(), new NoDialogs(), new NoMessages());
        var folder = ReviewWorkspaceTests.LoadSessionInto(vm.Analytics);
        var window = new MainWindow { DataContext = vm, Width = 1500, Height = 950 };
        window.Show();
        vm.SelectedWorkspace = 1;
        vm.Analytics.SelectedRow = vm.Analytics.IonRows[0];
        vm.Gamepad.IsConnected = true;
        Dispatcher.UIThread.RunJobs();
        vm.Gamepad.EnterNavigation();
        Dispatcher.UIThread.RunJobs();
        return (vm, window, Assert.IsType<GamepadNavigator>(vm.Gamepad.Navigator), folder);
    }

    private static void Close(MainWindow window, string folder)
    {
        window.Close();
        try { Directory.Delete(folder, true); } catch { }
    }

    private static MappedFrame Frame(params GamepadAction[] actions)
    {
        var frame = new MappedFrame();
        frame.Actions.AddRange(actions);
        return frame;
    }

    [AvaloniaFact]
    public void Navigation_starts_on_the_ion_table_and_the_triggers_go_round_every_area()
    {
        var (vm, window, nav, folder) = Open();
        var pt = vm.Gamepad.Language == "pt";
        Assert.Equal(FocusKind.ReviewTable, nav.Context().Kind);

        var seen = new List<string?>();
        for (var i = 0; i < 12; i++)
        {
            Assert.Equal(NavOutcome.Moved, nav.Do(GamepadAction.NextZone));
            seen.Add(nav.Context().Zone);
            if (nav.Context().Kind == FocusKind.ReviewTable) break;
        }
        // all the way round, back where it started, through the places a reviewer needs
        Assert.Equal(FocusKind.ReviewTable, nav.Context().Kind);
        foreach (var area in pt
                     ? new[] { "Veredito", "Integração", "Evidência", "Filtros", "Lote e exportação", "Grade de picos" }
                     : new[] { "Verdict", "Integration", "Evidence", "Filters", "Batch and export", "Peak grid" })
            Assert.Contains(area, seen);
        Assert.Equal(seen.Count, seen.Distinct().Count());

        // and back again the other way lands on the same neighbour
        nav.Do(GamepadAction.NextZone);
        var next = nav.Context().Zone;
        nav.Do(GamepadAction.PreviousZone);
        nav.Do(GamepadAction.NextZone);
        Assert.Equal(next, nav.Context().Zone);
        Close(window, folder);
    }

    [AvaloniaFact]
    public void The_dpad_walks_the_rows_of_the_table_and_leaves_it_sideways()
    {
        var (vm, window, nav, folder) = Open();
        var first = vm.Analytics.SelectedRow;
        Assert.Equal(NavOutcome.Moved, nav.Do(GamepadAction.ArrowDown));
        Assert.NotSame(first, vm.Analytics.SelectedRow);
        Assert.Equal(FocusKind.ReviewTable, nav.Context().Kind);

        // right does not walk the cells: it goes to what is beside the table
        Assert.Equal(NavOutcome.Moved, nav.Do(GamepadAction.ArrowRight));
        Assert.NotEqual(FocusKind.ReviewTable, nav.Context().Kind);
        Close(window, folder);
    }

    [AvaloniaFact]
    public void The_dpad_stays_in_its_area_while_something_lies_that_way()
    {
        var (vm, window, nav, folder) = Open();
        var verdict = vm.Gamepad.Language == "pt" ? "Veredito" : "Verdict";
        for (var i = 0; i < 12 && nav.Context().Zone != verdict; i++) nav.Do(GamepadAction.NextZone);
        Assert.Equal(verdict, nav.Context().Zone);
        // along the row of tag buttons, never out of it
        for (var i = 0; i < 4; i++)
        {
            Assert.Equal(NavOutcome.Moved, nav.Do(GamepadAction.ArrowRight));
            Assert.Equal(verdict, nav.Context().Zone);
        }
        // the comment box spans the panel below the buttons: it is down, not right
        Assert.IsType<Avalonia.Controls.Button>(window.FocusManager?.GetFocusedElement());
        Assert.Equal(NavOutcome.Moved, nav.Do(GamepadAction.ArrowDown));
        Assert.IsType<Avalonia.Controls.TextBox>(window.FocusManager?.GetFocusedElement());
        Assert.Equal(verdict, nav.Context().Zone);
        Close(window, folder);
    }

    [AvaloniaFact]
    public void Cross_on_the_ion_table_starts_the_review_and_the_hints_follow()
    {
        var (vm, window, _, folder) = Open();
        var pt = vm.Gamepad.Language == "pt";
        vm.Gamepad.HandleFrame(Frame(), 0.016);
        Assert.StartsWith(pt ? "NAVEGAÇÃO" : "NAVIGATION", vm.Gamepad.HintTitle);
        Assert.Contains(vm.Gamepad.Hints, h => h.Glyph == "✕" && h.Text == (pt ? "Revisar daqui" : "Review from here"));
        Assert.Contains(vm.Gamepad.Hints, h => h.Glyph == "L2 R2");

        vm.Gamepad.HandleFrame(Frame(GamepadAction.Activate), 0.016);
        Assert.Equal(PadMode.Review, vm.Gamepad.Mode);
        Assert.Equal(pt ? "REVISÃO" : "REVIEW", vm.Gamepad.HintTitle);
        var confirm = ControllerMap.Find(PadButton.Cross, false)!;
        Assert.Contains(vm.Gamepad.Hints, h => h.Glyph == "✕" && h.Text == (pt ? confirm.Pt : confirm.En));

        // holding L1 shows the second layer instead of asking for it to be remembered
        vm.Gamepad.HandleFrame(new MappedFrame { L1Held = true }, 0.016);
        var tag = ControllerMap.Find(PadButton.Cross, true)!;
        Assert.Contains(vm.Gamepad.Hints, h => h.Glyph == "✕" && h.Text == (pt ? tag.Pt : tag.En));
        Close(window, folder);
    }

    [AvaloniaFact]
    public void The_menu_lists_the_areas_and_presses_the_buttons_of_the_screen()
    {
        var (vm, window, nav, folder) = Open();
        var pt = vm.Gamepad.Language == "pt";
        var entries = nav.MenuEntries();

        // every area by name, to jump to
        var goTo = entries.Where(e => e.Section == (pt ? "Ir para" : "Go to")).Select(e => e.Label).ToList();
        Assert.Contains(pt ? "Tabela de íons" : "Ion table", goTo);
        Assert.Contains(pt ? "Integração" : "Integration", goTo);

        // the screen's own buttons, under their area, and the menu bar after them
        var screen = entries.Where(e => e.Section == (pt ? "Nesta tela" : "On this screen")).ToList();
        Assert.Contains(screen, e => e.Label.EndsWith("Process batch", StringComparison.Ordinal));
        Assert.Contains(screen, e => e.Label.EndsWith("Split isomer", StringComparison.Ordinal));
        Assert.Contains(screen, e => e.Label.Contains("Same Y", StringComparison.Ordinal));
        Assert.DoesNotContain(screen, e => string.IsNullOrWhiteSpace(e.Label));
        Assert.Contains(entries, e => e.Section == "Menus" && e.Label.StartsWith("File", StringComparison.Ordinal));

        // running one presses the button
        var before = vm.Analytics.ConfirmedCount;
        screen.First(e => e.Label.EndsWith("Confirm ▸", StringComparison.Ordinal)).Run();
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(before + 1, vm.Analytics.ConfirmedCount);

        // and "go to" hands the controller to navigation, in that area
        vm.Gamepad.EnterReview();
        entries.First(e => e.Section == (pt ? "Ir para" : "Go to") && e.Label == (pt ? "Integração" : "Integration")).Run();
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(PadMode.Navigate, vm.Gamepad.Mode);
        Assert.Equal(pt ? "Integração" : "Integration", nav.Context().Zone);
        Close(window, folder);
    }

    [AvaloniaFact]
    public void Every_workspace_has_named_areas()
    {
        var (vm, window, nav, folder) = Open();
        var pt = vm.Gamepad.Language == "pt";
        var expected = new Dictionary<int, string[]>
        {
            [0] = pt ? new[] { "Exibição", "Amostras e canais", "Traço e canal", "Scan e seleção", "Picos e ferramentas" }
                     : new[] { "Display", "Samples and channels", "Trace and channel", "Scan and selection", "Peaks and tools" },
            [2] = pt ? new[] { "Arquivo do método", "Tipo de dado", "Detecção de picos", "Identificação", "Alinhamento" }
                     : new[] { "Method file", "Data type", "Peak detection", "Identification", "Alignment" },
            [3] = pt ? new[] { "Ações das amostras", "Tabela de amostras" } : new[] { "Sample actions", "Sample table" },
            [4] = pt ? new[] { "Conjunto de dados" } : new[] { "Dataset" },
        };
        foreach (var (workspace, names) in expected)
        {
            vm.SelectedWorkspace = workspace;
            Dispatcher.UIThread.RunJobs();
            var seen = new List<string?>();
            for (var i = 0; i < 30; i++)
            {
                nav.Do(GamepadAction.NextZone);
                var zone = nav.Context().Zone;
                if (seen.Contains(zone)) break;
                seen.Add(zone);
            }
            foreach (var name in names) Assert.Contains(name, seen);
            // nothing a trigger lands on is left without a name
            Assert.DoesNotContain(null, seen);
        }
        Close(window, folder);
    }

    [AvaloniaFact]
    public void The_focus_frame_follows_the_window_and_is_only_there_with_a_controller()
    {
        var (vm, window, nav, folder) = Open();
        Avalonia.Controls.Border Frame() => Avalonia.Controls.Primitives.OverlayLayer.GetOverlayLayer(window)!.Children
            .OfType<Avalonia.Controls.Border>().First(b => b.BorderThickness.Left == 3);
        Avalonia.Rect Around()
        {
            var table = (Avalonia.Controls.Control)window.FocusManager!.GetFocusedElement()!;
            var at = table.TranslatePoint(default, window)!.Value;
            return new Avalonia.Rect(at.X - 4, at.Y - 4, table.Bounds.Width + 8, table.Bounds.Height + 8);
        }
        Avalonia.Rect Drawn() => new(Avalonia.Controls.Canvas.GetLeft(Frame()), Avalonia.Controls.Canvas.GetTop(Frame()), Frame().Width, Frame().Height);
        Assert.True(Frame().IsVisible);
        Assert.Equal(Around(), Drawn());

        // the window changes size with no frame from the controller in between: the frame is still on the table
        var before = Drawn();
        window.Width = 1100;
        window.Height = 700;
        Dispatcher.UIThread.RunJobs();
        Assert.NotEqual(before, Drawn());
        Assert.Equal(Around(), Drawn());

        // unplugged, nothing of the controller's stays on screen
        vm.Gamepad.IsConnected = false;
        Assert.False(Frame().IsVisible);
        Close(window, folder);
    }

    private sealed class NoDialogs : IFileDialogService
    {
        public Task<IReadOnlyList<string>> PickFilesAsync(string title, IReadOnlyList<string> patterns, bool allowMultiple, string? startFolder = null)
            => Task.FromResult<IReadOnlyList<string>>(Array.Empty<string>());
        public Task<string?> PickFolderAsync(string title, string? startFolder = null) => Task.FromResult<string?>(null);
        public Task<string?> SaveFileAsync(string title, string suggestedName, string extension, string? startFolder = null) => Task.FromResult<string?>(null);
    }

    private sealed class NoMessages : IMessageService
    {
        public Task<DiscardChoice> ConfirmDiscardAsync(string question) => Task.FromResult(DiscardChoice.Discard);
        public Task ShowErrorAsync(string title, string message) => Task.CompletedTask;
        public Task<bool> ConfirmAsync(string title, string message, string okLabel = "OK") => Task.FromResult(true);
    }

    [AvaloniaFact]
    public void A_table_that_can_be_edited_is_walked_cell_by_cell_and_Cross_acts_on_the_cell()
    {
        var (vm, window, nav, folder) = Open();
        vm.Samples.Samples.Add(new InputFileViewModel(Path.Combine(folder, "a.mzML"), 1, default));
        vm.Samples.Samples.Add(new InputFileViewModel(Path.Combine(folder, "b.mzML"), 2, default));
        vm.SelectedWorkspace = 3;
        Dispatcher.UIThread.RunJobs();
        var grid = window.GetVisualDescendants().OfType<Avalonia.Controls.DataGrid>().First(g => g.IsEffectivelyVisible && !g.IsReadOnly);
        grid.Focus();
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(FocusKind.Cell, nav.Context().Kind);

        // right walks the columns; the second one is the "Use" tick, which Cross flips
        Assert.Equal(NavOutcome.Moved, nav.Do(GamepadAction.ArrowRight));
        Assert.Equal("Use", grid.CurrentColumn?.Header as string);
        var first = vm.Samples.Samples[0];
        Assert.True(first.Included);
        Assert.Equal(NavOutcome.Activated, nav.Do(GamepadAction.Activate));
        Assert.False(first.Included);

        // down keeps the column and changes the row
        Assert.Equal(NavOutcome.Moved, nav.Do(GamepadAction.ArrowDown));
        Assert.Same(vm.Samples.Samples[1], grid.SelectedItem);
        Assert.Equal("Use", grid.CurrentColumn?.Header as string);

        // a cell of text is written through the row's own property, and a word in a number column is not
        Assert.True(GamepadNavigator.WriteCell(first, typeof(InputFileViewModel).GetProperty(nameof(InputFileViewModel.Class))!, "QC", "1"));
        Assert.Equal("QC", first.Class);
        Assert.False(GamepadNavigator.WriteCell(first, typeof(InputFileViewModel).GetProperty(nameof(InputFileViewModel.Batch))!, "two", "1"));
        Assert.True(GamepadNavigator.WriteCell(first, typeof(InputFileViewModel).GetProperty(nameof(InputFileViewModel.Dilution))!, "2,5", "1"));
        Assert.Equal(2.5, first.Dilution);
        Close(window, folder);
    }

    [AvaloniaFact]
    public void A_number_box_is_changed_with_the_dpad_only_after_Cross()
    {
        var (vm, window, nav, folder) = Open();
        vm.SelectedWorkspace = 2;
        Dispatcher.UIThread.RunJobs();
        var box = window.GetVisualDescendants().OfType<Avalonia.Controls.NumericUpDown>().First(n => n.IsEffectivelyVisible && n.IsEffectivelyEnabled && n.Value is not null);
        (box.GetVisualDescendants().OfType<Avalonia.Controls.TextBox>().FirstOrDefault() ?? (Avalonia.Input.InputElement)box).Focus();
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(FocusKind.Number, nav.Context().Kind);
        var value = box.Value!.Value;

        Assert.Equal(NavOutcome.Opened, nav.Do(GamepadAction.Activate));
        Assert.Equal(FocusKind.Adjusting, nav.Context().Kind);
        var up = nav.Do(GamepadAction.ArrowUp);
        var after = box.Value!.Value;
        Assert.True(up == NavOutcome.Moved ? after == value + box.Increment : after == value);
        nav.Do(GamepadAction.ArrowDown);
        nav.Do(GamepadAction.ArrowDown);
        Assert.True(box.Value!.Value <= value);

        // Circle is done: the D-pad moves focus again and the value stays
        var kept = box.Value!.Value;
        Assert.Equal(NavOutcome.Activated, nav.Do(GamepadAction.Back));
        Assert.Equal(FocusKind.Number, nav.Context().Kind);
        nav.Do(GamepadAction.ArrowDown);
        Assert.Equal(kept, box.Value!.Value);
        Close(window, folder);
    }

    [AvaloniaFact]
    public void A_tree_is_walked_line_by_line_and_Cross_opens_a_line()
    {
        var (vm, window, nav, folder) = Open();
        var file = new ExplorerNode("file.wiff");
        file.Children.Add(new ExplorerNode("sample 1"));
        file.Children.Add(new ExplorerNode("sample 2"));
        vm.Explorer.Tree.Add(file);
        vm.Explorer.Tree.Add(new ExplorerNode("other.wiff"));
        vm.SelectedWorkspace = 0;
        Dispatcher.UIThread.RunJobs();
        var tree = window.GetVisualDescendants().OfType<Avalonia.Controls.TreeView>().First(t => t.IsEffectivelyVisible);
        var top = Assert.IsType<Avalonia.Controls.TreeViewItem>(tree.ContainerFromIndex(0));
        top.Focus();
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(FocusKind.Tree, nav.Context().Kind);

        // right opens it, down goes to its first child and not past it to the next file
        Assert.Equal(NavOutcome.Moved, nav.Do(GamepadAction.ArrowRight));
        Assert.True(file.IsExpanded);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(NavOutcome.Moved, nav.Do(GamepadAction.ArrowDown));
        var focused = Assert.IsType<Avalonia.Controls.TreeViewItem>(window.FocusManager!.GetFocusedElement());
        Assert.Same(file.Children[0], focused.DataContext);

        // left on a child goes up to its parent, left again closes it
        Assert.Equal(NavOutcome.Moved, nav.Do(GamepadAction.ArrowLeft));
        Assert.Same(top, window.FocusManager!.GetFocusedElement());
        Assert.Equal(NavOutcome.Moved, nav.Do(GamepadAction.ArrowLeft));
        Assert.False(file.IsExpanded);
        Assert.Equal(NavOutcome.Activated, nav.Do(GamepadAction.Activate));
        Assert.True(file.IsExpanded);
        Close(window, folder);
    }
}
