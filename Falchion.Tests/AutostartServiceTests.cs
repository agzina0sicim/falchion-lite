using System.Security;
using Falchion.App.Models;
using Falchion.App.Services;
using Falchion.App.ViewModels;
using Falchion.Hid;

namespace Falchion.Tests;

public sealed class AutostartServiceTests
{
    private const string InstalledExe = @"C:\Users\Test User\AppData\Local\Programs\Falchion Lite\Falchion.App.exe";
    private const string OldExe = @"D:\Portable\Falchion.App.exe";

    [Fact]
    public void ParseCommandLineHandlesQuotedUnquotedAndMissingTrayArg()
    {
        var quoted = WindowsAutostartService.ParseCommandLine($"\"{InstalledExe}\" --tray");
        Assert.Equal(InstalledExe, quoted.ExecutablePath);
        Assert.True(quoted.HasTrayArgument);

        var quotedUpper = WindowsAutostartService.ParseCommandLine($"\"{InstalledExe}\" --TRAY");
        Assert.Equal(InstalledExe, quotedUpper.ExecutablePath);
        Assert.True(quotedUpper.HasTrayArgument);

        var quotedNoTray = WindowsAutostartService.ParseCommandLine($"\"{InstalledExe}\"");
        Assert.Equal(InstalledExe, quotedNoTray.ExecutablePath);
        Assert.False(quotedNoTray.HasTrayArgument);

        var unquoted = WindowsAutostartService.ParseCommandLine($"{OldExe} --tray");
        Assert.Equal(OldExe, unquoted.ExecutablePath);
        Assert.True(unquoted.HasTrayArgument);

        var malformed = WindowsAutostartService.ParseCommandLine("\"C:\\Unclosed\\Falchion.App.exe --tray");
        Assert.Null(malformed.ExecutablePath);
        Assert.False(malformed.HasTrayArgument);
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData(new byte[0], true)]
    [InlineData(new byte[] { 0x02, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00 }, true)]
    [InlineData(new byte[] { 0x06, 0x00, 0x00, 0x00, 0x11, 0x22, 0x33, 0x44, 0x55, 0x66, 0x77, 0x88 }, true)]
    [InlineData(new byte[] { 0x03, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00 }, false)]
    [InlineData(new byte[] { 0x07, 0x00, 0x00, 0x00, 0xAA, 0xBB, 0xCC, 0xDD, 0xEE, 0xFF, 0x00, 0x01 }, false)]
    [InlineData(new byte[] { 0x01, 0x00, 0x00, 0x00 }, false)]
    public void IsApprovedEnabledEvaluatesTaskManagerBytes(byte[]? data, bool expected)
    {
        Assert.Equal(expected, WindowsAutostartService.IsApprovedEnabled(data));
    }

    [Fact]
    public void EnableAndDisableKeepRunAndStartupApprovedSynchronized()
    {
        var registry = new FakeAutostartRegistry
        {
            StartupApprovedValue = [0x03, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00]
        };
        var service = CreateService(registry, InstalledExe, [InstalledExe]);

        var initial = service.GetStatus();
        Assert.False(initial.IsActive);
        Assert.Equal(AutostartState.Disabled, initial.State);

        var enabled = service.SetEnabled(true);
        Assert.True(enabled.Succeeded);
        Assert.True(enabled.Status.IsActive);
        Assert.Equal(AutostartState.Enabled, enabled.Status.State);
        Assert.Equal($"\"{InstalledExe}\" --tray", registry.RunValue);
        Assert.Null(registry.StartupApprovedValue);

        registry.StartupApprovedValue = [0x03, 0x00, 0x00, 0x00, 0x10, 0x20, 0x30, 0x40, 0x50, 0x60, 0x70, 0x80];
        var disabledInTm = service.GetStatus();
        Assert.False(disabledInTm.IsActive);
        Assert.Equal(AutostartState.DisabledInTaskManager, disabledInTm.State);

        var reenabled = service.SetEnabled(true);
        Assert.True(reenabled.Succeeded);
        Assert.True(reenabled.Status.IsActive);
        Assert.Equal(AutostartState.Enabled, reenabled.Status.State);
        Assert.Null(registry.StartupApprovedValue);

        var disabled = service.SetEnabled(false);
        Assert.True(disabled.Succeeded);
        Assert.False(disabled.Status.IsActive);
        Assert.Equal(AutostartState.Disabled, disabled.Status.State);
        Assert.Null(registry.RunValue);
        Assert.Null(registry.StartupApprovedValue);
    }

