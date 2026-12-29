using Falchion.Protocol;

namespace Falchion.Tests;

public class VerifiedCommandsTests
{
    private static byte[] Expected(string prefixHex) =>
        Convert.FromHexString(prefixHex.Replace(" ", "").PadRight(StatusQuery.ReportSize * 2, '0'));

    [Fact]
    public void CommitMatchesCapturedBytes() =>
        Assert.Equal(Expected("00 50 55"), VerifiedCommands.Commit());

    [Theory]
    [InlineData(TouchLedMode.SyncWithKeyboard, "00 51 0A 00 00 00")]
    [InlineData(TouchLedMode.BatteryMode, "00 51 0A 00 00 01")]
    public void SetTouchLedModeMatchesCapturedBytes(TouchLedMode mode, string expectedHex) =>
        Assert.Equal(Expected(expectedHex), VerifiedCommands.SetTouchLedMode(mode));

    [Theory]
    [InlineData(SleepTimerPreset.Minutes1, "00 51 38 00 00 00")]
    [InlineData(SleepTimerPreset.Minutes2, "00 51 38 00 00 01")]
    [InlineData(SleepTimerPreset.Minutes3, "00 51 38 00 00 02")]
    [InlineData(SleepTimerPreset.Minutes5, "00 51 38 00 00 03")]
    [InlineData(SleepTimerPreset.Minutes10, "00 51 38 00 00 04")]
    [InlineData(SleepTimerPreset.Never, "00 51 38 00 00 FF")]
    public void SetSleepTimerMatchesCapturedBytes(SleepTimerPreset preset, string expectedHex) =>
        Assert.Equal(Expected(expectedHex), VerifiedCommands.SetSleepTimer(preset));

    [Theory]
    [InlineData(BatteryWarningPreset.Never, "00 51 3A 00 00 00")]
    [InlineData(BatteryWarningPreset.Percent10, "00 51 3A 00 00 01")]
    [InlineData(BatteryWarningPreset.Percent20, "00 51 3A 00 00 02")]
    [InlineData(BatteryWarningPreset.Percent30, "00 51 3A 00 00 03")]
    [InlineData(BatteryWarningPreset.Percent40, "00 51 3A 00 00 04")]
    [InlineData(BatteryWarningPreset.Percent50, "00 51 3A 00 00 05")]
    public void SetBatteryWarningMatchesCapturedBytes(BatteryWarningPreset preset, string expectedHex) =>
        Assert.Equal(Expected(expectedHex), VerifiedCommands.SetBatteryWarning(preset));

    [Theory]
    [InlineData(PowerSaveAction.Off, "00 51 39 00 00 00")]
    [InlineData(PowerSaveAction.TurnOffKeyboardLeds, "00 51 39 00 00 01")]
    [InlineData(PowerSaveAction.DimKeyboardLeds, "00 51 39 00 00 02")]
    public void SetPowerSaveActionMatchesCapturedBytes(PowerSaveAction action, string expectedHex) =>
        Assert.Equal(Expected(expectedHex), VerifiedCommands.SetPowerSaveAction(action));

