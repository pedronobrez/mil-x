using System.ComponentModel;
using System.Globalization;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MilX.Desktop.Gamepad;
using MilX.Desktop.Services;
using MilX.Pipeline.Curation;

namespace MilX.Desktop.ViewModels;

/// <summary>
/// The game controller in the review: what each action does to the Analytics workspace, the light
/// bar coloured by the confidence of the selected feature, the vibration, the two touchpad
/// gestures, and everything the controller window shows.
///
/// The controller acts only where the keyboard's review shortcuts act — the Analytics workspace, or
/// the ion table in its own window — except for Options (the map) and the mute button (vibration),
/// which work everywhere.
/// </summary>
public sealed partial class GamepadViewModel : ViewModelBase
{
    private readonly MainWindowViewModel _main;
    private readonly SettingsService _settings;
    private GamepadService? _service;
    private Func<bool> _isActive = () => true;

    private readonly TouchWindow _touchWindow = new();
    private (double Min, double Max) _gestureView = (double.NaN, double.NaN);
    private bool _gestureCommitted;
    private bool _gestureIsRuler;
    private KnownDelta? _lastRulerMatch;
    private IReadOnlyList<HapticStep>? _prefix;
    private bool _padNavigating;
    private bool _padSwitchingWorkspace;

    /// <summary>Explorer, Analytics, Method, Samples, Statistics.</summary>
    private const int WorkspaceCount = 5;

