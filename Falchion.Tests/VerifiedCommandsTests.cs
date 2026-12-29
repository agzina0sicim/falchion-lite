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
        Assert.Throws<ArgumentOutOfRangeException>(() => VerifiedCommands.RemapAction(VerifiedCommands.KeyA, VerifiedCommands.KeyS));
        Assert.Throws<ArgumentOutOfRangeException>(() => VerifiedCommands.SetLightingStatic(0, 0, 0, 101));
        Assert.Throws<ArgumentOutOfRangeException>(() => VerifiedCommands.SetLightingReactive(0, 0, 0, 50, (ReactiveSpeed)0x10));
        Assert.Throws<ArgumentOutOfRangeException>(() => VerifiedCommands.SetLightingPreset((LightingEffectPreset)0x0A));
    }
}
