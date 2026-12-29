using Falchion.App.Models;
using Falchion.App.Services;
using Falchion.App.ViewModels;
using Falchion.Hid;
using Falchion.Protocol;

namespace Falchion.Tests;

public sealed class FeedbackDiagnosticsQolTests : IDisposable
{
    private readonly DirectoryInfo _dir = Directory.CreateTempSubdirectory("FalchionQol-");

    [Fact]
    public void LowAndFullBatterySendNotificationsWithHysteresis()
    {
        var wired = new MockCommandTransport { ChargeFlag = 0, BatteryPercent = 12 };
        var notifier = new RecordingNotifier();
        var vm = Create(wired, notifications: notifier);

        Assert.Single(notifier.Items);
        Assert.Equal(NotificationKind.Warning, notifier.Items[0].Kind);
        Assert.Contains("12%", notifier.Items[0].Message);

        vm.PollBatteryReadOnly();
        Assert.Single(notifier.Items);

        vm.FullBatteryNotificationEnabled = true;
        wired.ChargeFlag = 1;
        wired.BatteryPercent = 100;
        vm.PollBatteryReadOnly();
        Assert.Equal(2, notifier.Items.Count);
        Assert.Equal(NotificationKind.Info, notifier.Items[1].Kind);
        Assert.Contains("100%", notifier.Items[1].Message);

        vm.PollBatteryReadOnly();
        Assert.Equal(2, notifier.Items.Count);
    }

    [Fact]
    public void AutoDismissFiresAndBlockedCommandsAreLogged()
    {
        var wired = new TestTransport { FirmwareTimeout = true };
        var dismissedKinds = new List<BannerKind>();
        var vm = Create(wired);
        vm.AutoDismissBannerRequested += dismissedKinds.Add;

        vm.ApplyLightingCommand.Execute(null);
        Assert.Equal(1, vm.LogCount);
        Assert.True(vm.LogEntries[0].IsBlocked);
        Assert.Equal("Blocked", vm.LogEntries[0].EchoSummary);
        Assert.Equal("Skipped", vm.LogEntries[0].CommitSummary);
        Assert.Contains(BannerKind.Warning, dismissedKinds);
        Assert.Empty(wired.Device.History);
    }

    [Fact]
    public void ConnectionTransitionsAnnounceBannerAfterStartup()
    {
        var wired = new TestTransport();
        var wireless = new TestTransport(FalchionDevice.Wireless) { Available = false };
        var vm = new MainViewModel(wired, wireless);
        Assert.False(vm.IsBannerVisible);

        wired.Available = false;
        wireless.Available = true;
        vm.PollBatteryReadOnly();
        Assert.True(vm.IsBannerVisible);
        Assert.Equal(BannerKind.Info, vm.BannerKind);

        wireless.Available = false;
        vm.PollBatteryReadOnly();
        Assert.True(vm.IsBannerVisible);
        Assert.Equal(BannerKind.Info, vm.BannerKind);
    }

    [Fact]
    public void DiagnosticsReportFilterAndTimingWork()
    {
        var wired = new MockCommandTransport { BatteryGauge = 7, ChargeFlag = 1 };
        var env = new FakeDiagnosticsEnv(
            [
                new HidCollection(
                    FalchionDevice.VendorId,
                    FalchionDevice.Wired,
                    $"{Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)}\\hid#mi_01",
                    [0xFF000001],
                    65, 65, 0, true)
            ],
            ["ArmouryCrate.Service"]);
        var crashLog = new CrashLogService(_dir.FullName);
        crashLog.Record("Test", new InvalidOperationException("Boom"));

        var vm = Create(wired, env: env, crashLog: crashLog);
        vm.ApplyBatteryWarningCommand.Execute(null);

        var entry = vm.LogEntries[0];
        Assert.True(entry.HasResponseHex);
        Assert.True(entry.HasCommitResponseHex);

        vm.ErrorsOnlyLogFilter = true;
        Assert.False(vm.HasFilteredLogEntries);
        vm.ErrorsOnlyLogFilter = false;
        Assert.True(vm.HasFilteredLogEntries);

        var report = vm.BuildDiagnosticsReportText();
        Assert.Contains("ArmouryCrate.Service", report);
        Assert.Contains("gauge raw: 7", report);
        Assert.Contains("charge flag raw: 1", report);
        Assert.Contains("STATUS_INTERFACE", report);
        Assert.DoesNotContain(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), report, StringComparison.OrdinalIgnoreCase);