    [Theory]
    [InlineData(@"C:\Program Files\dotnet\dotnet.exe")]
    [InlineData(@"C:\Dev\Falchion-Lite\Falchion.Tests\bin\Release\net8.0\testhost.exe")]
    [InlineData(@"C:\Program Files\Microsoft Visual Studio\devenv.exe")]
    [InlineData(@"C:\Dev\Falchion-Lite\Falchion.App.dll")]
    public void DevAndHostProcessesCannotBeRegisteredForAutostart(string hostPath)
    {
        var registry = new FakeAutostartRegistry();
        var service = CreateService(registry, hostPath, [hostPath]);

        var status = service.GetStatus();
        Assert.False(status.IsActive);
        Assert.Equal(AutostartState.UnsupportedHost, status.State);

        var result = service.SetEnabled(true);
        Assert.False(result.Succeeded);
        Assert.Null(registry.RunValue);
    }

    [Fact]
    public void DevHostCanStillDisableAnExistingEntry()
    {
        var registry = new FakeAutostartRegistry
        {
            RunValue = $"\"{InstalledExe}\" --tray"
        };
        var service = CreateService(registry, @"C:\Program Files\dotnet\dotnet.exe", [InstalledExe]);

        var status = service.GetStatus();
        Assert.True(status.IsActive);
        Assert.Equal(AutostartState.Enabled, status.State);

        var result = service.SetEnabled(false);
        Assert.True(result.Succeeded);
        Assert.Null(registry.RunValue);
    }

    [Fact]
    public void DetectsMovedExecutableAndMissingTrayArgument()
    {
        var registry = new FakeAutostartRegistry
        {
            RunValue = $"\"{OldExe}\" --tray"
        };
        var movedMissing = CreateService(registry, InstalledExe, [InstalledExe]);
        var missingStatus = movedMissing.GetStatus();
        Assert.True(missingStatus.IsActive);
        Assert.Equal(AutostartState.StalePath, missingStatus.State);
        Assert.True(missingStatus.NeedsPathRepair);

        var movedOtherExists = CreateService(registry, InstalledExe, [InstalledExe, OldExe]);
        var otherStatus = movedOtherExists.GetStatus();
        Assert.True(otherStatus.IsActive);
        Assert.Equal(AutostartState.StalePath, otherStatus.State);
        Assert.True(otherStatus.NeedsPathRepair);

        registry.RunValue = $"\"{InstalledExe}\"";
        var noTrayStatus = movedOtherExists.GetStatus();
        Assert.True(noTrayStatus.IsActive);
        Assert.Equal(AutostartState.MissingTrayArgument, noTrayStatus.State);
        Assert.True(noTrayStatus.NeedsPathRepair);

        var repaired = movedOtherExists.SetEnabled(true);
        Assert.True(repaired.Succeeded);
        Assert.Equal(AutostartState.Enabled, repaired.Status.State);
        Assert.False(repaired.Status.NeedsPathRepair);
        Assert.Equal($"\"{InstalledExe}\" --tray", registry.RunValue);
    }

    [Fact]
    public void RegistryErrorsFailGracefullyWithoutThrowing()
    {
        var registry = new FakeAutostartRegistry
        {
            ReadException = new SecurityException("Denied"),
            WriteException = new UnauthorizedAccessException("Read-only"),
            DeleteException = new IOException("Registry unavailable")
        };
        var service = CreateService(registry, InstalledExe, [InstalledExe]);

        var readStatus = service.GetStatus();
        Assert.False(readStatus.IsActive);
        Assert.Equal(AutostartState.Unavailable, readStatus.State);
        Assert.NotNull(readStatus.ErrorMessage);

        var enableResult = service.SetEnabled(true);
        Assert.False(enableResult.Succeeded);
        Assert.NotNull(enableResult.ErrorMessage);

        var disableResult = service.SetEnabled(false);
        Assert.False(disableResult.Succeeded);
        Assert.NotNull(disableResult.ErrorMessage);
    }