    [Theory]
    [InlineData(VerifiedCommands.KeyA, VerifiedCommands.KeyB, "00 51 20 1F 00 32")]                                // 01_remap_key
    [InlineData(VerifiedCommands.KeyA, VerifiedCommands.TargetDefault, "00 51 20 1F 00 FF")]                       // 01_remap_key_reverse
    [InlineData(VerifiedCommands.KeyIsoNonUsBackslash, VerifiedCommands.KeyB, "00 51 20 2D 00 32")]                // 01b_iso_key
    [InlineData(VerifiedCommands.KeyA, VerifiedCommands.KeyC, "00 51 20 1F 00 30")]                                // 01c_remap_a_to_c
    [InlineData(VerifiedCommands.KeyS, VerifiedCommands.KeyB, "00 51 20 20 00 32")]                                // 01d_remap_s_to_b
    [InlineData(VerifiedCommands.KeyA, VerifiedCommands.TargetDisabled, "00 51 20 1F 00 00")]                      // 01e_disable_a
    [InlineData(VerifiedCommands.KeyB, VerifiedCommands.KeyA, "00 51 20 32 00 1F")]                                // 01f_remap_b_to_a
    [InlineData(VerifiedCommands.TouchSwipeUp, VerifiedCommands.TargetDisabled, "00 51 20 C1 00 00")]              // 11 #7
    [InlineData(VerifiedCommands.TouchSwipeDown, VerifiedCommands.TargetDefault, "00 51 20 C2 00 FF")]             // 11 #31
    [InlineData(VerifiedCommands.TouchTapTop, VerifiedCommands.TargetDisabled, "00 51 20 C3 00 00")]               // 11 #39
    [InlineData(VerifiedCommands.TouchTapBottom, VerifiedCommands.TargetDefault, "00 51 20 C5 00 FF")]             // 11 #63
    [InlineData(VerifiedCommands.TouchTapMiddle, VerifiedCommands.TargetZoom, "00 51 20 C4 00 C7")]                // 11 #71
    [InlineData(VerifiedCommands.TouchTapMiddle, VerifiedCommands.TargetMediaVolumeUp, "00 51 20 C4 00 BB")]       // 03 / 11 #79
    [InlineData(VerifiedCommands.TouchTapMiddle, VerifiedCommands.TargetMediaVolumeDown, "00 51 20 C4 00 BC")]     // 11 #87
    [InlineData(VerifiedCommands.TouchTapMiddle, VerifiedCommands.TargetMediaPrev, "00 51 20 C4 00 B5")]           // 11 #95
    [InlineData(VerifiedCommands.TouchTapMiddle, VerifiedCommands.TargetMediaNext, "00 51 20 C4 00 B4")]           // 11 #103
    [InlineData(VerifiedCommands.TouchTapMiddle, VerifiedCommands.TargetMediaStop, "00 51 20 C4 00 B6")]           // 11 #111
    [InlineData(VerifiedCommands.TouchTapMiddle, VerifiedCommands.TargetMediaPlayPause, "00 51 20 C4 00 B7")]      // 03b
    [InlineData(VerifiedCommands.TouchTapMiddle, VerifiedCommands.TargetDefault, "00 51 20 C4 00 FF")]             // 11 #119
    public void RemapActionMatchesCapturedBytes(byte source, byte target, string expectedHex) =>
        Assert.Equal(Expected(expectedHex), VerifiedCommands.RemapAction(source, target));

    [Fact]
    public void KnownSourceCodesContain68KeysAnd5TouchZones()
    {
        Assert.Equal(73, VerifiedCommands.KnownSourceCodes.Count);
        Assert.Equal(Expected("00 51 20 6E 00 00"), VerifiedCommands.DisableAction(0x6E)); // Esc (12 #15)
        Assert.Equal(Expected("00 51 20 2C 00 00"), VerifiedCommands.DisableAction(0x2C)); // LShift (12 #551)
        Assert.Equal(Expected("00 51 20 39 00 00"), VerifiedCommands.DisableAction(0x39)); // RShift (12 #559)
        Assert.Equal(Expected("00 51 20 C1 00 FF"), VerifiedCommands.ResetActionToDefault(VerifiedCommands.TouchSwipeUp));
    }

    [Fact]
    public void SingleColorLightingAndColorsMatchCapturedBytes()
    {
        // 09a_rgb_colors
        Assert.Equal(Expected("00 51 2C 03 00 0F 32 00 FF FF FF 00 00"), VerifiedCommands.SetLightingReactive(255, 0, 0));
        Assert.Equal(Expected("00 51 2C 03 00 0F 32 00 FF FF 00 FF 00"), VerifiedCommands.SetLightingReactive(0, 255, 0));
        Assert.Equal(Expected("00 51 2C 03 00 0F 32 00 FF FF 00 00 FF"), VerifiedCommands.SetLightingReactive(0, 0, 255));
        Assert.Equal(Expected("00 51 2C 03 00 0F 32 00 FF FF FF FF 00"), VerifiedCommands.SetLightingReactive(255, 255, 0));
        Assert.Equal(Expected("00 51 2C 03 00 0F 32 00 FF FF FF 00 A7"), VerifiedCommands.SetLightingReactive(255, 0, 167));

        // 07b / 09b brightness & speed
        Assert.Equal(Expected("00 51 2C 03 00 0F 00 00 FF FF FF FF 00"), VerifiedCommands.SetLightingReactive(255, 255, 0, 0));
        Assert.Equal(Expected("00 51 2C 03 00 0F 19 00 FF FF FF FF 00"), VerifiedCommands.SetLightingReactive(255, 255, 0, 25));
        Assert.Equal(Expected("00 51 2C 03 00 0F 4B 00 FF FF FF FF 00"), VerifiedCommands.SetLightingReactive(255, 255, 0, 75));
        Assert.Equal(Expected("00 51 2C 03 00 0F 64 00 FF FF FF FF 00"), VerifiedCommands.SetLightingReactive(255, 255, 0, 100));
        Assert.Equal(Expected("00 51 2C 03 00 16 32 00 FF FF FF FF 00"), VerifiedCommands.SetLightingReactive(255, 255, 0, 50, ReactiveSpeed.Slow));
        Assert.Equal(Expected("00 51 2C 03 00 08 32 00 FF FF FF FF 00"), VerifiedCommands.SetLightingReactive(255, 255, 0, 50, ReactiveSpeed.Fast));

        // 07c / 09b LED off
        Assert.Equal(Expected("00 51 2C 00 00 FF 32 00 FF FF FF FF 00"), VerifiedCommands.SetLightingStatic(255, 255, 0, 50));
        Assert.Equal(Expected("00 51 2C 00 00 FF 64 00 FF FF 00 00 00"), VerifiedCommands.SetLightingOff());
    }

