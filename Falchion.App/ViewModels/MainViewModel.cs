using System.Collections.ObjectModel;
using System.IO;
using System.Text.Json;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Falchion.App.Models;
using Falchion.App.Services;
using Falchion.Hid;
using Falchion.Protocol;

namespace Falchion.App.ViewModels;

public sealed partial class MainViewModel : ObservableObject
{
    private const int MaxLogEntries = 500;

    private readonly IFalchionCommandTransport _wiredTransport;
    private readonly IFalchionCommandTransport _wirelessTransport;
    private readonly AppSettingsStore? _settingsStore;
    private readonly TouchStateStore? _touchStateStore;
    private readonly IAutostartService _autostartService;
    private readonly IAppUpdateService _updateService;
    private readonly Dictionary<byte, byte> _savedTouchBindings = [];

    private bool _syncingColor;
    private bool _syncingAutostart;
    private bool _lowBatteryWarnedForCurrentDip;
    private byte? _lastSyncedSleepRaw;

    public MainViewModel(AppSection initialSection = AppSection.Keys)
        : this(new HidSharpCommandTransport(FalchionDevice.Wired),
            new HidSharpCommandTransport(FalchionDevice.Wireless), initialSection,
            AppSettingsStore.ForCurrentUser, TouchStateStore.ForCurrentUser,
            new WindowsAutostartService(), new GitHubUpdateService())
    {
    }

    internal MainViewModel(IFalchionCommandTransport wired, IFalchionCommandTransport wireless,
        AppSection initialSection = AppSection.Keys, Func<AppSettingsStore>? createSettingsStore = null,
        Func<TouchStateStore>? createTouchStateStore = null, IAutostartService? autostartService = null,
        IAppUpdateService? updateService = null)
    {
        _wiredTransport = wired;
        _wirelessTransport = wireless;
        _autostartService = autostartService ?? NullAutostartService.Instance;
        _updateService = updateService ?? NullAppUpdateService.Instance;
        _currentSection = initialSection;

        Keys = new ObservableCollection<KeyCapViewModel>(KeyCapViewModel.BuildDeIsoLayout());
        TouchZones = new ObservableCollection<TouchZoneViewModel>(
            AppCatalogs.TouchZones.Select(def => new TouchZoneViewModel(def)));
        LogEntries = new ObservableCollection<LogEntryViewModel>();

        LightingPresets = AppCatalogs.LightingPresets;
        VerifiedTargets = AppCatalogs.VerifiedTargets;
        TouchLedModes = AppCatalogs.TouchLedModes;
        SleepTimers = AppCatalogs.SleepTimers;
        BatteryWarnings = AppCatalogs.BatteryWarnings;
        PowerSaveActions = AppCatalogs.PowerSaveActions;
        ReactiveSpeeds = AppCatalogs.ReactiveSpeeds;
        ColorSwatches = AppCatalogs.ColorSwatches;
        QuickBrightnessSteps = AppCatalogs.QuickBrightnessSteps;

        _selectedKeyTarget = VerifiedTargets[0];
        _selectedTouchTarget = VerifiedTargets[0];
        _selectedTouchLedMode = TouchLedModes[0];
        _selectedSleepTimer = SleepTimers[2]; // 3 min
        _selectedBatteryWarning = BatteryWarnings[2]; // 20 %
        _selectedPowerSaveAction = PowerSaveActions[1]; // LEDs aus
        _selectedReactiveSpeed = ReactiveSpeeds[1]; // Normal
        _selectedLightingPreset = LightingPresets[0];

        if (createTouchStateStore is not null)
        {
            try
            {
                var touchStore = createTouchStateStore();
                foreach (var (source, target) in touchStore.Load())
                    _savedTouchBindings[source] = target;
                _touchStateStore = touchStore;
                ApplySavedTouchBindings();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                ShowBanner(BannerKind.Warning, "Could not load touch state");
            }
        }

        SelectKey(Keys.FirstOrDefault(k => !k.IsProtected) ?? Keys[0]);
        SelectTouchZone(TouchZones[0]);

        if (createSettingsStore is not null)
        {
            try
            {
                var store = createSettingsStore();
                var settings = store.Load();
                TrayWarningEnabled = settings.TrayWarningEnabled;
                PollIntervalSeconds = settings.PollIntervalSeconds;
                LowBatteryThresholdPercent = settings.LowBatteryThresholdPercent;
                MinimizeToTrayOnClose = settings.MinimizeToTrayOnClose;
                AutoCheckUpdates = settings.AutoCheckUpdates;
                _settingsStore = store;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                ShowBanner(BannerKind.Warning, "Could not load settings");
            }
        }

        SyncColorDerivedProperties();
        RefreshAutostartStatus();
        RefreshStatusInternal(silentIfError: true);
    }

