using Falchion.App.Models;
using Falchion.App.Services;
using Falchion.App.ViewModels;
using Falchion.Hid;

namespace Falchion.Tests;

public sealed class GamingModeTests : IDisposable
{
    private readonly DirectoryInfo _dir = Directory.CreateTempSubdirectory("FalchionGaming-");

    [Fact]
    public void PolicyBlocksOnlyConfiguredCombinationsAndNeverCallsFullscreenUnnecessarily()
    {
        var fullscreenCalls = 0;
        bool Fullscreen() { fullscreenCalls++; return true; }

        var disabled = new GamingModeConfig(Enabled: false, BlockAltTab: true, BlockAltF4: true, BlockWin: true, FullscreenOnly: true);
        Assert.False(GamingModePolicy.ShouldBlockKeyDown(disabled, GamingModePolicy.VkLWin, false, false, Fullscreen));
        Assert.Equal(0, fullscreenCalls);

        var enabled = new GamingModeConfig(Enabled: true, BlockAltTab: true, BlockAltF4: false, BlockWin: true, FullscreenOnly: false);
        Assert.True(GamingModePolicy.ShouldBlockKeyDown(enabled, GamingModePolicy.VkLWin, false, false, Fullscreen));
        Assert.True(GamingModePolicy.ShouldBlockKeyDown(enabled, GamingModePolicy.VkRWin, false, false, Fullscreen));
        Assert.True(GamingModePolicy.ShouldBlockKeyDown(enabled, GamingModePolicy.VkTab, altDown: true, false, Fullscreen));
        Assert.False(GamingModePolicy.ShouldBlockKeyDown(enabled, GamingModePolicy.VkTab, altDown: false, false, Fullscreen));
        Assert.False(GamingModePolicy.ShouldBlockKeyDown(enabled, GamingModePolicy.VkF4, altDown: true, false, Fullscreen));
        Assert.False(GamingModePolicy.ShouldBlockKeyDown(enabled, 0x41 /* A */, altDown: true, false, Fullscreen));
        Assert.Equal(0, fullscreenCalls);

        // Injected keys pass through so accessibility/on-screen keyboards remain usable.
        Assert.False(GamingModePolicy.ShouldBlockKeyDown(enabled, GamingModePolicy.VkLWin, false, isInjected: true, Fullscreen));

        var allLocks = enabled with { BlockAltF4 = true };
        Assert.True(GamingModePolicy.ShouldBlockKeyDown(allLocks, GamingModePolicy.VkF4, altDown: true, false, Fullscreen));
        Assert.False(GamingModePolicy.ShouldBlockKeyDown(allLocks, GamingModePolicy.VkF4, altDown: false, false, Fullscreen));
    }

    [Fact]
    public void PolicyChecksFullscreenOnDemandOnlyForCandidateKeys()
    {
        var fullscreen = false;
        var calls = 0;
        bool Check() { calls++; return fullscreen; }

        var config = new GamingModeConfig(Enabled: true, BlockAltTab: true, BlockAltF4: true, BlockWin: true, FullscreenOnly: true);
        Assert.False(GamingModePolicy.ShouldBlockKeyDown(config, 0x41 /* A */, false, false, Check));
        Assert.Equal(0, calls);

        Assert.False(GamingModePolicy.ShouldBlockKeyDown(config, GamingModePolicy.VkTab, altDown: false, false, Check));
        Assert.Equal(0, calls);

        Assert.False(GamingModePolicy.ShouldBlockKeyDown(config, GamingModePolicy.VkTab, altDown: true, false, Check));
        Assert.Equal(1, calls);

        fullscreen = true;
        Assert.True(GamingModePolicy.ShouldBlockKeyDown(config, GamingModePolicy.VkLWin, false, false, Check));
        Assert.Equal(2, calls);
    }

    [Fact]
    public void TrackerMatchesSuppressedKeyUpEvenIfAltReleasedEarlyAndResetsCleanly()
    {
        var tracker = new GamingModeKeyTracker();
        var config = new GamingModeConfig(Enabled: true, BlockAltTab: true, BlockAltF4: false, BlockWin: true);

        Assert.True(tracker.Evaluate(config, isKeyDown: true, GamingModePolicy.VkTab, altDown: true, false, () => true));
        // Alt already released before Tab key-up: still swallow matching Tab key-up once.
        Assert.True(tracker.Evaluate(config, isKeyDown: false, GamingModePolicy.VkTab, altDown: false, false, () => true));
        // Subsequent plain Tab key-up must not be swallowed.
        Assert.False(tracker.Evaluate(config, isKeyDown: false, GamingModePolicy.VkTab, altDown: false, false, () => true));

        Assert.True(tracker.Evaluate(config, isKeyDown: true, GamingModePolicy.VkLWin, altDown: false, false, () => true));
        tracker.Reset();
        Assert.False(tracker.Evaluate(config, isKeyDown: false, GamingModePolicy.VkLWin, altDown: false, false, () => true));
    }