    [Theory]
    [InlineData(LightingEffectPreset.Static, "00 51 2C 00 00 FF 32 00 FF FF FF FF 00")]
    [InlineData(LightingEffectPreset.Breathing, "00 51 2C 01 00 1E 32 00 FF FF FF FF 00")]
    [InlineData(LightingEffectPreset.ColorCycle, "00 51 2C 02 00 1F 32 00 FF FF 00 00 00")]
    [InlineData(LightingEffectPreset.Reactive, "00 51 2C 03 00 0F 32 00 FF FF FF FF 00")]
    [InlineData(LightingEffectPreset.Rainbow, "00 51 2C 04 00 3E 32 00 00 02 07 0E F5 00 FF 1D 00 06 FF 2B 00 FA FF 39 01 FF 00 48 FF F6 00 56 FF 78 07 64 FF 00 0D")]
    [InlineData(LightingEffectPreset.Ripple, "00 51 2C 05 00 64 32 00 FF 02 07 0E F5 00 FF 1D 00 06 FF 2B 00 FA FF 39 01 FF 00 48 FF F6 00 56 FF 78 07 64 FF 00 0D")]
    [InlineData(LightingEffectPreset.StarryNight, "00 51 2C 06 00 0F 32 00 FF FF FF FF 00")]
    [InlineData(LightingEffectPreset.Quicksand, "00 51 2C 07 00 0F 32 00 02 FF FF 00 00 D1 00 DF 00 18 E7 00 E7 DA 06 FF 02")]
    [InlineData(LightingEffectPreset.Current, "00 51 2C 08 00 0A 32 00 FF FF FF FF 00")]
    [InlineData(LightingEffectPreset.Raindrop, "00 51 2C 09 00 14 32 00 FF FF FF FF 00")]
    public void SetLightingPresetMatchesCapturedBytes(LightingEffectPreset preset, string expectedHex) =>
        Assert.Equal(Expected(expectedHex), VerifiedCommands.SetLightingPreset(preset));

    [Fact]
    public void MatchesEchoRequiresExact65ByteEquality()
    {
        var cmd = VerifiedCommands.SetSleepTimer(SleepTimerPreset.Never);
        var echo = cmd.ToArray();
        Assert.True(VerifiedCommands.MatchesEcho(cmd, echo));

        echo[5] = 0x00;
        Assert.False(VerifiedCommands.MatchesEcho(cmd, echo));
        Assert.False(VerifiedCommands.MatchesEcho(cmd, cmd[..64]));
        Assert.False(VerifiedCommands.MatchesEcho(cmd[..64], cmd[..64]));
    }

