using System.Diagnostics;
using System.IO;
using System.Text;
using Falchion.Hid;

namespace Falchion.App.Services;

internal sealed record DiagnosticsSnapshot(
    string AppVersion,
    string Language,
    string ConnectionDetail,
    string DevicePid,
    string FirmwareVersion,
    int BatteryPercent,
    int BatteryGauge,
    byte ChargeFlag,
    string SleepTimerDecoded,
    string SleepTimerRawHex,
    string TransportDetail,
    string LastUpdated,
    string StatusError,
    string AutostartSummary,
    string LastUpdateCheck,
    IReadOnlyList<string> ConflictingProcesses,
    IReadOnlyList<HidCollection> DetectedCollections,
    string CrashLogSummary,
    IReadOnlyList<string> LogLines,
    string? LastSelfTestSummary = null,
    string PowerSaveRawHex = "—",
    string BatteryWarningRawHex = "—");

internal interface IDiagnosticsEnvironment
{
    IReadOnlyList<HidCollection> ScanFalchionDevices();
    IReadOnlyList<string> FindConflictingProcesses();
}

internal sealed class DefaultDiagnosticsEnvironment : IDiagnosticsEnvironment
{
    public static readonly DefaultDiagnosticsEnvironment Instance = new();

    private static readonly string[] KnownConflictProcessNames =
    [
        "ArmouryCrate",
        "ArmouryCrate.Service",
        "ArmouryCrate.UserSessionHelper",
        "LightingService",
        "AuraWallpaperService",
        "RogLiveService",
        "AcPowerNotification",
        "atkexComSvc"
    ];

    public IReadOnlyList<HidCollection> ScanFalchionDevices() =>
        HidSharpDeviceScanner.ScanFalchionDevices();

    public IReadOnlyList<string> FindConflictingProcesses()
    {
        var matches = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var name in KnownConflictProcessNames)
        {
            try
            {
                var processes = Process.GetProcessesByName(name);
                try
                {
                    if (processes.Length > 0)
                        matches.Add(name);
                }
                finally
                {
                    foreach (var p in processes)
                        p.Dispose();
                }
            }
            catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException)
            {
                // Best-effort read-only process check.
            }
        }

        return matches.OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToArray();
    }
}

internal static class DiagnosticsReportBuilder
{
    public static string BuildTextReport(DiagnosticsSnapshot s)
    {
        var sb = new StringBuilder(2048);
        sb.AppendLine("=== Falchion Lite Diagnostics Report ===");
        sb.AppendLine($"Generated (UTC): {DateTimeOffset.UtcNow:O}");
        sb.AppendLine($"App Version:     {s.AppVersion}");
        sb.AppendLine($".NET Runtime:    {Environment.Version}");
        sb.AppendLine($"OS:              {Environment.OSVersion}");
        sb.AppendLine($"Language:        {s.Language}");
        sb.AppendLine();
        sb.AppendLine("--- Connection & Status ---");
        sb.AppendLine($"Connection:      {s.ConnectionDetail}");
        sb.AppendLine($"VID:PID:         {s.DevicePid}");
        sb.AppendLine($"Transport:       {s.TransportDetail}");
        sb.AppendLine($"Firmware:        {s.FirmwareVersion}");
        sb.AppendLine($"Battery:         {s.BatteryPercent}% (gauge raw: {s.BatteryGauge}, charge flag raw: {s.ChargeFlag})");
        sb.AppendLine($"Sleep Timer:     {s.SleepTimerDecoded} (raw: {s.SleepTimerRawHex})");
        sb.AppendLine($"Power Save Raw:  {s.PowerSaveRawHex}");
        sb.AppendLine($"Bat. Warn Raw:   {s.BatteryWarningRawHex}");
        sb.AppendLine($"Last Updated:    {s.LastUpdated}");
        sb.AppendLine($"Status Error:    {(string.IsNullOrEmpty(s.StatusError) ? "None" : s.StatusError)}");
        sb.AppendLine();
        sb.AppendLine("--- Environment ---");
        sb.AppendLine($"Autostart:       {s.AutostartSummary}");
        sb.AppendLine($"Last Upd. Check: {s.LastUpdateCheck}");
        sb.AppendLine($"Crash Log:       {s.CrashLogSummary}");
        sb.AppendLine($"Conflicts:       {(s.ConflictingProcesses.Count == 0 ? "None detected" : string.Join(", ", s.ConflictingProcesses))}");
        sb.AppendLine();
        sb.AppendLine($"--- Detected 0B05 HID Collections ({s.DetectedCollections.Count}) ---");
        if (s.DetectedCollections.Count == 0)
        {
            sb.AppendLine("(none)");
        }
        else
        {
            foreach (var c in s.DetectedCollections)
            {
                var usages = c.Usages.Count == 0
                    ? "none"
                    : string.Join(", ", c.Usages.Select(u => $"0x{u:X8}"));
                var status = c.Error is not null
                    ? $"ERROR: {c.Error}"
                    : c.IsStatusInterface ? "STATUS_INTERFACE" : "other";
                sb.AppendLine(
                    $"- {c.VendorId:X4}:{c.ProductId:X4} [{status}] in={c.InputLength} out={c.OutputLength} feat={c.FeatureLength} unnumbered={c.Unnumbered} usages=[{usages}]");
                sb.AppendLine($"  path={RedactUserProfile(c.DevicePath)}");
            }
        }

        sb.AppendLine();
        sb.AppendLine("--- Last Self-Test ---");
        sb.AppendLine(string.IsNullOrWhiteSpace(s.LastSelfTestSummary) ? "(not run)" : RedactUserProfile(s.LastSelfTestSummary));
        sb.AppendLine();
        sb.AppendLine($"--- Recent Command Log ({s.LogLines.Count}) ---");
        if (s.LogLines.Count == 0)
        {
            sb.AppendLine("(no entries)");
        }
        else
        {
            foreach (var line in s.LogLines)
                sb.AppendLine(RedactUserProfile(line));
        }

        return sb.ToString();
    }

    public static string RedactUserProfile(string text)
    {
        var userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (!string.IsNullOrEmpty(userProfile))
            text = text.Replace(userProfile, "%USERPROFILE%", StringComparison.OrdinalIgnoreCase);
        return text;
    }

    public static bool TryOpenFolderInExplorer(string directoryPath, out string? error)
    {
        try
        {
            Directory.CreateDirectory(directoryPath);
            Process.Start(new ProcessStartInfo
            {
                FileName = directoryPath,
                UseShellExecute = true
            });
            error = null;
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            error = ex.Message;
            return false;
        }
    }

    public static bool TryOpenFile(string filePath, out string? error)
    {
        try
        {
            if (!File.Exists(filePath))
            {
                error = "File does not exist.";
                return false;
            }

            Process.Start(new ProcessStartInfo
            {
                FileName = filePath,
                UseShellExecute = true
            });
            error = null;
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            error = ex.Message;
            return false;
        }
    }
}
