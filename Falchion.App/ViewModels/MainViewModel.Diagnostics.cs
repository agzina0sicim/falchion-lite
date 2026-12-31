using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Falchion.App.Models;
using Falchion.App.Services;
using Falchion.Hid;

namespace Falchion.App.ViewModels;

public sealed record HidDeviceDisplayItem(
    string Title,
    string Detail,
    bool IsStatusInterface,
    bool HasError);

public sealed record SelfTestStepDisplayItem(
    string Title,
    string StatusBadge,
    string TimingText,
    string Detail,
    string ErrorText,
    bool Passed,
    bool HasError);

public sealed partial class MainViewModel
{
    public ObservableCollection<LogEntryViewModel> FilteredLogEntries { get; } = [];
    public ObservableCollection<HidDeviceDisplayItem> DetectedDevices { get; } = [];
    public ObservableCollection<SelfTestStepDisplayItem> SelfTestSteps { get; } = [];

    private IReadOnlyList<HidCollection> _lastScannedCollections = [];
    private IReadOnlyList<string> _lastConflictingProcesses = [];
    private SelfTestReport? _lastSelfTestReport;

    [ObservableProperty]
    private bool _errorsOnlyLogFilter;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasStatusError))]
    private string _statusErrorDisplay = "—";

    [ObservableProperty]
    private string _conflictingProcessesText = "None detected";

    [ObservableProperty]
    private bool _hasConflictingProcesses;

    [ObservableProperty]
    private string _crashLogSummaryText = "None";

    [ObservableProperty]
    private bool _hasCrashLogEntries;

    [ObservableProperty]
    private string _autostartEntrySummary = "—";

    [ObservableProperty]
    private bool _hasDetectedDevices;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelfTestStatusText))]
    [NotifyPropertyChangedFor(nameof(SelfTestFailed))]
    private bool _hasSelfTestResult;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelfTestStatusText))]
    [NotifyPropertyChangedFor(nameof(SelfTestFailed))]
    private bool _selfTestOverallPassed;

    public bool SelfTestFailed => HasSelfTestResult && !SelfTestOverallPassed;

    [ObservableProperty]
    private bool _isStageBConfirmVisible;

    public string SelfTestStatusText
    {
        get
        {
            if (_lastSelfTestReport is null)
                return L["Diag_SelfTestNotRun"];

            var stage = _lastSelfTestReport.Stage;
            var outcome = _lastSelfTestReport.OverallPassed
                ? (_lastSelfTestReport.HasWirelessCaveat ? L["Diag_SelfTestPassWireless"] : L["Diag_SelfTestPass"])
                : L["Diag_SelfTestFail"];
            var time = _lastSelfTestReport.TimestampUtc.ToLocalTime().ToString("HH:mm:ss");
            return $"{stage} · {outcome} ({time})";
        }
    }

    public bool HasStatusError => !string.IsNullOrEmpty(StatusError);

    public string ChargeFlagRawText => IsConnected ? ChargeFlag.ToString() : "—";

    public string BatteryGaugeRawText => IsConnected ? $"{BatteryGauge} / 10" : "—";

    partial void OnErrorsOnlyLogFilterChanged(bool value) => RebuildFilteredLogs();

    private void RebuildFilteredLogs()
    {
        FilteredLogEntries.Clear();
        foreach (var entry in LogEntries)
        {
            if (!ErrorsOnlyLogFilter || !entry.IsSuccess)
                FilteredLogEntries.Add(entry);
        }

        OnPropertyChanged(nameof(HasFilteredLogEntries));
    }

    public bool HasFilteredLogEntries => FilteredLogEntries.Count > 0;

    private void UpdateAutostartDiagnostics(AutostartStatus status)
    {
        var keyPath = $@"HKCU\{AutostartConstants.RunKeyPath}\{AutostartConstants.ValueName}";
        AutostartEntrySummary = status.RegisteredCommand is { } cmd
            ? $"{status.State} · {keyPath} → {DiagnosticsReportBuilder.RedactUserProfile(cmd)}"
            : $"{status.State} · {keyPath}";
    }

    public void RefreshEnvironmentDiagnostics()
    {
        _lastScannedCollections = _diagnosticsEnv.ScanFalchionDevices();
        DetectedDevices.Clear();
        foreach (var c in _lastScannedCollections)
        {
            var pidRole = c.ProductId switch
            {
                0x193C => "Wired",
                0x193E => "2.4 GHz",
                _ => "Other"
            };
            var usages = c.Usages.Count == 0
                ? "none"
                : string.Join(", ", c.Usages.Select(u => $"0x{u:X4}"));
            var tag = c.Error is not null
                ? $"Error: {c.Error}"
                : c.IsStatusInterface ? "Status MI_01" : "Interface";
            DetectedDevices.Add(new HidDeviceDisplayItem(
                $"{c.VendorId:X4}:{c.ProductId:X4} ({pidRole}) · {tag}",
                $"IN {c.InputLength} / OUT {c.OutputLength} / FEAT {c.FeatureLength} · Unnumbered: {c.Unnumbered} · Usages: {usages}",
                c.IsStatusInterface,
                c.Error is not null));
        }

        HasDetectedDevices = DetectedDevices.Count > 0;

        _lastConflictingProcesses = _diagnosticsEnv.FindConflictingProcesses();
        HasConflictingProcesses = _lastConflictingProcesses.Count > 0;
        ConflictingProcessesText = HasConflictingProcesses
            ? string.Join(", ", _lastConflictingProcesses)
            : L["Info_ConflictsNone"];

        RefreshCrashLogSummary();
    }

    private void RefreshCrashLogSummary()
    {
        if (_crashLog is null)
        {
            CrashLogSummaryText = "Disabled";
            HasCrashLogEntries = false;
            return;
        }

        CrashLogSummaryText = _crashLog.GetSummary();
        HasCrashLogEntries = _crashLog.HasEntries();
    }

    [RelayCommand]
    private void ScanDevices()
    {
        RefreshEnvironmentDiagnostics();
    }

    [RelayCommand(CanExecute = nameof(NotBusy))]
    private async Task RunStageASelfTestAsync()
    {
        IsStageBConfirmVisible = false;
        SetBusy(true, L["State_Busy_SelfTest"]);

        try
        {
            var preferWireless = IsWirelessConnected;
            SelfTestReport report;
            if (_dispatchToUi is null)
            {
                report = DiagnosticsSelfTestService.RunStageAReadOnly(_wiredTransport, _wirelessTransport, preferWireless);
                ApplySelfTestReport(report);
            }
            else
            {
                report = await Task.Run(() =>
                    DiagnosticsSelfTestService.RunStageAReadOnly(_wiredTransport, _wirelessTransport, preferWireless))
                    .ConfigureAwait(false);
                _dispatchToUi(() => ApplySelfTestReport(report));
            }
        }
        finally
        {
            if (_dispatchToUi is null)
                SetBusy(false);
            else
                _dispatchToUi(() => SetBusy(false));
        }
    }

    [RelayCommand(CanExecute = nameof(CanWrite))]
    private void RequestStageBSelfTest()
    {
        if (CanWrite)
            IsStageBConfirmVisible = true;
    }

    [RelayCommand]
    private void CancelStageBSelfTest() => IsStageBConfirmVisible = false;

    [RelayCommand(CanExecute = nameof(CanWrite))]
    private async Task ConfirmStageBSelfTestAsync()
    {
        IsStageBConfirmVisible = false;
        if (!CanWrite)
            return;

        SetBusy(true, L["State_Busy_SelfTest"]);
        try
        {
            var wiredConnected = IsWiredConnected;
            SelfTestReport report;
            if (_dispatchToUi is null)
            {
                report = DiagnosticsSelfTestService.RunStageBCommitEcho(_wiredTransport, wiredConnected);
                ApplySelfTestReport(report);
            }
            else
            {
                report = await Task.Run(() =>
                    DiagnosticsSelfTestService.RunStageBCommitEcho(_wiredTransport, wiredConnected))
                    .ConfigureAwait(false);
                _dispatchToUi(() => ApplySelfTestReport(report));
            }
        }
        finally
        {
            if (_dispatchToUi is null)
                SetBusy(false);
            else
                _dispatchToUi(() => SetBusy(false));
        }
    }

    private void ApplySelfTestReport(SelfTestReport report)
    {
        _lastSelfTestReport = report;
        SelfTestOverallPassed = report.OverallPassed;
        HasSelfTestResult = true;
        OnPropertyChanged(nameof(SelfTestStatusText));
        OnPropertyChanged(nameof(SelfTestFailed));

        SelfTestSteps.Clear();
        foreach (var step in report.Steps)
        {
            var badge = step.Passed ? "OK" : "FAIL";
            var timing = step.ElapsedMs.HasValue ? $"{step.ElapsedMs.Value} ms" : "—";
            SelfTestSteps.Add(new SelfTestStepDisplayItem(
                step.StepCode,
                badge,
                timing,
                step.Detail,
                step.Error ?? string.Empty,
                step.Passed,
                !string.IsNullOrEmpty(step.Error)));

            var entry = LogEntryViewModel.ForDiagnostic(
                commandName: "SelfTest",
                description: $"{L["Diag_SelfTestLogPrefix"]}: {step.StepCode}",
                statusSummary: badge,
                detailSummary: step.Detail,
                rawTxHex: step.TxHex,
                rawRxHex: step.RxHex,
                elapsedMs: step.ElapsedMs,
                isSuccess: step.Passed,
                error: step.Error,
                timestampUtc: report.TimestampUtc);
            InsertLogEntry(entry);
        }

        var kind = report.OverallPassed
            ? (report.HasWirelessCaveat ? BannerKind.Info : BannerKind.Success)
            : BannerKind.Danger;
        var summary = report.OverallPassed
            ? (report.HasWirelessCaveat ? L["Msg_SelfTestPassWireless"] : L.Format("Msg_SelfTestPass", report.Stage))
            : L.Format("Msg_SelfTestFail", report.Stage);
        ShowBanner(kind, summary);
    }

    private void InsertLogEntry(LogEntryViewModel entry)
    {
        LogEntries.Insert(0, entry);
        while (LogEntries.Count > MaxLogEntries)
            LogEntries.RemoveAt(LogEntries.Count - 1);
        LogCount = LogEntries.Count;
        RebuildFilteredLogs();
    }

    [RelayCommand]
    private void OpenDataFolder()
    {
        var dir = _settingsStore?.DirectoryPath;
        if (string.IsNullOrEmpty(dir))
            return;

        if (!DiagnosticsReportBuilder.TryOpenFolderInExplorer(dir, out var error))
            ShowBanner(BannerKind.Warning, error ?? L["Msg_OpenFolderFailed"]);
    }

    [RelayCommand]
    private void OpenCrashLog()
    {
        if (_crashLog is null)
            return;

        if (!DiagnosticsReportBuilder.TryOpenFile(_crashLog.FilePath, out var error))
            ShowBanner(BannerKind.Warning, error ?? L["Msg_OpenFolderFailed"]);
    }

    [RelayCommand]
    private void ClearCrashLog()
    {
        if (_crashLog is null)
            return;

        if (_crashLog.Clear())
        {
            RefreshCrashLogSummary();
            ShowBanner(BannerKind.Success, L["Msg_CrashLogCleared"]);
        }
        else
        {
            ShowBanner(BannerKind.Warning, "Could not clear crash log.");
        }
    }

    public string BuildDiagnosticsReportText()
    {
        RefreshEnvironmentDiagnostics();
        var logLines = LogEntries.Take(100).Select(e => e.FormatForDiagnostics()).ToArray();
        var snapshot = new DiagnosticsSnapshot(
            AppVersion: AppVersionText,
            Language: L.Language,
            ConnectionDetail: ConnectionDetailText,
            DevicePid: DevicePidText,
            FirmwareVersion: FirmwareVersion,
            BatteryPercent: BatteryPercent,
            BatteryGauge: BatteryGauge,
            ChargeFlag: ChargeFlag,
            SleepTimerDecoded: SleepTimerDecoded,
            SleepTimerRawHex: SleepTimerRawHex,
            TransportDetail: TransportDetailText,
            LastUpdated: LastUpdatedText,
            StatusError: StatusError,
            AutostartSummary: AutostartEntrySummary,
            LastUpdateCheck: HasLastUpdateCheck ? LastUpdateCheckText : "—",
            ConflictingProcesses: _lastConflictingProcesses,
            DetectedCollections: _lastScannedCollections,
            CrashLogSummary: CrashLogSummaryText,
            LogLines: logLines,
            LastSelfTestSummary: _lastSelfTestReport?.FormatForDiagnostics(),
            PowerSaveRawHex: PowerSaveRawHex,
            BatteryWarningRawHex: BatteryWarningRawHex);

        return DiagnosticsReportBuilder.BuildTextReport(snapshot);
    }

    public void NotifyDiagnosticsCopied() => ShowBanner(BannerKind.Success, L["Msg_DiagnosticsCopied"]);
    public void NotifyHexCopied() => ShowBanner(BannerKind.Info, L["Msg_HexCopied"]);
    public void NotifyReportExported() => ShowBanner(BannerKind.Success, L["Msg_ReportExported"]);
    public void NotifyBackupExported() => ShowBanner(BannerKind.Success, L["Msg_BackupExported"]);
    public void NotifyProfilesExported() => ShowBanner(BannerKind.Success, L.Format("Msg_ProfilesExported", Profiles.Count));
    public void NotifyClipboardError(string message) => ShowBanner(BannerKind.Warning, message);
}
