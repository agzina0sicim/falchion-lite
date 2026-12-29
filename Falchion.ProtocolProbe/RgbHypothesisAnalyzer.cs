using Falchion.Protocol;

namespace Falchion.ProtocolProbe;

internal sealed record RgbFrameRecord(
    long OutFrame,
    long? InFrame,
    byte[] Payload,
    string EchoStatus);

internal sealed class RgbHypothesisSink
{
    private readonly List<RgbFrameRecord> _records = [];
    private PendingRgb? _pending;
    private int _orphanEchoes;

    public int Count => _records.Count + _orphanEchoes;

    public void Accept(long number, string pipe, ReadOnlySpan<byte> payload)
    {
        if (payload.Length != StatusQuery.PayloadSize)
            return;

        if (RemapSummarySink.IsInputEndpointPipe(pipe))
            return;

        var isOut = RemapSummarySink.IsOutPipe(pipe);
        var isIn = RemapSummarySink.IsInPipe(pipe);

        if (payload[0] == 0x51 && payload[1] == 0x2C)
        {
            if (isIn)
            {
                if (_pending is { } pending)
                {
                    var echoStatus = payload.SequenceEqual(pending.Payload) ? "OK" : "MISMATCH";
                    _records.Add(new RgbFrameRecord(pending.Frame, number, pending.Payload, echoStatus));
                    _pending = null;
                }
                else
                {
                    _orphanEchoes++;
                }

                return;
            }

            FlushPending();
            if (!isOut)
                _records.Add(new RgbFrameRecord(number, null, payload.ToArray(), "N/A"));
            else
                _pending = new PendingRgb(number, payload.ToArray());

            return;
        }

        if (isOut && _pending is not null)
            FlushPending();
    }

    public void Complete() => FlushPending();

    public void WriteReport(TextWriter output)
    {
        Complete();
        output.WriteLine("=== 51 2C LIGHTING ANALYSIS (verified fields from 07b/07c/09a/09b/14a–14k3) ===");
        output.WriteLine("All listed fields reflect capture-verified offsets; unverified offsets (if any) stay marked explicitly.");
        output.WriteLine();

        if (_records.Count == 0 && _orphanEchoes == 0)
        {
            output.WriteLine("No 51 2C lighting reports found.");
            return;
        }

        var paletteSignatures = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        foreach (var r in _records)
        {
            var p = r.Payload;
            var eff = p[2];
            var effName = Enum.IsDefined((LightingEffectPreset)eff)
                ? ((LightingEffectPreset)eff).ToString()
                : "Unknown";
            var modeText = DescribeColorMode(p[6]);
            var dirText = DescribeDirection(p[7]);
            var widthText = DescribeWidth(p[8]);
            var lastNz = FindLastNonZero(p);
            var tailLen = Math.Max(0, lastNz - 6);
            var tailHex = tailLen == 0 ? "(all zero)" : BitConverter.ToString(p, 7, tailLen).Replace('-', ' ');
            var inText = r.InFrame.HasValue ? $"#{r.InFrame}" : "—";

            output.WriteLine(
                $"OUT #{r.OutFrame} / IN {inText} | echo={r.EchoStatus} | eff=0x{eff:X2} ({effName}) | [3]=0x{p[3]:X2} | spd[4]=0x{p[4]:X2} | bri[5]={p[5]}% (0x{p[5]:X2}) | mode[6]={modeText} | dir[7]={dirText} | wid[8]={widthText} | lastNZ=[{lastNz}]");
            output.WriteLine($"  raw [7..{Math.Max(7, lastNz)}]: {tailHex}");

            if (p[6] == (byte)LightingColorMode.Double && p[7] == 0xFF && p[8] == 0xFF && lastNz <= 14)
            {
                output.WriteLine(
                    $"  [VERIFIED - double-color, 14a] RGB1=[9..11]=#{p[9]:X2}{p[10]:X2}{p[11]:X2}, RGB2=[12..14]=#{p[12]:X2}{p[13]:X2}{p[14]:X2}");
            }
            else if (p[7] == 0xFF && p[8] == 0xFF && lastNz <= 11)
            {
                output.WriteLine(
                    $"  [VERIFIED - single-color] RGB=[9..11]=( {p[9]}, {p[10]}, {p[11]} ) (#{p[9]:X2}{p[10]:X2}{p[11]:X2})");
            }
            else if (eff is 0x08 or 0x09 && p[7] == 0xFF && p[8] == 0xFF && lastNz is >= 16 and <= 17)
            {
                var bgDesc = p[15] == 0xFF && p[16] == 0xFF && p[17] == 0x00
                    ? "bg=Off(FF FF 00)"
                    : $"bgRGB[15..17]=#{p[15]:X2}{p[16]:X2}{p[17]:X2}";
                output.WriteLine(
                    $"  [VERIFIED - pattern+bg, 14a/14b/14j/14k2] RGB1=[9..11]=#{p[9]:X2}{p[10]:X2}{p[11]:X2}, RGB2=[12..14]=#{p[12]:X2}{p[13]:X2}{p[14]:X2}, {bgDesc}");
            }
            else if (TryInspectPaletteHypothesis(p, lastNz, out var stopSummary, out var sig))
            {
                output.WriteLine($"  [VERIFIED - gradient stops, 14k2/14k3] {stopSummary}");
                if (!paletteSignatures.TryGetValue(sig, out var owners))
                {
                    owners = [];
                    paletteSignatures[sig] = owners;
                }
                owners.Add($"#{r.OutFrame} ({effName}, dir[7]={dirText}, wid[8]={widthText})");
            }
            else if (eff == 0x07 && p[8] == 0xFF && lastNz is >= 21 and <= 23)
            {
                var triplets = new List<string>();
                for (var i = 9; i + 2 <= 23; i += 3)
                    triplets.Add($"#{p[i]:X2}{p[i + 1]:X2}{p[i + 2]:X2}");
                output.WriteLine(
                    $"  [VERIFIED - Quicksand 5xRGB, 14k2] dir[7]={dirText}; wid[8]=0xFF(None); colors [9..23]={string.Join(", ", triplets)}");
            }
            else if (lastNz >= 7)
            {
                output.WriteLine("  [HYPOTHESIS] No known candidate layout matched; inspect raw bytes manually.");
            }
        }

        var sharedPalettes = paletteSignatures.Where(kv => kv.Value.Count > 1).ToArray();
        if (sharedPalettes.Length > 0)
        {
            output.WriteLine();
            output.WriteLine("Shared identical [9..end] candidate palettes:");
            foreach (var (_, owners) in sharedPalettes)
                output.WriteLine($"  - {string.Join(" == ", owners)}");
        }

        output.WriteLine();
        output.WriteLine($"Summary: {_records.Count} lighting OUT | Orphan IN={_orphanEchoes}");
        output.WriteLine("=== END LIGHTING ANALYSIS ===");
    }

