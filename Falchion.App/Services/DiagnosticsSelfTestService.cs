using System.Diagnostics;
using System.IO;
using System.Text;
using Falchion.Hid;
using Falchion.Protocol;

namespace Falchion.App.Services;

internal sealed record SelfTestStepResult(
    string StepCode,
    bool Passed,
    long? ElapsedMs,
    string Detail,
    string? Error,
    string TxHex,
    string? RxHex);

internal sealed record SelfTestReport(
    string Stage,
    DateTimeOffset TimestampUtc,
    int? ProductId,
    bool OverallPassed,
    bool HasWirelessCaveat,
    IReadOnlyList<SelfTestStepResult> Steps)
{
    public string FormatForDiagnostics()
    {
        var sb = new StringBuilder();
        var pidText = ProductId.HasValue ? $"0B05:{ProductId.Value:X4}" : "none";
        var status = OverallPassed
            ? (HasWirelessCaveat ? "PASS (2.4 GHz caveats)" : "PASS")
            : "FAIL";
        sb.AppendLine($"Stage: {Stage} | Result: {status} | PID: {pidText} | Time (UTC): {TimestampUtc:O}");
        foreach (var step in Steps)
        {
            var stepState = step.Passed ? "OK" : "FAIL";
            var timing = step.ElapsedMs.HasValue ? $"{step.ElapsedMs.Value} ms" : "n/a";
            var err = string.IsNullOrEmpty(step.Error) ? string.Empty : $" | ERROR: {step.Error}";
            sb.AppendLine($"  - {step.StepCode}: {stepState} ({timing}) | {step.Detail}{err}");
        }

        return sb.ToString().TrimEnd();
    }
}

internal static class DiagnosticsSelfTestService
{
    public const string StageA = "A (Read-only)";
    public const string StageB = "B (Commit Echo 50 55)";

    public static SelfTestReport RunStageAReadOnly(
        IFalchionCommandTransport wired,
        IFalchionCommandTransport wireless,
        bool preferWireless)
    {
        var now = DateTimeOffset.UtcNow;
        IFalchionCommandTransport target;
        int expectedPid;

        if (preferWireless)
        {
            target = wireless;
            expectedPid = FalchionDevice.Wireless;
        }
        else
        {
            target = wired;
            expectedPid = FalchionDevice.Wired;
        }

        var fwStep = ExecuteFirmwareQuery(target, expectedPid, out var fwTransportError);
        if (!fwStep.Passed && !preferWireless && IsDeviceMissingError(fwTransportError))
        {
            // Wired not attached: check 2.4 GHz receiver once (strictly read-only).
            var wirelessFw = ExecuteFirmwareQuery(wireless, FalchionDevice.Wireless, out _);
            if (wirelessFw.Passed || wireless.ProductId == FalchionDevice.Wireless)
            {
                target = wireless;
                expectedPid = FalchionDevice.Wireless;
                fwStep = wirelessFw;
            }
        }

        var actualPid = target.ProductId ?? expectedPid;
        var isWireless = actualPid == FalchionDevice.Wireless;
        var batStep = ExecuteBatteryQuery(target, isWireless);

        var overallPassed = fwStep.Passed && batStep.Passed;
        return new SelfTestReport(
            Stage: StageA,
            TimestampUtc: now,
            ProductId: actualPid,
            OverallPassed: overallPassed,
            HasWirelessCaveat: isWireless,
            Steps: [fwStep, batStep]);
    }

