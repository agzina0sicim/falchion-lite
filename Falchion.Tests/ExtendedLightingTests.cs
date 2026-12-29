using Falchion.App.Models;
using Falchion.App.Services;
using Falchion.App.ViewModels;
using Falchion.Hid;
using Falchion.Protocol;

namespace Falchion.Tests;

public sealed class ExtendedLightingTests
{
    private static MainViewModel Create(IFalchionCommandTransport wired) =>
        new(wired, new UnavailableWirelessTransport());

    private sealed class UnavailableWirelessTransport : IFalchionCommandTransport
    {
        public string TransportName => "Wireless (Unavailable)";
        public bool SupportsWrites => false;
        public bool IsSimulated => true;
        public int? ProductId => FalchionDevice.Wireless;
        public HidCollection? LastDevice => null;
        public byte[] Query(StatusQuery query) => throw new TimeoutException("Unavailable");
        public CommandExecutionResult Execute(VerifiedCommand command, bool? commit = null) =>
            throw new NotSupportedException("Read-only");
    }

    [Fact]
    public void VerifiedTargetsCatalogContainsAll105Targets()
    {
        Assert.Equal(105, AppCatalogs.VerifiedTargets.Count);
        Assert.Contains(AppCatalogs.VerifiedTargets, t => t.Value == 0x63 && t.Label == "Num 0");
        Assert.Contains(AppCatalogs.VerifiedTargets, t => t.Value == 0x65 && t.Label == "Num 9");
        Assert.Contains(AppCatalogs.VerifiedTargets, t => t.Value == 0x68 && t.Label == "Num .");
    }

    [Fact]
    public void ApplyLightingEmitsVerifiedExtendedCommands()
    {
        var mock = new MockCommandTransport();
        var vm = Create(mock);

        // Breathing double color
        vm.SelectLightingPresetCommand.Execute(vm.LightingPresets.Single(p => p.Preset == LightingEffectPreset.Breathing));
        vm.HexColorInput = "#112233";
        vm.HexColor2Input = "#445566";
        vm.LightingDoubleColorEnabled = true;
        vm.BrightnessPercent = 80;
        vm.ApplyLightingCommand.Execute(null);
        var last = mock.History[^1].Command.CopyReport65();
        Assert.Equal(0x01, last[3]);
        Assert.Equal(0x10, last[7]);
        Assert.Equal(new byte[] { 0x11, 0x22, 0x33, 0x44, 0x55, 0x66 }, last[10..16]);

        // Rainbow diagonal + width + 6 stops
        vm.SelectLightingPresetCommand.Execute(vm.LightingPresets.Single(p => p.Preset == LightingEffectPreset.Rainbow));
        vm.SelectedLightingDirection = vm.LightingDirections.Single(d => d.Value == LightingDirection.UpLeft);
        vm.SelectedLightingWidth = vm.LightingWidths.Single(w => w.Value == LightingWidth.Low);
        vm.RemoveRainbowStopCommand.Execute(vm.RainbowStops[1]);
        Assert.Equal(6, vm.RainbowStops.Count);
        vm.ApplyLightingCommand.Execute(null);
        last = mock.History[^1].Command.CopyReport65();
        Assert.Equal(0x04, last[3]);
        Assert.Equal(0x01, last[8]);
        Assert.Equal(0x00, last[9]);
        Assert.Equal(0x06, last[10]);

        // Quicksand random + Up + Fast
        vm.SelectLightingPresetCommand.Execute(vm.LightingPresets.Single(p => p.Preset == LightingEffectPreset.Quicksand));
        vm.LightingRandomEnabled = true;
        vm.SelectedQuicksandDirection = vm.QuicksandDirections.Single(d => d.Value == LightingDirection.Up);
        vm.SelectedLightingSpeedLevel = vm.LightingSpeedLevels.Single(s => s.Value == LightingSpeedLevel.Fast);
        vm.ApplyLightingCommand.Execute(null);
        last = mock.History[^1].Command.CopyReport65();
        Assert.Equal(0x07, last[3]);
        Assert.Equal(0x0C, last[5]);
        Assert.Equal(0x01, last[7]);
        Assert.Equal(0x06, last[8]);
        Assert.Equal(0xFF, last[9]);

        // Raindrop Fast + background color
        vm.SelectLightingPresetCommand.Execute(vm.LightingPresets.Single(p => p.Preset == LightingEffectPreset.Raindrop));
        vm.SelectedLightingSpeedLevel = vm.LightingSpeedLevels.Single(s => s.Value == LightingSpeedLevel.Fast);
        vm.LightingBackgroundEnabled = true;
        vm.HexBgColorInput = "#00FFFF";
        vm.ApplyLightingCommand.Execute(null);
        last = mock.History[^1].Command.CopyReport65();
        Assert.Equal(0x09, last[3]);
        Assert.Equal(0x0E, last[5]);
        Assert.Equal(new byte[] { 0x00, 0xFF, 0xFF }, last[16..19]);

        // Starry Night Fast
        vm.SelectLightingPresetCommand.Execute(vm.LightingPresets.Single(p => p.Preset == LightingEffectPreset.StarryNight));
        vm.SelectedLightingSpeedLevel = vm.LightingSpeedLevels.Single(s => s.Value == LightingSpeedLevel.Fast);
        vm.ApplyLightingCommand.Execute(null);
        last = mock.History[^1].Command.CopyReport65();
        Assert.Equal(0x06, last[3]);
        Assert.Equal(0x0A, last[5]);

        // Current with background off
        vm.SelectLightingPresetCommand.Execute(vm.LightingPresets.Single(p => p.Preset == LightingEffectPreset.Current));
        vm.LightingBackgroundEnabled = false;
        vm.ApplyLightingCommand.Execute(null);
        last = mock.History[^1].Command.CopyReport65();
        Assert.Equal(0x08, last[3]);
        Assert.Equal(new byte[] { 0xFF, 0xFF, 0x00 }, last[16..19]);
    }

