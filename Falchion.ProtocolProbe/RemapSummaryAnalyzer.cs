using Falchion.Protocol;

namespace Falchion.ProtocolProbe;

internal sealed record RemapRecord(
    long OutFrame,
    long? InFrame,
    byte Source,
    byte Target,
    string EchoStatus,
    IReadOnlyList<string> Anomalies);

internal sealed class RemapSummarySink
{
    private static readonly Dictionary<byte, string> SourceLabels = BuildSourceLabels();

    private readonly List<RemapRecord> _records = [];
    private PendingRemap? _pending;
    private int _orphanEchoes;

    public IReadOnlyList<RemapRecord> Records => _records;
    public int OrphanEchoes => _orphanEchoes;
    public int Count => _records.Count + _orphanEchoes;

    public void Accept(long number, string pipe, ReadOnlySpan<byte> payload)
    {
        if (payload.Length != StatusQuery.PayloadSize)
            return;

        // Strictly ignore personal input endpoints.
        if (IsInputEndpointPipe(pipe))
            return;

        var isOut = IsOutPipe(pipe);
        var isIn = IsInPipe(pipe);

        if (payload[0] == 0x51 && payload[1] == 0x20)
        {
            if (isIn)
            {
                if (_pending is { } pending)
                {
                    var anomalies = new List<string>(pending.Anomalies);
                    string echoStatus;
                    if (payload.SequenceEqual(pending.Payload))
                    {
                        echoStatus = "OK";
                    }
                    else
                    {
                        echoStatus = "MISMATCH";
                        var diffs = new List<string>();
                        for (var i = 0; i < payload.Length; i++)
                        {
                            if (payload[i] != pending.Payload[i])
                                diffs.Add($"[{i}] {pending.Payload[i]:X2}->{payload[i]:X2}");
                        }
                        anomalies.Add($"echo diff: {string.Join(", ", diffs)}");
                    }

                    _records.Add(new RemapRecord(
                        pending.Frame,
                        number,
                        pending.Payload[2],
                        pending.Payload[4],
                        echoStatus,
                        anomalies));
                    _pending = null;
                }
                else
                {
                    _orphanEchoes++;
                }

                return;
            }

            FlushPendingAsMissing();

            var outAnomalies = InspectRemapAnomalies(payload);
            if (!isOut)
            {
                // Offline hex dump without direction metadata.
                _records.Add(new RemapRecord(number, null, payload[2], payload[4], "N/A", outAnomalies));
            }
            else
            {
                _pending = new PendingRemap(number, payload.ToArray(), outAnomalies);
            }

            return;
        }

        // Any other report on the OUT pipe closes a pending remap without an echo.
        if (isOut && _pending is not null)
            FlushPendingAsMissing();
    }

    public void Complete() => FlushPendingAsMissing();

