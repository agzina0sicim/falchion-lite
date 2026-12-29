using Falchion.Protocol;
using Falchion.ProtocolProbe;

namespace Falchion.Tests;

public sealed class ProtocolProbeExtensionTests
{
    private static byte[] MakePayload(params byte[] prefix)
    {
        var payload = new byte[StatusQuery.PayloadSize];
        prefix.CopyTo(payload, 0);
        return payload;
    }

    [Fact]
    public void RemapSummaryTracksEchoAnomaliesUnverifiedTargetsAndIgnoresInputEndpoints()
    {
        var sink = new RemapSummarySink();

        // Personal input endpoints must be completely ignored.
        sink.Accept(1, "INT 0x81", MakePayload(0x51, 0x20, 0x1F, 0x00, 0x32));
        sink.Accept(2, "INT 0x84", MakePayload(0x51, 0x20, 0x1F, 0x00, 0x32));

        // Verified remap A -> B with OK echo.
        var okFrame = MakePayload(0x51, 0x20, VerifiedCommands.KeyA, 0x00, VerifiedCommands.KeyB);
        sink.Accept(7, "INT 0x03", okFrame);
        sink.Accept(9, "INT 0x83", okFrame);

        // Unverified target (comma=0x35) with anomalous [3]=0x01 and nonzero tail [5]=0x77, mismatched echo.
        var badOut = MakePayload(0x51, 0x20, VerifiedCommands.KeyA, 0x01, 0x35, 0x77);
        var badIn = MakePayload(0x51, 0x20, VerifiedCommands.KeyA, 0x01, 0x35, 0x00);
        sink.Accept(15, "INT 0x03", badOut);
        sink.Accept(17, "INT 0x83", badIn);

        // 0x9F reset candidate with missing echo.
        sink.Accept(23, "INT 0x03", MakePayload(0x51, 0x20, 0x9F, 0x00, 0xFF));

        using var writer = new StringWriter();
        sink.WriteReport(writer);
        var output = writer.ToString();

        Assert.Equal(3, sink.Records.Count);
        Assert.Contains("verified: B", output);
        Assert.Contains("UNVERIFIED (IBM-102 match: ,)", output);
        Assert.Contains("unknown (Fn cand.)", output);
        Assert.Contains("[3]=0x01", output);
        Assert.Contains("nonzero tail at [5]", output);
        Assert.Contains("MISMATCH", output);
        Assert.Contains("MISSING", output);
        Assert.Contains("Unverified dst (NOT in KnownTargetCodes): 0x35 (,)", output);
        Assert.DoesNotContain("#1 ", output);
        Assert.DoesNotContain("#2 ", output);
    }

    [Fact]
    public void RgbHypothesisInspectorMarksVerifiedFieldsAndDetectsSharedPalettes()
    {
        var sink = new RgbHypothesisSink();

        // Personal input endpoints ignored.
        sink.Accept(1, "INT 0x81", MakePayload(0x51, 0x2C, 0x03, 0x00, 0x0F, 0x32, 0x00, 0xFF, 0xFF, 0xFF, 0x00, 0x00));

        var rainbow = VerifiedCommands.SetLightingPreset(LightingEffectPreset.Rainbow)[1..];
        var ripple = VerifiedCommands.SetLightingPreset(LightingEffectPreset.Ripple)[1..];
        var quicksand = VerifiedCommands.SetLightingPreset(LightingEffectPreset.Quicksand)[1..];
        var dbl = VerifiedCommands.SetLightingDoubleColor(LightingEffectPreset.Reactive, 0xFF, 0x00, 0x00, 0xFF, 0x00, 0xFF)[1..];

        sink.Accept(10, "INT 0x03", rainbow);
        sink.Accept(12, "INT 0x83", rainbow);
        sink.Accept(20, "INT 0x03", ripple);
        sink.Accept(22, "INT 0x83", ripple);
        sink.Accept(30, "INT 0x03", quicksand);
        sink.Accept(32, "INT 0x83", quicksand);
        sink.Accept(40, "INT 0x03", dbl);
        sink.Accept(42, "INT 0x83", dbl);

        using var writer = new StringWriter();
        sink.WriteReport(writer);
        var output = writer.ToString();

        Assert.Contains("51 2C LIGHTING ANALYSIS", output);
        Assert.Contains("monotonic=True", output);
        Assert.Contains("Quicksand 5xRGB", output);
        Assert.Contains("VERIFIED - double-color, 14a", output);
        Assert.Contains("#10 (Rainbow, dir[7]=0x00(Right), wid[8]=0x02(High)) == #20 (Ripple, dir[7]=0xFF(None), wid[8]=0x02(High))", output);
        Assert.DoesNotContain("#1 ", output);
    }
}
