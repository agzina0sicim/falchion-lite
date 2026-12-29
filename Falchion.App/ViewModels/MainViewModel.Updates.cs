using System.IO;
using System.Net.Http;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Falchion.App.Models;
using Falchion.App.Services;

namespace Falchion.App.ViewModels;

public sealed partial class MainViewModel
{
    private UpdateReleaseInfo? _availableRelease;
    private CancellationTokenSource? _updateDownloadCts;

    public event Action? UpdateExitRequested;

    public string AppVersionText => $"v{_updateService.CurrentVersionDisplay}";

    public bool IsUpdateAvailable => _availableRelease is not null;

    public string AvailableUpdateVersionText =>
        _availableRelease is null ? string.Empty : $"v{_availableRelease.VersionDisplay}";

    public string UpdateBannerText =>
        _availableRelease is null ? string.Empty : $"Update available: v{_availableRelease.VersionDisplay}";

    [ObservableProperty]
    private bool _autoCheckUpdates = true;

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
    private string _updateStatusText = "Not checked yet";

    [ObservableProperty]
    private bool _isUpdateStatusError;

    [ObservableProperty]
    private bool _updateBannerVisible;

    public bool CanCheckForUpdates => !IsCheckingForUpdates && !IsDownloadingUpdate;

    public bool CanInstallUpdate => IsUpdateAvailable && !IsDownloadingUpdate && !IsCheckingForUpdates;

    partial void OnAutoCheckUpdatesChanged(bool value) => SaveSettings();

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
            UpdateStatusText = "Checking for updates…";
        }

        try
        {
            var result = await _updateService.CheckForUpdateAsync();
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
                SetAvailableRelease(result.Release);
                IsUpdateStatusError = false;
                UpdateStatusText = $"New version v{result.Release.VersionDisplay} available.";
                UpdateBannerVisible = true;
                TrayStateChanged?.Invoke();
                break;

            case UpdateCheckStatus.UpToDate:
                SetAvailableRelease(null);
                UpdateBannerVisible = false;
                if (interactive)
                {
                    IsUpdateStatusError = false;
                    UpdateStatusText = $"You are up to date ({AppVersionText}).";
                }
                TrayStateChanged?.Invoke();
                break;

            case UpdateCheckStatus.NoCompatibleAsset:
                SetAvailableRelease(null);
                UpdateBannerVisible = false;
                if (interactive)
                {
                    IsUpdateStatusError = true;
                    UpdateStatusText = result.ErrorMessage ?? "No compatible Windows installer found in release.";
                }
                break;

            default:
                if (interactive)
                {
                    IsUpdateStatusError = true;
                    UpdateStatusText = result.ErrorMessage ?? "Update check failed.";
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
        OnPropertyChanged(nameof(CanInstallUpdate));
        OnPropertyChanged(nameof(TrayTooltipText));
        InstallUpdateCommand.NotifyCanExecuteChanged();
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
        UpdateStatusText = $"Downloading v{release.VersionDisplay}…";

        try
        {
            var progress = new Progress<double>(percent =>
            {
                UpdateDownloadProgress = percent;
                UpdateStatusText = $"Downloading v{release.VersionDisplay} ({percent:0}%)…";
            });

            var installerPath = await _updateService.DownloadInstallerAsync(release, progress, cts.Token);
            UpdateStatusText = "Starting installer…";

            if (!_updateService.LaunchInstaller(installerPath, out var launchError))
            {
                IsUpdateStatusError = true;
                UpdateStatusText = launchError ?? "Could not start installer.";
                ShowBanner(BannerKind.Warning, UpdateStatusText);
                return;
            }

            UpdateBannerVisible = false;
            ShowBanner(BannerKind.Success, $"Installing update v{release.VersionDisplay}…");
            UpdateExitRequested?.Invoke();
        }
        catch (OperationCanceledException)
        {
            IsUpdateStatusError = false;
            UpdateStatusText = "Download canceled.";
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