    public void WriteReport(TextWriter output)
    {
        Complete();
        output.WriteLine("Remap summary for 51 20 <src> 00 <dst> (0-based payload offsets; 0x81/0x84 ignored)");
        if (_records.Count == 0 && _orphanEchoes == 0)
        {
            output.WriteLine("No 51 20 remap reports found.");
            return;
        }

        output.WriteLine("OUT#  | IN#   | src  | src_label            | dst  | dst_status                                | echo     | anomalies");
        output.WriteLine("------+-------+------+----------------------+------+-------------------------------------------+----------+----------");

        foreach (var r in _records)
        {
            var inLabel = r.InFrame?.ToString() ?? "—";
            var srcLabel = GetSourceLabel(r.Source);
            var dstStatus = GetTargetStatus(r.Target);
            var anomalyText = r.Anomalies.Count == 0 ? "—" : string.Join("; ", r.Anomalies);
            output.WriteLine(
                $"#{r.OutFrame,-4} | {(r.InFrame.HasValue ? "#" + inLabel : inLabel),-5} | 0x{r.Source:X2} | {srcLabel,-20} | 0x{r.Target:X2} | {dstStatus,-41} | {r.EchoStatus,-8} | {anomalyText}");
        }

        var echoOk = _records.Count(r => r.EchoStatus == "OK");
        var echoMismatch = _records.Count(r => r.EchoStatus == "MISMATCH");
        var echoMissing = _records.Count(r => r.EchoStatus == "MISSING");
        var withAnomalies = _records.Count(r => r.Anomalies.Count > 0);
        var distinctSrc = _records.Select(r => r.Source).Distinct().Order().ToArray();
        var distinctDst = _records.Select(r => r.Target).Distinct().Order().ToArray();
        var unverifiedDst = distinctDst.Where(d => !VerifiedCommands.KnownTargetCodes.Contains(d)).ToArray();

        output.WriteLine();
        output.WriteLine(
            $"Summary: {_records.Count} remap OUT | Echo OK={echoOk}, MISMATCH={echoMismatch}, MISSING={echoMissing}, Orphan IN={_orphanEchoes} | Anomalies={withAnomalies}");
        output.WriteLine($"Distinct src ({distinctSrc.Length}): {string.Join(", ", distinctSrc.Select(b => $"0x{b:X2}"))}");
        output.WriteLine($"Distinct dst ({distinctDst.Length}): {string.Join(", ", distinctDst.Select(b => $"0x{b:X2}"))}");
        output.WriteLine(unverifiedDst.Length == 0
            ? "Unverified dst (not in KnownTargetCodes): none"
            : $"Unverified dst (NOT in KnownTargetCodes): {string.Join(", ", unverifiedDst.Select(b => $"0x{b:X2} ({GetSourceLabel(b)})"))}");
    }

    private void FlushPendingAsMissing()
    {
        if (_pending is null)
            return;

        var anomalies = new List<string>(_pending.Anomalies) { "missing echo" };
        _records.Add(new RemapRecord(_pending.Frame, null, _pending.Payload[2], _pending.Payload[4], "MISSING", anomalies));
        _pending = null;
    }

    private static List<string> InspectRemapAnomalies(ReadOnlySpan<byte> payload)
    {
        var anomalies = new List<string>();
        if (payload[3] != 0x00)
            anomalies.Add($"[3]=0x{payload[3]:X2}");

        var nonZeroTail = new List<int>();
        for (var i = 5; i < payload.Length; i++)
        {
            if (payload[i] != 0)
                nonZeroTail.Add(i);
        }
        if (nonZeroTail.Count > 0)
            anomalies.Add($"nonzero tail at [{string.Join(",", nonZeroTail)}]");

        return anomalies;
    }

    private static string GetSourceLabel(byte code) =>
        SourceLabels.TryGetValue(code, out var label)
            ? label
            : code == 0x9F ? "unknown (Fn cand.)" : "unknown";

    private static string GetTargetStatus(byte code)
    {
        if (VerifiedCommands.VerifiedKeyTargetLabels.TryGetValue(code, out var verifiedName))
            return $"verified: {verifiedName}";

        if (SourceLabels.TryGetValue(code, out var srcMatch))
            return $"UNVERIFIED (IBM-102 match: {srcMatch})";

        return "UNVERIFIED (unknown)";
    }

    private static Dictionary<byte, string> BuildSourceLabels()
    {
        var map = new Dictionary<byte, string>();
        foreach (var key in DeIsoLayout.Keys)
        {
            if (key.FirmwareKeyCode is { } code)
                map[code] = key.Label;
        }

        map[VerifiedCommands.TouchSwipeUp] = "Touch Swipe Up";
        map[VerifiedCommands.TouchSwipeDown] = "Touch Swipe Down";
        map[VerifiedCommands.TouchTapTop] = "Touch Tap Top";
        map[VerifiedCommands.TouchTapMiddle] = "Touch Tap Middle";
        map[VerifiedCommands.TouchTapBottom] = "Touch Tap Bottom";
        return map;
    }

    internal static bool IsInputEndpointPipe(string pipe) =>
        pipe.Contains("0x81", StringComparison.OrdinalIgnoreCase) ||
        pipe.Contains("0x84", StringComparison.OrdinalIgnoreCase);

    internal static bool IsOutPipe(string pipe) =>
        pipe.Equals("INT 0x03", StringComparison.OrdinalIgnoreCase) ||
        pipe.StartsWith("SET_REPORT", StringComparison.OrdinalIgnoreCase);

    internal static bool IsInPipe(string pipe) =>
        pipe.Equals("INT 0x83", StringComparison.OrdinalIgnoreCase) ||
        pipe.StartsWith("GET_REPORT", StringComparison.OrdinalIgnoreCase);

    private sealed record PendingRemap(long Frame, byte[] Payload, List<string> Anomalies);
}
