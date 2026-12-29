using Falchion.App.Models;
using Falchion.App.Services;

namespace Falchion.Tests;

public sealed class StartupArgumentsTests
{
    [Theory]
    [InlineData(null, AppSection.Keys, false, false)]
    [InlineData(new string[0], AppSection.Keys, false, false)]
    [InlineData(new[] { "--tray" }, AppSection.Keys, true, false)]
    [InlineData(new[] { "--TRAY" }, AppSection.Keys, true, false)]
    [InlineData(new[] { "--smoke-tab", "3" }, AppSection.Power, false, false)]
    [InlineData(new[] { "--smoke-tab", "3", "--tray" }, AppSection.Power, true, false)]
    [InlineData(new[] { "--tray", "--smoke-tray" }, AppSection.Keys, true, true)]
    [InlineData(new[] { "--smoke-tab", "99", "--unknown" }, AppSection.Keys, false, false)]
    [InlineData(new[] { "--smoke-tab" }, AppSection.Keys, false, false)]
    [InlineData(new[] { "--smoke-tab", "abc", "--tray" }, AppSection.Keys, true, false)]
    public void ParsesStartupArgumentsAccurately(
        string[]? args,
        AppSection expectedSection,
        bool expectedTray,
        bool expectedSmokeTray)
    {
        var result = StartupArguments.Parse(args);

        Assert.Equal(expectedSection, result.InitialSection);
        Assert.Equal(expectedTray, result.StartInTray);
        Assert.Equal(expectedSmokeTray, result.SmokeTray);
    }

    [Fact]
    public void SingleInstanceGuardBlocksSecondInstanceAndSignalsActivate()
    {
        var suffix = Guid.NewGuid().ToString("N");
        var mutexName = $@"Local\Falchion-Lite.Test.{suffix}.Mutex";
        var activateName = $@"Local\Falchion-Lite.Test.{suffix}.Activate";
        var shutdownName = $@"Local\Falchion-Lite.Test.{suffix}.Shutdown";

        using var primary = SingleInstanceGuard.TryAcquire(mutexName, activateName, shutdownName);
        Assert.True(primary.IsPrimaryInstance);

        var activated = new ManualResetEventSlim(false);
        var shutdown = new ManualResetEventSlim(false);
        primary.StartListening(activated.Set, shutdown.Set);

        // Named Win32 mutexes are re-entrant on the owning thread; simulate a second process on a separate thread.
        bool? secondaryIsPrimary = null;
        var thread = new Thread(() =>
        {
            using var secondary = SingleInstanceGuard.TryAcquire(mutexName, activateName, shutdownName);
            secondaryIsPrimary = secondary.IsPrimaryInstance;
        });
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(5)));
        Assert.False(secondaryIsPrimary);

        Assert.True(SingleInstanceGuard.SignalActivate(activateName));
        Assert.True(activated.Wait(TimeSpan.FromSeconds(2)));
        Assert.False(shutdown.IsSet);

        Assert.True(SingleInstanceGuard.SignalShutdown(shutdownName));
        Assert.True(shutdown.Wait(TimeSpan.FromSeconds(2)));
    }
}
