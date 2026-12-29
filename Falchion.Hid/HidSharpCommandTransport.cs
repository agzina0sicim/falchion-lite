using System.Diagnostics;
using Falchion.Protocol;
using HidSharp;

namespace Falchion.Hid;

/// <summary>
/// Wired-only (0B05:193C) command transport over HidSharp using short-lived handles per operation.
/// Rejects wireless 0B05:193E writes until wireless packets are capture-verified.
/// Accepts only pre-validated <see cref="VerifiedCommand"/> instances; no raw byte write API exists.
/// </summary>
public sealed class HidSharpCommandTransport(int? productId = null)
    : IFalchionCommandTransport, ITimedStatusQueryTransport, IDirectLedTransport
{
    private readonly object _gate = new();

    public string TransportName => (ProductId ?? productId) == FalchionDevice.Wireless
        ? "USB HID (Wireless 0B05:193E, read-only)"
        : "USB HID (Wired 0B05:193C)";
    public bool SupportsWrites => (ProductId ?? productId) == FalchionDevice.Wired;
    public bool IsSimulated => false;
    public HidCollection? LastDevice { get; private set; }
    public int? ProductId => LastDevice?.ProductId;

    private static IEnumerable<HidDevice> Devices() =>
        DeviceList.Local.GetHidDevices(FalchionDevice.VendorId)
            .Where(d => FalchionDevice.IsTarget(d.VendorID, d.ProductID));

    public byte[] Query(StatusQuery query) => QueryWithTiming(query).Response;

    public TimedQueryResult QueryWithTiming(StatusQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        lock (_gate)
        {
            var (device, info) = ResolveSingleStatusDevice();
            using var stream = device.Open();
            stream.WriteTimeout = 500;
            stream.ReadTimeout = 1000;
            LastDevice = info;

            var report = query.CreateReport();
            var start = Stopwatch.GetTimestamp();
            stream.Write(report);
            var response = ReadSingleReport(stream);
            var elapsedMs = (long)Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            return new TimedQueryResult(response, elapsedMs);
        }
    }

    public CommandExecutionResult Execute(VerifiedCommand command, bool? commit = null)
    {
        ArgumentNullException.ThrowIfNull(command);
        lock (_gate)
        {
            var (device, info) = ResolveSingleStatusDevice();
            if (info.ProductId != FalchionDevice.Wired)
                throw new NotSupportedException("Write commands are currently only supported for the wired Falchion (0B05:193C).");

            var timestamp = DateTimeOffset.UtcNow.ToString("O");
            var shouldCommit = commit ?? command.RequiresCommit;
            var cmdReport = command.CopyReport65();

            byte[]? response = null;
            byte[]? commitResponse = null;
            bool echoMatched = false;
            bool commitSent = false;
            bool commitEchoMatched = false;
            long? echoElapsedMs = null;
            long? commitElapsedMs = null;

            try
            {
                using var stream = device.Open();
                stream.WriteTimeout = 500;
                // Observed 50 55 commit echoes take up to ~75 ms; keep generous timeout without retries.
                stream.ReadTimeout = 1500;
                LastDevice = info;

                var echoStart = Stopwatch.GetTimestamp();
                stream.Write(cmdReport);
                response = ReadSingleReport(stream);
                echoElapsedMs = (long)Stopwatch.GetElapsedTime(echoStart).TotalMilliseconds;
                echoMatched = VerifiedCommands.MatchesEcho(cmdReport, response);
                if (!echoMatched)
                {
                    return new CommandExecutionResult(
                        command, false, false, false, false, response, null, timestamp,
                        "Command echo did not match the transmitted frame.",
                        echoElapsedMs, null);
                }

                if (shouldCommit)
                {
                    commitSent = true;
                    var commitReport = VerifiedCommands.CommitCommand().CopyReport65();
                    var commitStart = Stopwatch.GetTimestamp();
                    stream.Write(commitReport);
                    commitResponse = ReadSingleReport(stream);
                    commitElapsedMs = (long)Stopwatch.GetElapsedTime(commitStart).TotalMilliseconds;
                    commitEchoMatched = VerifiedCommands.MatchesEcho(commitReport, commitResponse);
                    if (!commitEchoMatched)
                    {
                        return new CommandExecutionResult(
                            command, false, true, true, false, response, commitResponse, timestamp,
                            "Commit echo (50 55) did not match.",
                            echoElapsedMs, commitElapsedMs);
                    }
                }

                return new CommandExecutionResult(
                    command, false, commitSent, echoMatched, commitEchoMatched, response, commitResponse, timestamp,
                    null, echoElapsedMs, commitElapsedMs);
            }
            catch (Exception e) when (e is IOException or TimeoutException or UnauthorizedAccessException)
            {
                return new CommandExecutionResult(
                    command, false, commitSent, echoMatched, commitEchoMatched, response, commitResponse, timestamp,
                    e.Message, echoElapsedMs, commitElapsedMs);
            }
        }
    }

    public DirectLedExecutionResult SendDirectLedFrame(DirectLedFrame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        lock (_gate)
        {
            var (device, info) = ResolveSingleStatusDevice();
            if (info.ProductId != FalchionDevice.Wired)
                throw new NotSupportedException("Direct per-key LED streaming is only supported for the wired Falchion (0B05:193C).");

            var timestamp = DateTimeOffset.UtcNow.ToString("O");
            var packets = frame.CopyPackets65();
            try
            {
                using var stream = device.Open();
                stream.WriteTimeout = 500;
                stream.ReadTimeout = 1000;
                LastDevice = info;

                var start = Stopwatch.GetTimestamp();
                foreach (var packet in packets)
                    stream.Write(packet);

                var ack = ReadSingleReport(stream);
                var elapsedMs = (long)Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                var ackOk = ack.Length == StatusQuery.ReportSize &&
                            ack[0] == 0x00 && ack[1] == 0xC0 && ack[2] == 0x82 && ack[3] == 0x90;
                return new DirectLedExecutionResult(
                    IsDryRun: false,
                    AckMatched: ackOk,
                    AckReport65: ack,
                    ElapsedMs: elapsedMs,
                    TimestampUtc: timestamp,
                    Error: ackOk ? null : "Unexpected ACK for C0 81 direct LED frame.");
            }
            catch (Exception e) when (e is IOException or TimeoutException or UnauthorizedAccessException)
            {
                return new DirectLedExecutionResult(
                    IsDryRun: false,
                    AckMatched: false,
                    AckReport65: null,
                    ElapsedMs: null,
                    TimestampUtc: timestamp,
                    Error: e.Message);
            }
        }
    }

    private (HidDevice Device, HidCollection Info) ResolveSingleStatusDevice()
    {
        LastDevice = null;
        var candidates = Devices()
            .Where(d => productId is null || d.ProductID == productId)
            .Select(d => (Device: d, Info: HidCollection.Inspect(d)))
            .Where(pair => pair.Info.IsStatusInterface)
            .Take(2)
            .ToArray();

        if (candidates.Length != 1)
            throw new IOException(candidates.Length == 0
                ? "No matching Falchion collection (MI_01, FF00, 65/65). See --list-devices."
                : "Multiple matching devices found. Select PID 193C or 193E, or disconnect one.");

        return candidates[0];
    }

    private static byte[] ReadSingleReport(HidStream stream)
    {
        var buffer = new byte[StatusQuery.ReportSize];
        var count = stream.Read(buffer);
        return buffer[..count];
    }
}
