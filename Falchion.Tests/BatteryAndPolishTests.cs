using Falchion.App.Models;
using Falchion.App.Services;
using Falchion.App.ViewModels;
using Falchion.Hid;
using Falchion.Protocol;

namespace Falchion.Tests;

public sealed class BatteryAndPolishTests : IDisposable
{
    private readonly DirectoryInfo _dir = Directory.CreateTempSubdirectory("FalchionV12-");

    [Fact]
    public void BatteryAnalyticsCalculatesRemainingTimeChargeTimeAndLightingComparison()
    {
        var baseTime = DateTimeOffset.UtcNow.AddHours(-6).ToUnixTimeMilliseconds();
        var samples = new List<BatterySample>
        {
            new(baseTime, 90, 0, LightingIsOff: false),
            new(baseTime + 3_600_000, 80, 0, LightingIsOff: false), // 10 %/h LEDs On
            new(baseTime + 7_200_000, 70, 0, LightingIsOff: false),
            new(baseTime + 7_200_000 + 1, 70, 0, LightingIsOff: true),
            new(baseTime + 10_800_000, 65, 0, LightingIsOff: true)  // 5 %/h LEDs Off
        };

        var est = BatteryAnalytics.Analyze(samples, currentPercent: 65, currentChargeFlag: 0);
        Assert.True(est.HasEnoughData);
        Assert.False(est.IsCharging);
        Assert.NotNull(est.RatePercentPerHour);
        Assert.InRange(est.RatePercentPerHour!.Value, 8.0, 8.6);
        Assert.NotNull(est.EstimatedDuration);
        Assert.InRange(est.EstimatedDuration!.Value.TotalHours, 7.5, 8.2);
        Assert.NotNull(est.DrainRateLightingOn);
        Assert.InRange(est.DrainRateLightingOn!.Value, 9.5, 10.5);
        Assert.NotNull(est.DrainRateLightingOff);
        Assert.InRange(est.DrainRateLightingOff!.Value, 4.5, 5.5);

        var chargeBase = DateTimeOffset.UtcNow.AddMinutes(-20).ToUnixTimeMilliseconds();
        var chargeSamples = new List<BatterySample>
        {
            new(chargeBase, 60, 1, LightingIsOff: false),
            new(chargeBase + 1_200_000, 80, 1, LightingIsOff: false) // 60 %/h charging
        };
        var chargeEst = BatteryAnalytics.Analyze(chargeSamples, currentPercent: 80, currentChargeFlag: 1);
        Assert.True(chargeEst.IsCharging);
        Assert.NotNull(chargeEst.EstimatedDuration);
        Assert.InRange(chargeEst.EstimatedDuration!.Value.TotalMinutes, 18.0, 22.0);
    }

    [Fact]
    public void BatteryHistoryStorePersistsPrunesAndClears()
    {
        var store = new BatteryHistoryStore(_dir.FullName);
        var now = DateTimeOffset.UtcNow;
        var oldSample = new BatterySample((now - TimeSpan.FromHours(80)).ToUnixTimeMilliseconds(), 90, 0, false);
        var freshSample = new BatterySample((now - TimeSpan.FromMinutes(10)).ToUnixTimeMilliseconds(), 80, 0, false);

        var pruned = store.Prune([oldSample, freshSample], now);
        Assert.Single(pruned);
        Assert.Equal((byte)80, pruned[0].Percent);
        Assert.False(store.ShouldAppend(pruned, new BatterySample((now - TimeSpan.FromMinutes(8)).ToUnixTimeMilliseconds(), 80, 0, false)));
        Assert.True(store.ShouldAppend(pruned, new BatterySample((now - TimeSpan.FromMinutes(8)).ToUnixTimeMilliseconds(), 79, 0, false)));

        store.Save(pruned);
        Assert.Single(store.Load());
        store.Clear();
        Assert.Empty(store.Load());
    }

    [Fact]
    public void FullGermanLocalizationTranslatesDynamicStringsAndOptions()
    {
        var wired = new MockCommandTransport { ChargeFlag = 1, BatteryPercent = 75 };
        var vm = new MainViewModel(wired, new DryRunCommandTransport());

        Assert.Equal("Connected", vm.ConnectionLabel);
        Assert.Equal("Charging", vm.ChargingText);
        Assert.Equal("Default", vm.TouchZones[0].TargetLabel == "Unknown" ? "Default" : "");

        vm.SetLanguageCommand.Execute("de");
        Assert.Equal("Verbunden", vm.ConnectionLabel);
        Assert.Equal("Kabel (USB)", vm.ConnectionDetailText);
        Assert.Equal("Lädt", vm.ChargingText);
        Assert.Equal("Unbekannt", vm.TouchZones[0].TargetLabel);
        Assert.Equal("Nach oben wischen", vm.TouchZones[0].DisplayLabel);
        Assert.Equal("Noch nicht geprüft", vm.UpdateStatusText);
        Assert.Contains("Akku: 75%", vm.TrayBatteryMenuText);
    }