    public event Action? TrayStateChanged;
    public event Action<int>? PollIntervalChanged;

    // Collections & Catalogs
    public ObservableCollection<KeyCapViewModel> Keys { get; }
    public ObservableCollection<TouchZoneViewModel> TouchZones { get; }
    public ObservableCollection<LogEntryViewModel> LogEntries { get; }

    public IReadOnlyList<LightingPresetInfo> LightingPresets { get; }
    public IReadOnlyList<ChoiceOption<byte>> VerifiedTargets { get; }
    public IReadOnlyList<ChoiceOption<TouchLedMode>> TouchLedModes { get; }
    public IReadOnlyList<ChoiceOption<SleepTimerPreset>> SleepTimers { get; }
    public IReadOnlyList<ChoiceOption<BatteryWarningPreset>> BatteryWarnings { get; }
    public IReadOnlyList<ChoiceOption<PowerSaveAction>> PowerSaveActions { get; }
    public IReadOnlyList<ChoiceOption<ReactiveSpeed>> ReactiveSpeeds { get; }
    public IReadOnlyList<ColorSwatch> ColorSwatches { get; }
    public IReadOnlyList<int> QuickBrightnessSteps { get; }

    // Navigation
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsKeysSection))]
    [NotifyPropertyChangedFor(nameof(IsTouchSection))]
    [NotifyPropertyChangedFor(nameof(IsLightingSection))]
    [NotifyPropertyChangedFor(nameof(IsPowerSection))]
    [NotifyPropertyChangedFor(nameof(IsLogSection))]
    private AppSection _currentSection;

    public bool IsKeysSection => CurrentSection == AppSection.Keys;
    public bool IsTouchSection => CurrentSection == AppSection.Touch;
    public bool IsLightingSection => CurrentSection == AppSection.Lighting;
    public bool IsPowerSection => CurrentSection == AppSection.Power;
    public bool IsLogSection => CurrentSection == AppSection.Log;

    partial void OnCurrentSectionChanged(AppSection value)
    {
        if (value == AppSection.Power)
            RefreshAutostartStatus();
    }

    [RelayCommand]
    private void Navigate(AppSection section) => CurrentSection = section;

    // Hardware Connection & Status
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDisconnected))]
    [NotifyPropertyChangedFor(nameof(BatterySummaryText))]
    [NotifyPropertyChangedFor(nameof(BatteryHeroText))]
    [NotifyPropertyChangedFor(nameof(BatteryStatusLine))]
    [NotifyPropertyChangedFor(nameof(ChargingText))]
    [NotifyPropertyChangedFor(nameof(IsBatteryLow))]
    [NotifyPropertyChangedFor(nameof(TrayTooltipText))]
    [NotifyPropertyChangedFor(nameof(TrayBatteryMenuText))]
    private bool _isConnected;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDisconnected))]
    [NotifyPropertyChangedFor(nameof(CanWrite))]
    [NotifyPropertyChangedFor(nameof(ShowWriteHint))]
    [NotifyPropertyChangedFor(nameof(WriteHint))]
    [NotifyPropertyChangedFor(nameof(ConnectionDetailText))]
    [NotifyCanExecuteChangedFor(nameof(ApplySelectedKeyCommand))]
    [NotifyCanExecuteChangedFor(nameof(DisableSelectedKeyCommand))]
    [NotifyCanExecuteChangedFor(nameof(ResetSelectedKeyCommand))]
    [NotifyCanExecuteChangedFor(nameof(ApplySelectedTouchZoneCommand))]
    [NotifyCanExecuteChangedFor(nameof(ResetSelectedTouchZoneCommand))]
    [NotifyCanExecuteChangedFor(nameof(SelectTouchLedModeCommand))]
    [NotifyCanExecuteChangedFor(nameof(ApplyLightingCommand))]
    [NotifyCanExecuteChangedFor(nameof(TurnOffLightingCommand))]
    [NotifyCanExecuteChangedFor(nameof(ApplySleepTimerCommand))]
    [NotifyCanExecuteChangedFor(nameof(ApplyBatteryWarningCommand))]
    [NotifyCanExecuteChangedFor(nameof(ApplyPowerSaveActionCommand))]
    private bool _isWiredConnected;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FirmwareVersion))]
    private FirmwareInfo _firmware;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ConnectionDetailText))]
    [NotifyPropertyChangedFor(nameof(TrayTooltipText))]
    private bool _isWirelessConnected;

    public bool IsDisconnected => !IsConnected;
    public bool CanWrite => IsWiredConnected && _wiredTransport.SupportsWrites;
    public bool ShowWriteHint => !CanWrite;
    public string WriteHint => !IsWiredConnected ? "Wired only" : "Read-only";

    [ObservableProperty]
    private string _connectionLabel = "Not connected";

    public string ConnectionDetailText =>
        IsWiredConnected ? "Wired (USB)" :
        IsWirelessConnected ? "Wireless (read-only)" :
        "Not connected";

    public string FirmwareVersion => Firmware.Version ?? "—";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BatterySummaryText))]
    [NotifyPropertyChangedFor(nameof(BatteryHeroText))]
    [NotifyPropertyChangedFor(nameof(BatteryStatusLine))]
    [NotifyPropertyChangedFor(nameof(IsBatteryLow))]
    [NotifyPropertyChangedFor(nameof(TrayTooltipText))]
    [NotifyPropertyChangedFor(nameof(TrayBatteryMenuText))]
    private int _batteryPercent;

    [ObservableProperty]
    private int _batteryGauge;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ChargingText))]
    [NotifyPropertyChangedFor(nameof(BatterySummaryText))]
    [NotifyPropertyChangedFor(nameof(BatteryStatusLine))]
    [NotifyPropertyChangedFor(nameof(IsBatteryLow))]
    [NotifyPropertyChangedFor(nameof(TrayTooltipText))]
    [NotifyPropertyChangedFor(nameof(TrayBatteryMenuText))]
    private byte _chargeFlag;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BatteryStatusLine))]
    private string _sleepTimerDecoded = "—";

    [ObservableProperty]
    private string _sleepTimerRawHex = "—";

    [ObservableProperty]
    private string _devicePidText = "—";

    [ObservableProperty]
    private string _transportDetailText = "Not connected";

    [ObservableProperty]
    private string _lastUpdatedText = "—";

    [ObservableProperty]
    private string _statusError = string.Empty;

    public string ChargingText => !IsConnected
        ? "—"
        : ChargeFlag switch
        {
            1 => "Charging",
            0 => "On battery",
            _ => "Unknown"
        };

    public string BatteryHeroText => IsConnected ? $"{BatteryPercent}%" : "—";

    public string BatterySummaryText => !IsConnected
        ? string.Empty
        : ChargeFlag == 1
            ? $"{BatteryPercent}% · Charging"
            : $"{BatteryPercent}%";

    public string BatteryStatusLine => !IsConnected
        ? "Not connected"
        : SleepTimerDecoded switch
        {
            "—" => ChargingText,
            "Never" => $"{ChargingText} · Sleep: Never",
            _ => $"{ChargingText} · Sleep: {SleepTimerDecoded}"
        };

    public bool IsBatteryLow => IsConnected && BatteryPercent <= LowBatteryThresholdPercent && ChargeFlag != 1;

    public string TrayTooltipText
    {
        get
        {
            var baseText = !IsConnected
                ? "Falchion Lite – Not connected"
                : IsWirelessConnected
                    ? $"Falchion Lite – {BatteryPercent}% (2.4 GHz)"
                    : $"Falchion Lite – {BatteryPercent}% ({ChargingText})";
            return IsUpdateAvailable ? $"{baseText} · Update available" : baseText;
        }
    }

    public string TrayBatteryMenuText => !IsConnected
        ? "Battery: —"
        : ChargeFlag == 1
            ? $"Battery: {BatteryPercent}% · Charging"
            : $"Battery: {BatteryPercent}%";

    // Notification Banner
    [ObservableProperty]
    private bool _isBannerVisible;

    [ObservableProperty]
    private string _bannerMessage = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBannerSuccess))]
    [NotifyPropertyChangedFor(nameof(IsBannerWarning))]
    [NotifyPropertyChangedFor(nameof(IsBannerDanger))]
    [NotifyPropertyChangedFor(nameof(IsBannerInfo))]
    private BannerKind _bannerKind = BannerKind.Info;

    public bool IsBannerInfo => BannerKind == BannerKind.Info;
    public bool IsBannerSuccess => BannerKind == BannerKind.Success;
    public bool IsBannerWarning => BannerKind == BannerKind.Warning;
    public bool IsBannerDanger => BannerKind == BannerKind.Danger;

    [RelayCommand]
    private void DismissBanner() => IsBannerVisible = false;

    // Low Battery Banner
    [ObservableProperty]
    private bool _lowBatteryBannerVisible;

    [ObservableProperty]
    private string _lowBatteryBannerText = string.Empty;

    [RelayCommand]
    private void DismissLowBatteryBanner() => LowBatteryBannerVisible = false;

    // Keys Section
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanEditSelectedKey))]
    private KeyCapViewModel? _selectedKey;

    [ObservableProperty]
    private ChoiceOption<byte> _selectedKeyTarget;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasModifiedKeys))]
    private int _modifiedKeysCount;

    public bool CanEditSelectedKey => SelectedKey is { IsProtected: false };
    public bool HasModifiedKeys => ModifiedKeysCount > 0;

    [RelayCommand]
    private void SelectKey(KeyCapViewModel? key)
    {
        if (key is null)
            return;

        if (SelectedKey is not null)
            SelectedKey.IsSelected = false;

        SelectedKey = key;
        key.IsSelected = true;

        if (!key.IsProtected)
            SelectedKeyTarget = AppCatalogs.FindTargetOption(key.CurrentTargetCode);
    }

    [RelayCommand(CanExecute = nameof(CanWrite))]
    private void ApplySelectedKey()
    {
        if (SelectedKey is not { IsProtected: false, FirmwareKeyCode: { } src })
            return;

        var target = SelectedKeyTarget.Value;
        var cmd = target == VerifiedCommands.TargetDefault
            ? VerifiedCommands.ResetActionToDefaultCommand(src)
            : target == VerifiedCommands.TargetDisabled
                ? VerifiedCommands.DisableActionCommand(src)
                : VerifiedCommands.RemapActionCommand(src, target);

        ExecuteCommand(cmd);
    }

    [RelayCommand(CanExecute = nameof(CanWrite))]
    private void DisableSelectedKey()
    {
        if (SelectedKey is not { IsProtected: false, FirmwareKeyCode: { } src })
            return;

        ExecuteCommand(VerifiedCommands.DisableActionCommand(src));
    }

    [RelayCommand(CanExecute = nameof(CanWrite))]
    private void ResetSelectedKey()
    {
        if (SelectedKey is not { IsProtected: false, FirmwareKeyCode: { } src })
            return;

        ExecuteCommand(VerifiedCommands.ResetActionToDefaultCommand(src));
    }

    // Touch Section
    [ObservableProperty]
    private TouchZoneViewModel? _selectedTouchZone;

    [ObservableProperty]
    private ChoiceOption<byte> _selectedTouchTarget;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsTouchLedBatteryMode))]
    [NotifyPropertyChangedFor(nameof(IsTouchLedSyncMode))]
    private ChoiceOption<TouchLedMode> _selectedTouchLedMode;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasModifiedTouch))]
    private int _modifiedTouchCount;

    public bool HasModifiedTouch => ModifiedTouchCount > 0;
    public bool IsTouchLedBatteryMode => SelectedTouchLedMode.Value == TouchLedMode.BatteryMode;
    public bool IsTouchLedSyncMode => SelectedTouchLedMode.Value == TouchLedMode.SyncWithKeyboard;

    [RelayCommand]
    private void SelectTouchZone(TouchZoneViewModel? zone)
    {
        if (zone is null)
            return;

        if (SelectedTouchZone is not null)
            SelectedTouchZone.IsSelected = false;

        SelectedTouchZone = zone;
        zone.IsSelected = true;
        SelectedTouchTarget = zone.CurrentTargetCode is { } code
            ? AppCatalogs.FindTargetOption(code)
            : VerifiedTargets[0];
    }

    [RelayCommand(CanExecute = nameof(CanWrite))]
    private void ApplySelectedTouchZone()
    {
        if (SelectedTouchZone is null)
            return;

        var target = SelectedTouchTarget.Value;
        var cmd = target == VerifiedCommands.TargetDefault
            ? VerifiedCommands.ResetActionToDefaultCommand(SelectedTouchZone.SourceCode)
            : target == VerifiedCommands.TargetDisabled
                ? VerifiedCommands.DisableActionCommand(SelectedTouchZone.SourceCode)
                : VerifiedCommands.RemapActionCommand(SelectedTouchZone.SourceCode, target);

        ExecuteCommand(cmd);
    }

    [RelayCommand(CanExecute = nameof(CanWrite))]
    private void ResetSelectedTouchZone()
    {
        if (SelectedTouchZone is null)
            return;

        ExecuteCommand(VerifiedCommands.ResetActionToDefaultCommand(SelectedTouchZone.SourceCode));
    }

    [RelayCommand(CanExecute = nameof(CanWrite))]
    private void SelectTouchLedMode(TouchLedMode mode)
    {
        ExecuteCommand(VerifiedCommands.SetTouchLedModeCommand(mode));
    }

    // Lighting Section
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedPresetSupportsColor))]
    [NotifyPropertyChangedFor(nameof(SelectedPresetSupportsSpeed))]
    [NotifyPropertyChangedFor(nameof(SelectedPresetSupportsBrightness))]
    private LightingPresetInfo _selectedLightingPreset;

    [ObservableProperty]
    private bool _lightingIsOff;

    [ObservableProperty]
    private byte _lightR = 0x2E;

    [ObservableProperty]
    private byte _lightG = 0xC4;

    [ObservableProperty]
    private byte _lightB = 0xD6;

    [ObservableProperty]
    private string _hexColorInput = "#2EC4D6";

    [ObservableProperty]
    private string _hexColorError = string.Empty;

    [ObservableProperty]
    private int _brightnessPercent = 50;

    [ObservableProperty]
    private ChoiceOption<ReactiveSpeed> _selectedReactiveSpeed;

    [ObservableProperty]
    private string _previewColorHex = "#2EC4D6";

    [ObservableProperty]
    private IBrush _previewBrush = new SolidColorBrush(Color.FromRgb(0x2E, 0xC4, 0xD6));

    public bool SelectedPresetSupportsColor => SelectedLightingPreset.SupportsColor;
    public bool SelectedPresetSupportsSpeed => SelectedLightingPreset.SupportsSpeed;
    public bool SelectedPresetSupportsBrightness => SelectedLightingPreset.SupportsBrightness;

    partial void OnLightRChanged(byte value)
    {
        if (!_syncingColor)
            SyncColorDerivedProperties();
    }

    partial void OnLightGChanged(byte value)
    {
        if (!_syncingColor)
            SyncColorDerivedProperties();
    }

    partial void OnLightBChanged(byte value)
    {
        if (!_syncingColor)
            SyncColorDerivedProperties();
    }

    partial void OnHexColorInputChanged(string value)
    {
        if (_syncingColor)
            return;

        var raw = value.Trim().TrimStart('#');
        if (raw.Length == 6 &&
            byte.TryParse(raw.AsSpan(0, 2), System.Globalization.NumberStyles.HexNumber, null, out var r) &&
            byte.TryParse(raw.AsSpan(2, 2), System.Globalization.NumberStyles.HexNumber, null, out var g) &&
            byte.TryParse(raw.AsSpan(4, 2), System.Globalization.NumberStyles.HexNumber, null, out var b))
        {
            _syncingColor = true;
            try
            {
                LightR = r;
                LightG = g;
                LightB = b;
                HexColorError = string.Empty;
                UpdatePreviewBrush(r, g, b);
            }
            finally
            {
                _syncingColor = false;
            }
        }
        else
        {
            HexColorError = "#RRGGBB";
        }
    }

    private void SyncColorDerivedProperties()
    {
        _syncingColor = true;
        try
        {
            HexColorInput = $"#{LightR:X2}{LightG:X2}{LightB:X2}";
            HexColorError = string.Empty;
            UpdatePreviewBrush(LightR, LightG, LightB);
        }
        finally
        {
            _syncingColor = false;
        }
    }

    private void UpdatePreviewBrush(byte r, byte g, byte b)
    {
        PreviewColorHex = $"#{r:X2}{g:X2}{b:X2}";
        PreviewBrush = new SolidColorBrush(Color.FromRgb(r, g, b));
    }

    [RelayCommand]
    private void SelectLightingPreset(LightingPresetInfo? presetInfo)
    {
        if (presetInfo is null)
            return;

        SelectedLightingPreset = presetInfo;
        LightingIsOff = false;
    }

    [RelayCommand]
    private void ApplySwatch(ColorSwatch? swatch)
    {
        if (swatch is null)
            return;

        _syncingColor = true;
        try
        {
            LightR = swatch.R;
            LightG = swatch.G;
            LightB = swatch.B;
            HexColorInput = swatch.Hex;
            HexColorError = string.Empty;
            UpdatePreviewBrush(swatch.R, swatch.G, swatch.B);
        }
        finally
        {
            _syncingColor = false;
        }
    }

    [RelayCommand]
    private void SetBrightnessQuick(int value)
    {
        BrightnessPercent = Math.Clamp(value, 0, 100);
    }

    [RelayCommand(CanExecute = nameof(CanWrite))]
    private void ApplyLighting()
    {
        var brightness = (byte)Math.Clamp(BrightnessPercent, 0, 100);
        VerifiedCommand cmd = SelectedLightingPreset.Preset switch
        {
            LightingEffectPreset.Static => VerifiedCommands.SetLightingStaticCommand(LightR, LightG, LightB, brightness),
            LightingEffectPreset.Reactive => VerifiedCommands.SetLightingReactiveCommand(
                LightR, LightG, LightB, brightness, SelectedReactiveSpeed.Value),
            _ => VerifiedCommands.SetLightingPresetCommand(SelectedLightingPreset.Preset)
        };

        ExecuteCommand(cmd);
    }

    [RelayCommand(CanExecute = nameof(CanWrite))]
    private void TurnOffLighting()
    {
        ExecuteCommand(VerifiedCommands.SetLightingOffCommand());
    }

    // Power & Tray Polling Section
    [ObservableProperty]
    private ChoiceOption<SleepTimerPreset> _selectedSleepTimer;

    [ObservableProperty]
    private ChoiceOption<BatteryWarningPreset> _selectedBatteryWarning;

    [ObservableProperty]
    private ChoiceOption<PowerSaveAction> _selectedPowerSaveAction;

    [ObservableProperty]
    private bool _trayWarningEnabled = true;

    [ObservableProperty]
    private int _pollIntervalSeconds = 45;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBatteryLow))]
    private int _lowBatteryThresholdPercent = 15;

    [ObservableProperty]
    private bool _minimizeToTrayOnClose = true;

    [ObservableProperty]
    private bool _startWithWindows;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasAutostartHint))]
    private string _autostartHintText = string.Empty;

    [ObservableProperty]
    private bool _isAutostartWarning;

    [ObservableProperty]
    private bool _canRepairAutostart;

    public bool HasAutostartHint => !string.IsNullOrEmpty(AutostartHintText);

    partial void OnTrayWarningEnabledChanged(bool value)
    {
        _lowBatteryWarnedForCurrentDip = false;
        LowBatteryBannerVisible = false;
        EvaluateLowBatteryAlert();
        SaveSettings();
    }

    partial void OnMinimizeToTrayOnCloseChanged(bool value) => SaveSettings();

    partial void OnStartWithWindowsChanged(bool value)
    {
        if (_syncingAutostart)
            return;

        var result = _autostartService.SetEnabled(value);
        ApplyAutostartStatus(result.Status, result.Succeeded ? null : result.ErrorMessage);

        if (!result.Succeeded)
            ShowBanner(BannerKind.Warning, result.ErrorMessage ?? "Could not change autostart setting.");
    }

    [RelayCommand]
    private void RepairAutostart()
    {
        var result = _autostartService.SetEnabled(true);
        ApplyAutostartStatus(result.Status, result.Succeeded ? null : result.ErrorMessage);

        if (!result.Succeeded)
            ShowBanner(BannerKind.Warning, result.ErrorMessage ?? "Could not update autostart path.");
        else
            ShowBanner(BannerKind.Success, "Autostart path updated.");
    }

    public void RefreshAutostartStatus()
    {
        ApplyAutostartStatus(_autostartService.GetStatus(), errorOverride: null);
    }

    private void ApplyAutostartStatus(AutostartStatus status, string? errorOverride)
    {
        _syncingAutostart = true;
        try
        {
            StartWithWindows = status.IsActive;
        }
        finally
        {
            _syncingAutostart = false;
        }

        CanRepairAutostart = status.NeedsPathRepair;

        if (!string.IsNullOrWhiteSpace(errorOverride))
        {
            AutostartHintText = errorOverride;
            IsAutostartWarning = true;
            return;
        }

        switch (status.State)
        {
            case AutostartState.DisabledInTaskManager:
                AutostartHintText = "Disabled in Windows Task Manager. Enabling restores the entry.";
                IsAutostartWarning = true;
                break;
            case AutostartState.StalePath:
                AutostartHintText = status.RegisteredExecutablePath is { } path
                    ? $"Outdated path detected: {path}"
                    : "Outdated autostart path detected.";
                IsAutostartWarning = true;
                break;
            case AutostartState.MissingTrayArgument:
                AutostartHintText = "Autostart entry does not start minimized (--tray missing).";
                IsAutostartWarning = true;
                break;
            case AutostartState.UnsupportedHost:
                AutostartHintText = status.ErrorMessage ?? "Autostart is disabled in a development/test process.";
                IsAutostartWarning = false;
                break;
            case AutostartState.Unavailable:
                AutostartHintText = status.ErrorMessage ?? "Autostart is currently unavailable.";
                IsAutostartWarning = true;
                break;
            default:
                AutostartHintText = string.Empty;
                IsAutostartWarning = false;
                break;
        }
    }

    partial void OnPollIntervalSecondsChanged(int value)
    {
        var clamped = Math.Clamp(value, 30, 60);
        if (clamped != value)
        {
            PollIntervalSeconds = clamped;
            return;
        }

        PollIntervalChanged?.Invoke(clamped);
        SaveSettings();
    }

    partial void OnLowBatteryThresholdPercentChanged(int value)
    {
        var clamped = Math.Clamp(value, 5, 50);
        if (clamped != value)
        {
            LowBatteryThresholdPercent = clamped;
            return;
        }

        EvaluateLowBatteryAlert();
        SaveSettings();
    }

    private void SaveSettings()
    {
        try
        {
            _settingsStore?.Save(new AppSettings
            {
                TrayWarningEnabled = TrayWarningEnabled,
                PollIntervalSeconds = PollIntervalSeconds,
                LowBatteryThresholdPercent = LowBatteryThresholdPercent,
                MinimizeToTrayOnClose = MinimizeToTrayOnClose,
                AutoCheckUpdates = AutoCheckUpdates
            });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            ShowBanner(BannerKind.Warning, "Could not save settings");
        }
    }

    [RelayCommand(CanExecute = nameof(CanWrite))]
    private void ApplySleepTimer()
    {
        var res = ExecuteCommand(VerifiedCommands.SetSleepTimerCommand(SelectedSleepTimer.Value));
        if (res.Succeeded)
            RefreshStatusInternal(silentIfError: true);
    }

    [RelayCommand(CanExecute = nameof(CanWrite))]
    private void ApplyBatteryWarning()
    {
        ExecuteCommand(VerifiedCommands.SetBatteryWarningCommand(SelectedBatteryWarning.Value));
    }

    [RelayCommand(CanExecute = nameof(CanWrite))]
    private void ApplyPowerSaveAction()
    {
        ExecuteCommand(VerifiedCommands.SetPowerSaveActionCommand(SelectedPowerSaveAction.Value));
    }

    // Log Section
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLogEntries))]
    private int _logCount;

    public bool HasLogEntries => LogCount > 0;

    [RelayCommand]
    private void ClearLog()
    {
        LogEntries.Clear();
        LogCount = 0;
    }

    // Status Refresh & Read-only Battery Polling
    [RelayCommand]
    private void RefreshStatus() => RefreshStatusInternal(silentIfError: false);

    public void PollBatteryReadOnly() => RefreshStatusInternal(silentIfError: true);

    private void RefreshStatusInternal(bool silentIfError)
    {
        var wired = TryQueryBattery(_wiredTransport, out var battery, out var error);
        if (!wired && !TryQueryBattery(_wirelessTransport, out battery, out _))
        {
            MarkDisconnected(error);
            TrayStateChanged?.Invoke();
            if (!silentIfError)
                ShowBanner(BannerKind.Info, "Not connected");
            return;
        }

        var connectionChanged = !IsConnected || IsWiredConnected != wired;
        IsConnected = true;
        IsWiredConnected = wired;
        IsWirelessConnected = !wired;
        ConnectionLabel = wired ? "Connected" : "Wireless · Read-only";
        DevicePidText = $"0B05:{(wired ? FalchionDevice.Wired : FalchionDevice.Wireless):X4}";
        TransportDetailText = (wired ? _wiredTransport : _wirelessTransport).TransportName;
        StatusError = string.Empty;

        if (connectionChanged)
            ResetSessionState();

        if (wired)
            QueryWiredFirmware();
        else
            Firmware = default;

        ApplyBatteryInfo(wired ? battery : battery with { SleepTimerRaw = null });
        LastUpdatedText = DateTime.Now.ToString("HH:mm:ss");
        EvaluateLowBatteryAlert();
        TrayStateChanged?.Invoke();
    }

    private void QueryWiredFirmware()
    {
        try
        {
            var report = _wiredTransport.Query(StatusQuery.Firmware);
            Firmware = FirmwareStatus.ParseInfo(report, FalchionDevice.Wired);
            StatusError = string.Empty;
        }
        catch (Exception ex) when (IsStatusError(ex))
        {
            Firmware = default;
            StatusError = ex.Message;
        }
    }

    private static bool IsStatusError(Exception ex) =>
        ex is IOException or TimeoutException or InvalidDataException or UnauthorizedAccessException
            or NotSupportedException or ArgumentOutOfRangeException or System.ComponentModel.Win32Exception;

    private static bool TryQueryBattery(IFalchionCommandTransport transport, out BatteryInfo info, out string error)
    {
        try
        {
            info = BatteryStatus.ParseInfo(transport.Query(StatusQuery.Battery));
            error = string.Empty;
            return true;
        }
        catch (Exception ex) when (IsStatusError(ex))
        {
            info = default;
            error = ex.Message;
            return false;
        }
    }

    private void MarkDisconnected(string error)
    {
        IsConnected = false;
        IsWiredConnected = false;
        IsWirelessConnected = false;
        Firmware = default;
        ResetSessionState();
        BatteryPercent = 0;
        BatteryGauge = 0;
        ChargeFlag = 0;
        SleepTimerDecoded = "—";
        SleepTimerRawHex = "—";
        DevicePidText = "—";
        TransportDetailText = "Not connected";
        ConnectionLabel = "Not connected";
        StatusError = error;
        LastUpdatedText = DateTime.Now.ToString("HH:mm:ss");
        LowBatteryBannerVisible = false;
        _lowBatteryWarnedForCurrentDip = false;
    }

    private void ApplyBatteryInfo(BatteryInfo bat)
    {
        BatteryPercent = bat.Percent;
        BatteryGauge = bat.Gauge;
        ChargeFlag = bat.ChargeFlag;
        SleepTimerRawHex = bat.SleepTimerRaw.HasValue ? $"0x{bat.SleepTimerRaw.Value:X2}" : "—";
        SleepTimerDecoded = AppCatalogs.FormatSleepRaw(bat.SleepTimerRaw);

        if (bat.SleepTimerRaw is not { } raw || !Enum.IsDefined((SleepTimerPreset)raw))
        {
            _lastSyncedSleepRaw = null;
            return;
        }

        if (raw != _lastSyncedSleepRaw)
        {
            SelectedSleepTimer = SleepTimers.First(s => (byte)s.Value == raw);
            _lastSyncedSleepRaw = raw;
        }
    }

    private void EvaluateLowBatteryAlert()
    {
        if (!IsConnected || !TrayWarningEnabled)
            return;

        if (ChargeFlag == 1 || BatteryPercent > LowBatteryThresholdPercent + 2)
        {
            _lowBatteryWarnedForCurrentDip = false;
            if (LowBatteryBannerVisible && (ChargeFlag == 1 || BatteryPercent > LowBatteryThresholdPercent))
                LowBatteryBannerVisible = false;
            return;
        }

        if (BatteryPercent <= LowBatteryThresholdPercent && !_lowBatteryWarnedForCurrentDip)
        {
            _lowBatteryWarnedForCurrentDip = true;
            LowBatteryBannerText = $"Low battery ({BatteryPercent}%)";
            LowBatteryBannerVisible = true;
            TrayStateChanged?.Invoke();
        }
    }

    // Command Execution (wired 0B05:193C only, exclusively VerifiedCommand)
    private CommandExecutionResult ExecuteCommand(VerifiedCommand command)
    {
        if (CanWrite)
            QueryWiredFirmware();

        if (!CanWrite || Firmware.Version is null)
        {
            var message = !CanWrite ? WriteHint : "Firmware not readable";
            var blocked = new CommandExecutionResult(
                command,
                IsDryRun: false,
                CommitSent: false,
                EchoMatched: false,
                CommitEchoMatched: false,
                Response65: null,
                CommitResponse65: null,
                TimestampUtc: DateTimeOffset.UtcNow.ToString("O"),
                Error: message);

            ShowBanner(BannerKind.Warning, message);
            TrayStateChanged?.Invoke();
            return blocked;
        }

        CommandExecutionResult result;
        try
        {
            result = _wiredTransport.Execute(command);
        }
        catch (Exception ex) when (IsStatusError(ex))
        {
            result = new CommandExecutionResult(
                command,
                IsDryRun: false,
                CommitSent: false,
                EchoMatched: false,
                CommitEchoMatched: false,
                Response65: null,
                CommitResponse65: null,
                TimestampUtc: DateTimeOffset.UtcNow.ToString("O"),
                Error: ex.Message);
        }

        AddLogEntry(result);
        var persistenceWarning = RecordSetting(command, result.Succeeded);

        if (!result.Succeeded)
            ShowBanner(BannerKind.Danger, $"Failed: {result.Error ?? "Not confirmed"}");
        else if (persistenceWarning is not null)
            ShowBanner(BannerKind.Warning, persistenceWarning);
        else
            ShowBanner(BannerKind.Success, $"Applied: {AppCatalogs.FormatCommandSummary(command)}");

        return result;
    }

    private void AddLogEntry(CommandExecutionResult result)
    {
        LogEntries.Insert(0, new LogEntryViewModel(result));
        while (LogEntries.Count > MaxLogEntries)
            LogEntries.RemoveAt(LogEntries.Count - 1);
        LogCount = LogEntries.Count;
    }

    private void UpdateModifiedCounts()
    {
        ModifiedKeysCount = Keys.Count(k => !k.IsProtected && k.CurrentTargetCode != VerifiedCommands.TargetDefault);
        ModifiedTouchCount = TouchZones.Count(z => z.CurrentTargetCode is { } code && code != VerifiedCommands.TargetDefault);
    }

    private void ShowBanner(BannerKind kind, string message)
    {
        BannerKind = kind;
        BannerMessage = message;
        IsBannerVisible = true;
    }
}
