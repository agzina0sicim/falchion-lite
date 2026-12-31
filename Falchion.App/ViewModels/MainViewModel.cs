using System.Collections.ObjectModel;
using System.IO;
using System.Text.Json;
using Avalonia;
using Avalonia.Media;
using Avalonia.Styling;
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
    private const int MaxFavoriteColors = 12;

    public const string ThemeLight = "light";
    public const string ThemeDark = "dark";
    public const string ThemeSystem = "system";

    private readonly IFalchionCommandTransport _wiredTransport;
    private readonly IFalchionCommandTransport _wirelessTransport;
    private readonly AppSettingsStore? _settingsStore;
    private readonly TouchStateStore? _touchStateStore;
    private readonly ProfileStore? _profileStore;
    private readonly BatteryHistoryStore? _batteryHistoryStore;
    private readonly IAutostartService _autostartService;
    private readonly IAppUpdateService _updateService;
    private readonly INotificationService _notificationService;
    private readonly IDiagnosticsEnvironment _diagnosticsEnv;
    private readonly IGamingModeHookService _gamingModeHook;
    private readonly CrashLogService? _crashLog;
    private readonly Action<Action>? _dispatchToUi;
    private readonly Dictionary<byte, byte> _savedTouchBindings = [];

    private bool _syncingColor;
    private bool _syncingAutostart;
    private bool _loadingSettings;
    private bool _lowBatteryWarnedForCurrentDip;
    private bool _fullBatteryNotified;
    private bool _hasCompletedInitialStatusPoll;
    private bool _asyncRefreshInFlight;
    private byte? _lastSyncedSleepRaw;
    private byte? _lastSyncedPowerSaveRaw;
    private byte? _lastSyncedBatteryWarningRaw;

    public MainViewModel() : this(AppSection.Keys)
    {
    }

    internal MainViewModel(
        AppSection initialSection = AppSection.Keys,
        bool explicitSectionOverride = false,
        INotificationService? notificationService = null,
        CrashLogService? crashLog = null,
        Action<Action>? dispatchToUi = null)
        : this(
            new HidSharpCommandTransport(FalchionDevice.Wired),
            new HidSharpCommandTransport(FalchionDevice.Wireless),
            initialSection,
            AppSettingsStore.ForCurrentUser,
            TouchStateStore.ForCurrentUser,
            new WindowsAutostartService(),
            new GitHubUpdateService(),
            ProfileStore.ForCurrentUser,
            notificationService,
            DefaultDiagnosticsEnvironment.Instance,
            crashLog,
            explicitSectionOverride,
            dispatchToUi,
            BatteryHistoryStore.ForCurrentUser,
            new Win32GamingModeHookService())
    {
    }

    internal MainViewModel(
        IFalchionCommandTransport wired,
        IFalchionCommandTransport wireless,
        AppSection initialSection = AppSection.Keys,
        Func<AppSettingsStore>? createSettingsStore = null,
        Func<TouchStateStore>? createTouchStateStore = null,
        IAutostartService? autostartService = null,
        IAppUpdateService? updateService = null,
        Func<ProfileStore>? createProfileStore = null,
        INotificationService? notificationService = null,
        IDiagnosticsEnvironment? diagnosticsEnv = null,
        CrashLogService? crashLog = null,
        bool explicitSectionOverride = false,
        Action<Action>? dispatchToUi = null,
        Func<BatteryHistoryStore>? createBatteryHistoryStore = null,
        IGamingModeHookService? gamingModeHook = null)
    {
        _wiredTransport = wired;
        _wirelessTransport = wireless;
        _autostartService = autostartService ?? NullAutostartService.Instance;
        _updateService = updateService ?? NullAppUpdateService.Instance;
        _notificationService = notificationService ?? NullNotificationService.Instance;
        _diagnosticsEnv = diagnosticsEnv ?? DefaultDiagnosticsEnvironment.Instance;
        _gamingModeHook = gamingModeHook ?? NullGamingModeHookService.Instance;
        _crashLog = crashLog;
        _dispatchToUi = dispatchToUi;
        _currentSection = initialSection;

        L = new AppLocalizer();

        Keys = new ObservableCollection<KeyCapViewModel>(KeyCapViewModel.BuildDeIsoLayout(L));
        TouchZones = new ObservableCollection<TouchZoneViewModel>(
            AppCatalogs.TouchZones.Select(def => new TouchZoneViewModel(def, L)));
        LogEntries = new ObservableCollection<LogEntryViewModel>();

        LightingPresets = AppCatalogs.LightingPresets;
        VerifiedTargets = AppCatalogs.VerifiedTargets;
        FilteredKeyTargets = new ObservableCollection<ChoiceOption<byte>>(VerifiedTargets);
        TouchLedModes = AppCatalogs.TouchLedModes;
        SleepTimers = AppCatalogs.SleepTimers;
        BatteryWarnings = AppCatalogs.BatteryWarnings;
        PowerSaveActions = AppCatalogs.PowerSaveActions;
        ReactiveSpeeds = AppCatalogs.ReactiveSpeeds;
        LightingSpeedLevels = AppCatalogs.LightingSpeedLevels;
        LightingDirections = AppCatalogs.LightingDirections;
        QuicksandDirections = AppCatalogs.QuicksandDirections;
        LightingWidths = AppCatalogs.LightingWidths;
        DirectLedModes = AppCatalogs.DirectLedModes;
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
        InitializeExtendedLightingDefaults();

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

        if (createProfileStore is not null)
        {
            _profileStore = createProfileStore();
            LoadProfilesFromStore();
        }

        if (createBatteryHistoryStore is not null)
        {
            _batteryHistoryStore = createBatteryHistoryStore();
            LoadBatteryHistory();
        }

        SelectKey(Keys.FirstOrDefault(k => !k.IsProtected) ?? Keys[0]);
        SelectTouchZone(TouchZones[0]);

        if (createSettingsStore is not null)
        {
            _loadingSettings = true;
            try
            {
                var store = createSettingsStore();
                var settings = store.Load();
                ApplySettingsObject(settings, explicitSectionOverride);
                _settingsStore = store;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                ShowBanner(BannerKind.Warning, "Could not load settings");
            }
            finally
            {
                _loadingSettings = false;
            }
        }

        SyncColorDerivedProperties();
        AppLocalizer.Shared.LanguageInternal(L.Language);
        UpdateStatusText = L["Upd_NotChecked"];
        ConflictingProcessesText = L["Info_ConflictsNone"];
        ApplyThemeVariant(_themeMode);
        RefreshAutostartStatus();
        RefreshCrashLogSummary();
        RefreshBatteryAnalytics();
        RefreshStatusInternal(silentIfError: true, announceConnectionChange: false);
        _hasCompletedInitialStatusPoll = true;
    }

    public event Action? TrayStateChanged;
    public event Action<int>? PollIntervalChanged;
    public event Action<BannerKind>? AutoDismissBannerRequested;
    public event Action? LiveColorPreviewRequested;
    public event Action<string>? ThemeModeChanged;

    public AppLocalizer L { get; }

    private string _themeMode = ThemeSystem;
    private bool _isDarkThemeActive;

    public string ThemeMode => _themeMode;
    public bool IsThemeLight => string.Equals(_themeMode, ThemeLight, StringComparison.Ordinal);
    public bool IsThemeDark => string.Equals(_themeMode, ThemeDark, StringComparison.Ordinal);
    public bool IsThemeSystem => string.Equals(_themeMode, ThemeSystem, StringComparison.Ordinal);
    public bool IsDarkThemeActive => _isDarkThemeActive;
    public string ThemeToggleToolTip => _isDarkThemeActive ? L["Theme_SwitchToLight"] : L["Theme_SwitchToDark"];

    public static string NormalizeThemeMode(string? mode) => mode?.Trim().ToLowerInvariant() switch
    {
        ThemeLight => ThemeLight,
        ThemeDark => ThemeDark,
        _ => ThemeSystem
    };

    public static ThemeVariant ToThemeVariant(string? mode) => NormalizeThemeMode(mode) switch
    {
        ThemeLight => ThemeVariant.Light,
        ThemeDark => ThemeVariant.Dark,
        _ => ThemeVariant.Default
    };

    [RelayCommand]
    private void SetThemeMode(string? mode)
    {
        var normalized = NormalizeThemeMode(mode);
        var changed = !string.Equals(_themeMode, normalized, StringComparison.Ordinal);
        _themeMode = normalized;
        ApplyThemeVariant(normalized);
        if (!changed)
            return;

        OnPropertyChanged(nameof(ThemeMode));
        OnPropertyChanged(nameof(IsThemeLight));
        OnPropertyChanged(nameof(IsThemeDark));
        OnPropertyChanged(nameof(IsThemeSystem));
        ThemeModeChanged?.Invoke(normalized);
        SaveSettings();
    }

    [RelayCommand]
    private void ToggleTheme()
    {
        var target = _themeMode switch
        {
            ThemeLight => ThemeDark,
            ThemeDark => ThemeLight,
            _ => _isDarkThemeActive ? ThemeLight : ThemeDark
        };
        SetThemeMode(target);
    }

    public void SetEffectiveDarkTheme(bool isDark)
    {
        if (_isDarkThemeActive == isDark)
            return;

        _isDarkThemeActive = isDark;
        OnPropertyChanged(nameof(IsDarkThemeActive));
        OnPropertyChanged(nameof(ThemeToggleToolTip));
        NotifyPreviewVisualsChanged();
    }

    private void ApplyThemeVariant(string mode)
    {
        var variant = ToThemeVariant(mode);
        if (Application.Current is { } app)
        {
            app.RequestedThemeVariant = variant;
            SetEffectiveDarkTheme(app.ActualThemeVariant == ThemeVariant.Dark);
        }
        else if (variant == ThemeVariant.Dark)
        {
            SetEffectiveDarkTheme(true);
        }
        else if (variant == ThemeVariant.Light)
        {
            SetEffectiveDarkTheme(false);
        }
    }

    public string Language => L.Language;
    public bool IsGerman => L.IsGerman;
    public bool IsEnglish => L.IsEnglish;

    [RelayCommand]
    private void SetLanguage(string? language)
    {
        var normalized = AppLocalizer.Normalize(language);
        if (string.Equals(L.Language, normalized, StringComparison.Ordinal))
            return;

        L.Language = normalized;
        NotifyLocalizedPropertiesChanged();
        SaveSettings();
    }

    private void NotifyLocalizedPropertiesChanged()
    {
        OnPropertyChanged(nameof(Language));
        OnPropertyChanged(nameof(IsGerman));
        OnPropertyChanged(nameof(IsEnglish));
        OnPropertyChanged(nameof(ThemeToggleToolTip));
        OnPropertyChanged(nameof(ResetAllConfirmText));
        OnPropertyChanged(nameof(WriteHint));
        OnPropertyChanged(nameof(ConnectionDetailText));
        OnPropertyChanged(nameof(ChargingText));
        OnPropertyChanged(nameof(BatteryStatusLine));
        OnPropertyChanged(nameof(TrayTooltipText));
        OnPropertyChanged(nameof(TrayBatteryMenuText));
        OnPropertyChanged(nameof(UpdateBannerText));
        OnPropertyChanged(nameof(PickKeyButtonText));
        OnPropertyChanged(nameof(GamingModeStatusText));
        OnPropertyChanged(nameof(SelfTestStatusText));

        ConnectionLabel = !IsConnected
            ? L["Conn_NotConnected"]
            : IsWiredConnected ? L["Conn_Connected"] : L["Conn_WirelessReadOnly"];

        if (!IsCheckingForUpdates && !IsDownloadingUpdate && !IsUpdateAvailable)
            UpdateStatusText = L["Upd_NotChecked"];
        else if (IsUpdateAvailable && _availableRelease is not null)
            UpdateStatusText = L.Format("Upd_Available", _availableRelease.VersionDisplay);

        ConflictingProcessesText = HasConflictingProcesses
            ? string.Join(", ", _lastConflictingProcesses)
            : L["Info_ConflictsNone"];

        foreach (var k in Keys)
            k.NotifyLanguageChanged();
        foreach (var z in TouchZones)
            z.NotifyLanguageChanged();

        var selectedProfileName = SelectedProfile?.Name;
        var profileModels = Profiles.Select(p => p.Profile).ToArray();
        Profiles.Clear();
        foreach (var p in profileModels)
            Profiles.Add(new ProfileItemViewModel(p, L));
        SelectedProfile = selectedProfileName is not null
            ? Profiles.FirstOrDefault(p => string.Equals(p.Name, selectedProfileName, StringComparison.OrdinalIgnoreCase))
            : null;

        RefreshAutostartStatus();
        RefreshBatteryAnalytics();
        TrayStateChanged?.Invoke();
    }

    private void ApplySettingsObject(AppSettings settings, bool explicitSectionOverride)
    {
        TrayWarningEnabled = settings.TrayWarningEnabled;
        PollIntervalSeconds = settings.PollIntervalSeconds;
        LowBatteryThresholdPercent = settings.LowBatteryThresholdPercent;
        MinimizeToTrayOnClose = settings.MinimizeToTrayOnClose;
        AutoCheckUpdates = settings.AutoCheckUpdates;
        FullBatteryNotificationEnabled = settings.FullBatteryNotificationEnabled;
        UpdateNotificationEnabled = settings.UpdateNotificationEnabled;
        CrashLogEnabled = settings.CrashLogEnabled;
        L.Language = settings.Language;
        _themeMode = NormalizeThemeMode(settings.ThemeMode);
        OnPropertyChanged(nameof(ThemeMode));
        OnPropertyChanged(nameof(IsThemeLight));
        OnPropertyChanged(nameof(IsThemeDark));
        OnPropertyChanged(nameof(IsThemeSystem));
        LiveColorPreview = settings.LiveColorPreview;
        SkippedUpdateVersion = settings.SkippedUpdateVersion;
        RememberWindowState = settings.RememberWindowState;
        WindowWidth = settings.WindowWidth;
        WindowHeight = settings.WindowHeight;
        WindowX = settings.WindowX;
        WindowY = settings.WindowY;
        GamingModeBlockAltTab = settings.GamingModeBlockAltTab;
        GamingModeBlockAltF4 = settings.GamingModeBlockAltF4;
        GamingModeBlockWin = settings.GamingModeBlockWin;
        GamingModeFullscreenOnly = settings.GamingModeFullscreenOnly;

        LoadFavoriteColors(settings.FavoriteColors);

        if (!explicitSectionOverride &&
            settings.RememberWindowState &&
            settings.LastSection is { } savedSection &&
            Enum.IsDefined((AppSection)savedSection))
        {
            CurrentSection = (AppSection)savedSection;
        }

        if (_crashLog is not null)
            _crashLog.IsEnabled = settings.CrashLogEnabled;
    }

    private AppSettings BuildCurrentSettings() => new()
    {
        TrayWarningEnabled = TrayWarningEnabled,
        PollIntervalSeconds = PollIntervalSeconds,
        LowBatteryThresholdPercent = LowBatteryThresholdPercent,
        MinimizeToTrayOnClose = MinimizeToTrayOnClose,
        AutoCheckUpdates = AutoCheckUpdates,
        FullBatteryNotificationEnabled = FullBatteryNotificationEnabled,
        UpdateNotificationEnabled = UpdateNotificationEnabled,
        CrashLogEnabled = CrashLogEnabled,
        Language = L.Language,
        ThemeMode = ThemeMode,
        FavoriteColors = FavoriteColors.Select(c => c.Hex).ToList(),
        LiveColorPreview = LiveColorPreview,
        SkippedUpdateVersion = SkippedUpdateVersion,
        RememberWindowState = RememberWindowState,
        LastSection = RememberWindowState ? (int)CurrentSection : null,
        WindowWidth = RememberWindowState ? WindowWidth : null,
        WindowHeight = RememberWindowState ? WindowHeight : null,
        WindowX = RememberWindowState ? WindowX : null,
        WindowY = RememberWindowState ? WindowY : null,
        GamingModeBlockAltTab = GamingModeBlockAltTab,
        GamingModeBlockAltF4 = GamingModeBlockAltF4,
        GamingModeBlockWin = GamingModeBlockWin,
        GamingModeFullscreenOnly = GamingModeFullscreenOnly
    };

    // Collections & Catalogs
    public ObservableCollection<KeyCapViewModel> Keys { get; }
    public ObservableCollection<TouchZoneViewModel> TouchZones { get; }
    public ObservableCollection<LogEntryViewModel> LogEntries { get; }
    public ObservableCollection<ChoiceOption<byte>> FilteredKeyTargets { get; }
    public ObservableCollection<ColorSwatch> FavoriteColors { get; } = [];

    public IReadOnlyList<LightingPresetInfo> LightingPresets { get; }
    public IReadOnlyList<ChoiceOption<byte>> VerifiedTargets { get; }
    public IReadOnlyList<ChoiceOption<TouchLedMode>> TouchLedModes { get; }
    public IReadOnlyList<ChoiceOption<SleepTimerPreset>> SleepTimers { get; }
    public IReadOnlyList<ChoiceOption<BatteryWarningPreset>> BatteryWarnings { get; }
    public IReadOnlyList<ChoiceOption<PowerSaveAction>> PowerSaveActions { get; }
    public IReadOnlyList<ChoiceOption<ReactiveSpeed>> ReactiveSpeeds { get; }
    public IReadOnlyList<ChoiceOption<LightingSpeedLevel>> LightingSpeedLevels { get; }
    public IReadOnlyList<ChoiceOption<LightingDirection>> LightingDirections { get; }
    public IReadOnlyList<ChoiceOption<LightingDirection>> QuicksandDirections { get; }
    public IReadOnlyList<ChoiceOption<LightingWidth>> LightingWidths { get; }
    public IReadOnlyList<ChoiceOption<DirectLedMode>> DirectLedModes { get; }
    public IReadOnlyList<ColorSwatch> ColorSwatches { get; }
    public IReadOnlyList<int> QuickBrightnessSteps { get; }

    // Busy State
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NotBusy))]
    [NotifyPropertyChangedFor(nameof(CanWrite))]
    [NotifyCanExecuteChangedFor(nameof(RefreshStatusCommand))]
    [NotifyCanExecuteChangedFor(nameof(ApplySelectedKeyCommand))]
    [NotifyCanExecuteChangedFor(nameof(DisableSelectedKeyCommand))]
    [NotifyCanExecuteChangedFor(nameof(ResetSelectedKeyCommand))]
    [NotifyCanExecuteChangedFor(nameof(ConfirmResetAllModifiedKeysCommand))]
    [NotifyCanExecuteChangedFor(nameof(ApplySelectedTouchZoneCommand))]
    [NotifyCanExecuteChangedFor(nameof(ResetSelectedTouchZoneCommand))]
    [NotifyCanExecuteChangedFor(nameof(SelectTouchLedModeCommand))]
    [NotifyCanExecuteChangedFor(nameof(ApplyLightingCommand))]
    [NotifyCanExecuteChangedFor(nameof(TurnOffLightingCommand))]
    [NotifyCanExecuteChangedFor(nameof(ApplyDirectLedFrameCommand))]
    [NotifyCanExecuteChangedFor(nameof(ExitDirectLedModeCommand))]
    [NotifyCanExecuteChangedFor(nameof(ApplySleepTimerCommand))]
    [NotifyCanExecuteChangedFor(nameof(ApplyBatteryWarningCommand))]
    [NotifyCanExecuteChangedFor(nameof(ApplyPowerSaveActionCommand))]
    [NotifyCanExecuteChangedFor(nameof(ApplySelectedProfileCommand))]
    [NotifyCanExecuteChangedFor(nameof(RunStageASelfTestCommand))]
    [NotifyCanExecuteChangedFor(nameof(RequestStageBSelfTestCommand))]
    [NotifyCanExecuteChangedFor(nameof(ConfirmStageBSelfTestCommand))]
    private bool _isBusy;

    [ObservableProperty]
    private string _busyText = string.Empty;

    public bool NotBusy => !IsBusy;

    private void SetBusy(bool busy, string? text = null)
    {
        IsBusy = busy;
        BusyText = busy ? text ?? string.Empty : string.Empty;
    }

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
        {
            RefreshAutostartStatus();
            RefreshBatteryAnalytics();
        }
        else if (value == AppSection.Log)
        {
            RefreshEnvironmentDiagnostics();
        }

        if (value != AppSection.Keys && IsPickingKey)
            IsPickingKey = false;

        if (!_loadingSettings && RememberWindowState)
            SaveSettings();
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
    [NotifyPropertyChangedFor(nameof(ChargeFlagRawText))]
    [NotifyPropertyChangedFor(nameof(BatteryGaugeRawText))]
    [NotifyPropertyChangedFor(nameof(IsBatteryLow))]
    [NotifyPropertyChangedFor(nameof(TrayBatteryMenuText))]
    private bool _isConnected;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDisconnected))]
    [NotifyPropertyChangedFor(nameof(CanWrite))]
    [NotifyPropertyChangedFor(nameof(ShowWriteHint))]
    [NotifyPropertyChangedFor(nameof(WriteHint))]
    [NotifyPropertyChangedFor(nameof(ConnectionDetailText))]
    [NotifyPropertyChangedFor(nameof(SleepSourceBadgeKey))]
    [NotifyCanExecuteChangedFor(nameof(ApplySelectedKeyCommand))]
    [NotifyCanExecuteChangedFor(nameof(DisableSelectedKeyCommand))]
    [NotifyCanExecuteChangedFor(nameof(ResetSelectedKeyCommand))]
    [NotifyCanExecuteChangedFor(nameof(ConfirmResetAllModifiedKeysCommand))]
    [NotifyCanExecuteChangedFor(nameof(ApplySelectedTouchZoneCommand))]
    [NotifyCanExecuteChangedFor(nameof(ResetSelectedTouchZoneCommand))]
    [NotifyCanExecuteChangedFor(nameof(SelectTouchLedModeCommand))]
    [NotifyCanExecuteChangedFor(nameof(ApplyLightingCommand))]
    [NotifyCanExecuteChangedFor(nameof(TurnOffLightingCommand))]
    [NotifyCanExecuteChangedFor(nameof(ApplyDirectLedFrameCommand))]
    [NotifyCanExecuteChangedFor(nameof(ExitDirectLedModeCommand))]
    [NotifyCanExecuteChangedFor(nameof(ApplySleepTimerCommand))]
    [NotifyCanExecuteChangedFor(nameof(ApplyBatteryWarningCommand))]
    [NotifyCanExecuteChangedFor(nameof(ApplyPowerSaveActionCommand))]
    [NotifyCanExecuteChangedFor(nameof(ApplySelectedProfileCommand))]
    [NotifyCanExecuteChangedFor(nameof(RequestStageBSelfTestCommand))]
    [NotifyCanExecuteChangedFor(nameof(ConfirmStageBSelfTestCommand))]
    private bool _isWiredConnected;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FirmwareVersion))]
    private FirmwareInfo _firmware;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ConnectionDetailText))]
    private bool _isWirelessConnected;

    public bool IsDisconnected => !IsConnected;
    public bool CanWrite => IsWiredConnected && _wiredTransport.SupportsWrites && !IsBusy;
    public bool ShowWriteHint => !IsWiredConnected || !_wiredTransport.SupportsWrites;
    public string WriteHint => !IsWiredConnected ? L["Write_WiredOnly"] : L["Write_ReadOnly"];

    public string SleepSourceBadgeKey => IsWiredConnected ? "State_DeviceRead" : "State_SessionOnly";

    [ObservableProperty]
    private string _connectionLabel = "Not connected";

    public string ConnectionDetailText =>
        IsWiredConnected ? L["Conn_Detail_Wired"] :
        IsWirelessConnected ? L["Conn_Detail_Wireless"] :
        L["Conn_NotConnected"];

    public string FirmwareVersion => Firmware.Version ?? "—";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BatterySummaryText))]
    [NotifyPropertyChangedFor(nameof(BatteryHeroText))]
    [NotifyPropertyChangedFor(nameof(BatteryStatusLine))]
    [NotifyPropertyChangedFor(nameof(IsBatteryLow))]
    [NotifyPropertyChangedFor(nameof(TrayBatteryMenuText))]
    private int _batteryPercent;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BatteryGaugeRawText))]
    private int _batteryGauge;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ChargingText))]
    [NotifyPropertyChangedFor(nameof(ChargeFlagRawText))]
    [NotifyPropertyChangedFor(nameof(BatterySummaryText))]
    [NotifyPropertyChangedFor(nameof(BatteryStatusLine))]
    [NotifyPropertyChangedFor(nameof(IsBatteryLow))]
    [NotifyPropertyChangedFor(nameof(TrayBatteryMenuText))]
    private byte _chargeFlag;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BatteryStatusLine))]
    private string _sleepTimerDecoded = "—";

    [ObservableProperty]
    private string _sleepTimerRawHex = "—";

    [ObservableProperty]
    private string _powerSaveRawHex = "—";

    [ObservableProperty]
    private string _batteryWarningRawHex = "—";

    [ObservableProperty]
    private string _devicePidText = "—";

    [ObservableProperty]
    private string _transportDetailText = "Not connected";

    [ObservableProperty]
    private string _lastUpdatedText = "—";

    [ObservableProperty]
    private string _statusError = string.Empty;

    partial void OnStatusErrorChanged(string value)
    {
        StatusErrorDisplay = string.IsNullOrEmpty(value) ? "—" : value;
    }

    public string ChargingText => !IsConnected
        ? "—"
        : ChargeFlag switch
        {
            1 => L["Charge_Charging"],
            0 => L["Charge_OnBattery"],
            _ => L["Common_Unknown"]
        };

    public string BatteryHeroText => IsConnected ? $"{BatteryPercent}%" : "—";

    public string BatterySummaryText => !IsConnected
        ? string.Empty
        : ChargeFlag == 1
            ? $"{BatteryPercent}% · {L["Charge_Charging"]}"
            : $"{BatteryPercent}%";

    public string BatteryStatusLine => !IsConnected
        ? L["Conn_NotConnected"]
        : SleepTimerDecoded switch
        {
            "—" => ChargingText,
            "Never" => $"{ChargingText} · {L["Sleep_Label"]}: {L["Common_Never"]}",
            _ => $"{ChargingText} · {L["Sleep_Label"]}: {L.TranslateSleepShort(ParseSleepByte(SleepTimerRawHex))}"
        };

    private static byte? ParseSleepByte(string rawHex) =>
        rawHex.StartsWith("0x", StringComparison.OrdinalIgnoreCase) &&
        byte.TryParse(rawHex.AsSpan(2), System.Globalization.NumberStyles.HexNumber, null, out var b)
            ? b
            : null;

    public bool IsBatteryLow => IsConnected && BatteryPercent <= LowBatteryThresholdPercent && ChargeFlag != 1;

    public string TrayTooltipText => IsUpdateAvailable
        ? $"Falchion Lite · {L["Tray_UpdateAvailable"]}"
        : "Falchion Lite";

    public string TrayBatteryMenuText => !IsConnected
        ? L.Format("Tray_Battery", "—")
        : ChargeFlag == 1
            ? L.Format("Tray_Battery", $"{BatteryPercent}% · {L["Charge_Charging"]}")
            : L.Format("Tray_Battery", $"{BatteryPercent}%");

    public IBrush TouchBarPreviewBrush
    {
        get
        {
            if (IsTouchLedBatteryMode)
            {
                if (!IsConnected)
                    return new SolidColorBrush(_isDarkThemeActive ? Color.FromRgb(0x73, 0x7F, 0x92) : Color.FromRgb(0x74, 0x7E, 0x8E));
                return IsBatteryLow
                    ? new SolidColorBrush(_isDarkThemeActive ? Color.FromRgb(0xEF, 0x44, 0x44) : Color.FromRgb(0xDC, 0x26, 0x26))
                    : new SolidColorBrush(_isDarkThemeActive ? Color.FromRgb(0x34, 0xD3, 0x99) : Color.FromRgb(0x16, 0xA3, 0x4A));
            }

            return LightingIsOff
                ? new SolidColorBrush(_isDarkThemeActive ? Color.FromRgb(0x34, 0x3E, 0x52) : Color.FromRgb(0xCB, 0xD2, 0xDC))
                : PreviewBrush;
        }
    }

    public double TouchBarPreviewHeight
    {
        get
        {
            if (IsTouchLedBatteryMode && IsConnected)
                return Math.Max(14, Math.Round(186.0 * Math.Clamp(BatteryPercent, 0, 100) / 100.0));
            return LightingIsOff ? 36 : 148;
        }
    }

    public IBrush KeyboardStageBorderBrush => LightingIsOff
        ? new SolidColorBrush(_isDarkThemeActive ? Color.FromRgb(0x25, 0x2C, 0x3B) : Color.FromRgb(0xCB, 0xD2, 0xDC))
        : new SolidColorBrush(Color.FromArgb(_isDarkThemeActive ? (byte)0x55 : (byte)0x88, LightR, LightG, LightB));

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
    private string _targetSearchText = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasModifiedKeys))]
    [NotifyPropertyChangedFor(nameof(ResetAllConfirmText))]
    [NotifyCanExecuteChangedFor(nameof(RequestResetAllModifiedKeysCommand))]
    [NotifyCanExecuteChangedFor(nameof(ConfirmResetAllModifiedKeysCommand))]
    private int _modifiedKeysCount;

    [ObservableProperty]
    private bool _isResetAllConfirmVisible;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PickKeyButtonText))]
    private bool _isPickingKey;

    public bool CanEditSelectedKey => SelectedKey is { IsProtected: false };
    public bool HasModifiedKeys => ModifiedKeysCount > 0;
    public string ResetAllConfirmText => L.Format("Keys_ResetAllConfirm", ModifiedKeysCount);
    public string PickKeyButtonText => IsPickingKey ? L["Keys_PickingKey"] : L["Keys_PickKey"];

    [RelayCommand]
    private void TogglePickKey() => IsPickingKey = !IsPickingKey;

    [RelayCommand]
    private void CancelPickKey() => IsPickingKey = false;

    public bool TryPickKeyFromInput(Avalonia.Input.PhysicalKey physicalKey, Avalonia.Input.Key logicalKey)
    {
        if (!IsPickingKey)
            return false;

        if (logicalKey == Avalonia.Input.Key.Escape && physicalKey != Avalonia.Input.PhysicalKey.Escape)
        {
            IsPickingKey = false;
            return true;
        }

        var label = MapPhysicalKeyToDeIsoLabel(physicalKey) ?? MapLogicalKeyToDeIsoLabel(logicalKey);
        IsPickingKey = false;

        if (label is not null && Keys.FirstOrDefault(k => string.Equals(k.Label, label, StringComparison.OrdinalIgnoreCase)) is { } match)
        {
            SelectKey(match);
            return true;
        }

        ShowBanner(BannerKind.Info, L["Keys_PickNotMapped"]);
        return true;
    }

    private static string? MapPhysicalKeyToDeIsoLabel(Avalonia.Input.PhysicalKey key) => key switch
    {
        Avalonia.Input.PhysicalKey.Escape => "Esc",
        Avalonia.Input.PhysicalKey.Digit1 => "1",
        Avalonia.Input.PhysicalKey.Digit2 => "2",
        Avalonia.Input.PhysicalKey.Digit3 => "3",
        Avalonia.Input.PhysicalKey.Digit4 => "4",
        Avalonia.Input.PhysicalKey.Digit5 => "5",
        Avalonia.Input.PhysicalKey.Digit6 => "6",
        Avalonia.Input.PhysicalKey.Digit7 => "7",
        Avalonia.Input.PhysicalKey.Digit8 => "8",
        Avalonia.Input.PhysicalKey.Digit9 => "9",
        Avalonia.Input.PhysicalKey.Digit0 => "0",
        Avalonia.Input.PhysicalKey.Minus => "ß",
        Avalonia.Input.PhysicalKey.Equal => "´",
        Avalonia.Input.PhysicalKey.Backspace => "Backspace",
        Avalonia.Input.PhysicalKey.Insert => "Ins",
        Avalonia.Input.PhysicalKey.Tab => "Tab",
        Avalonia.Input.PhysicalKey.Q => "Q",
        Avalonia.Input.PhysicalKey.W => "W",
        Avalonia.Input.PhysicalKey.E => "E",
        Avalonia.Input.PhysicalKey.R => "R",
        Avalonia.Input.PhysicalKey.T => "T",
        Avalonia.Input.PhysicalKey.Y => "Z",
        Avalonia.Input.PhysicalKey.U => "U",
        Avalonia.Input.PhysicalKey.I => "I",
        Avalonia.Input.PhysicalKey.O => "O",
        Avalonia.Input.PhysicalKey.P => "P",
        Avalonia.Input.PhysicalKey.BracketLeft => "Ü",
        Avalonia.Input.PhysicalKey.BracketRight => "+",
        Avalonia.Input.PhysicalKey.Enter => "Enter",
        Avalonia.Input.PhysicalKey.Delete => "Del",
        Avalonia.Input.PhysicalKey.CapsLock => "Caps Lock",
        Avalonia.Input.PhysicalKey.A => "A",
        Avalonia.Input.PhysicalKey.S => "S",
        Avalonia.Input.PhysicalKey.D => "D",
        Avalonia.Input.PhysicalKey.F => "F",
        Avalonia.Input.PhysicalKey.G => "G",
        Avalonia.Input.PhysicalKey.H => "H",
        Avalonia.Input.PhysicalKey.J => "J",
        Avalonia.Input.PhysicalKey.K => "K",
        Avalonia.Input.PhysicalKey.L => "L",
        Avalonia.Input.PhysicalKey.Semicolon => "Ö",
        Avalonia.Input.PhysicalKey.Quote => "Ä",
        Avalonia.Input.PhysicalKey.Backslash => "#",
        Avalonia.Input.PhysicalKey.PageUp => "PgUp",
        Avalonia.Input.PhysicalKey.ShiftLeft => "Shift L",
        Avalonia.Input.PhysicalKey.IntlBackslash => "<>|",
        Avalonia.Input.PhysicalKey.Z => "Y",
        Avalonia.Input.PhysicalKey.X => "X",
        Avalonia.Input.PhysicalKey.C => "C",
        Avalonia.Input.PhysicalKey.V => "V",
        Avalonia.Input.PhysicalKey.B => "B",
        Avalonia.Input.PhysicalKey.N => "N",
        Avalonia.Input.PhysicalKey.M => "M",
        Avalonia.Input.PhysicalKey.Comma => ",",
        Avalonia.Input.PhysicalKey.Period => ".",
        Avalonia.Input.PhysicalKey.Slash => "-",
        Avalonia.Input.PhysicalKey.ShiftRight => "Shift R",
        Avalonia.Input.PhysicalKey.ArrowUp => "↑",
        Avalonia.Input.PhysicalKey.PageDown => "PgDn",
        Avalonia.Input.PhysicalKey.ControlLeft => "Ctrl L",
        Avalonia.Input.PhysicalKey.MetaLeft => "Win",
        Avalonia.Input.PhysicalKey.AltLeft => "Alt",
        Avalonia.Input.PhysicalKey.Space => "Space",
        Avalonia.Input.PhysicalKey.AltRight => "AltGr",
        Avalonia.Input.PhysicalKey.ControlRight => "Ctrl R",
        Avalonia.Input.PhysicalKey.ArrowLeft => "←",
        Avalonia.Input.PhysicalKey.ArrowDown => "↓",
        Avalonia.Input.PhysicalKey.ArrowRight => "→",
        _ => null
    };

    private static string? MapLogicalKeyToDeIsoLabel(Avalonia.Input.Key key) => key switch
    {
        Avalonia.Input.Key.Escape => "Esc",
        Avalonia.Input.Key.Back => "Backspace",
        Avalonia.Input.Key.Tab => "Tab",
        Avalonia.Input.Key.Return => "Enter",
        Avalonia.Input.Key.Space => "Space",
        Avalonia.Input.Key.Insert => "Ins",
        Avalonia.Input.Key.Delete => "Del",
        Avalonia.Input.Key.PageUp => "PgUp",
        Avalonia.Input.Key.PageDown => "PgDn",
        Avalonia.Input.Key.Left => "←",
        Avalonia.Input.Key.Right => "→",
        Avalonia.Input.Key.Up => "↑",
        Avalonia.Input.Key.Down => "↓",
        >= Avalonia.Input.Key.A and <= Avalonia.Input.Key.Z => key.ToString(),
        >= Avalonia.Input.Key.D0 and <= Avalonia.Input.Key.D9 => key.ToString()[1..],
        _ => null
    };

    partial void OnTargetSearchTextChanged(string value)
    {
        var query = value?.Trim() ?? string.Empty;
        FilteredKeyTargets.Clear();
        foreach (var option in VerifiedTargets)
        {
            if (string.IsNullOrEmpty(query) ||
                option.Label.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                L.TranslateTarget(option.Value).Contains(query, StringComparison.OrdinalIgnoreCase))
            {
                FilteredKeyTargets.Add(option);
            }
        }

        if (FilteredKeyTargets.Count > 0 && !FilteredKeyTargets.Contains(SelectedKeyTarget))
            SelectedKeyTarget = FilteredKeyTargets[0];
    }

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
        {
            var option = AppCatalogs.FindTargetOption(key.CurrentTargetCode);
            if (!FilteredKeyTargets.Contains(option))
                TargetSearchText = string.Empty;
            SelectedKeyTarget = option;
        }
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

    [RelayCommand(CanExecute = nameof(HasModifiedKeys))]
    private void RequestResetAllModifiedKeys()
    {
        if (HasModifiedKeys)
            IsResetAllConfirmVisible = true;
    }

    [RelayCommand]
    private void CancelResetAllModifiedKeys() => IsResetAllConfirmVisible = false;

    [RelayCommand(CanExecute = nameof(CanWrite))]
    private void ConfirmResetAllModifiedKeys()
    {
        IsResetAllConfirmVisible = false;
        var modified = Keys
            .Where(k => !k.IsProtected && k.FirmwareKeyCode.HasValue && k.CurrentTargetCode != VerifiedCommands.TargetDefault)
            .ToList();

        if (modified.Count == 0)
            return;

        SetBusy(true, L["State_Busy_ResetAll"]);
        try
        {
            var resetCount = 0;
            foreach (var key in modified)
            {
                var res = ExecuteCommand(VerifiedCommands.ResetActionToDefaultCommand(key.FirmwareKeyCode!.Value));
                if (!res.Succeeded)
                    return;
                resetCount++;
            }

            ShowBanner(BannerKind.Success, L.Format("Msg_ResetAllDone", resetCount));
        }
        finally
        {
            SetBusy(false);
        }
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
    [NotifyPropertyChangedFor(nameof(SelectedPresetSupportsDoubleColor))]
    [NotifyPropertyChangedFor(nameof(SelectedPresetSupportsRandom))]
    [NotifyPropertyChangedFor(nameof(SelectedPresetSupportsDirection))]
    [NotifyPropertyChangedFor(nameof(SelectedPresetSupportsQuicksandDirection))]
    [NotifyPropertyChangedFor(nameof(SelectedPresetSupportsWidth))]
    [NotifyPropertyChangedFor(nameof(SelectedPresetSupportsBackground))]
    [NotifyPropertyChangedFor(nameof(SelectedPresetSupportsGradientStops))]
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

    [ObservableProperty]
    private bool _liveColorPreview;

    [ObservableProperty]
    private bool _hasFavoriteColors;

    public bool SelectedPresetSupportsColor => SelectedLightingPreset.SupportsColor;
    public bool SelectedPresetSupportsSpeed => SelectedLightingPreset.SupportsSpeed;
    public bool SelectedPresetSupportsBrightness => SelectedLightingPreset.SupportsBrightness;

    partial void OnLiveColorPreviewChanged(bool value)
    {
        if (!_loadingSettings)
            SaveSettings();
    }

    partial void OnLightRChanged(byte value)
    {
        if (!_syncingColor)
        {
            SyncColorDerivedProperties();
            RequestLiveColorPreview();
        }
    }

    partial void OnLightGChanged(byte value)
    {
        if (!_syncingColor)
        {
            SyncColorDerivedProperties();
            RequestLiveColorPreview();
        }
    }

    partial void OnLightBChanged(byte value)
    {
        if (!_syncingColor)
        {
            SyncColorDerivedProperties();
            RequestLiveColorPreview();
        }
    }

    partial void OnBrightnessPercentChanged(int value)
    {
        if (!_syncingColor)
            RequestLiveColorPreview();
    }

    partial void OnSelectedReactiveSpeedChanged(ChoiceOption<ReactiveSpeed> value)
    {
        if (!_syncingColor)
        {
            _syncingColor = true;
            try
            {
                var level = FromReactiveSpeed(value.Value);
                SelectedLightingSpeedLevel = LightingSpeedLevels.First(s => s.Value == level);
            }
            finally
            {
                _syncingColor = false;
            }
            if (SelectedPresetSupportsSpeed)
                RequestLiveColorPreview();
        }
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

            RequestLiveColorPreview();
        }
        else
        {
            HexColorError = "#RRGGBB";
        }
    }

    private void RequestLiveColorPreview()
    {
        if (LiveColorPreview && CanWrite && SelectedPresetSupportsColor && !LightingIsOff)
            LiveColorPreviewRequested?.Invoke();
    }

    public void SendLiveColorPreview()
    {
        if (!LiveColorPreview || !CanWrite || !SelectedPresetSupportsColor || LightingIsOff)
            return;

        ExecuteCommand(BuildCurrentLightingCommand(), commitOverride: false, showSuccessBanner: false);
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
        NotifyPreviewVisualsChanged();
    }

    private void NotifyPreviewVisualsChanged()
    {
        OnPropertyChanged(nameof(TouchBarPreviewBrush));
        OnPropertyChanged(nameof(TouchBarPreviewHeight));
        OnPropertyChanged(nameof(KeyboardStageBorderBrush));
    }

    partial void OnLightingIsOffChanged(bool value)
    {
        NotifyPreviewVisualsChanged();
        if (IsConnected)
            RecordBatterySampleIfNeeded((byte)BatteryPercent, ChargeFlag);
    }

    partial void OnSelectedTouchLedModeChanged(ChoiceOption<TouchLedMode> value) => NotifyPreviewVisualsChanged();

    private void LoadFavoriteColors(IEnumerable<string>? hexColors)
    {
        FavoriteColors.Clear();
        if (hexColors is not null)
        {
            foreach (var raw in hexColors)
            {
                if (FavoriteColors.Count >= MaxFavoriteColors)
                    break;
                if (TryParseHexColor(raw, out var normalized, out var r, out var g, out var b) &&
                    !FavoriteColors.Any(c => string.Equals(c.Hex, normalized, StringComparison.OrdinalIgnoreCase)))
                {
                    FavoriteColors.Add(new ColorSwatch(normalized, normalized, r, g, b));
                }
            }
        }

        HasFavoriteColors = FavoriteColors.Count > 0;
    }

    private static bool TryParseHexColor(string? input, out string normalizedHex, out byte r, out byte g, out byte b)
    {
        normalizedHex = string.Empty;
        r = g = b = 0;
        if (string.IsNullOrWhiteSpace(input))
            return false;

        var raw = input.Trim().TrimStart('#');
        if (raw.Length != 6 ||
            !byte.TryParse(raw.AsSpan(0, 2), System.Globalization.NumberStyles.HexNumber, null, out r) ||
            !byte.TryParse(raw.AsSpan(2, 2), System.Globalization.NumberStyles.HexNumber, null, out g) ||
            !byte.TryParse(raw.AsSpan(4, 2), System.Globalization.NumberStyles.HexNumber, null, out b))
        {
            return false;
        }

        normalizedHex = $"#{r:X2}{g:X2}{b:X2}";
        return true;
    }

    [RelayCommand]
    private void AddFavoriteColor()
    {
        var hex = $"#{LightR:X2}{LightG:X2}{LightB:X2}";
        if (FavoriteColors.Any(c => string.Equals(c.Hex, hex, StringComparison.OrdinalIgnoreCase)))
            return;

        if (FavoriteColors.Count >= MaxFavoriteColors)
        {
            ShowBanner(BannerKind.Warning, L["Msg_FavoriteLimit"]);
            return;
        }

        FavoriteColors.Add(new ColorSwatch(hex, hex, LightR, LightG, LightB));
        HasFavoriteColors = true;
        SaveSettings();
        ShowBanner(BannerKind.Success, L["Msg_FavoriteAdded"]);
    }

    [RelayCommand]
    private void RemoveFavoriteColor(ColorSwatch? swatch)
    {
        if (swatch is null)
            return;

        if (FavoriteColors.Remove(swatch))
        {
            HasFavoriteColors = FavoriteColors.Count > 0;
            SaveSettings();
        }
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

        RequestLiveColorPreview();
    }

    [RelayCommand]
    private void SetBrightnessQuick(int value)
    {
        BrightnessPercent = Math.Clamp(value, 0, 100);
    }

    [RelayCommand(CanExecute = nameof(CanWrite))]
    private void ApplyLighting()
    {
        ExecuteCommand(BuildCurrentLightingCommand());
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
    private bool _fullBatteryNotificationEnabled;

    [ObservableProperty]
    private bool _updateNotificationEnabled = true;

    [ObservableProperty]
    private bool _crashLogEnabled = true;

    [ObservableProperty]
    private bool _rememberWindowState = true;

    [ObservableProperty]
    private double? _windowWidth;

    [ObservableProperty]
    private double? _windowHeight;

    [ObservableProperty]
    private int? _windowX;

    [ObservableProperty]
    private int? _windowY;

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
    private string? _autostartHintToolTip;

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

    partial void OnFullBatteryNotificationEnabledChanged(bool value)
    {
        _fullBatteryNotified = false;
        SaveSettings();
    }

    partial void OnUpdateNotificationEnabledChanged(bool value) => SaveSettings();

    partial void OnCrashLogEnabledChanged(bool value)
    {
        if (_crashLog is not null)
            _crashLog.IsEnabled = value;
        SaveSettings();
    }

    partial void OnRememberWindowStateChanged(bool value) => SaveSettings();

    partial void OnMinimizeToTrayOnCloseChanged(bool value) => SaveSettings();

    public void SaveWindowBounds(double width, double height, int x, int y)
    {
        if (!RememberWindowState || width < 600 || height < 400)
            return;

        WindowWidth = Math.Round(width);
        WindowHeight = Math.Round(height);
        WindowX = x;
        WindowY = y;
        SaveSettings();
    }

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
        UpdateAutostartDiagnostics(status);

        if (!string.IsNullOrWhiteSpace(errorOverride))
        {
            AutostartHintText = errorOverride;
            AutostartHintToolTip = null;
            IsAutostartWarning = true;
            return;
        }

        AutostartHintToolTip = null;
        switch (status.State)
        {
            case AutostartState.DisabledInTaskManager:
                AutostartHintText = L["Auto_DisabledInTm"];
                IsAutostartWarning = true;
                break;
            case AutostartState.StalePath:
                AutostartHintText = L["Auto_StalePath"];
                AutostartHintToolTip = status.RegisteredExecutablePath;
                IsAutostartWarning = true;
                break;
            case AutostartState.MissingTrayArgument:
                AutostartHintText = L["Auto_MissingTray"];
                IsAutostartWarning = true;
                break;
            case AutostartState.UnsupportedHost:
                AutostartHintText = L.IsGerman ? L["Auto_Unsupported"] : (status.ErrorMessage ?? L["Auto_Unsupported"]);
                IsAutostartWarning = false;
                break;
            case AutostartState.Unavailable:
                AutostartHintText = L.IsGerman ? L["Auto_Unavailable"] : (status.ErrorMessage ?? L["Auto_Unavailable"]);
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
        if (_loadingSettings)
            return;

        try
        {
            _settingsStore?.Save(BuildCurrentSettings());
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
            RefreshStatusInternal(silentIfError: true, announceConnectionChange: false);
    }

    [RelayCommand(CanExecute = nameof(CanWrite))]
    private void ApplyBatteryWarning()
    {
        var res = ExecuteCommand(VerifiedCommands.SetBatteryWarningCommand(SelectedBatteryWarning.Value));
        if (res.Succeeded)
            RefreshStatusInternal(silentIfError: true, announceConnectionChange: false);
    }

    [RelayCommand(CanExecute = nameof(CanWrite))]
    private void ApplyPowerSaveAction()
    {
        var res = ExecuteCommand(VerifiedCommands.SetPowerSaveActionCommand(SelectedPowerSaveAction.Value));
        if (res.Succeeded)
            RefreshStatusInternal(silentIfError: true, announceConnectionChange: false);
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
        FilteredLogEntries.Clear();
        LogCount = 0;
        OnPropertyChanged(nameof(HasFilteredLogEntries));
    }

    // Status Refresh & Read-only Battery Polling
    [RelayCommand(CanExecute = nameof(NotBusy))]
    private void RefreshStatus() => RefreshStatusInternal(silentIfError: false, announceConnectionChange: true);

    public void PollBatteryReadOnly() => RefreshStatusInternal(silentIfError: true, announceConnectionChange: true);

    public async Task RefreshStatusAsync(bool silentIfError = false)
    {
        if (_dispatchToUi is null)
        {
            RefreshStatusInternal(silentIfError, announceConnectionChange: true);
            return;
        }

        if (_asyncRefreshInFlight)
            return;

        _asyncRefreshInFlight = true;
        SetBusy(true, L["State_Busy_Refresh"]);
        try
        {
            var probeResult = await Task.Run(ProbeStatusSnapshot).ConfigureAwait(false);
            _dispatchToUi(() =>
            {
                ApplyStatusSnapshot(probeResult, silentIfError, announceConnectionChange: true);
                SetBusy(false);
                _asyncRefreshInFlight = false;
            });
        }
        catch
        {
            _dispatchToUi(() =>
            {
                SetBusy(false);
                _asyncRefreshInFlight = false;
            });
        }
    }

    private sealed record StatusProbeSnapshot(
        bool Found,
        bool Wired,
        BatteryInfo Battery,
        FirmwareInfo Firmware,
        string Error,
        string TransportName);

    private StatusProbeSnapshot ProbeStatusSnapshot()
    {
        var wired = TryQueryBattery(_wiredTransport, out var battery, out var error);
        if (!wired && !TryQueryBattery(_wirelessTransport, out battery, out _))
            return new StatusProbeSnapshot(false, false, default, default, error, "Not connected");

        FirmwareInfo fw = default;
        var fwError = string.Empty;
        if (wired)
        {
            try
            {
                var report = _wiredTransport.Query(StatusQuery.Firmware);
                fw = FirmwareStatus.ParseInfo(report, FalchionDevice.Wired);
            }
            catch (Exception ex) when (IsStatusError(ex))
            {
                fwError = ex.Message;
            }
        }

        var transportName = (wired ? _wiredTransport : _wirelessTransport).TransportName;
        return new StatusProbeSnapshot(true, wired, battery, fw, fwError, transportName);
    }

    private void RefreshStatusInternal(bool silentIfError, bool announceConnectionChange)
    {
        SetBusy(true, L["State_Busy_Refresh"]);
        try
        {
            var snapshot = ProbeStatusSnapshot();
            ApplyStatusSnapshot(snapshot, silentIfError, announceConnectionChange);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void ApplyStatusSnapshot(StatusProbeSnapshot snapshot, bool silentIfError, bool announceConnectionChange)
    {
        var wasConnected = IsConnected;
        var wasWired = IsWiredConnected;

        if (!snapshot.Found)
        {
            MarkDisconnected(snapshot.Error);
            TrayStateChanged?.Invoke();
            if (announceConnectionChange && _hasCompletedInitialStatusPoll && wasConnected)
                ShowBanner(BannerKind.Info, L["Msg_ConnectionChanged_Disconnected"]);
            else if (!silentIfError)
                ShowBanner(BannerKind.Info, "Not connected");
            return;
        }

        var connectionChanged = !wasConnected || wasWired != snapshot.Wired;
        IsConnected = true;
        IsWiredConnected = snapshot.Wired;
        IsWirelessConnected = !snapshot.Wired;
        ConnectionLabel = snapshot.Wired ? L["Conn_Connected"] : L["Conn_WirelessReadOnly"];
        DevicePidText = $"0B05:{(snapshot.Wired ? FalchionDevice.Wired : FalchionDevice.Wireless):X4}";
        TransportDetailText = snapshot.TransportName;
        StatusError = snapshot.Error;

        if (connectionChanged)
            ResetSessionState();

        Firmware = snapshot.Wired ? snapshot.Firmware : default;
        ApplyBatteryInfo(snapshot.Wired
            ? snapshot.Battery
            : snapshot.Battery with
            {
                SleepTimerRaw = null,
                PowerSaveActionRaw = null,
                BatteryWarningRaw = null
            });
        LastUpdatedText = DateTime.Now.ToString("HH:mm:ss");
        RecordBatterySampleIfNeeded(snapshot.Battery.Percent, snapshot.Battery.ChargeFlag);
        NotifyPreviewVisualsChanged();
        EvaluateLowBatteryAlert();
        EvaluateFullBatteryAlert();
        TrayStateChanged?.Invoke();

        if (announceConnectionChange && _hasCompletedInitialStatusPoll && connectionChanged)
        {
            ShowBanner(
                BannerKind.Info,
                snapshot.Wired ? L["Msg_ConnectionChanged_Wired"] : L["Msg_ConnectionChanged_Wireless"]);
        }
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
        PowerSaveRawHex = "—";
        BatteryWarningRawHex = "—";
        DevicePidText = "—";
        TransportDetailText = "Not connected";
        ConnectionLabel = L["Conn_NotConnected"];
        StatusError = error;
        LastUpdatedText = DateTime.Now.ToString("HH:mm:ss");
        LowBatteryBannerVisible = false;
        _lowBatteryWarnedForCurrentDip = false;
        _fullBatteryNotified = false;
        NotifyPreviewVisualsChanged();
    }

    private void ApplyBatteryInfo(BatteryInfo bat)
    {
        BatteryPercent = bat.Percent;
        BatteryGauge = bat.Gauge;
        ChargeFlag = bat.ChargeFlag;
        SleepTimerRawHex = bat.SleepTimerRaw.HasValue ? $"0x{bat.SleepTimerRaw.Value:X2}" : "—";
        PowerSaveRawHex = bat.PowerSaveActionRaw.HasValue ? $"0x{bat.PowerSaveActionRaw.Value:X2}" : "—";
        BatteryWarningRawHex = bat.BatteryWarningRaw.HasValue ? $"0x{bat.BatteryWarningRaw.Value:X2}" : "—";
        SleepTimerDecoded = AppCatalogs.FormatSleepRaw(bat.SleepTimerRaw);

        if (bat.SleepTimerRaw is { } sleepRaw && Enum.IsDefined((SleepTimerPreset)sleepRaw))
        {
            if (sleepRaw != _lastSyncedSleepRaw)
            {
                SelectedSleepTimer = SleepTimers.First(s => (byte)s.Value == sleepRaw);
                _lastSyncedSleepRaw = sleepRaw;
            }
        }
        else
        {
            _lastSyncedSleepRaw = null;
        }

        if (bat.PowerSaveActionRaw is { } powerSaveRaw && Enum.IsDefined((PowerSaveAction)powerSaveRaw))
        {
            if (powerSaveRaw != _lastSyncedPowerSaveRaw)
            {
                SelectedPowerSaveAction = PowerSaveActions.First(a => (byte)a.Value == powerSaveRaw);
                _lastSyncedPowerSaveRaw = powerSaveRaw;
            }
        }
        else
        {
            _lastSyncedPowerSaveRaw = null;
        }

        if (bat.BatteryWarningRaw is { } warningRaw && Enum.IsDefined((BatteryWarningPreset)warningRaw))
        {
            if (warningRaw != _lastSyncedBatteryWarningRaw)
            {
                SelectedBatteryWarning = BatteryWarnings.First(w => (byte)w.Value == warningRaw);
                _lastSyncedBatteryWarningRaw = warningRaw;
            }
        }
        else
        {
            _lastSyncedBatteryWarningRaw = null;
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
            LowBatteryBannerText = L.Format("Bat_Low", BatteryPercent);
            LowBatteryBannerVisible = true;
            _notificationService.ShowNotification(
                AppIdentity.DisplayName,
                LowBatteryBannerText,
                NotificationKind.Warning);
            TrayStateChanged?.Invoke();
        }
    }

    private void EvaluateFullBatteryAlert()
    {
        if (!IsConnected || !FullBatteryNotificationEnabled)
            return;

        if (BatteryPercent < 95 || ChargeFlag != 1)
        {
            _fullBatteryNotified = false;
            return;
        }

        if (BatteryPercent >= 100 && !_fullBatteryNotified)
        {
            _fullBatteryNotified = true;
            _notificationService.ShowNotification(
                AppIdentity.DisplayName,
                L["Bat_Full"],
                NotificationKind.Info);
        }
    }

    // Command Execution (wired 0B05:193C only, exclusively VerifiedCommand)
    private CommandExecutionResult ExecuteCommand(
        VerifiedCommand command,
        bool? commitOverride = null,
        bool showSuccessBanner = true)
    {
        var writable = IsWiredConnected && _wiredTransport.SupportsWrites;
        if (writable)
            QueryWiredFirmware();

        if (!writable || Firmware.Version is null)
        {
            var message = !writable ? WriteHint : "Firmware not readable";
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

            AddLogEntry(blocked, isBlocked: true);
            ShowBanner(BannerKind.Warning, message);
            TrayStateChanged?.Invoke();
            return blocked;
        }

        CommandExecutionResult result;
        try
        {
            result = _wiredTransport.Execute(command, commitOverride);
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

        AddLogEntry(result, isBlocked: false);
        var persistenceWarning = RecordSetting(command, result.Succeeded);

        if (!result.Succeeded)
            ShowBanner(BannerKind.Danger, $"Failed: {result.Error ?? "Not confirmed"}");
        else if (persistenceWarning is not null)
            ShowBanner(BannerKind.Warning, persistenceWarning);
        else if (showSuccessBanner)
            ShowBanner(BannerKind.Success, $"Applied: {AppCatalogs.FormatCommandSummary(command)}");

        return result;
    }

    private void AddLogEntry(CommandExecutionResult result, bool isBlocked)
    {
        var entry = new LogEntryViewModel(result, isBlocked);
        LogEntries.Insert(0, entry);
        while (LogEntries.Count > MaxLogEntries)
            LogEntries.RemoveAt(LogEntries.Count - 1);
        LogCount = LogEntries.Count;
        RebuildFilteredLogs();
    }

    private void UpdateModifiedCounts()
    {
        ModifiedKeysCount = Keys.Count(k => !k.IsProtected && k.CurrentTargetCode != VerifiedCommands.TargetDefault);
        ModifiedTouchCount = TouchZones.Count(z => z.CurrentTargetCode is { } code && code != VerifiedCommands.TargetDefault);
        if (ModifiedKeysCount == 0)
            IsResetAllConfirmVisible = false;
    }

    private void ShowBanner(BannerKind kind, string message)
    {
        BannerKind = kind;
        BannerMessage = message;
        IsBannerVisible = true;
        AutoDismissBannerRequested?.Invoke(kind);
    }
}
