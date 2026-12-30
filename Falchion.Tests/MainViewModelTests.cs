using Falchion.App.Models;
using Falchion.App.ViewModels;
using Falchion.Hid;
using Falchion.Protocol;

namespace Falchion.Tests;

public class MainViewModelTests
{
    [Fact]
    public void StartupNavigationAndBatteryPollingNeverSendCommands()
    {
        var wired = new TestTransport { Sleep = 0xFF, PowerSave = 0x00, BatteryWarning = 0x00 };
        var wireless = new TestTransport(FalchionDevice.Wireless);
        var vm = new MainViewModel(wired, wireless);

        Assert.True(vm.CanWrite);
        Assert.Equal(SleepTimerPreset.Never, vm.SelectedSleepTimer.Value);
        Assert.Equal(PowerSaveAction.Off, vm.SelectedPowerSaveAction.Value);
        Assert.Equal(BatteryWarningPreset.Never, vm.SelectedBatteryWarning.Value);
        Assert.Equal("0xFF", vm.SleepTimerRawHex);
        Assert.Equal("0x00", vm.PowerSaveRawHex);
        Assert.Equal("0x00", vm.BatteryWarningRawHex);

        foreach (var section in Enum.GetValues<AppSection>())
            vm.NavigateCommand.Execute(section);

        vm.SelectedSleepTimer = vm.SleepTimers[0];
        vm.SelectedPowerSaveAction = vm.PowerSaveActions.Single(a => a.Value == PowerSaveAction.DimKeyboardLeds);
        vm.SelectedBatteryWarning = vm.BatteryWarnings.Single(w => w.Value == BatteryWarningPreset.Percent50);
        vm.PollBatteryReadOnly();
        Assert.Equal(SleepTimerPreset.Minutes1, vm.SelectedSleepTimer.Value);
        Assert.Equal(PowerSaveAction.DimKeyboardLeds, vm.SelectedPowerSaveAction.Value);
        Assert.Equal(BatteryWarningPreset.Percent50, vm.SelectedBatteryWarning.Value);

        wired.Sleep = 0x02;
        wired.PowerSave = 0x01;
        wired.BatteryWarning = 0x03;
        vm.PollBatteryReadOnly();
        Assert.Equal(SleepTimerPreset.Minutes3, vm.SelectedSleepTimer.Value);
        Assert.Equal(PowerSaveAction.TurnOffKeyboardLeds, vm.SelectedPowerSaveAction.Value);
        Assert.Equal(BatteryWarningPreset.Percent30, vm.SelectedBatteryWarning.Value);
        Assert.Equal([StatusQuery.Battery, StatusQuery.Firmware, StatusQuery.Battery, StatusQuery.Firmware,
            StatusQuery.Battery, StatusQuery.Firmware], wired.Queries);
        Assert.Empty(wireless.Queries);
        Assert.Empty(wired.Device.History);
        Assert.Empty(wireless.Device.History);
    }

    [Fact]
    public void AppliedPowerSettingsReloadFromDeviceAfterRestart()
    {
        var wired = new TestTransport();
        var wireless = new TestTransport(FalchionDevice.Wireless) { Available = false };
        var vm = new MainViewModel(wired, wireless);

        vm.SelectedSleepTimer = vm.SleepTimers.Single(s => s.Value == SleepTimerPreset.Never);
        vm.SelectedBatteryWarning = vm.BatteryWarnings.Single(w => w.Value == BatteryWarningPreset.Never);
        vm.SelectedPowerSaveAction = vm.PowerSaveActions.Single(a => a.Value == PowerSaveAction.Off);

        vm.ApplySleepTimerCommand.Execute(null);
        vm.ApplyBatteryWarningCommand.Execute(null);
        vm.ApplyPowerSaveActionCommand.Execute(null);

        Assert.Equal("0xFF", vm.SleepTimerRawHex);
        Assert.Equal("0x00", vm.BatteryWarningRawHex);
        Assert.Equal("0x00", vm.PowerSaveRawHex);

        // Simulate closing and restarting the app against the same device state.
        var restarted = new MainViewModel(wired, wireless);
        Assert.Equal(SleepTimerPreset.Never, restarted.SelectedSleepTimer.Value);
        Assert.Equal(BatteryWarningPreset.Never, restarted.SelectedBatteryWarning.Value);
        Assert.Equal(PowerSaveAction.Off, restarted.SelectedPowerSaveAction.Value);
        Assert.Equal(3, wired.Device.History.Count);
    }