    [Fact]
    public void DirectLedCommandsRespectWriteGuardsAndSendAckedFrames()
    {
        var mock = new MockCommandTransport();
        var vm = Create(mock);

        vm.SelectedDirectLedMode = vm.DirectLedModes.Single(m => m.Value == DirectLedMode.WasdArrows);
        vm.HexColorInput = "#001122";
        vm.DirectAccentHexInput = "#FF8800";
        vm.ApplyDirectLedFrameCommand.Execute(null);

        Assert.Equal(1, mock.DirectLedFrameCount);
        Assert.True(vm.IsDirectModeActive);
        Assert.Equal(BannerKind.Success, vm.BannerKind);

        vm.ExitDirectLedModeCommand.Execute(null);
        Assert.False(vm.IsDirectModeActive);
        Assert.Single(mock.History);

        // Read-only DryRun cannot send direct frames
        var dryRun = new DryRunCommandTransport();
        var dryVm = Create(dryRun);
        Assert.False(dryVm.CanWrite);
        Assert.False(dryVm.ApplyDirectLedFrameCommand.CanExecute(null));
        dryVm.ApplyDirectLedFrameCommand.Execute(null);
        Assert.False(dryVm.IsDirectModeActive);
    }

    [Fact]
    public void AppLocalizerHasEnDeParityForNewKeys()
    {
        var loc = new AppLocalizer();
        loc.Language = "en";
        Assert.Equal("→ Right", loc.TranslateDirection(LightingDirection.Right));
        Assert.Equal("Per-Key RGB (Direct C0 81)", loc["Lighting_DirectTitle"]);

        loc.Language = "de";
        Assert.Equal("→ Rechts", loc.TranslateDirection(LightingDirection.Right));
        Assert.Equal("Per-Key RGB (Direkt C0 81)", loc["Lighting_DirectTitle"]);
    }
}