    [Fact]
    public void StartingInGermanInitializesLocalizedUpdateStatusAndSharedLocalizer()
    {
        var dir = Directory.CreateTempSubdirectory("FalchionDeStart-");
        try
        {
            File.WriteAllText(Path.Combine(dir.FullName, "settings.json"), """{"language":"de"}""");
            var vmDe = new MainViewModel(
                new MockCommandTransport(),
                new DryRunCommandTransport(),
                createSettingsStore: () => new AppSettingsStore(dir.FullName));

            Assert.Equal("de", vmDe.Language);
            Assert.Equal("de", AppLocalizer.Shared.Language);
            Assert.Equal("Noch nicht geprüft", vmDe.UpdateStatusText);
            Assert.False(vmDe.HasLastUpdateCheck);

            File.WriteAllText(Path.Combine(dir.FullName, "settings.json"), """{"language":"en"}""");
            var vmEn = new MainViewModel(
                new MockCommandTransport(),
                new DryRunCommandTransport(),
                createSettingsStore: () => new AppSettingsStore(dir.FullName));

            Assert.Equal("en", vmEn.Language);
            Assert.Equal("en", AppLocalizer.Shared.Language);
            Assert.Equal("Not checked yet", vmEn.UpdateStatusText);
            Assert.False(vmEn.HasLastUpdateCheck);
        }
        finally
        {
            dir.Delete(true);
        }
    }

    [Fact]
    public void KeyPickerMapsPhysicalDeIsoKeysIncludingZYAndUmlauts()
    {
        var vm = new MainViewModel(new MockCommandTransport(), new DryRunCommandTransport());
        vm.TogglePickKeyCommand.Execute(null);
        Assert.True(vm.IsPickingKey);

        Assert.True(vm.TryPickKeyFromInput(Avalonia.Input.PhysicalKey.Y, Avalonia.Input.Key.Z));
        Assert.False(vm.IsPickingKey);
        Assert.Equal("Z", vm.SelectedKey!.Label);

        vm.TogglePickKeyCommand.Execute(null);
        Assert.True(vm.TryPickKeyFromInput(Avalonia.Input.PhysicalKey.Semicolon, Avalonia.Input.Key.OemSemicolon));
        Assert.Equal("Ö", vm.SelectedKey!.Label);
    }

    [Fact]
    public void ProfileRenameUpdateAndImportExportRoundTripWithoutWriting()
    {
        var wired = new MockCommandTransport();
        var vm = Create(wired);
        vm.NewProfileName = "Desk";
        vm.HexColorInput = "#102030";
        vm.BrightnessPercent = 40;
        vm.SaveCurrentProfileCommand.Execute(null);

        vm.HexColorInput = "#405060";
        vm.BrightnessPercent = 80;
        vm.UpdateSelectedProfileCommand.Execute(null);
        Assert.Equal(80, vm.SelectedProfile!.Profile.BrightnessPercent);

        vm.RenameProfileName = "Office";
        vm.RenameSelectedProfileCommand.Execute(null);
        Assert.Equal("Office", vm.SelectedProfile!.Name);

        var exported = vm.ExportProfilesToJson();
        vm.DeleteSelectedProfileCommand.Execute(null);
        Assert.Empty(vm.Profiles);

        Assert.True(vm.ImportProfilesFromJson(exported));
        Assert.Single(vm.Profiles);
        Assert.Equal("Office", vm.Profiles[0].Name);
        Assert.Equal(80, vm.Profiles[0].Profile.BrightnessPercent);
        Assert.Empty(wired.History);
    }

    [Fact]
    public void FullBackupRoundTripRestoresSettingsTouchAndProfilesWithoutWrites()
    {
        var wired = new MockCommandTransport();
        var vm = Create(wired);
        vm.SetLanguageCommand.Execute("de");
        vm.HexColorInput = "#123456";
        vm.AddFavoriteColorCommand.Execute(null);
        vm.NewProfileName = "Night";
        vm.SaveCurrentProfileCommand.Execute(null);

        var backupJson = vm.ExportFullBackupJson();

        var freshWired = new MockCommandTransport();
        var freshDir = Directory.CreateTempSubdirectory("FalchionRestore-");
        try
        {
            var fresh = new MainViewModel(
                freshWired,
                new DryRunCommandTransport(),
                createSettingsStore: () => new AppSettingsStore(freshDir.FullName),
                createTouchStateStore: () => new TouchStateStore(freshDir.FullName),
                createProfileStore: () => new ProfileStore(freshDir.FullName));

            Assert.True(fresh.ImportFullBackupJson(backupJson));
            Assert.Equal("de", fresh.Language);
            Assert.Single(fresh.FavoriteColors);
            Assert.Equal("#123456", fresh.FavoriteColors[0].Hex);
            Assert.Single(fresh.Profiles);
            Assert.Equal("Night", fresh.Profiles[0].Name);
            Assert.Empty(freshWired.History);
        }
        finally
        {
            if (freshDir.Exists)
                freshDir.Delete(recursive: true);
        }
    }

    [Fact]
    public void TouchBarPreviewReflectsBatteryAndSyncModes()
    {
        var wired = new MockCommandTransport { BatteryPercent = 50, ChargeFlag = 0 };
        var vm = new MainViewModel(wired, new DryRunCommandTransport());
        Assert.True(vm.IsTouchLedBatteryMode);
        Assert.Equal(93, vm.TouchBarPreviewHeight);

        vm.SelectTouchLedModeCommand.Execute(TouchLedMode.SyncWithKeyboard);
        Assert.True(vm.IsTouchLedSyncMode);
        Assert.Equal(148, vm.TouchBarPreviewHeight);

        vm.TurnOffLightingCommand.Execute(null);
        Assert.Equal(36, vm.TouchBarPreviewHeight);
    }

    private MainViewModel Create(IFalchionCommandTransport wired) =>
        new(
            wired,
            new DryRunCommandTransport(),
            createSettingsStore: () => new AppSettingsStore(_dir.FullName),
            createTouchStateStore: () => new TouchStateStore(_dir.FullName),
            createProfileStore: () => new ProfileStore(_dir.FullName),
            createBatteryHistoryStore: () => new BatteryHistoryStore(_dir.FullName));

    public void Dispose()
    {
        if (_dir.Exists)
            _dir.Delete(recursive: true);
    }
}