    public static SelfTestReport RunStageBCommitEcho(
        IFalchionCommandTransport wired,
        bool isWiredConnected)
    {
        var now = DateTimeOffset.UtcNow;
        var commitCmd = VerifiedCommands.CommitCommand();
        var txHex = FormatPayloadHex(commitCmd.CopyReport65());

        // Defense in depth: wireless 0B05:193E must NEVER receive 50 55.
        if (!isWiredConnected || !wired.SupportsWrites || wired.ProductId == FalchionDevice.Wireless)
        {
            var reason = wired.ProductId == FalchionDevice.Wireless
                ? "Blocked: 2.4 GHz receiver (0B05:193E) is strictly read-only."
                : !isWiredConnected
                    ? "Blocked: wired keyboard (0B05:193C) is not connected."
                    : "Blocked: active transport does not support writes.";
            return new SelfTestReport(
                Stage: StageB,
                TimestampUtc: now,
                ProductId: wired.ProductId,
                OverallPassed: false,
                HasWirelessCaveat: false,
                Steps: [new SelfTestStepResult("50 55 Commit Echo", false, null, "Not sent", reason, txHex, null)]);
        }

        // Follow the app's mandatory write guard: verify 12 00 before sending 50 55.
        var fwStep = ExecuteFirmwareQuery(wired, FalchionDevice.Wired, out _);
        if (!fwStep.Passed)
        {
            return new SelfTestReport(
                Stage: StageB,
                TimestampUtc: now,
                ProductId: wired.ProductId ?? FalchionDevice.Wired,
                OverallPassed: false,
                HasWirelessCaveat: false,
                Steps:
                [
                    fwStep,
                    new SelfTestStepResult(
                        "50 55 Commit Echo",
                        false,
                        null,
                        "Aborted (12 00 firmware check failed)",
                        fwStep.Error,
                        txHex,
                        null)
                ]);
        }

        CommandExecutionResult execResult;
        try
        {
            // commit: false guarantees exactly one 50 55 frame is sent.
            execResult = wired.Execute(commitCmd, commit: false);
        }
        catch (Exception ex) when (IsRecoverableError(ex))
        {
            return new SelfTestReport(
                Stage: StageB,
                TimestampUtc: now,
                ProductId: wired.ProductId ?? FalchionDevice.Wired,
                OverallPassed: false,
                HasWirelessCaveat: false,
                Steps:
                [
                    fwStep,
                    new SelfTestStepResult("50 55 Commit Echo", false, null, "Transport error", ex.Message, txHex, null)
                ]);
        }

        var responseLen = execResult.Response65?.Length ?? 0;
        var rxHex = execResult.Response65 is { Length: > 0 } ? FormatPayloadHex(execResult.Response65) : null;
        var lengthOk = responseLen == StatusQuery.ReportSize;
        var passed = execResult.Succeeded && execResult.EchoMatched && lengthOk;

        string? error = execResult.Error;
        if (error is null && !lengthOk)
            error = $"Invalid response length ({responseLen} bytes, expected {StatusQuery.ReportSize}).";
        else if (error is null && !execResult.EchoMatched)
            error = "Commit echo (50 55) did not match the transmitted frame.";

        var detail = passed
            ? "Echo OK (ref: ~70–75 ms for 50 55, ~2–6 ms for config)"
            : $"Echo FAIL (len={responseLen} B)";

        var commitStep = new SelfTestStepResult(
            "50 55 Commit Echo",
            passed,
            execResult.EchoElapsedMs,
            detail,
            error,
            txHex,
            rxHex);

        return new SelfTestReport(
            Stage: StageB,
            TimestampUtc: now,
            ProductId: wired.ProductId ?? FalchionDevice.Wired,
            OverallPassed: passed,
            HasWirelessCaveat: false,
            Steps: [fwStep, commitStep]);
    }