    [Fact]
    public void ViewModelSyncsWithAutostartServiceAndRevertsOnFailure()
    {
        var fake = new FakeAutostartService(new AutostartStatus(false, AutostartState.Disabled));
        var wired = new MockCommandTransport();
        var vm = new MainViewModel(wired, new DryRunCommandTransport(), autostartService: fake);

        Assert.False(vm.StartWithWindows);
        Assert.Empty(fake.SetCalls);
        Assert.Empty(wired.History);

        // Fail enable -> toggle reverts cleanly without recursive SetEnabled call.
        fake.NextFailureMessage = "Registry access denied.";
        vm.StartWithWindows = true;
        Assert.False(vm.StartWithWindows);
        Assert.Equal([true], fake.SetCalls);
        Assert.Equal(BannerKind.Warning, vm.BannerKind);
        Assert.True(vm.HasAutostartHint);
        Assert.True(vm.IsAutostartWarning);

        // Succeed enable.
        fake.NextFailureMessage = null;
        vm.StartWithWindows = true;
        Assert.True(vm.StartWithWindows);
        Assert.Equal([true, true], fake.SetCalls);
        Assert.False(vm.HasAutostartHint);

        // Simulate external Task Manager disable -> picked up when navigating to Power tab.
        fake.Status = new AutostartStatus(false, AutostartState.DisabledInTaskManager,
            ErrorMessage: "Disabled in Windows Task Manager.");
        vm.NavigateCommand.Execute(AppSection.Power);
        Assert.False(vm.StartWithWindows);
        Assert.True(vm.HasAutostartHint);
        Assert.True(vm.IsAutostartWarning);
        Assert.Equal([true, true], fake.SetCalls);

        // Simulate stale path -> RepairAutostart fixes it.
        fake.Status = new AutostartStatus(true, AutostartState.StalePath,
            RegisteredExecutablePath: OldExe, CurrentExecutablePath: InstalledExe);
        vm.RefreshAutostartStatus();
        Assert.True(vm.StartWithWindows);
        Assert.True(vm.CanRepairAutostart);
        Assert.Equal("Outdated autostart path", vm.AutostartHintText);
        Assert.Equal(OldExe, vm.AutostartHintToolTip);

        vm.RepairAutostartCommand.Execute(null);
        Assert.True(vm.StartWithWindows);
        Assert.False(vm.CanRepairAutostart);
        Assert.Equal(BannerKind.Success, vm.BannerKind);
        Assert.Equal([true, true, true], fake.SetCalls);
    }

    private static WindowsAutostartService CreateService(
        FakeAutostartRegistry registry,
        string currentExe,
        IEnumerable<string> existingFiles)
    {
        var fileSet = new HashSet<string>(existingFiles, StringComparer.OrdinalIgnoreCase);
        return new WindowsAutostartService(
            registry,
            () => currentExe,
            fileSet.Contains,
            () => true);
    }

    private sealed class FakeAutostartRegistry : IAutostartRegistry
    {
        public string? RunValue { get; set; }
        public byte[]? StartupApprovedValue { get; set; }
        public Exception? ReadException { get; set; }
        public Exception? WriteException { get; set; }
        public Exception? DeleteException { get; set; }

        public string? ReadRunValue(string valueName)
        {
            if (ReadException is not null)
                throw ReadException;
            return RunValue;
        }

        public byte[]? ReadStartupApprovedValue(string valueName)
        {
            if (ReadException is not null)
                throw ReadException;
            return StartupApprovedValue;
        }

        public void WriteRunValue(string valueName, string commandLine)
        {
            if (WriteException is not null)
                throw WriteException;
            RunValue = commandLine;
        }

        public void DeleteRunValue(string valueName)
        {
            if (DeleteException is not null)
                throw DeleteException;
            RunValue = null;
        }

        public void DeleteStartupApprovedValue(string valueName)
        {
            if (DeleteException is not null)
                throw DeleteException;
            StartupApprovedValue = null;
        }
    }

    private sealed class FakeAutostartService(AutostartStatus initialStatus) : IAutostartService
    {
        public AutostartStatus Status { get; set; } = initialStatus;
        public string? NextFailureMessage { get; set; }
        public List<bool> SetCalls { get; } = [];

        public AutostartStatus GetStatus() => Status;

        public AutostartChangeResult SetEnabled(bool enabled)
        {
            SetCalls.Add(enabled);
            if (NextFailureMessage is { } error)
                return new AutostartChangeResult(false, Status, error);

            Status = enabled
                ? new AutostartStatus(true, AutostartState.Enabled, $"\"{InstalledExe}\" --tray", InstalledExe, InstalledExe)
                : new AutostartStatus(false, AutostartState.Disabled, CurrentExecutablePath: InstalledExe);
            return new AutostartChangeResult(true, Status);
        }
    }
}
