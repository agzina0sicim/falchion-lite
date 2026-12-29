using Falchion.App.Models;
using Falchion.Hid;

namespace Falchion.App.ViewModels;

public sealed class LogEntryViewModel
{
    public LogEntryViewModel(CommandExecutionResult result, bool isBlocked = false)
    {
        Timestamp = DateTimeOffset.TryParse(result.TimestampUtc, out var dto)
            ? dto.ToLocalTime().ToString("HH:mm:ss")
            : result.TimestampUtc;
        CommandName = result.Command.Name;
        Description = AppCatalogs.FormatCommandSummary(result.Command);
        RawSentHex = result.Command.ToHexPayload();
        HexPayloadGrouped = AppCatalogs.FormatHexGrouped(RawSentHex);

        RawResponseHex = result.Response65 is { Length: > 0 }
            ? Convert.ToHexString(StripReportId(result.Response65))
            : string.Empty;
        ResponseHexGrouped = AppCatalogs.FormatHexGrouped(RawResponseHex);
        HasResponseHex = !string.IsNullOrEmpty(ResponseHexGrouped);

        RawCommitResponseHex = result.CommitResponse65 is { Length: > 0 }
            ? Convert.ToHexString(StripReportId(result.CommitResponse65))
            : string.Empty;
        CommitResponseHexGrouped = AppCatalogs.FormatHexGrouped(RawCommitResponseHex);
        HasCommitResponseHex = !string.IsNullOrEmpty(CommitResponseHexGrouped);

        IsBlocked = isBlocked;
        IsSuccess = !isBlocked && result.Succeeded;
        HasError = !string.IsNullOrEmpty(result.Error);
        Error = result.Error ?? string.Empty;

        EchoSummary = isBlocked
            ? "Blocked"
            : result.EchoMatched ? "Echo OK" : "Echo Error";

        CommitSummary = isBlocked
            ? "Skipped"
            : !result.CommitSent
                ? "No Commit"
                : result.CommitEchoMatched
                    ? "Commit OK"
                    : "Commit Error";

        EchoElapsedMs = result.EchoElapsedMs;
        CommitElapsedMs = result.CommitElapsedMs;
        TimingSummary = BuildTimingSummary(result.EchoElapsedMs, result.CommitElapsedMs);
        HasTiming = !string.IsNullOrEmpty(TimingSummary);
    }

    private LogEntryViewModel(
        string timestamp,
        string commandName,
        string description,
        string statusSummary,
        string detailSummary,
        string rawTxHex,
        string? rawRxHex,
        long? elapsedMs,
        bool isSuccess,
        string? error)
    {
        Timestamp = timestamp;
        CommandName = commandName;
        Description = description;
        RawSentHex = rawTxHex;
        HexPayloadGrouped = AppCatalogs.FormatHexGrouped(rawTxHex);
        RawResponseHex = rawRxHex ?? string.Empty;
        ResponseHexGrouped = AppCatalogs.FormatHexGrouped(RawResponseHex);
        HasResponseHex = !string.IsNullOrEmpty(ResponseHexGrouped);
        RawCommitResponseHex = string.Empty;
        CommitResponseHexGrouped = string.Empty;
        HasCommitResponseHex = false;
        IsBlocked = false;
        IsSuccess = isSuccess;
        HasError = !string.IsNullOrEmpty(error);
        Error = error ?? string.Empty;
        EchoSummary = statusSummary;
        CommitSummary = detailSummary;
        EchoElapsedMs = elapsedMs;
        CommitElapsedMs = null;
        TimingSummary = elapsedMs.HasValue ? $"{elapsedMs.Value} ms" : string.Empty;
        HasTiming = !string.IsNullOrEmpty(TimingSummary);
    }

    public static LogEntryViewModel ForDiagnostic(
        string commandName,
        string description,
        string statusSummary,
        string detailSummary,
        string rawTxHex,
        string? rawRxHex,
        long? elapsedMs,
        bool isSuccess,
        string? error = null,
        DateTimeOffset? timestampUtc = null)
    {
        var ts = (timestampUtc ?? DateTimeOffset.UtcNow).ToLocalTime().ToString("HH:mm:ss");
        return new LogEntryViewModel(
            ts, commandName, description, statusSummary, detailSummary, rawTxHex, rawRxHex, elapsedMs, isSuccess, error);
    }

    public string Timestamp { get; }
    public string CommandName { get; }
    public string Description { get; }
    public string RawSentHex { get; }
    public string HexPayloadGrouped { get; }
    public string RawResponseHex { get; }
    public string ResponseHexGrouped { get; }
    public bool HasResponseHex { get; }
    public string RawCommitResponseHex { get; }
    public string CommitResponseHexGrouped { get; }
    public bool HasCommitResponseHex { get; }
    public bool IsBlocked { get; }
    public bool IsSuccess { get; }
    public bool HasError { get; }
    public string Error { get; }
    public string EchoSummary { get; }
    public string CommitSummary { get; }
    public long? EchoElapsedMs { get; }
    public long? CommitElapsedMs { get; }
    public string TimingSummary { get; }
    public bool HasTiming { get; }

    public string FormatForDiagnostics()
    {
        var timing = HasTiming ? $" [{TimingSummary}]" : string.Empty;
        var error = HasError ? $" ERROR={Error}" : string.Empty;
        var rx = HasResponseHex ? $" RX={ResponseHexGrouped}" : string.Empty;
        var crx = HasCommitResponseHex ? $" CRX={CommitResponseHexGrouped}" : string.Empty;
        return $"{Timestamp} | {Description} | {EchoSummary} | {CommitSummary}{timing}{error} | TX={HexPayloadGrouped}{rx}{crx}";
    }

    private static ReadOnlySpan<byte> StripReportId(byte[] report) =>
        report.Length > 1 && report[0] == 0x00 ? report.AsSpan(1) : report.AsSpan();

    private static string BuildTimingSummary(long? echoMs, long? commitMs) => (echoMs, commitMs) switch
    {
        (not null, not null) => $"Echo {echoMs} ms · Commit {commitMs} ms",
        (not null, null) => $"Echo {echoMs} ms",
        (null, not null) => $"Commit {commitMs} ms",
        _ => string.Empty
    };
}