    public GamepadViewModel(MainWindowViewModel main, SettingsService settings)
    {
        _main = main;
        _settings = settings;
        _hapticsEnabled = settings.Current.GamepadHaptics;
        _hapticStrength = settings.Current.GamepadHapticStrength;
        _enabled = settings.Current.GamepadEnabled;
        Analytics.PropertyChanged += OnAnalyticsChanged;
        OnAnalyticsChanged(this, new PropertyChangedEventArgs(nameof(AnalyticsViewModel.EvidenceTab)));
        // entering the review with a result to review switches to review mode; leaving it, to navigation
        main.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName != nameof(MainWindowViewModel.SelectedWorkspace)) return;
            // L1/R1 passing through Analytics in navigation mode must not be caught there: the pad
            // stays a remote until Options is held, or the workspace is chosen some other way
            if (_padSwitchingWorkspace && Mode == PadMode.Navigate) return;
            Mode = SuitedMode();
        };
        Mode = SuitedMode();
        OnModeChanged(Mode);
        Services.FileDialogService.PreferInApp = () => RecentlyUsed;
    }

    private AnalyticsViewModel Analytics => _main.Analytics;

    /// <summary>Set by the main window: opens or brings forward the controller window, or closes it.</summary>
    public Action? ToggleWindow { get; set; }

    /// <summary>Set by the main window: the interface side of navigation mode.</summary>
    public IUiNavigator? Navigator { get; set; }

    /// <summary>
    /// Set by the main window: true while a window other than the main one, the ion table's and the
    /// controller's is in front — a dialog, the keyboard, the file browser — where only navigation makes sense.
    /// </summary>
    public Func<bool> DialogInFront { get; set; } = () => false;

    private long _lastInputTicks;
    private PadMode _lastEffective = PadMode.Navigate;

    /// <summary>True when the controller was used in the last 20 seconds: dialogs then open in the in-application browser.</summary>
    public bool RecentlyUsed => _service is not null && IsConnected && Environment.TickCount64 - _lastInputTicks < 20_000;

    /// <summary>"pt" or "en", from the manual's language setting: the map is labelled in it.</summary>
    public string Language => _settings.Current.HelpLanguage == "pt" ? "pt" : "en";

    // ------------------------------------------------------------------ state for the window

    [ObservableProperty] private bool _enabled;
    [ObservableProperty] private bool _isConnected;
    [ObservableProperty] private string _status = "Controller not started.";
    [ObservableProperty] private string _deviceText = string.Empty;
    [ObservableProperty] private string _capabilitiesText = string.Empty;
    [ObservableProperty] private GamepadState _state = GamepadState.Idle;
    [ObservableProperty] private bool _hapticsEnabled;
    [ObservableProperty] private double _hapticStrength;
    [ObservableProperty] private double _confidence = double.NaN;
    [ObservableProperty] private string _confidenceText = "No feature selected.";
    [ObservableProperty] private string _confidenceFactors = string.Empty;
    [ObservableProperty] private Color _lightColor = Color.FromRgb(70, 70, 80);
    [ObservableProperty] private string _lastAction = string.Empty;
    [ObservableProperty] private string _touchModeText = string.Empty;
    [ObservableProperty] private string _rulerText = string.Empty;
    [ObservableProperty] private string _rulerLabel = string.Empty;
    [ObservableProperty] private IReadOnlyList<(double Mz, double Intensity)> _rulerPeaks = Array.Empty<(double, double)>();
    [ObservableProperty] private int _rulerA = -1;
    [ObservableProperty] private int _rulerB = -1;

    /// <summary>Review (the feature-by-feature pass) or navigation (the whole interface).</summary>
    [ObservableProperty] private PadMode _mode = PadMode.Navigate;
    [ObservableProperty] private string _modeText = string.Empty;

    /// <summary>True while the controller window is open; the 60 Hz picture is only published then.</summary>
    public bool WindowOpen { get; set; }

    // ------------------------------------------------------------------ life cycle

    /// <summary>Starts reading the controller. Called once the main window is up; MILX_GAMEPAD=0 keeps it off.</summary>
    public void Start(Func<bool> isApplicationActive)
    {
        _isActive = isApplicationActive;
        if (_service is not null || !Enabled) return;
        if (Environment.GetEnvironmentVariable("MILX_GAMEPAD") == "0")
        {
            Status = "The controller is switched off by MILX_GAMEPAD=0.";
            return;
        }
        var device = new SdlGamepad();
        if (device.Unavailable is not null)
        {
            Status = device.Unavailable;
            device.Dispose();
            return;
        }
        _service = new GamepadService(device) { IsApplicationActive = isApplicationActive };
        _service.Haptics.Enabled = HapticsEnabled;
        _service.Haptics.Strength = HapticStrength;
        _service.Mode = Mode;
        _service.Frame += OnFrame;
        _service.ConnectionChanged += OnConnectionChanged;
        Status = $"Waiting for a controller (SDL {device.Version}). Connect a DualSense by USB-C or Bluetooth.";
        _service.Start();
    }

    public void Shutdown()
    {
        _service?.Dispose();
        _service = null;
    }

    partial void OnEnabledChanged(bool value)
    {
        _settings.Current.GamepadEnabled = value;
        _ = _settings.SaveAsync();
        if (!value)
        {
            Shutdown();
            IsConnected = false;
            Status = "The controller is switched off.";
        }
        else
        {
            Start(_isActive);
        }
    }

    partial void OnHapticsEnabledChanged(bool value)
    {
        if (_service is not null) _service.Haptics.Enabled = value;
        _settings.Current.GamepadHaptics = value;
        _ = _settings.SaveAsync();
    }

    partial void OnHapticStrengthChanged(double value)
    {
        if (_service is not null) _service.Haptics.Strength = value;
        _settings.Current.GamepadHapticStrength = value;
        _ = _settings.SaveAsync();
    }

    private void OnConnectionChanged(GamepadCapabilities? caps)
    {
        IsConnected = caps is not null;
        if (caps is null)
        {
            DeviceText = string.Empty;
            CapabilitiesText = string.Empty;
            Status = "Controller disconnected. Waiting for one.";
            return;
        }
        DeviceText = caps.Name;
        string Yes(bool b) => b ? "yes" : "no";
        CapabilitiesText = $"touchpad {Yes(caps.HasTouchpad)} · vibration {Yes(caps.HasRumble)} · light bar {Yes(caps.HasLed)}";
        Status = caps.IsDualSense ? "DualSense connected." : "Controller connected. The layout is drawn for a DualSense; other controllers use the same positions.";
        UpdateConfidence();
    }

    [RelayCommand]
    private void ShowWindow() => ToggleWindow?.Invoke();

    [RelayCommand]
    private void TestVibration()
    {
        _service?.Haptics.Play(HapticPatterns.ArriveOnFeature(0.1));
    }

    private void Play(IReadOnlyList<HapticStep> pattern) => _service?.Haptics.Play(pattern);

    // ------------------------------------------------------------------ the frame

    private bool ReviewOnScreen => _main.SelectedWorkspace == 1 || Analytics.IonTableDetached;

    private PadMode SuitedMode() => _main.SelectedWorkspace == 1 && Analytics.HasResults ? PadMode.Review : PadMode.Navigate;

    partial void OnModeChanged(PadMode value)
    {
        if (_service is not null) _service.Mode = value;
        Navigator?.SetActive(value == PadMode.Navigate);
        ModeText = value == PadMode.Review
            ? (Language == "pt" ? "Modo revisão" : "Review mode")
            : (Language == "pt" ? "Modo navegação" : "Navigation mode");
        UpdateConfidence();
    }

    /// <summary>The mode the frame is read in: a dialog in front always means navigation.</summary>
    private PadMode EffectiveMode => DialogInFront() ? PadMode.Navigate : Mode;

    private void OnFrame(MappedFrame frame, double dt) => HandleFrame(frame, dt);

    /// <summary>One frame of the controller, already mapped to actions. Public for the tests.</summary>
    public void HandleFrame(MappedFrame frame, double dt)
    {
        if (WindowOpen) State = _service?.State ?? GamepadState.Idle;
        var raw = _service?.State ?? GamepadState.Idle;
        if (raw.Buttons != 0 || frame.Actions.Count > 0 || raw.FingerCount > 0 || Math.Abs(raw.LeftX) + Math.Abs(raw.LeftY) + Math.Abs(raw.RightX) + Math.Abs(raw.RightY) > 0.3)
            _lastInputTicks = Environment.TickCount64;

        // the service reads with the mode's table; a dialog in front switches it for as long as it is there
        var effective = EffectiveMode;
        if (_service is not null && _service.Mode != effective) _service.Mode = effective;
        if (effective != _lastEffective)
        {
            _lastEffective = effective;
            Navigator?.SetActive(effective == PadMode.Navigate);
        }

        if (effective == PadMode.Navigate)
        {
            NavigateFrame(frame, raw, dt);
            return;
        }

        foreach (var action in frame.Actions)
        {
            if (action == GamepadAction.ToggleMode) { Mode = PadMode.Navigate; Play(HapticPatterns.Commit); LastAction = ModeText; continue; }
            if (action == GamepadAction.ToggleControllerWindow) { ToggleWindow?.Invoke(); continue; }
            if (action == GamepadAction.ToggleHaptics)
            {
                HapticsEnabled = !HapticsEnabled;
                LastAction = HapticsEnabled ? "Vibration on" : "Vibration off";
                if (HapticsEnabled) Play(HapticPatterns.Commit);
                continue;
            }
            if (action is GamepadAction.PreviousWorkspace or GamepadAction.NextWorkspace)
            {
                // the way out of the review without changing mode first: leaving Analytics starts navigation
                var step = action == GamepadAction.NextWorkspace ? 1 : -1;
                _main.SelectedWorkspace = ((_main.SelectedWorkspace + step) % WorkspaceCount + WorkspaceCount) % WorkspaceCount;
                Play(HapticPatterns.Detent);
                LastAction = Language == "pt" ? "Saiu da revisão · " + ModeText : "Left the review · " + ModeText;
                continue;
            }
            if (!ReviewOnScreen || !Analytics.HasResults) continue;
            Do(action);
        }
        if (!ReviewOnScreen || !Analytics.HasResults) return;

        if (frame.Pan != 0) Analytics.PanRt(frame.Pan * dt);
        if (frame.Zoom != 0) Analytics.ZoomRt(Math.Pow(0.25, frame.Zoom * dt));

        Touch(frame);
    }

    private void Do(GamepadAction action)
    {
        var label = ControllerMap.Buttons.FirstOrDefault(b => b.Action == action);
        if (label is not null) LastAction = Language == "pt" ? label.Pt : label.En;
        switch (action)
        {
            case GamepadAction.ConfirmAndNext:
                if (Analytics.SelectedRow is null) { Play(HapticPatterns.Refused); return; }
                Navigate(HapticPatterns.Confirm, () => Analytics.ConfirmAndNextCommand.Execute(null));
                break;
            case GamepadAction.RejectAndNext:
                if (Analytics.SelectedRow is null) { Play(HapticPatterns.Refused); return; }
                Navigate(HapticPatterns.Reject, () => Analytics.RejectAndNextCommand.Execute(null));
                break;
            case GamepadAction.TagLowQuality: Tag(PeakSpotTagKind.LowQualitySpectrum); break;
            case GamepadAction.TagCoelution: Tag(PeakSpotTagKind.Coelution); break;
            case GamepadAction.TagOverannotation: Tag(PeakSpotTagKind.Overannotation); break;
            case GamepadAction.ClearTags:
                Analytics.ClearTagsCommand.Execute(null);
                Play(HapticPatterns.Tag);
                break;
            case GamepadAction.ApplyWindowToAll:
            case GamepadAction.ApplyWindowToSample:
                if (!Analytics.CanReintegrate) { Play(HapticPatterns.Refused); return; }
                if (action == GamepadAction.ApplyWindowToAll) Analytics.ReintegrateAllCommand.Execute(null);
                else Analytics.ReintegrateSampleCommand.Execute(null);
                Play(HapticPatterns.Commit);
                break;
            case GamepadAction.ResetWindow:
                Analytics.ClearIntegrationPreview();
                Analytics.ResetIntegrationWindowCommand.Execute(null);
                break;
            case GamepadAction.ToggleMagnify: Analytics.ToggleMagnifyFocused(); break;
            case GamepadAction.NextFeature:
                if (Analytics.AtLastFeature()) { Play(HapticPatterns.End); return; }
                Navigate(null, () => Analytics.NextSpotCommand.Execute(null));
                break;
            case GamepadAction.PreviousFeature: Navigate(null, () => Analytics.PreviousSpotCommand.Execute(null)); break;
            case GamepadAction.NextUnreviewed:
                if (Analytics.AllShownReviewed) { Play(HapticPatterns.End); Analytics.Summary = "Every feature in the current filter has been reviewed."; return; }
                Navigate(null, () => Analytics.NextUnreviewedCommand.Execute(null));
                break;
            case GamepadAction.NextSample: if (!Analytics.StepSample(1)) Play(HapticPatterns.Refused); break;
            case GamepadAction.PreviousSample: if (!Analytics.StepSample(-1)) Play(HapticPatterns.Refused); break;
            case GamepadAction.NextPage: Analytics.PageForward(); break;
            case GamepadAction.PreviousPage: Analytics.PageBack(); break;
            case GamepadAction.NextEvidenceTab: Analytics.StepEvidenceTab(1); break;
            case GamepadAction.PreviousEvidenceTab: Analytics.StepEvidenceTab(-1); break;
            case GamepadAction.Undo: Analytics.UndoCommand.Execute(null); UpdateConfidence(); break;
            case GamepadAction.Redo: Analytics.RedoCommand.Execute(null); UpdateConfidence(); break;
            case GamepadAction.ResetView: Analytics.ResetRtView(); break;
            case GamepadAction.ZoomToPeak: Analytics.ZoomToPeaks(); break;
            case GamepadAction.SaveReview:
                if (!Analytics.CurationDirty && !Analytics.PeaksEdited) { Play(HapticPatterns.Refused); Analytics.Summary = "Nothing to save."; return; }
                Analytics.SaveCurationCommand.Execute(null);
                Play(HapticPatterns.Saved);
                break;
            case GamepadAction.TouchpadCommit: Commit(); break;
        }
    }

    /// <summary>
    /// Runs a command that moves to another feature, so the arrival is felt: the action's own tick
    /// first, then the pattern of the new feature's confidence.
    /// </summary>
    private void Navigate(IReadOnlyList<HapticStep>? prefix, Action move)
    {
        _prefix = prefix;
        _padNavigating = true;
        var before = Analytics.SelectedRow;
        try { move(); }
        finally { _padNavigating = false; }
        if (ReferenceEquals(before, Analytics.SelectedRow) && _prefix is not null)
        {
            // stayed put (the last row): the action still happened
            Play(_prefix);
        }
        _prefix = null;
    }

    private void Tag(PeakSpotTagKind tag)
    {
        if (Analytics.SelectedRow is null) { Play(HapticPatterns.Refused); return; }
        var on = Analytics.ToggleTagFromPad(tag);
        LastAction += on ? " ✓" : " ✗";
        Play(HapticPatterns.Tag);
    }

    private void OnAnalyticsChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AnalyticsViewModel.HasResults))
        {
            Mode = SuitedMode();
        }
        else if (e.PropertyName == nameof(AnalyticsViewModel.SelectedRow))
        {
            UpdateConfidence();
            if (_padNavigating && Analytics.SelectedRow is not null)
            {
                var arrive = HapticPatterns.ArriveOnFeature(double.IsNaN(Confidence) ? 0 : Confidence);
                if (_prefix is null) Play(arrive);
                else Play(_prefix.Append(new HapticStep(0, 0, 60)).Concat(arrive).ToList());
                _prefix = null;
            }
        }
        else if (e.PropertyName == nameof(AnalyticsViewModel.EvidenceTab) || e.PropertyName == nameof(AnalyticsViewModel.MagnifiedPanel))
        {
            TouchModeText = Analytics.TouchpadMeasures
                ? (Language == "pt" ? "Touchpad: régua de Δm/z" : "Touchpad: Δm/z ruler")
                : (Language == "pt" ? "Touchpad: janela de integração" : "Touchpad: integration window");
        }
    }

    /// <summary>Recolours the light bar for the selected feature.</summary>
    private void UpdateConfidence()
    {
        if (Mode == PadMode.Navigate)
        {
            LightColor = Color.FromRgb(225, 230, 245);
            _service?.Device.SetLightBar(200, 205, 230);
        }
        var c = Analytics.SelectedConfidence();
        if (c is null)
        {
            Confidence = double.NaN;
            ConfidenceText = Language == "pt" ? "Nenhuma feature selecionada." : "No feature selected.";
            ConfidenceFactors = string.Empty;
            if (Mode == PadMode.Review)
            {
                LightColor = Color.FromRgb(70, 70, 80);
                _service?.Device.SetLightBar(20, 20, 30);
            }
            return;
        }
        Confidence = c.Value;
        var band = Language == "pt" ? c.Band switch { "high" => "alta", "medium" => "média", _ => "baixa" } : c.Band;
        ConfidenceText = (Language == "pt" ? "Confiança " : "Confidence ") + $"{c.Value.ToString("0.00", CultureInfo.InvariantCulture)} ({band})";
        ConfidenceFactors = string.Join("\n", c.Factors.Select(f => $"{f.Name} {f.Value.ToString("0.00", CultureInfo.InvariantCulture)} — {f.Note}"));
        if (Mode == PadMode.Navigate) return;
        var (r, g, b) = ConfidenceIndex.Colour(c.Value);
        LightColor = Color.FromRgb(r, g, b);
        _service?.Device.SetLightBar(r, g, b);
    }

    // ------------------------------------------------------------------ navigation mode

    private void NavigateFrame(MappedFrame frame, GamepadState raw, double dt)
    {
        foreach (var action in frame.Actions)
        {
            switch (action)
            {
                case GamepadAction.ToggleMode:
                    if (DialogInFront()) { Play(HapticPatterns.Refused); continue; }
                    Mode = Analytics.HasResults ? PadMode.Review : PadMode.Navigate;
                    if (Mode == PadMode.Review && _main.SelectedWorkspace != 1) _main.SelectedWorkspace = 1;
                    Play(Mode == PadMode.Review ? HapticPatterns.Commit : HapticPatterns.Refused);
                    LastAction = Mode == PadMode.Review ? ModeText : (Language == "pt" ? "Sem resultado para revisar." : "No result to review.");
                    continue;
                case GamepadAction.ToggleControllerWindow:
                    ToggleWindow?.Invoke();
                    continue;
                case GamepadAction.ToggleHaptics:
                    HapticsEnabled = !HapticsEnabled;
                    LastAction = HapticsEnabled ? "Vibration on" : "Vibration off";
                    if (HapticsEnabled) Play(HapticPatterns.Commit);
                    continue;
                case GamepadAction.PointerClick:
                case GamepadAction.PointerShiftClick:
                    continue;   // the touchpad click is read from the raw state, which a drag needs
            }
            var label = ControllerMap.NavButtons.FirstOrDefault(b => b.Action == action);
            if (label is not null) LastAction = Language == "pt" ? label.Pt : label.En;
            NavOutcome outcome;
            if (action is GamepadAction.PreviousWorkspace or GamepadAction.NextWorkspace)
            {
                _padSwitchingWorkspace = true;
                try { outcome = Navigator?.Do(action) ?? NavOutcome.Nothing; }
                finally { _padSwitchingWorkspace = false; }
                if (_main.SelectedWorkspace == 1 && Analytics.HasResults && !DialogInFront())
                {
                    LastAction = Language == "pt" ? "Analytics · segure Options para revisar" : "Analytics · hold Options to review";
                    _main.Status = Language == "pt"
                        ? "Controle em modo navegação: segure Options para revisar, L1 / R1 trocam de workspace."
                        : "Controller in navigation mode: hold Options to review, L1 / R1 change workspace.";
                }
            }
            else
            {
                outcome = Navigator?.Do(action) ?? NavOutcome.Nothing;
            }
            Play(outcome switch
            {
                NavOutcome.Moved => HapticPatterns.Detent,
                NavOutcome.Activated => HapticPatterns.Confirm,
                NavOutcome.Opened => HapticPatterns.Tag,
                _ => HapticPatterns.Refused,
            });
        }
        if (frame.ScrollX != 0 || frame.ScrollY != 0) Navigator?.Scroll(frame.ScrollX, frame.ScrollY, dt);
        Navigator?.Pointer(raw, dt);
    }

    // ------------------------------------------------------------------ touchpad

    private void Touch(MappedFrame frame)
    {
        var two = frame.Finger1.Down && frame.Finger2.Down;
        if (frame.TwoFingersBegan)
        {
            _gestureCommitted = false;
            _gestureIsRuler = Analytics.TouchpadMeasures;
            _gestureView = Analytics.CurrentRtView();
            _touchWindow.Reset();
            _lastRulerMatch = null;
            if (_gestureIsRuler)
            {
                var (peaks, _, label) = Analytics.RulerSpectrum();
                RulerPeaks = peaks;
                RulerLabel = label;
            }
        }
        if (two)
        {
            if (_gestureIsRuler) MoveRuler(frame);
            else MoveWindow(frame);
        }
        if (frame.TwoFingersEnded && !_gestureCommitted && !_gestureIsRuler)
        {
            Analytics.ClearIntegrationPreview();
            Analytics.IntegrationHint = "Touchpad window cancelled.";
        }
    }

    private void MoveWindow(MappedFrame frame)
    {
        if (_gestureCommitted || double.IsNaN(_gestureView.Min)) return;
        var crossings = _touchWindow.Update(frame.Finger1.X, frame.Finger2.X, _gestureView.Min, _gestureView.Max, Analytics.IntegrationLandmarks());
        if (!_touchWindow.IsValid) return;
        Analytics.PreviewIntegrationWindow(_touchWindow.From, _touchWindow.To);
        if (crossings > 0) Play(HapticPatterns.Detent);
    }

    private void MoveRuler(MappedFrame frame)
    {
        var peaks = RulerPeaks;
        if (peaks.Count < 2) { RulerText = Language == "pt" ? "Sem espectro para medir." : "No spectrum to measure."; return; }
        var range = MassDeltaRuler.Range(peaks);
        var a = MassDeltaRuler.Snap(peaks, frame.Finger1.X, range);
        var b = MassDeltaRuler.Snap(peaks, frame.Finger2.X, range);
        RulerA = a;
        RulerB = b;
        if (a < 0 || b < 0 || a == b) { RulerText = "Δm/z —"; _lastRulerMatch = null; return; }
        var (_, tol, _) = Analytics.RulerSpectrum();
        var reading = MassDeltaRuler.Measure(peaks[a], peaks[b], tol);
        RulerText = reading.Describe();
        if (reading.Match is not null && !ReferenceEquals(reading.Match, _lastRulerMatch)) Play(HapticPatterns.RulerMatch);
        _lastRulerMatch = reading.Match;
    }

    private void Commit()
    {
        if (_gestureIsRuler && RulerText.Length > 0)
        {
            Analytics.Summary = $"{RulerLabel}: {RulerText}";
            Play(HapticPatterns.Commit);
            return;
        }
        if (_touchWindow.IsValid && !_gestureCommitted)
        {
            // the shaded preview stays on the panels: it is the window △ will apply
            Analytics.SetIntegrationWindow(_touchWindow.From, _touchWindow.To);
            _gestureCommitted = true;
            Play(HapticPatterns.Commit);
            return;
        }
        Play(HapticPatterns.Refused);
    }
}