    [Fact]
    public void UnknownPowerBytesDoNotThrowAndPreserveSelection()
    {
        var wired = new TestTransport { Sleep = 0xAA, PowerSave = 0xBB, BatteryWarning = 0xCC };
        var vm = Create(wired);

        Assert.Equal(SleepTimerPreset.Minutes3, vm.SelectedSleepTimer.Value);
        Assert.Equal(PowerSaveAction.TurnOffKeyboardLeds, vm.SelectedPowerSaveAction.Value);
        Assert.Equal(BatteryWarningPreset.Percent20, vm.SelectedBatteryWarning.Value);
        Assert.Equal("0xAA", vm.SleepTimerRawHex);
        Assert.Equal("0xBB", vm.PowerSaveRawHex);
        Assert.Equal("0xCC", vm.BatteryWarningRawHex);
    }

    [Fact]
    public void PollingClearsStaleWiredStatusAndRequeriesFirmwareOnReconnect()
    {
        var wired = new TestTransport();
        var wireless = new TestTransport(FalchionDevice.Wireless) { Sleep = 0xFF };
        var vm = new MainViewModel(wired, wireless);
        wired.Available = false;
        vm.PollBatteryReadOnly();
        Assert.True(vm.IsWirelessConnected);
        Assert.False(vm.CanWrite);
        Assert.Equal("—", vm.FirmwareVersion);
        Assert.Equal("—", vm.SleepTimerRawHex);
        Assert.Equal("—", vm.PowerSaveRawHex);
        Assert.Equal("—", vm.BatteryWarningRawHex);
        vm.ApplyLightingCommand.Execute(null);
        Assert.Empty(wired.Device.History);
        Assert.Empty(wireless.Device.History);
        Assert.Equal(StatusQuery.Battery, Assert.Single(wireless.Queries));

        wireless.Available = false;
        vm.PollBatteryReadOnly();
        Assert.True(vm.IsDisconnected);
        Assert.False(vm.CanWrite);
        wired.Available = true;
        wired.Sleep = 0xFF;
        wired.PowerSave = 0x02;
        wired.BatteryWarning = 0x05;
        vm.PollBatteryReadOnly();
        Assert.True(vm.CanWrite);
        Assert.Equal("32.92.02", vm.FirmwareVersion);
        Assert.Equal(SleepTimerPreset.Never, vm.SelectedSleepTimer.Value);
        Assert.Equal(PowerSaveAction.DimKeyboardLeds, vm.SelectedPowerSaveAction.Value);
        Assert.Equal(BatteryWarningPreset.Percent50, vm.SelectedBatteryWarning.Value);
        Assert.Equal(2, wired.Queries.Count(query => query == StatusQuery.Firmware));
        Assert.Empty(wired.Device.History);
    }

    [Fact]
    public void FailedFirmwareReadBlocksWritesUntilANewStatusArrives()
    {
        var wired = new TestTransport { FirmwareTimeout = true };
        var vm = Create(wired);
        Assert.True(vm.IsWiredConnected);
        Assert.Equal("—", vm.FirmwareVersion);
        Assert.NotEmpty(vm.StatusError);

        vm.ApplyLightingCommand.Execute(null);
        Assert.Empty(wired.Device.History);
        Assert.Equal(BannerKind.Warning, vm.BannerKind);

        wired.FirmwareTimeout = false;
        vm.PollBatteryReadOnly();
        Assert.True(vm.CanWrite);
        Assert.Equal("32.92.02", vm.FirmwareVersion);
        Assert.Empty(vm.StatusError);

        wired.FirmwareTimeout = true;
        vm.ApplyLightingCommand.Execute(null);
        Assert.Equal("—", vm.FirmwareVersion);
        Assert.NotEmpty(vm.StatusError);
        Assert.Empty(wired.Device.History);
    }

