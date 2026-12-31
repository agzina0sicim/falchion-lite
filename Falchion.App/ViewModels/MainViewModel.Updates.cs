using System.IO;
using System.Net.Http;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Falchion.App.Models;
using Falchion.App.Services;

namespace Falchion.App.ViewModels;

public sealed partial class MainViewModel
{
    private const int MaxReleaseNotesLength = 800;

    private UpdateReleaseInfo? _availableRelease;
    private CancellationTokenSource? _updateDownloadCts;

    public event Action? UpdateExitRequested;

    public string AppVersionText => $"v{_updateService.CurrentVersionDisplay}";

    public bool IsUpdateAvailable => _availableRelease is not null;

    public string AvailableUpdateVersionText =>
        _availableRelease is null ? string.Empty : $"v{_availableRelease.VersionDisplay}";

    public string UpdateBannerText =>
        _availableRelease is null ? string.Empty : L.Format("Upd_Banner", _availableRelease.VersionDisplay);

    public string ReleaseNotesText
    {
        get
        {
            var raw = _availableRelease?.ReleaseNotes?.Trim();
            if (string.IsNullOrWhiteSpace(raw))
                return string.Empty;

            return raw.Length <= MaxReleaseNotesLength
                ? raw
                : raw[..MaxReleaseNotesLength].TrimEnd() + "…";
        }
    }

    public bool HasReleaseNotes => !string.IsNullOrEmpty(ReleaseNotesText);

    [ObservableProperty]
    private bool _autoCheckUpdates = true;