    [Fact]
    public void RejectsUnmeasuredValues()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => VerifiedCommands.SetTouchLedMode((TouchLedMode)0x02));
        Assert.Throws<ArgumentOutOfRangeException>(() => VerifiedCommands.SetSleepTimer((SleepTimerPreset)0x05));
        Assert.Throws<ArgumentOutOfRangeException>(() => VerifiedCommands.SetBatteryWarning((BatteryWarningPreset)0x06));
        Assert.Throws<ArgumentOutOfRangeException>(() => VerifiedCommands.SetPowerSaveAction((PowerSaveAction)0x03));
        Assert.Throws<ArgumentOutOfRangeException>(() => VerifiedCommands.RemapAction(0x01, VerifiedCommands.KeyB));
        Assert.Throws<ArgumentOutOfRangeException>(() => VerifiedCommands.RemapAction(VerifiedCommands.KeyA, 0x9F));
        Assert.Throws<ArgumentOutOfRangeException>(() => VerifiedCommands.RemapAction(VerifiedCommands.KeyA, 0x35));
        Assert.Throws<ArgumentOutOfRangeException>(() => VerifiedCommands.RemapAction(VerifiedCommands.KeyA, 0x3C));
        Assert.Throws<ArgumentOutOfRangeException>(() => VerifiedCommands.SetLightingStatic(0, 0, 0, 101));
        Assert.Throws<ArgumentOutOfRangeException>(() => VerifiedCommands.SetLightingReactive(0, 0, 0, 50, (ReactiveSpeed)0x10));
        Assert.Throws<ArgumentOutOfRangeException>(() => VerifiedCommands.SetLightingDoubleColor(LightingEffectPreset.Static, 255, 0, 0, 0, 0, 255));
        Assert.Throws<ArgumentOutOfRangeException>(() => VerifiedCommands.SetLightingPreset((LightingEffectPreset)0x0A));
        Assert.Throws<ArgumentOutOfRangeException>(() => VerifiedCommands.BuildDirectLedPackets([]));
    }

    [Fact]
    public void KnownTargetCodesCover105CaptureVerifiedTargets()
    {
        Assert.Equal(105, VerifiedCommands.KnownTargetCodes.Count);
        Assert.Equal(VerifiedCommands.KnownTargetCodes.Count, VerifiedCommands.VerifiedKeyTargetLabels.Count);
        // Spot-check newly verified groups (13a-13i)
        Assert.Equal(Expected("00 51 20 1F 00 02"), VerifiedCommands.RemapAction(VerifiedCommands.KeyA, 0x02)); // 1
        Assert.Equal(Expected("00 51 20 1F 00 07"), VerifiedCommands.RemapAction(VerifiedCommands.KeyA, 0x07)); // 6
        Assert.Equal(Expected("00 51 20 1F 00 2E"), VerifiedCommands.RemapAction(VerifiedCommands.KeyA, 0x2E)); // Y
        Assert.Equal(Expected("00 51 20 1F 00 16"), VerifiedCommands.RemapAction(VerifiedCommands.KeyA, 0x16)); // Z
        Assert.Equal(Expected("00 51 20 1F 00 28"), VerifiedCommands.RemapAction(VerifiedCommands.KeyA, 0x28)); // Ö
        Assert.Equal(Expected("00 51 20 1F 00 70"), VerifiedCommands.RemapAction(VerifiedCommands.KeyA, 0x70)); // F1
        Assert.Equal(Expected("00 51 20 1F 00 7B"), VerifiedCommands.RemapAction(VerifiedCommands.KeyA, 0x7B)); // F12
        Assert.Equal(Expected("00 51 20 1F 00 50"), VerifiedCommands.RemapAction(VerifiedCommands.KeyA, 0x50)); // Home
        Assert.Equal(Expected("00 51 20 1F 00 41"), VerifiedCommands.RemapAction(VerifiedCommands.KeyA, 0x41)); // Menu
        Assert.Equal(Expected("00 51 20 1F 00 5A"), VerifiedCommands.RemapAction(VerifiedCommands.KeyA, 0x5A)); // Num Lock
        Assert.Equal(Expected("00 51 20 1F 00 7D"), VerifiedCommands.RemapAction(VerifiedCommands.KeyA, 0x7D)); // Scroll Lock
        Assert.Equal(Expected("00 51 20 1F 00 5F"), VerifiedCommands.RemapAction(VerifiedCommands.KeyA, 0x5F)); // Num /
        Assert.Equal(Expected("00 51 20 1F 00 6A"), VerifiedCommands.RemapAction(VerifiedCommands.KeyA, 0x6A)); // Num +
        // 13i_targets_numpad_on: Num 0-9 and Num .
        Assert.Equal(Expected("00 51 20 1F 00 63"), VerifiedCommands.RemapAction(VerifiedCommands.KeyA, 0x63)); // Num 0
        Assert.Equal(Expected("00 51 20 1F 00 5D"), VerifiedCommands.RemapAction(VerifiedCommands.KeyA, 0x5D)); // Num 1
        Assert.Equal(Expected("00 51 20 1F 00 62"), VerifiedCommands.RemapAction(VerifiedCommands.KeyA, 0x62)); // Num 2
        Assert.Equal(Expected("00 51 20 1F 00 67"), VerifiedCommands.RemapAction(VerifiedCommands.KeyA, 0x67)); // Num 3
        Assert.Equal(Expected("00 51 20 1F 00 5C"), VerifiedCommands.RemapAction(VerifiedCommands.KeyA, 0x5C)); // Num 4
        Assert.Equal(Expected("00 51 20 1F 00 61"), VerifiedCommands.RemapAction(VerifiedCommands.KeyA, 0x61)); // Num 5
        Assert.Equal(Expected("00 51 20 1F 00 66"), VerifiedCommands.RemapAction(VerifiedCommands.KeyA, 0x66)); // Num 6
        Assert.Equal(Expected("00 51 20 1F 00 5B"), VerifiedCommands.RemapAction(VerifiedCommands.KeyA, 0x5B)); // Num 7
        Assert.Equal(Expected("00 51 20 1F 00 60"), VerifiedCommands.RemapAction(VerifiedCommands.KeyA, 0x60)); // Num 8
        Assert.Equal(Expected("00 51 20 1F 00 65"), VerifiedCommands.RemapAction(VerifiedCommands.KeyA, 0x65)); // Num 9
        Assert.Equal(Expected("00 51 20 1F 00 68"), VerifiedCommands.RemapAction(VerifiedCommands.KeyA, 0x68)); // Num .
    }

    [Theory]
    [InlineData(LightingDirection.Right, 0x00)]
    [InlineData(LightingDirection.UpLeft, 0x01)]
    [InlineData(LightingDirection.Down, 0x02)]
    [InlineData(LightingDirection.UpRight, 0x03)]
    [InlineData(LightingDirection.Left, 0x04)]
    [InlineData(LightingDirection.DownRight, 0x05)]
    [InlineData(LightingDirection.Up, 0x06)]
    [InlineData(LightingDirection.DownLeft, 0x07)]
    [InlineData(LightingDirection.Center, 0x08)]
    public void RainbowDirectionsMatchCapturedBytes14g(LightingDirection direction, byte expectedByte)
    {
        var report = VerifiedCommands.SetLightingRainbow(50, direction, LightingWidth.High);
        Assert.Equal(0x04, report[3]);
        Assert.Equal(expectedByte, report[8]);
        Assert.Equal(0x02, report[9]);
    }

    [Fact]
    public void ExtendedLightingBuildersMatchCapturedBytes14cThrough14k3()
    {
        // 14k3: 6-stop Rainbow (blue stop #2 removed -> count=6, last nonzero byte payload [33] = report [34]).
        GradientStop[] sixStops =
        [
            new(14, 0xF5, 0x00, 0xFF),
            new(43, 0x00, 0xFA, 0xFF),
            new(57, 0x01, 0xFF, 0x00),
            new(72, 0xFF, 0xF6, 0x00),
            new(86, 0xFF, 0x78, 0x07),
            new(100, 0xFF, 0x00, 0x0D)
        ];
        var rb6 = VerifiedCommands.SetLightingRainbow(50, LightingDirection.Right, LightingWidth.Normal, sixStops);
        Assert.Equal(0x01, rb6[9]);
        Assert.Equal(0x06, rb6[10]);
        Assert.Equal(0x0D, rb6[34]);
        Assert.All(rb6[35..], b => Assert.Equal(0x00, b));

        // 14c: Ripple width
        Assert.Equal(0x00, VerifiedCommands.SetLightingRipple(50, LightingWidth.Low)[9]);
        Assert.Equal(0x01, VerifiedCommands.SetLightingRipple(50, LightingWidth.Normal)[9]);
        Assert.Equal(0x02, VerifiedCommands.SetLightingRipple(50, LightingWidth.High)[9]);

        // 14d/14k2: Quicksand [8]=FF, [9..23]=5xRGB, Random [6]=01, Up/Down [7]=06/02, Fast=0C
        var qs = VerifiedCommands.SetLightingQuicksand(50, QuicksandSpeed.Fast, LightingDirection.Up, random: true);
        Assert.Equal(0x0C, qs[5]);
        Assert.Equal(0x01, qs[7]);
        Assert.Equal(0x06, qs[8]);
        Assert.Equal(0xFF, qs[9]);
        Assert.Equal(new byte[] { 0x06, 0xFF, 0x02 }, qs[22..25]);

        // 14i: StarryNight & Raindrop speeds
        Assert.Equal(0x0A, VerifiedCommands.SetLightingStarryNight(255, 255, 0, 50, StarryNightSpeed.Fast)[5]);
        Assert.Equal(0x19, VerifiedCommands.SetLightingStarryNight(255, 255, 0, 50, StarryNightSpeed.Slow)[5]);
        Assert.Equal(0x0E, VerifiedCommands.SetLightingRaindrop(255, 255, 0, 50, RaindropSpeed.Fast)[5]);
        Assert.Equal(0x1B, VerifiedCommands.SetLightingRaindrop(255, 255, 0, 50, RaindropSpeed.Slow)[5]);

        // 14j/14k2: Current & Raindrop background RGB at payload [15..17] (report [16..18]) vs FF FF 00 off
        var curBg = VerifiedCommands.SetLightingCurrent(255, 0, 0, 50, backgroundEnabled: true, 0x00, 0xFF, 0xFF);
        Assert.Equal(new byte[] { 0x00, 0xFF, 0xFF }, curBg[16..19]);
        var curOff = VerifiedCommands.SetLightingCurrent(255, 0, 0, 50, backgroundEnabled: false);
        Assert.Equal(new byte[] { 0xFF, 0xFF, 0x00 }, curOff[16..19]);

        // Breathing single-color
        Assert.Equal(
            Expected("00 51 2C 01 00 1E 4B 00 FF FF 11 22 33"),
            VerifiedCommands.SetLightingBreathing(0x11, 0x22, 0x33, 75));

        // Solid direct frame
        var solid = VerifiedCommands.BuildSolidDirectLedFrame(0x12, 0x34, 0x56).CopyPackets65();
        Assert.Equal(10, solid.Length);
        Assert.Equal(new byte[] { 0x00, 0x12, 0x34, 0x56 }, solid[0][5..9]);
    }

    [Fact]
    public void DoubleColorAndDirectLedPacketsMatchCapturedProtocol()
    {
        // 14a_rgb_single_modes #23 (Reactive Double) & #47 (Breathing Double)
        Assert.Equal(
            Expected("00 51 2C 03 00 0F 32 10 FF FF FF 00 00 FF 00 FF"),
            VerifiedCommands.SetLightingDoubleColor(LightingEffectPreset.Reactive, 0xFF, 0x00, 0x00, 0xFF, 0x00, 0xFF));
        Assert.Equal(
            Expected("00 51 2C 01 00 1E 32 10 FF FF FF 00 00 FF 00 FF"),
            VerifiedCommands.SetLightingDoubleColor(LightingEffectPreset.Breathing, 0xFF, 0x00, 0x00, 0xFF, 0x00, 0xFF));

        // 14e_aura_sync_stream: 10 packets of 15x4B LED tuples (144 total, remaining 0x90..0x09)
        var leds = Enumerable.Range(0, VerifiedCommands.DirectLedCount)
            .Select(i => new DirectLedColor((byte)i, (byte)i, (byte)(255 - i), 0x42))
            .ToArray();
        var packets = VerifiedCommands.BuildDirectLedPackets(leds);

        Assert.Equal(10, packets.Length);
        for (var p = 0; p < 10; p++)
        {
            Assert.Equal(StatusQuery.ReportSize, packets[p].Length);
            Assert.Equal(0x00, packets[p][0]);
            Assert.Equal(0xC0, packets[p][1]);
            Assert.Equal(0x81, packets[p][2]);
            Assert.Equal((byte)(0x90 - p * 0x0F), packets[p][3]);
            Assert.Equal(0x00, packets[p][4]);
        }

        // First LED in packet 0, last LED (index 143) in packet 9, trailing bytes zeroed.
        Assert.Equal(new byte[] { 0x00, 0x00, 0xFF, 0x42 }, packets[0][5..9]);
        Assert.Equal(new byte[] { 0x8F, 0x8F, 0x70, 0x42 }, packets[9][37..41]);
        Assert.All(packets[9][41..], b => Assert.Equal(0x00, b));
    }
}