    [Fact]
    public void ReadOnlyTransportCannotBeUsedToApplyChanges()
    {
        var transport = new DryRunCommandTransport();
        var vm = Create(transport);
        Assert.True(vm.IsWiredConnected);
        Assert.False(vm.CanWrite);
        Assert.True(vm.ShowWriteHint);
        vm.TurnOffLightingCommand.Execute(null);
        Assert.Empty(transport.History);
    }

    [Fact]
    public void OfflineChangesUpdateDeviceStateAndUiWithoutProfiles()
    {
        var device = new MockCommandTransport();
        var vm = Create(device);

        vm.SelectKeyCommand.Execute(vm.Keys.Single(key => key.Label == "A"));
        vm.SelectedKeyTarget = AppCatalogs.FindTargetOption(VerifiedCommands.KeyB);
        vm.ApplySelectedKeyCommand.Execute(null);
        Assert.Equal(VerifiedCommands.KeyB, device.GetStateSnapshot().KeyTargetOverrides["A"]);
        Assert.Equal(1, vm.ModifiedKeysCount);

        vm.SelectTouchZoneCommand.Execute(vm.TouchZones.Single(z => z.SourceCode == VerifiedCommands.TouchTapMiddle));
        vm.SelectedTouchTarget = AppCatalogs.FindTargetOption(VerifiedCommands.TargetMediaPlayPause);
        vm.ApplySelectedTouchZoneCommand.Execute(null);
        Assert.Equal(VerifiedCommands.TargetMediaPlayPause, device.GetStateSnapshot().TouchBindings[VerifiedCommands.TouchTapMiddle]);
        Assert.Equal(1, vm.ModifiedTouchCount);

        vm.SelectTouchLedModeCommand.Execute(TouchLedMode.SyncWithKeyboard);
        Assert.True(vm.IsTouchLedSyncMode);
        Assert.Equal(TouchLedMode.SyncWithKeyboard, device.GetStateSnapshot().TouchLedMode);

        vm.SelectLightingPresetCommand.Execute(vm.LightingPresets.Single(p => p.Preset == LightingEffectPreset.Reactive));
        vm.HexColorInput = "#010203";
        vm.BrightnessPercent = 75;
        vm.SelectedReactiveSpeed = vm.ReactiveSpeeds.Single(s => s.Value == ReactiveSpeed.Fast);
        vm.ApplyLightingCommand.Execute(null);
        var state = device.GetStateSnapshot();
        Assert.Equal(LightingEffectPreset.Reactive, state.Lighting.Preset);
        Assert.Equal(75, state.Lighting.BrightnessPercent);
        Assert.Equal(ReactiveSpeed.Fast, state.Lighting.Speed);
        Assert.Equal((1, 2, 3), (state.Lighting.R, state.Lighting.G, state.Lighting.B));

        vm.SelectedSleepTimer = vm.SleepTimers.Single(s => s.Value == SleepTimerPreset.Never);
        vm.ApplySleepTimerCommand.Execute(null);
        Assert.Equal(SleepTimerPreset.Never, device.GetStateSnapshot().SleepTimer);
        Assert.Equal(SleepTimerPreset.Never, vm.SelectedSleepTimer.Value);

        vm.ResetSelectedKeyCommand.Execute(null);
        Assert.Empty(device.GetStateSnapshot().KeyTargetOverrides);
        Assert.Equal(0, vm.ModifiedKeysCount);

        vm.TurnOffLightingCommand.Execute(null);
        Assert.True(vm.LightingIsOff);
        Assert.True(device.GetStateSnapshot().Lighting.IsOff);

        Assert.Equal(7, device.History.Count);
    }

