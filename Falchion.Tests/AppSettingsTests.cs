using System.Text.Json;
using Falchion.App.Models;
using Falchion.App.Services;
using Falchion.App.ViewModels;
using Falchion.Hid;

namespace Falchion.Tests;

public sealed class AppSettingsTests : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("Falchion-");
    private readonly MockCommandTransport _wired = new();
    private string SettingsPath => Path.Combine(_directory.FullName, "settings.json");

    [Fact]
    public void OnlyUserChangesPersistAndDoNotSendCommands()
    {
        var vm = Create();
        Assert.False(File.Exists(SettingsPath));
        vm.TrayWarningEnabled = false;
        vm.MinimizeToTrayOnClose = false;
        vm.AutoCheckUpdates = false;
        vm.LowBatteryThresholdPercent = 25;
        vm.PollIntervalSeconds = 55;
        vm.HexColorInput = "#ABBCCD";
        vm.PollBatteryReadOnly();

        var reloaded = Create();
        Assert.False(reloaded.TrayWarningEnabled);
        Assert.False(reloaded.MinimizeToTrayOnClose);
        Assert.False(reloaded.AutoCheckUpdates);
        Assert.Equal(25, reloaded.LowBatteryThresholdPercent);
        Assert.Equal(55, reloaded.PollIntervalSeconds);
        using var settings = JsonDocument.Parse(File.ReadAllText(SettingsPath));
        Assert.Equal(23, settings.RootElement.EnumerateObject().Count());
        Assert.Equal("system", settings.RootElement.GetProperty("themeMode").GetString());
        Assert.Single(_directory.GetFiles());
        Assert.Empty(_wired.History);
    }

    [Fact]
    public void Legacy18PropertySettingsLoadWithGamingDefaults()
    {
        const string legacyJson = """
            {
              "trayWarningEnabled": false,
              "pollIntervalSeconds": 50,
              "lowBatteryThresholdPercent": 20,
              "minimizeToTrayOnClose": true,
              "autoCheckUpdates": false,
              "fullBatteryNotificationEnabled": true,
              "updateNotificationEnabled": false,
              "crashLogEnabled": true,
              "language": "de",
              "favoriteColors": ["#112233"],
              "liveColorPreview": true,
              "skippedUpdateVersion": "1.1.0",
              "rememberWindowState": false,
              "lastSection": 2,
              "windowWidth": 1200,
              "windowHeight": 700,
              "windowX": 10,
              "windowY": 20
            }
            """;
        File.WriteAllText(SettingsPath, legacyJson);
        var vm = Create();

        Assert.False(vm.IsBannerVisible);
        Assert.Equal("de", vm.Language);
        Assert.Equal("system", vm.ThemeMode);
        Assert.True(vm.IsThemeSystem);
        Assert.False(vm.IsThemeLight);
        Assert.False(vm.IsThemeDark);
        Assert.Equal(50, vm.PollIntervalSeconds);
        Assert.False(vm.GamingModeEnabled);
        Assert.True(vm.GamingModeBlockAltTab);
        Assert.False(vm.GamingModeBlockAltF4);
        Assert.True(vm.GamingModeBlockWin);
        Assert.False(vm.GamingModeFullscreenOnly);
        Assert.Empty(_wired.History);
    }

    [Fact]
    public void BoundsAreEnforcedWithoutRewritingTheLoadedFile()
    {
        const string input = """{"pollIntervalSeconds":5,"lowBatteryThresholdPercent":200}""";
        File.WriteAllText(SettingsPath, input);
        var vm = Create();
        Assert.Equal(30, vm.PollIntervalSeconds);
        Assert.Equal(50, vm.LowBatteryThresholdPercent);
        Assert.Equal(input, File.ReadAllText(SettingsPath));
        var intervals = new List<int>();
        vm.PollIntervalChanged += intervals.Add;
        vm.PollIntervalSeconds = 75;
        vm.LowBatteryThresholdPercent = -1;
        Assert.Equal(60, Assert.Single(intervals));
        var reloaded = Create();
        Assert.Equal(60, reloaded.PollIntervalSeconds);
        Assert.Equal(5, reloaded.LowBatteryThresholdPercent);
        Assert.Empty(_wired.History);
    }

    [Theory]
    [InlineData("{")]
    [InlineData("null")]
    [InlineData("""{"sourceSlot":1}""")]
    public void UnreadableOrUnrelatedSettingsArePreserved(string invalid)
    {
        File.WriteAllText(SettingsPath, invalid);
        var vm = Create();
        Assert.Equal(BannerKind.Warning, vm.BannerKind);
        Assert.Equal(45, vm.PollIntervalSeconds);
        vm.PollIntervalSeconds = 60;
        Assert.Equal(invalid, File.ReadAllText(SettingsPath));
        Assert.Empty(_wired.History);
    }

    [Fact]
    public void DisablingWarningsDismissesTheBannerAndRearmingWorks()
    {
        _wired.ChargeFlag = 0;
        _wired.BatteryPercent = 10;
        var vm = Create();
        Assert.True(vm.LowBatteryBannerVisible);
        vm.TrayWarningEnabled = false;
        Assert.False(vm.LowBatteryBannerVisible);
        Assert.False(Create().LowBatteryBannerVisible);
        vm.TrayWarningEnabled = true;
        Assert.True(vm.LowBatteryBannerVisible);
        Assert.Empty(_wired.History);
    }

    [Theory]
    [InlineData("invalid")]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("sepia")]
    public void InvalidThemeModeFallsBackToSystemWithoutRewriting(string rawTheme)
    {
        var input = $$"""{"themeMode":"{{rawTheme}}"}""";
        File.WriteAllText(SettingsPath, input);

        var vm = Create();

        Assert.False(vm.IsBannerVisible);
        Assert.Equal("system", vm.ThemeMode);
        Assert.True(vm.IsThemeSystem);
        Assert.Equal(input, File.ReadAllText(SettingsPath));
        Assert.Empty(_wired.History);
    }

    [Fact]
    public void ThemeModeChangesPersistToggleAndDoNotSendCommands()
    {
        var vm = Create();
        Assert.Equal("system", vm.ThemeMode);
        Assert.True(vm.IsThemeSystem);

        vm.SetThemeModeCommand.Execute("LIGHT");
        Assert.Equal("light", vm.ThemeMode);
        Assert.True(vm.IsThemeLight);
        Assert.False(vm.IsThemeDark);
        Assert.False(vm.IsThemeSystem);

        vm.ToggleThemeCommand.Execute(null);
        Assert.Equal("dark", vm.ThemeMode);
        Assert.True(vm.IsThemeDark);
        Assert.False(vm.IsThemeLight);
        Assert.False(vm.IsThemeSystem);
        Assert.True(vm.IsDarkThemeActive);

        var reloaded = Create();
        Assert.Equal("dark", reloaded.ThemeMode);
        Assert.True(reloaded.IsThemeDark);

        reloaded.ToggleThemeCommand.Execute(null);
        Assert.Equal("light", reloaded.ThemeMode);
        Assert.True(reloaded.IsThemeLight);
        Assert.False(reloaded.IsDarkThemeActive);

        reloaded.SetThemeModeCommand.Execute("system");
        Assert.Equal("system", reloaded.ThemeMode);
        Assert.True(reloaded.IsThemeSystem);
        Assert.Empty(_wired.History);
    }

    [Fact]
    public void SaveFailureShowsWarningAndCleansUpTemporaryFile()
    {
        var vm = Create();
        Directory.CreateDirectory(SettingsPath);
        try
        {
            vm.PollIntervalSeconds = 60;
            Assert.Equal(BannerKind.Warning, vm.BannerKind);
            Assert.Empty(_directory.GetFiles());
            Assert.Empty(_wired.History);
        }
        finally
        {
            Directory.Delete(SettingsPath);
        }
    }

    private MainViewModel Create() =>
        new(_wired, new DryRunCommandTransport(), createSettingsStore: () => new AppSettingsStore(_directory.FullName));

    public void Dispose()
    {
        File.Delete(SettingsPath);
        _directory.Delete();
    }
}
