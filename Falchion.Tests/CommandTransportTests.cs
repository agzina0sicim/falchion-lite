using Falchion.Hid;
using Falchion.Protocol;

namespace Falchion.Tests;

public class CommandTransportTests
{
    [Fact]
    public void VerifiedCommandProtectsBufferAndFormatsHexPayload()
    {
        var cmd = VerifiedCommands.SetSleepTimerCommand(SleepTimerPreset.Never);
        Assert.True(cmd.RequiresCommit);
        var copy = cmd.CopyReport65();
        copy[5] = 0x01;

        var fresh = cmd.CopyReport65();
        Assert.Equal(0xFF, fresh[5]);
        Assert.Equal(128, cmd.ToHexPayload().Length);
        Assert.StartsWith("51380000FF", cmd.ToHexPayload());

        var commit = VerifiedCommands.CommitCommand();
        Assert.False(commit.RequiresCommit);
        Assert.StartsWith("5055", commit.ToHexPayload());
    }

    [Fact]
    public void MockTransportTracksSleepRemapTouchAndLighting()
    {
        var mock = new MockCommandTransport();
        Assert.True(mock.SupportsWrites);
        Assert.True(mock.IsSimulated);

        var fw = FirmwareStatus.ParseInfo(mock.Query(StatusQuery.Firmware), FalchionDevice.Wired);
        Assert.Equal("32.92.02", fw.Version);

        var sleepRes = mock.Execute(VerifiedCommands.SetSleepTimerCommand(SleepTimerPreset.Never));
        Assert.True(sleepRes.Succeeded);
        Assert.True(sleepRes.CommitSent);
        Assert.True(sleepRes.EchoMatched);
        Assert.True(sleepRes.CommitEchoMatched);

        mock.Execute(VerifiedCommands.SetPowerSaveActionCommand(PowerSaveAction.DimKeyboardLeds));
        mock.Execute(VerifiedCommands.SetBatteryWarningCommand(BatteryWarningPreset.Percent50));

        var bat = BatteryStatus.ParseInfo(mock.Query(StatusQuery.Battery));
        Assert.Equal((byte)0xFF, bat.SleepTimerRaw);
        Assert.Equal((byte)0x02, bat.PowerSaveActionRaw);
        Assert.Equal((byte)0x05, bat.BatteryWarningRaw);

        mock.Execute(VerifiedCommands.RemapActionCommand(VerifiedCommands.KeyA, VerifiedCommands.KeyB));
        mock.Execute(VerifiedCommands.RemapActionCommand(VerifiedCommands.TouchTapMiddle, VerifiedCommands.TargetMediaPlayPause));
        mock.Execute(VerifiedCommands.SetLightingReactiveCommand(255, 0, 167, 75, ReactiveSpeed.Fast), commit: false);

        var state = mock.GetStateSnapshot();
        Assert.Equal(SleepTimerPreset.Never, state.SleepTimer);
        Assert.Equal(PowerSaveAction.DimKeyboardLeds, state.PowerSaveAction);
        Assert.Equal(BatteryWarningPreset.Percent50, state.BatteryWarning);
        Assert.Equal(VerifiedCommands.KeyB, state.KeyTargetOverrides["A"]);
        Assert.Equal(VerifiedCommands.TargetMediaPlayPause, state.TouchBindings[VerifiedCommands.TouchTapMiddle]);
        Assert.Equal(75, state.Lighting.BrightnessPercent);
        Assert.Equal(ReactiveSpeed.Fast, state.Lighting.Speed);
        Assert.Equal(167, state.Lighting.B);
        Assert.False(mock.History[^1].CommitSent);

        mock.Execute(VerifiedCommands.DisableActionCommand(VerifiedCommands.KeyA));
        Assert.Equal(VerifiedCommands.TargetDisabled, mock.GetStateSnapshot().KeyTargetOverrides["A"]);
        mock.Execute(VerifiedCommands.ResetActionToDefaultCommand(VerifiedCommands.KeyA));
        Assert.DoesNotContain("A", mock.GetStateSnapshot().KeyTargetOverrides.Keys);

        mock.Execute(VerifiedCommands.SetLightingOffCommand());
        Assert.True(mock.GetStateSnapshot().Lighting.IsOff);

        Assert.Equal(9, mock.History.Count);
    }

    [Fact]
    public void DryRunTransportNeverWritesToInnerReadTransport()
    {
        var batteryReply = Convert.FromHexString("0012010000000A020101026406".PadRight(130, '0'));
        var inner = new MockHidTransport(batteryReply) { ProductId = FalchionDevice.Wired };
        var dryRun = new DryRunCommandTransport(inner);

        Assert.False(dryRun.SupportsWrites);
        Assert.False(dryRun.IsSimulated);

        var bat = BatteryStatus.ParseInfo(dryRun.Query(StatusQuery.Battery));
        Assert.Equal((byte)100, bat.Percent);
        Assert.Single(inner.Requests);

        var res = dryRun.Execute(VerifiedCommands.SetLightingStaticCommand(10, 20, 30, 50));
        Assert.True(res.IsDryRun);
        Assert.True(res.Succeeded);
        Assert.True(res.CommitSent);
        Assert.Single(inner.Requests); // Still only the single battery read!
        Assert.Single(dryRun.History);
    }
}