    [ObservableProperty]
    private string? _skippedUpdateVersion;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLastUpdateCheck))]
    private string _lastUpdateCheckText = string.Empty;

    public bool HasLastUpdateCheck => !string.IsNullOrEmpty(LastUpdateCheckText);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanCheckForUpdates))]
    [NotifyPropertyChangedFor(nameof(CanInstallUpdate))]
    [NotifyCanExecuteChangedFor(nameof(CheckForUpdatesCommand))]
    [NotifyCanExecuteChangedFor(nameof(InstallUpdateCommand))]
    private bool _isCheckingForUpdates;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanCheckForUpdates))]
    [NotifyPropertyChangedFor(nameof(CanInstallUpdate))]
    [NotifyCanExecuteChangedFor(nameof(CheckForUpdatesCommand))]
    [NotifyCanExecuteChangedFor(nameof(InstallUpdateCommand))]
    private bool _isDownloadingUpdate;

    [ObservableProperty]
    private double _updateDownloadProgress;

    [ObservableProperty]
    private string _updateStatusText = string.Empty;

    [ObservableProperty]
    private bool _isUpdateStatusError;

    [ObservableProperty]
    private bool _updateBannerVisible;

    public bool CanCheckForUpdates => !IsCheckingForUpdates && !IsDownloadingUpdate;

    public bool CanInstallUpdate => IsUpdateAvailable && !IsDownloadingUpdate && !IsCheckingForUpdates;

    partial void OnAutoCheckUpdatesChanged(bool value) => SaveSettings();

    partial void OnSkippedUpdateVersionChanged(string? value)
    {
        if (!_loadingSettings)
            SaveSettings();
    }

    public Task CheckForUpdatesInBackgroundAsync() => CheckForUpdatesCoreAsync(interactive: false);

    public void CancelPendingUpdateOperations() => _updateDownloadCts?.Cancel();

    [RelayCommand(CanExecute = nameof(CanCheckForUpdates))]
    private Task CheckForUpdatesAsync() => CheckForUpdatesCoreAsync(interactive: true);

    private async Task CheckForUpdatesCoreAsync(bool interactive)
    {
        if (IsCheckingForUpdates || IsDownloadingUpdate)
            return;

        IsCheckingForUpdates = true;
        if (interactive)
        {
            IsUpdateStatusError = false;
            UpdateStatusText = L["Upd_Checking"];
        }

        try
        {
            var result = await _updateService.CheckForUpdateAsync();
            LastUpdateCheckText = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            ApplyUpdateCheckResult(result, interactive);
        }
        finally
        {
            IsCheckingForUpdates = false;
        }
    }

    private void ApplyUpdateCheckResult(UpdateCheckResult result, bool interactive)
    {
        switch (result.Status)
        {
            case UpdateCheckStatus.UpdateAvailable when result.Release is not null:
                var isSkipped = !interactive &&
                    !string.IsNullOrWhiteSpace(SkippedUpdateVersion) &&
                    string.Equals(SkippedUpdateVersion, result.Release.VersionDisplay, StringComparison.OrdinalIgnoreCase);

                SetAvailableRelease(result.Release);
                IsUpdateStatusError = false;
                UpdateStatusText = L.Format("Upd_Available", result.Release.VersionDisplay);
                UpdateBannerVisible = !isSkipped;
                TrayStateChanged?.Invoke();

                if (!interactive && !isSkipped && UpdateNotificationEnabled)
                {
                    _notificationService.ShowNotification(
                        AppIdentity.DisplayName,
                        L.Format("Upd_Banner", result.Release.VersionDisplay),
                        NotificationKind.Info);
                }
                break;

            case UpdateCheckStatus.UpToDate:
                SetAvailableRelease(null);
                UpdateBannerVisible = false;
                if (interactive)
                {
                    IsUpdateStatusError = false;
                    UpdateStatusText = L.Format("Upd_UpToDate", AppVersionText);
                }
                TrayStateChanged?.Invoke();
                break;

            case UpdateCheckStatus.NoCompatibleAsset:
                SetAvailableRelease(null);
                UpdateBannerVisible = false;
                if (interactive)
                {
                    IsUpdateStatusError = true;
                    UpdateStatusText = result.ErrorMessage ?? L["Upd_NoAsset"];
                }
                break;

            default:
                if (interactive)
                {
                    IsUpdateStatusError = true;
                    UpdateStatusText = result.ErrorMessage ?? L["Upd_Failed"];
                }
                break;
        }
    }

    private void SetAvailableRelease(UpdateReleaseInfo? release)
    {
        _availableRelease = release;
        OnPropertyChanged(nameof(IsUpdateAvailable));
        OnPropertyChanged(nameof(AvailableUpdateVersionText));
        OnPropertyChanged(nameof(UpdateBannerText));
        OnPropertyChanged(nameof(ReleaseNotesText));
        OnPropertyChanged(nameof(HasReleaseNotes));
        OnPropertyChanged(nameof(CanInstallUpdate));
        OnPropertyChanged(nameof(TrayTooltipText));
        InstallUpdateCommand.NotifyCanExecuteChanged();
        SkipAvailableUpdateCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand(CanExecute = nameof(IsUpdateAvailable))]
    private void SkipAvailableUpdate()
    {
        if (_availableRelease is null)
            return;

        SkippedUpdateVersion = _availableRelease.VersionDisplay;
        UpdateBannerVisible = false;
        ShowBanner(BannerKind.Info, L.Format("Msg_VersionSkipped", _availableRelease.VersionDisplay));
    }

    [RelayCommand(CanExecute = nameof(CanInstallUpdate))]
    private async Task InstallUpdateAsync()
    {
        var release = _availableRelease;
        if (release is null || IsDownloadingUpdate || IsCheckingForUpdates)
            return;

        using var cts = new CancellationTokenSource();
        _updateDownloadCts = cts;
        IsDownloadingUpdate = true;
        IsUpdateStatusError = false;
        UpdateDownloadProgress = 0;
        UpdateStatusText = L.Format("Upd_Downloading", release.VersionDisplay);

        try
        {
            var progress = new Progress<double>(percent =>
            {
                UpdateDownloadProgress = percent;
                UpdateStatusText = L.Format("Upd_DownloadingPct", release.VersionDisplay, percent);
            });

            var installerPath = await _updateService.DownloadInstallerAsync(release, progress, cts.Token);
            UpdateStatusText = L["Upd_Starting"];

            if (!_updateService.LaunchInstaller(installerPath, out var launchError))
            {
                IsUpdateStatusError = true;
                UpdateStatusText = launchError ?? "Could not start installer.";
                ShowBanner(BannerKind.Warning, UpdateStatusText);
                return;
            }

            UpdateBannerVisible = false;
            ShowBanner(BannerKind.Success, L.Format("Upd_Installing", release.VersionDisplay));
            UpdateExitRequested?.Invoke();
        }
        catch (OperationCanceledException)
        {
            IsUpdateStatusError = false;
            UpdateStatusText = L["Upd_Canceled"];
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or InvalidDataException or UnauthorizedAccessException or TaskCanceledException)
        {
            IsUpdateStatusError = true;
            UpdateStatusText = ex.Message;
            ShowBanner(BannerKind.Danger, $"Update failed: {ex.Message}");
        }
        finally
        {
            _updateDownloadCts = null;
            IsDownloadingUpdate = false;
            UpdateDownloadProgress = 0;
        }
    }

    [RelayCommand]
    private void CancelUpdateDownload() => _updateDownloadCts?.Cancel();

    [RelayCommand]
    private void OpenUpdateReleasePage()
    {
        if (!_updateService.OpenReleasePage(_availableRelease?.ReleaseUrl, out var error))
            ShowBanner(BannerKind.Warning, error ?? "Could not open GitHub release page.");
    }

    [RelayCommand]
    private void DismissUpdateBanner() => UpdateBannerVisible = false;

    [RelayCommand]
    private void ShowUpdateSection() => CurrentSection = AppSection.Log;
}