    [Fact]
    public void ConfigInstallsHookOnlyWhenEnabledWithAtLeastOneLock()
    {
        Assert.False(new GamingModeConfig(Enabled: false, BlockAltTab: true, BlockAltF4: true, BlockWin: true).ShouldInstallHook);
        Assert.False(new GamingModeConfig(Enabled: true, BlockAltTab: false, BlockAltF4: false, BlockWin: false).ShouldInstallHook);
        Assert.True(new GamingModeConfig(Enabled: true, BlockAltTab: false, BlockAltF4: true, BlockWin: false).ShouldInstallHook);
    }

    [Fact]
    public void ViewModelPersistsOptionsKeepsMasterOffOnRestartAndHandlesHookFailure()
    {
        var hook = new FakeGamingModeHook();
        var vm = CreateVm(hook);

        Assert.False(vm.GamingModeEnabled);
        Assert.False(vm.IsGamingModeHookActive);
        Assert.Empty(hook.AppliedConfigs);

        vm.GamingModeBlockAltF4 = true;
        vm.GamingModeFullscreenOnly = true;
        Assert.Empty(hook.AppliedConfigs); // Still off, so hook is never touched.

        vm.GamingModeEnabled = true;
        Assert.True(vm.IsGamingModeHookActive);
        Assert.Single(hook.AppliedConfigs);
        Assert.True(hook.AppliedConfigs[0].BlockAltF4);
        Assert.True(hook.AppliedConfigs[0].FullscreenOnly);

        vm.GamingModeBlockWin = false;
        Assert.Equal(2, hook.AppliedConfigs.Count);
        Assert.False(hook.AppliedConfigs[^1].BlockWin);

        // Reloading restores options while keeping master toggle OFF for safety.
        var hook2 = new FakeGamingModeHook();
        var reloaded = CreateVm(hook2);
        Assert.False(reloaded.GamingModeEnabled);
        Assert.True(reloaded.GamingModeBlockAltF4);
        Assert.True(reloaded.GamingModeFullscreenOnly);
        Assert.False(reloaded.GamingModeBlockWin);
        Assert.Empty(hook2.AppliedConfigs);

        // Simulated Win32 hook failure shows warning and reverts toggle without crashing.
        hook2.FailNext = "SetWindowsHookEx failed (Win32 error 5).";
        reloaded.GamingModeEnabled = true;
        Assert.False(reloaded.GamingModeEnabled);
        Assert.False(reloaded.IsGamingModeHookActive);
        Assert.True(reloaded.HasGamingModeError);
        Assert.Equal(BannerKind.Warning, reloaded.BannerKind);

        reloaded.SetLanguageCommand.Execute("de");
        Assert.Contains("Aus", reloaded.GamingModeStatusText);

        reloaded.DisposeGamingMode();
        Assert.True(hook2.Disposed);
    }

    private MainViewModel CreateVm(IGamingModeHookService hook) =>
        new(
            new MockCommandTransport(),
            new DryRunCommandTransport(),
            createSettingsStore: () => new AppSettingsStore(_dir.FullName),
            gamingModeHook: hook);

    public void Dispose()
    {
        if (_dir.Exists)
            _dir.Delete(recursive: true);
    }

    private sealed class FakeGamingModeHook : IGamingModeHookService
    {
        public List<GamingModeConfig> AppliedConfigs { get; } = [];
        public string? FailNext { get; set; }
        public bool IsHookActive { get; private set; }
        public string? LastError { get; private set; }
        public bool Disposed { get; private set; }

        public GamingModeHookResult Apply(GamingModeConfig config)
        {
            AppliedConfigs.Add(config);
            if (!config.ShouldInstallHook)
            {
                IsHookActive = false;
                LastError = null;
                return new GamingModeHookResult(false, null);
            }

            if (FailNext is { } err)
            {
                IsHookActive = false;
                LastError = err;
                return new GamingModeHookResult(false, err);
            }

            IsHookActive = true;
            LastError = null;
            return new GamingModeHookResult(true, null);
        }

        public void Dispose()
        {
            Disposed = true;
            IsHookActive = false;
        }
    }
}
