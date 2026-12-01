using Avalonia.Headless.XUnit;
using MilX.Desktop.Gamepad;
using MilX.Desktop.Services;
using MilX.Desktop.ViewModels;
using Xunit;

namespace MilX.Desktop.Tests;

/// <summary>
/// The controller and the workspaces: Analytics with a result starts review mode, and review mode
/// must never be a place the controller cannot leave.
/// </summary>
public class GamepadWorkspaceTests
{
    private static MainWindowViewModel WithResults()
    {
        var vm = new MainWindowViewModel(new SettingsService(), new NoDialogs(), new NoMessages());
        vm.Gamepad.Navigator = new StepsWorkspaces(vm);
        vm.Analytics.HasResults = true;
        return vm;
    }

    private static MappedFrame Frame(GamepadAction action)
    {
        var frame = new MappedFrame();
        frame.Actions.Add(action);
        return frame;
    }

    [AvaloniaFact]
    public void Choosing_Analytics_with_a_result_starts_the_review()
    {
        var vm = WithResults();
        vm.SelectedWorkspace = 1;
        Assert.Equal(PadMode.Review, vm.Gamepad.Mode);
        vm.SelectedWorkspace = 3;
        Assert.Equal(PadMode.Navigate, vm.Gamepad.Mode);
    }

    [AvaloniaFact]
    public void The_review_is_left_with_L1_and_the_dpad()
    {
        var vm = WithResults();
        vm.SelectedWorkspace = 1;
        vm.Gamepad.HandleFrame(Frame(GamepadAction.NextWorkspace), 0.016);
        Assert.Equal(2, vm.SelectedWorkspace);
        Assert.Equal(PadMode.Navigate, vm.Gamepad.Mode);

        vm.SelectedWorkspace = 1;
        vm.Gamepad.HandleFrame(Frame(GamepadAction.PreviousWorkspace), 0.016);
        Assert.Equal(0, vm.SelectedWorkspace);
        Assert.Equal(PadMode.Navigate, vm.Gamepad.Mode);
    }

    [AvaloniaFact]
    public void R1_in_navigation_passes_through_Analytics_without_being_caught()
    {
        var vm = WithResults();
        vm.SelectedWorkspace = 0;
        Assert.Equal(PadMode.Navigate, vm.Gamepad.Mode);

        vm.Gamepad.HandleFrame(Frame(GamepadAction.NextWorkspace), 0.016);
        Assert.Equal(1, vm.SelectedWorkspace);
        Assert.Equal(PadMode.Navigate, vm.Gamepad.Mode);

        vm.Gamepad.HandleFrame(Frame(GamepadAction.NextWorkspace), 0.016);
        Assert.Equal(2, vm.SelectedWorkspace);

        // and Options held there still starts the review
        vm.SelectedWorkspace = 0;
        vm.Gamepad.HandleFrame(Frame(GamepadAction.NextWorkspace), 0.016);
        vm.Gamepad.HandleFrame(Frame(GamepadAction.ToggleMode), 0.016);
        Assert.Equal(PadMode.Review, vm.Gamepad.Mode);
    }

    [AvaloniaFact]
    public void Two_fingers_on_Analytics_in_navigation_start_the_review()
    {
        var vm = WithResults();
        vm.SelectedWorkspace = 0;
        vm.Gamepad.HandleFrame(Frame(GamepadAction.NextWorkspace), 0.016);
        Assert.Equal(PadMode.Navigate, vm.Gamepad.Mode);

        var two = new MappedFrame
        {
            Finger1 = new TouchFinger(true, 0.3, 0.5),
            Finger2 = new TouchFinger(true, 0.6, 0.5),
            TwoFingersBegan = true,
        };
        vm.Gamepad.HandleFrame(two, 0.016);
        Assert.Equal(PadMode.Review, vm.Gamepad.Mode);

        // anywhere else two fingers change nothing
        vm.SelectedWorkspace = 3;
        vm.Gamepad.HandleFrame(two, 0.016);
        Assert.Equal(PadMode.Navigate, vm.Gamepad.Mode);
    }

    [AvaloniaFact]
    public void Two_fingers_are_the_ruler_only_with_L1()
    {
        var vm = WithResults();
        vm.SelectedWorkspace = 1;
        Assert.Equal(AnalyticsViewModel.Ms2Tab, vm.Analytics.EvidenceTab);
        MappedFrame Two(bool l1) => new()
        {
            Finger1 = new TouchFinger(true, 0.3, 0.5),
            Finger2 = new TouchFinger(true, 0.6, 0.5),
            TwoFingersBegan = true,
            L1Held = l1,
        };
        // the MS/MS tab is the one on show by default: without L1 the gesture is still the window
        vm.Gamepad.HandleFrame(Two(false), 0.016);
        Assert.Equal(string.Empty, vm.Gamepad.RulerText);
        vm.Gamepad.HandleFrame(Two(true), 0.016);
        Assert.NotEqual(string.Empty, vm.Gamepad.RulerText);
    }

    /// <summary>What Views/GamepadNavigator does with L1 and R1 in the main window.</summary>
    private sealed class StepsWorkspaces : IUiNavigator
    {
        private readonly MainWindowViewModel _vm;
        public StepsWorkspaces(MainWindowViewModel vm) => _vm = vm;

        public NavOutcome Do(GamepadAction action)
        {
            var step = action == GamepadAction.NextWorkspace ? 1 : action == GamepadAction.PreviousWorkspace ? -1 : 0;
            if (step == 0) return NavOutcome.Nothing;
            _vm.SelectedWorkspace = ((_vm.SelectedWorkspace + step) % 5 + 5) % 5;
            return NavOutcome.Moved;
        }

        public void Scroll(double x, double y, double dt) { }
        public void Pointer(GamepadState state, double dt) { }
        public void SetActive(bool active) { }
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
}
