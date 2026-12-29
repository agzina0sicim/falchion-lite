using CommunityToolkit.Mvvm.ComponentModel;
using Falchion.App.Models;
using Falchion.App.Services;

namespace Falchion.App.ViewModels;

public sealed partial class MainViewModel
{
    private bool _syncingGamingMode;

    // Session-only master toggle: always starts OFF so the app never silently intercepts keys on launch.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(GamingModeStatusText))]
    private bool _gamingModeEnabled;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(GamingModeStatusText))]
    private bool _gamingModeBlockAltTab = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(GamingModeStatusText))]
    private bool _gamingModeBlockAltF4;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(GamingModeStatusText))]
    private bool _gamingModeBlockWin = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(GamingModeStatusText))]
    private bool _gamingModeFullscreenOnly;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(GamingModeStatusText))]
    private bool _isGamingModeHookActive;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasGamingModeError))]
    private string _gamingModeErrorText = string.Empty;

    public bool HasGamingModeError => !string.IsNullOrEmpty(GamingModeErrorText);

    public string GamingModeStatusText
    {
        get
        {
            if (!GamingModeEnabled)
                return L["Gaming_Status_Off"];
            if (!IsGamingModeHookActive)
            {
                return HasAnyGamingModeLock()
                    ? L["Gaming_Status_Inactive"]
                    : L["Gaming_Status_NoLockSelected"];
            }

            return GamingModeFullscreenOnly
                ? L["Gaming_Status_ActiveFullscreen"]
                : L["Gaming_Status_Active"];
        }
    }

    private bool HasAnyGamingModeLock() => GamingModeBlockAltTab || GamingModeBlockAltF4 || GamingModeBlockWin;

    private GamingModeConfig BuildGamingModeConfig() => new(
        Enabled: GamingModeEnabled,
        BlockAltTab: GamingModeBlockAltTab,
        BlockAltF4: GamingModeBlockAltF4,
        BlockWin: GamingModeBlockWin,
        FullscreenOnly: GamingModeFullscreenOnly);

    partial void OnGamingModeEnabledChanged(bool value)
    {
        if (_loadingSettings || _syncingGamingMode)
            return;

        ApplyGamingModeHook(showWarningOnFailure: true);
    }

    partial void OnGamingModeBlockAltTabChanged(bool value) => OnGamingModeOptionChanged();
    partial void OnGamingModeBlockAltF4Changed(bool value) => OnGamingModeOptionChanged();
    partial void OnGamingModeBlockWinChanged(bool value) => OnGamingModeOptionChanged();
    partial void OnGamingModeFullscreenOnlyChanged(bool value) => OnGamingModeOptionChanged();

    private void OnGamingModeOptionChanged()
    {
        if (_loadingSettings)
            return;

        SaveSettings();
        if (GamingModeEnabled)
            ApplyGamingModeHook(showWarningOnFailure: true);
    }

    private void ApplyGamingModeHook(bool showWarningOnFailure)
    {
        var config = BuildGamingModeConfig();
        var result = _gamingModeHook.Apply(config);
        IsGamingModeHookActive = result.IsHookActive;

        if (!string.IsNullOrEmpty(result.ErrorMessage))
        {
            GamingModeErrorText = result.ErrorMessage;
            if (GamingModeEnabled && !result.IsHookActive)
            {
                _syncingGamingMode = true;
                try
                {
                    GamingModeEnabled = false;
                }
                finally
                {
                    _syncingGamingMode = false;
                }
            }

            if (showWarningOnFailure)
                ShowBanner(BannerKind.Warning, $"{L["Gaming_HookErrorPrefix"]} {result.ErrorMessage}");
        }
        else
        {
            GamingModeErrorText = string.Empty;
        }

        OnPropertyChanged(nameof(GamingModeStatusText));
    }

    public void DisposeGamingMode()
    {
        _gamingModeHook.Dispose();
        IsGamingModeHookActive = false;
        OnPropertyChanged(nameof(GamingModeStatusText));
    }
}
