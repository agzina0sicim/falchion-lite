using Falchion.App.Models;
using Falchion.App.Services;
using Falchion.App.ViewModels;
using Falchion.Hid;
using Falchion.Protocol;

namespace Falchion.Tests;

public sealed class TouchStateTests : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("FalchionTouch-");
    private readonly MockCommandTransport _wired = new();
    private string TouchStatePath => Path.Combine(_directory.FullName, "touch-state.json");
    private string SettingsPath => Path.Combine(_directory.FullName, "settings.json");

    [Fact]
    public void FreshStartShowsUnknownAndWritesNothing()
    {
        var vm = Create();

        Assert.All(vm.TouchZones, zone =>
        {
            Assert.Null(zone.CurrentTargetCode);
            Assert.Equal("Unknown", zone.TargetLabel);
            Assert.False(zone.IsModified);
            Assert.False(zone.IsDisabled);
        });
        Assert.Equal(0, vm.ModifiedTouchCount);
        Assert.False(vm.HasModifiedTouch);
        Assert.Equal("Default", vm.SelectedTouchTarget.Label);
        Assert.False(File.Exists(TouchStatePath));
        Assert.Empty(_wired.History);
    }

    [Fact]
    public void DisabledTouchZonesPersistAcrossRestartWithoutSendingCommands()
    {
        var vm = Create();
        foreach (var zone in vm.TouchZones)
        {
            vm.SelectTouchZoneCommand.Execute(zone);
            vm.SelectedTouchTarget = AppCatalogs.FindTargetOption(VerifiedCommands.TargetDisabled);
            vm.ApplySelectedTouchZoneCommand.Execute(null);
            Assert.Equal("Disabled", zone.TargetLabel);
            Assert.True(zone.IsDisabled);
            Assert.False(zone.IsModified);
        }

        Assert.Equal(5, vm.ModifiedTouchCount);
        Assert.True(File.Exists(TouchStatePath));
        Assert.False(File.Exists(SettingsPath));
        Assert.Equal(5, _wired.History.Count);

        var restartedWired = new MockCommandTransport();
        var restartedWireless = new DryRunCommandTransport();
        var restarted = new MainViewModel(
            restartedWired,
            restartedWireless,
            createTouchStateStore: () => new TouchStateStore(_directory.FullName));

        Assert.All(restarted.TouchZones, zone =>
        {
            Assert.Equal(VerifiedCommands.TargetDisabled, zone.CurrentTargetCode);
            Assert.Equal("Disabled", zone.TargetLabel);
            Assert.True(zone.IsDisabled);
        });
        Assert.Equal(5, restarted.ModifiedTouchCount);
        Assert.Equal(VerifiedCommands.TargetDisabled, restarted.SelectedTouchTarget.Value);
        Assert.Empty(restartedWired.History);
        Assert.Empty(restartedWireless.History);
    }

    [Fact]
    public void ResettingOneZonePersistsDefaultWhileOthersStayDisabled()
    {
        var vm = Create();
        foreach (var zone in vm.TouchZones)
        {
            vm.SelectTouchZoneCommand.Execute(zone);
            vm.SelectedTouchTarget = AppCatalogs.FindTargetOption(VerifiedCommands.TargetDisabled);
            vm.ApplySelectedTouchZoneCommand.Execute(null);
        }

        var first = vm.TouchZones[0];
        vm.SelectTouchZoneCommand.Execute(first);
        vm.ResetSelectedTouchZoneCommand.Execute(null);
        Assert.Equal(VerifiedCommands.TargetDefault, first.CurrentTargetCode);
        Assert.Equal("Default", first.TargetLabel);
        Assert.Equal(4, vm.ModifiedTouchCount);

        var restarted = Create();
        Assert.Equal(VerifiedCommands.TargetDefault, restarted.TouchZones[0].CurrentTargetCode);
        Assert.Equal("Default", restarted.TouchZones[0].TargetLabel);
        Assert.All(restarted.TouchZones.Skip(1), z => Assert.Equal("Disabled", z.TargetLabel));
        Assert.Equal(4, restarted.ModifiedTouchCount);
    }

    [Fact]
    public void TemporaryDisconnectAndReconnectPreserveSavedTouchState()
    {
        var wired = new FlakyTransport();
        var wireless = new FlakyTransport { Available = false };
        var vm = new MainViewModel(
            wired,
            wireless,
            createTouchStateStore: () => new TouchStateStore(_directory.FullName));

        vm.SelectTouchZoneCommand.Execute(vm.TouchZones[2]);
        vm.SelectedTouchTarget = AppCatalogs.FindTargetOption(VerifiedCommands.TargetDisabled);
        vm.ApplySelectedTouchZoneCommand.Execute(null);
        Assert.Equal(1, vm.ModifiedTouchCount);

        wired.Available = false;
        wireless.Available = true;
        vm.PollBatteryReadOnly();
        Assert.True(vm.IsWirelessConnected);
        Assert.Equal("Disabled", vm.TouchZones[2].TargetLabel);
        Assert.Equal(1, vm.ModifiedTouchCount);

        wireless.Available = false;
        vm.PollBatteryReadOnly();
        Assert.True(vm.IsDisconnected);
        Assert.Equal("Disabled", vm.TouchZones[2].TargetLabel);
        Assert.Equal(1, vm.ModifiedTouchCount);

        wired.Available = true;
        vm.PollBatteryReadOnly();
        Assert.True(vm.IsWiredConnected);
        Assert.Equal("Disabled", vm.TouchZones[2].TargetLabel);
        Assert.Equal(1, vm.ModifiedTouchCount);
        Assert.Single(wired.Device.History);
        Assert.Empty(wireless.Device.History);
    }

    [Fact]
    public void FailedCommandDoesNotPersistTouchZone()
    {
        var wired = new FlakyTransport { FailExecute = true };
        var vm = new MainViewModel(
            wired,
            new DryRunCommandTransport(),
            createTouchStateStore: () => new TouchStateStore(_directory.FullName));

        vm.SelectTouchZoneCommand.Execute(vm.TouchZones[0]);
        vm.SelectedTouchTarget = AppCatalogs.FindTargetOption(VerifiedCommands.TargetDisabled);
        vm.ApplySelectedTouchZoneCommand.Execute(null);

        Assert.Equal(BannerKind.Danger, vm.BannerKind);
        Assert.Null(vm.TouchZones[0].CurrentTargetCode);
        Assert.Equal("Unknown", vm.TouchZones[0].TargetLabel);
        Assert.False(File.Exists(TouchStatePath));
    }

    [Theory]
    [InlineData("{")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("""{"bindings":{"C1":0},"extra":true}""")]
    [InlineData("""{"bindings":{"1F":0}}""")]
    [InlineData("""{"bindings":{"c1":0}}""")]
    [InlineData("""{"bindings":{"C1":1}}""")]
    public void InvalidTouchStateFileIsPreservedAndShowsWarning(string invalid)
    {
        File.WriteAllText(TouchStatePath, invalid);
        var vm = Create();

        Assert.Equal(BannerKind.Warning, vm.BannerKind);
        Assert.Equal("Could not load touch state", vm.BannerMessage);
        Assert.All(vm.TouchZones, z => Assert.Equal("Unknown", z.TargetLabel));

        vm.SelectTouchZoneCommand.Execute(vm.TouchZones[0]);
        vm.SelectedTouchTarget = AppCatalogs.FindTargetOption(VerifiedCommands.TargetDisabled);
        vm.ApplySelectedTouchZoneCommand.Execute(null);

        Assert.Equal(invalid, File.ReadAllText(TouchStatePath));
    }

    [Fact]
    public void SaveFailureShowsWarningAndCleansUpTempFile()
    {
        var vm = Create();
        Directory.CreateDirectory(TouchStatePath);
        try
        {
            vm.SelectTouchZoneCommand.Execute(vm.TouchZones[0]);
            vm.SelectedTouchTarget = AppCatalogs.FindTargetOption(VerifiedCommands.TargetDisabled);
            vm.ApplySelectedTouchZoneCommand.Execute(null);

            Assert.Equal(BannerKind.Warning, vm.BannerKind);
            Assert.Equal("Could not save touch state", vm.BannerMessage);
            Assert.Empty(_directory.GetFiles());
        }
        finally
        {
            Directory.Delete(TouchStatePath);
        }
    }

    private MainViewModel Create() =>
        new(_wired, new DryRunCommandTransport(), createTouchStateStore: () => new TouchStateStore(_directory.FullName));

    public void Dispose()
    {
        if (File.Exists(TouchStatePath))
            File.Delete(TouchStatePath);
        if (Directory.Exists(TouchStatePath))
            Directory.Delete(TouchStatePath);
        if (_directory.Exists)
            _directory.Delete(recursive: true);
    }

    private sealed class FlakyTransport : IFalchionCommandTransport
    {
        public MockCommandTransport Device { get; } = new();
        public bool Available { get; set; } = true;
        public bool FailExecute { get; set; }
        public bool IsSimulated => true;
        public string TransportName => "Flaky";
        public int? ProductId => FalchionDevice.Wired;
        public bool SupportsWrites => true;
        public HidCollection? LastDevice => null;

        public byte[] Query(StatusQuery query)
        {
            if (!Available)
                throw new TimeoutException("Test device unreachable.");
            return Device.Query(query);
        }

        public CommandExecutionResult Execute(VerifiedCommand command, bool? commit = null)
        {
            if (FailExecute)
                throw new TimeoutException("Echo-Timeout.");
            return Device.Execute(command, commit);
        }
    }
}