    private static SelfTestStepResult ExecuteFirmwareQuery(
        IFalchionCommandTransport transport,
        int expectedPid,
        out string? rawError)
    {
        var query = StatusQuery.Firmware;
        var txHex = FormatPayloadHex(query.CreateReport());
        TimedQueryResult timed;

        try
        {
            timed = QueryWithTiming(transport, query);
        }
        catch (Exception ex) when (IsRecoverableError(ex))
        {
            rawError = ex.Message;
            return new SelfTestStepResult("12 00 Firmware", false, null, "Query failed", ex.Message, txHex, null);
        }

        var rxHex = timed.Response.Length > 0 ? FormatPayloadHex(timed.Response) : null;
        if (timed.Response.Length != StatusQuery.ReportSize)
        {
            rawError = $"Invalid length ({timed.Response.Length} B, expected {StatusQuery.ReportSize} B).";
            return new SelfTestStepResult("12 00 Firmware", false, timed.ElapsedMs, "Length mismatch", rawError, txHex, rxHex);
        }

        var pid = transport.ProductId ?? expectedPid;
        try
        {
            var info = FirmwareStatus.ParseInfo(timed.Response, pid);
            rawError = null;
            if (pid == FalchionDevice.Wireless)
            {
                return new SelfTestStepResult(
                    "12 00 Firmware",
                    true,
                    timed.ElapsedMs,
                    "Length/header OK (2.4 GHz version fields unverified)",
                    null,
                    txHex,
                    rxHex);
            }

            return new SelfTestStepResult(
                "12 00 Firmware",
                true,
                timed.ElapsedMs,
                $"FW {info.Version ?? "—"} (65 B OK)",
                null,
                txHex,
                rxHex);
        }
        catch (Exception ex) when (IsRecoverableError(ex))
        {
            rawError = ex.Message;
            return new SelfTestStepResult("12 00 Firmware", false, timed.ElapsedMs, "Parse failed", ex.Message, txHex, rxHex);
        }
    }

    private static SelfTestStepResult ExecuteBatteryQuery(IFalchionCommandTransport transport, bool isWireless)
    {
        var query = StatusQuery.Battery;
        var txHex = FormatPayloadHex(query.CreateReport());
        TimedQueryResult timed;

        try
        {
            timed = QueryWithTiming(transport, query);
        }
        catch (Exception ex) when (IsRecoverableError(ex))
        {
            return new SelfTestStepResult("12 01 Battery & Sleep", false, null, "Query failed", ex.Message, txHex, null);
        }

        var rxHex = timed.Response.Length > 0 ? FormatPayloadHex(timed.Response) : null;
        if (timed.Response.Length != StatusQuery.ReportSize)
        {
            var msg = $"Invalid length ({timed.Response.Length} B, expected {StatusQuery.ReportSize} B).";
            return new SelfTestStepResult("12 01 Battery & Sleep", false, timed.ElapsedMs, "Length mismatch", msg, txHex, rxHex);
        }

        try
        {
            var info = BatteryStatus.ParseInfo(timed.Response);
            var detail = isWireless
                ? $"{info.Percent}%, gauge={info.Gauge}/10, charge={info.ChargeFlag} (2.4 GHz power raw fields unverified)"
                : $"{info.Percent}%, gauge={info.Gauge}/10, charge={info.ChargeFlag}, sleep=0x{info.SleepTimerRaw:X2}, powersave=0x{info.PowerSaveActionRaw:X2}, warning=0x{info.BatteryWarningRaw:X2}";
            return new SelfTestStepResult("12 01 Battery & Sleep", true, timed.ElapsedMs, detail, null, txHex, rxHex);
        }
        catch (Exception ex) when (IsRecoverableError(ex))
        {
            return new SelfTestStepResult("12 01 Battery & Sleep", false, timed.ElapsedMs, "Parse failed", ex.Message, txHex, rxHex);
        }
    }

    private static TimedQueryResult QueryWithTiming(IFalchionCommandTransport transport, StatusQuery query)
    {
        if (transport is ITimedStatusQueryTransport timed)
            return timed.QueryWithTiming(query);

        var start = Stopwatch.GetTimestamp();
        var response = transport.Query(query);
        var elapsedMs = (long)Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        return new TimedQueryResult(response, elapsedMs);
    }

    private static string FormatPayloadHex(byte[] report)
    {
        var span = report.Length > 1 && report[0] == 0x00 ? report.AsSpan(1) : report.AsSpan();
        return Convert.ToHexString(span);
    }

    private static bool IsDeviceMissingError(string? message) =>
        !string.IsNullOrEmpty(message) &&
        message.Contains("No matching Falchion", StringComparison.OrdinalIgnoreCase);

    private static bool IsRecoverableError(Exception ex) =>
        ex is IOException or TimeoutException or InvalidDataException or UnauthorizedAccessException
            or NotSupportedException or ArgumentOutOfRangeException or System.ComponentModel.Win32Exception;
}