    private static string DescribeColorMode(byte b) => b switch
    {
        (byte)LightingColorMode.SingleOrPattern => "0x00(Single/Pattern)",
        (byte)LightingColorMode.Random => "0x01(Random)",
        (byte)LightingColorMode.Double => "0x10(Double)",
        _ => $"0x{b:X2}"
    };

    private static string DescribeDirection(byte b) => b switch
    {
        (byte)LightingDirection.Right => "0x00(Right)",
        (byte)LightingDirection.UpLeft => "0x01(UpLeft)",
        (byte)LightingDirection.Down => "0x02(Down)",
        (byte)LightingDirection.UpRight => "0x03(UpRight)",
        (byte)LightingDirection.Left => "0x04(Left)",
        (byte)LightingDirection.DownRight => "0x05(DownRight)",
        (byte)LightingDirection.Up => "0x06(Up)",
        (byte)LightingDirection.DownLeft => "0x07(DownLeft)",
        (byte)LightingDirection.Center => "0x08(Center)",
        (byte)LightingDirection.None => "0xFF(None)",
        _ => $"0x{b:X2}"
    };

    private static string DescribeWidth(byte b) => b switch
    {
        (byte)LightingWidth.Low => "0x00(Low)",
        (byte)LightingWidth.Normal => "0x01(Normal)",
        (byte)LightingWidth.High => "0x02(High)",
        (byte)LightingWidth.None => "0xFF(None)",
        _ => $"0x{b:X2}"
    };

    private static bool TryInspectPaletteHypothesis(
        byte[] payload,
        int lastNz,
        out string summary,
        out string signature)
    {
        summary = string.Empty;
        signature = string.Empty;

        if (payload[2] is not (0x04 or 0x05) || payload[8] > 0x02 || payload[9] == 0)
            return false;

        int count = payload[9];
        int endExclusive = 10 + count * 4;
        if (endExclusive > payload.Length || lastNz >= endExclusive)
            return false;

        var stops = new List<string>(count);
        var positions = new List<int>(count);
        var monotonic = true;

        for (var i = 0; i < count; i++)
        {
            var offset = 10 + i * 4;
            var pos = payload[offset];
            if (positions.Count > 0 && pos <= positions[^1])
                monotonic = false;
            positions.Add(pos);
            stops.Add($"({pos}%, #{payload[offset + 1]:X2}{payload[offset + 2]:X2}{payload[offset + 3]:X2})");
        }

        var inRange = positions.All(pos => pos is >= 0 and <= 100);
        summary =
            $"dir[7]={DescribeDirection(payload[7])}, wid[8]={DescribeWidth(payload[8])}, count[9]={count}, monotonic={monotonic}, in0..100={inRange}, stops={string.Join(" ", stops)}";
        signature = Convert.ToHexString(payload.AsSpan(9, endExclusive - 9));
        return true;
    }

    private void FlushPending()
    {
        if (_pending is null)
            return;

        _records.Add(new RgbFrameRecord(_pending.Frame, null, _pending.Payload, "MISSING"));
        _pending = null;
    }

    private static int FindLastNonZero(ReadOnlySpan<byte> payload)
    {
        for (var i = payload.Length - 1; i >= 0; i--)
        {
            if (payload[i] != 0)
                return i;
        }

        return -1;
    }

    private sealed record PendingRgb(long Frame, byte[] Payload);
}