    [Fact]
    public void DisconnectResetsSessionUiStateWithoutWriting()
    {
        var wired = new TestTransport();
        var vm = Create(wired);

        vm.SelectKeyCommand.Execute(vm.Keys.Single(key => key.Label == "A"));
        vm.SelectedKeyTarget = AppCatalogs.FindTargetOption(VerifiedCommands.KeyB);
        vm.ApplySelectedKeyCommand.Execute(null);
        Assert.Equal(1, vm.ModifiedKeysCount);

        wired.Available = false;
        vm.PollBatteryReadOnly();
        Assert.True(vm.IsDisconnected);
        Assert.Equal(0, vm.ModifiedKeysCount);
        Assert.Equal(0, vm.ModifiedTouchCount);
        Assert.False(vm.LightingIsOff);
        Assert.Single(wired.Device.History);
    }

    [Fact]
    public void TrayTooltipShowsOnlyAppNameAcrossStates()
    {
        var wired = new TestTransport();
        var wireless = new TestTransport(FalchionDevice.Wireless) { Available = false };
        var vm = new MainViewModel(wired, wireless);
        Assert.Equal("Falchion Lite", vm.TrayTooltipText);

        wired.Device.ChargeFlag = 0;
        vm.PollBatteryReadOnly();
        Assert.Equal("Falchion Lite", vm.TrayTooltipText);

        wired.Available = false;
        wireless.Available = true;
        vm.PollBatteryReadOnly();
        Assert.Equal("Falchion Lite", vm.TrayTooltipText);

        wireless.Available = false;
        vm.PollBatteryReadOnly();
        Assert.Equal("Falchion Lite", vm.TrayTooltipText);
    }

    [Fact]
    public void TrayBatteryMenuTextReflectsConnectionAndChargeState()
    {
        var wired = new TestTransport();
        var vm = Create(wired);
        var notified = new List<string?>();
        vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(MainViewModel.TrayBatteryMenuText))
                notified.Add(e.PropertyName);
        };

        Assert.Equal("Battery: 85% · Charging", vm.TrayBatteryMenuText);

        wired.Device.ChargeFlag = 0;
        vm.PollBatteryReadOnly();
        Assert.Equal("Battery: 85%", vm.TrayBatteryMenuText);
        Assert.NotEmpty(notified);

        notified.Clear();
        wired.Device.BatteryPercent = 64;
        vm.PollBatteryReadOnly();
        Assert.Equal("Battery: 64%", vm.TrayBatteryMenuText);
        Assert.NotEmpty(notified);

        notified.Clear();
        wired.Available = false;
        vm.PollBatteryReadOnly();
        Assert.Equal("Battery: —", vm.TrayBatteryMenuText);
        Assert.NotEmpty(notified);
    }

    private static MainViewModel Create(IFalchionCommandTransport wired) =>
        new(wired, new TestTransport(FalchionDevice.Wireless) { Available = false });

    private sealed class TestTransport(int pid = FalchionDevice.Wired) : IFalchionCommandTransport
    {
        public MockCommandTransport Device { get; } = new();
        public List<StatusQuery> Queries { get; } = [];
        public bool Available { get; set; } = true;
        public bool FirmwareTimeout { get; set; }
        public byte? Sleep { get; set; }
        public byte? PowerSave { get; set; }
        public byte? BatteryWarning { get; set; }
        public bool IsSimulated => true;
        public string TransportName => "Test";
        public int? ProductId => pid;
        public bool SupportsWrites => pid == FalchionDevice.Wired;
        public HidCollection? LastDevice => null;

        public byte[] Query(StatusQuery query)
        {
            Queries.Add(query);
            if (!Available || (FirmwareTimeout && query == StatusQuery.Firmware))
                throw new TimeoutException("Test device is not responding.");
            var report = Device.Query(query);
            if (query == StatusQuery.Battery)
            {
                if (Sleep is { } sleep)
                    report[7] = sleep;
                if (PowerSave is { } powerSave)
                    report[8] = powerSave;
                if (BatteryWarning is { } warning)
                    report[10] = warning;
            }
            return report;
        }

        public CommandExecutionResult Execute(VerifiedCommand command, bool? commit = null) =>
            Device.Execute(command, commit);
    }
}