        Assert.True(vm.HasConflictingProcesses);
        Assert.True(vm.HasDetectedDevices);
        Assert.True(vm.HasCrashLogEntries);
        vm.ClearCrashLogCommand.Execute(null);
        Assert.False(vm.HasCrashLogEntries);
    }

    [Fact]
    public void KeyTargetFilterAndResetAllModifiedSkipProtectedFn()
    {
        var wired = new MockCommandTransport();
        var vm = Create(wired);

        vm.TargetSearchText = "vol";
        Assert.Equal(2, vm.FilteredKeyTargets.Count);
        vm.TargetSearchText = string.Empty;
        Assert.Equal(vm.VerifiedTargets.Count, vm.FilteredKeyTargets.Count);

        vm.SelectKeyCommand.Execute(vm.Keys.Single(k => k.Label == "A"));
        vm.SelectedKeyTarget = AppCatalogs.FindTargetOption(VerifiedCommands.KeyB);
        vm.ApplySelectedKeyCommand.Execute(null);

        vm.SelectKeyCommand.Execute(vm.Keys.Single(k => k.Label == "C"));
        vm.SelectedKeyTarget = AppCatalogs.FindTargetOption(VerifiedCommands.TargetDisabled);
        vm.ApplySelectedKeyCommand.Execute(null);

        Assert.Equal(2, vm.ModifiedKeysCount);
        vm.RequestResetAllModifiedKeysCommand.Execute(null);
        Assert.True(vm.IsResetAllConfirmVisible);
        vm.ConfirmResetAllModifiedKeysCommand.Execute(null);
        Assert.Equal(0, vm.ModifiedKeysCount);
        Assert.False(vm.IsResetAllConfirmVisible);
        Assert.Empty(wired.GetStateSnapshot().KeyTargetOverrides);
    }

    [Fact]
    public void FavoriteColorsAndLivePreviewBehaveSafely()
    {
        var wired = new MockCommandTransport();
        var vm = Create(wired, withSettings: true);

        vm.HexColorInput = "#112233";
        vm.AddFavoriteColorCommand.Execute(null);
        vm.AddFavoriteColorCommand.Execute(null); // duplicate ignored
        Assert.Single(vm.FavoriteColors);
        Assert.Empty(wired.History);

        var previewRequests = 0;
        vm.LiveColorPreviewRequested += () => previewRequests++;

        vm.LiveColorPreview = true;
        vm.HexColorInput = "#445566";
        Assert.Equal(1, previewRequests);
        Assert.Empty(wired.History);

        vm.SendLiveColorPreview();
        Assert.Single(wired.History);
        Assert.False(wired.History[0].CommitSent);

        var reloaded = Create(new MockCommandTransport(), withSettings: true);
        Assert.Single(reloaded.FavoriteColors);
        Assert.Equal("#112233", reloaded.FavoriteColors[0].Hex);
        Assert.True(reloaded.LiveColorPreview);

        reloaded.RemoveFavoriteColorCommand.Execute(reloaded.FavoriteColors[0]);
        Assert.Empty(reloaded.FavoriteColors);
    }

    [Fact]
    public void ProfilesPersistWithoutWritingAndApplyExplicitly()
    {
        var wired = new MockCommandTransport();
        var vm = Create(wired, withProfiles: true);

        vm.SelectLightingPresetCommand.Execute(vm.LightingPresets.Single(p => p.Preset == LightingEffectPreset.Static));
        vm.HexColorInput = "#AA5500";
        vm.BrightnessPercent = 70;
        vm.SelectedSleepTimer = vm.SleepTimers.Single(s => s.Value == SleepTimerPreset.Minutes10);
        vm.NewProfileName = "Work";
        vm.SaveCurrentProfileCommand.Execute(null);
        Assert.Single(vm.Profiles);
        Assert.Empty(wired.History);

        var restartedWired = new MockCommandTransport();
        var restarted = Create(restartedWired, withProfiles: true);
        Assert.Single(restarted.Profiles);
        Assert.Empty(restartedWired.History);

        restarted.ApplySelectedProfileCommand.Execute(null);
        Assert.NotEmpty(restartedWired.History);
        var state = restartedWired.GetStateSnapshot();
        Assert.Equal(SleepTimerPreset.Minutes10, state.SleepTimer);
        Assert.Equal(70, state.Lighting.BrightnessPercent);
        Assert.Equal((0xAA, 0x55, 0x00), (state.Lighting.R, state.Lighting.G, state.Lighting.B));

        restarted.DeleteSelectedProfileCommand.Execute(null);
        Assert.Empty(restarted.Profiles);
    }

    [Fact]
    public async Task LanguageWindowBoundsAndUpdateSkipPersist()
    {
        var wired = new MockCommandTransport();
        var release = new UpdateReleaseInfo(
            new Version(1, 5, 0, 0), "1.5.0", "v1.5.0",
            "https://github.com/agzina0sicim/falchion-lite/releases/tag/v1.5.0",
            "FalchionLite-Setup-1.5.0-win-x64.exe",
            "https://github.com/agzina0sicim/falchion-lite/releases/download/v1.5.0/FalchionLite-Setup-1.5.0-win-x64.exe",
            100, null, null, "Bug fixes and improvements.");
        var updater = new FakeUpdateService(new UpdateCheckResult(UpdateCheckStatus.UpdateAvailable, new Version(1, 0, 0, 0), release));
        var notifier = new RecordingNotifier();

        var vm = Create(wired, withSettings: true, updateService: updater, notifications: notifier);
        vm.SetLanguageCommand.Execute("de");
        Assert.Equal("Tasten", vm.L["Nav_Keys"]);
        vm.NavigateCommand.Execute(AppSection.Power);
        vm.SaveWindowBounds(1280, 760, 100, 120);

        var reloaded = Create(new MockCommandTransport(), withSettings: true, updateService: updater, notifications: notifier);
        Assert.Equal("de", reloaded.Language);
        Assert.Equal(AppSection.Power, reloaded.CurrentSection);
        Assert.Equal(1280, reloaded.WindowWidth);

        var explicitTab = Create(new MockCommandTransport(), withSettings: true, initialSection: AppSection.Touch, explicitSectionOverride: true);
        Assert.Equal(AppSection.Touch, explicitTab.CurrentSection);

        await reloaded.CheckForUpdatesInBackgroundAsync();
        Assert.True(reloaded.UpdateBannerVisible);
        Assert.Equal("Bug fixes and improvements.", reloaded.ReleaseNotesText);
        Assert.Single(notifier.Items);

        reloaded.SkipAvailableUpdateCommand.Execute(null);
        Assert.False(reloaded.UpdateBannerVisible);
        Assert.Equal("1.5.0", reloaded.SkippedUpdateVersion);

        await reloaded.CheckForUpdatesInBackgroundAsync();
        Assert.False(reloaded.UpdateBannerVisible);
        Assert.Single(notifier.Items);

        await reloaded.CheckForUpdatesCommand.ExecuteAsync(null);
        Assert.True(reloaded.UpdateBannerVisible);
    }

    private MainViewModel Create(
        IFalchionCommandTransport wired,
        bool withSettings = false,
        bool withProfiles = false,
        INotificationService? notifications = null,
        IDiagnosticsEnvironment? env = null,
        CrashLogService? crashLog = null,
        IAppUpdateService? updateService = null,
        AppSection initialSection = AppSection.Keys,
        bool explicitSectionOverride = false) =>
        new(
            wired,
            new TestTransport(FalchionDevice.Wireless) { Available = false },
            initialSection,
            withSettings ? () => new AppSettingsStore(_dir.FullName) : null,
            createTouchStateStore: null,
            autostartService: null,
            updateService: updateService,
            createProfileStore: withProfiles ? () => new ProfileStore(_dir.FullName) : null,
            notificationService: notifications,
            diagnosticsEnv: env,
            crashLog: crashLog,
            explicitSectionOverride: explicitSectionOverride);

    public void Dispose()
    {
        if (_dir.Exists)
            _dir.Delete(recursive: true);
    }

    private sealed class RecordingNotifier : INotificationService
    {
        public List<(string Title, string Message, NotificationKind Kind)> Items { get; } = [];

        public void ShowNotification(string title, string message, NotificationKind kind = NotificationKind.Info) =>
            Items.Add((title, message, kind));
    }

    private sealed class FakeDiagnosticsEnv(
        IReadOnlyList<HidCollection> collections,
        IReadOnlyList<string> conflicts) : IDiagnosticsEnvironment
    {
        public IReadOnlyList<HidCollection> ScanFalchionDevices() => collections;
        public IReadOnlyList<string> FindConflictingProcesses() => conflicts;
    }

    private sealed class FakeUpdateService(UpdateCheckResult result) : IAppUpdateService
    {
        public Version CurrentVersion { get; } = new(1, 0, 0, 0);
        public string CurrentVersionDisplay => "1.0.0";
        public Task<UpdateCheckResult> CheckForUpdateAsync(CancellationToken cancellationToken = default) => Task.FromResult(result);
        public Task<string> DownloadInstallerAsync(UpdateReleaseInfo release, IProgress<double>? progress = null, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public bool LaunchInstaller(string installerPath, out string? errorMessage) { errorMessage = null; return true; }
        public bool OpenReleasePage(string? url, out string? errorMessage) { errorMessage = null; return true; }
    }

    private sealed class TestTransport(int pid = FalchionDevice.Wired) : IFalchionCommandTransport
    {
        public MockCommandTransport Device { get; } = new();
        public bool Available { get; set; } = true;
        public bool FirmwareTimeout { get; set; }
        public string TransportName => "Test";
        public bool SupportsWrites => pid == FalchionDevice.Wired;
        public bool IsSimulated => true;
        public int? ProductId => pid;
        public HidCollection? LastDevice => null;

        public byte[] Query(StatusQuery query)
        {
            if (!Available || (FirmwareTimeout && query == StatusQuery.Firmware))
                throw new TimeoutException("Device unavailable.");
            return Device.Query(query);
        }

        public CommandExecutionResult Execute(VerifiedCommand command, bool? commit = null) =>
            Device.Execute(command, commit);
    }
}
