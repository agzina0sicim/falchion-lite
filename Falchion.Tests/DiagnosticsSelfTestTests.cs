using Falchion.App.Models;
using Falchion.App.Services;
using Falchion.App.ViewModels;
using Falchion.Hid;
using Falchion.Protocol;

namespace Falchion.Tests;

public sealed class DiagnosticsSelfTestTests
{
    private static byte[] ValidWiredFirmware() =>
        Convert.FromHexString("0012000000029232000600010001".PadRight(130, '0'));

    private static byte[] ValidWiredBattery() =>
        Convert.FromHexString("0012010000000A020101026406".PadRight(130, '0'));

    [Fact]
    public void StageAReadOnlyPassesOnMockAndDryRunWithoutWriting()
    {
        var mock = new MockCommandTransport();
        var wireless = new StubTransport(FalchionDevice.Wireless) { Missing = true };
        var report = DiagnosticsSelfTestService.RunStageAReadOnly(mock, wireless, preferWireless: false);

        Assert.True(report.OverallPassed);
        Assert.False(report.HasWirelessCaveat);
        Assert.Equal(2, report.Steps.Count);
        Assert.All(report.Steps, s =>
        {
            Assert.True(s.Passed);
            Assert.NotNull(s.ElapsedMs);
        });
        Assert.Empty(mock.History);

        var dryRun = new DryRunCommandTransport();
        var dryReport = DiagnosticsSelfTestService.RunStageAReadOnly(dryRun, wireless, preferWireless: false);
        Assert.True(dryReport.OverallPassed);
        Assert.Empty(dryRun.History);
    }

    [Fact]
    public void StageAHandlesWirelessCaveatsAndUsesTimedInterface()
    {
        var wired = new StubTransport(FalchionDevice.Wired) { Missing = true };
        var wireless = new TimedStubTransport(FalchionDevice.Wireless, elapsedMs: 17)
        {
            FirmwareReply = ValidWiredFirmware(),
            BatteryReply = ValidWiredBattery()
        };

        var report = DiagnosticsSelfTestService.RunStageAReadOnly(wired, wireless, preferWireless: false);
        Assert.True(report.OverallPassed);
        Assert.True(report.HasWirelessCaveat);
        Assert.Equal(FalchionDevice.Wireless, report.ProductId);
        Assert.All(report.Steps, s => Assert.Equal(17, s.ElapsedMs));
        Assert.Contains("2.4 GHz", report.Steps[0].Detail);
        Assert.Contains("2.4 GHz", report.Steps[1].Detail);
        Assert.Equal(0, wireless.ExecuteCalls);
    }

    [Theory]
    [InlineData("timeout")]
    [InlineData("short_length")]
    [InlineData("bad_header")]
    public void StageAReportsTimeoutInvalidLengthAndWrongHeader(string mode)
    {
        var wired = new StubTransport(FalchionDevice.Wired)
        {
            QueryException = mode == "timeout" ? new TimeoutException("Timed out.") : null,
            FirmwareReply = mode switch
            {
                "short_length" => ValidWiredFirmware()[..64],
                "bad_header" => ValidWiredBattery(),
                _ => ValidWiredFirmware()
            },
            BatteryReply = ValidWiredBattery()
        };
        var wireless = new StubTransport(FalchionDevice.Wireless) { Missing = true };

        var report = DiagnosticsSelfTestService.RunStageAReadOnly(wired, wireless, preferWireless: false);
        Assert.False(report.OverallPassed);
        Assert.False(report.Steps[0].Passed);
        Assert.NotEmpty(report.Steps[0].Error ?? string.Empty);
    }

    [Fact]
    public void StageBSucceedsOnWiredMockAndNeverCommitsTwice()
    {
        var mock = new MockCommandTransport();
        var report = DiagnosticsSelfTestService.RunStageBCommitEcho(mock, isWiredConnected: true);

        Assert.True(report.OverallPassed);
        Assert.Equal(2, report.Steps.Count);
        var exec = Assert.Single(mock.History);
        Assert.Equal("Commit", exec.Command.Name);
        Assert.False(exec.CommitSent);
        Assert.Contains("70–75 ms", report.Steps[1].Detail);
    }

    [Fact]
    public void StageBRefusesWirelessDryRunDisconnectedAndFirmwareFailure()
    {
        // Wireless 0B05:193E must NEVER receive 50 55 even if SupportsWrites were true.
        var fakeWireless = new StubTransport(FalchionDevice.Wireless, forceSupportsWrites: true);
        var wirelessRes = DiagnosticsSelfTestService.RunStageBCommitEcho(fakeWireless, isWiredConnected: true);
        Assert.False(wirelessRes.OverallPassed);
        Assert.Equal(0, fakeWireless.ExecuteCalls);

        var dryRun = new DryRunCommandTransport();
        var dryRes = DiagnosticsSelfTestService.RunStageBCommitEcho(dryRun, isWiredConnected: true);
        Assert.False(dryRes.OverallPassed);
        Assert.Empty(dryRun.History);

        var mock = new MockCommandTransport();
        var discRes = DiagnosticsSelfTestService.RunStageBCommitEcho(mock, isWiredConnected: false);
        Assert.False(discRes.OverallPassed);
        Assert.Empty(mock.History);

        var fwFail = new StubTransport(FalchionDevice.Wired)
        {
            QueryException = new IOException("Device disconnected.")
        };
        var fwRes = DiagnosticsSelfTestService.RunStageBCommitEcho(fwFail, isWiredConnected: true);
        Assert.False(fwRes.OverallPassed);
        Assert.Equal(0, fwFail.ExecuteCalls);
    }

    [Theory]
    [InlineData("mismatch")]
    [InlineData("truncated")]
    [InlineData("exception")]
    public void StageBDetectsBadEchoAndTransportErrors(string mode)
    {
        var transport = new StubTransport(FalchionDevice.Wired)
        {
            FirmwareReply = ValidWiredFirmware(),
            ExecuteFactory = cmd =>
            {
                if (mode == "exception")
                    throw new TimeoutException("Echo timeout.");

                var bad = cmd.CopyReport65();
                if (mode == "mismatch")
                    bad[2] = 0xAA;
                if (mode == "truncated")
                    bad = bad[..64];

                return new CommandExecutionResult(
                    cmd, false, false, mode != "mismatch", false, bad, null,
                    DateTimeOffset.UtcNow.ToString("O"), null, 72, null);
            }
        };

        var report = DiagnosticsSelfTestService.RunStageBCommitEcho(transport, isWiredConnected: true);
        Assert.False(report.OverallPassed);
        Assert.False(report.Steps[1].Passed);
        Assert.NotEmpty(report.Steps[1].Error ?? string.Empty);
    }

    [Fact]
    public async Task ViewModelRequiresConfirmationNeverRunsAutomaticallyAndIncludesResultInReport()
    {
        var wired = new MockCommandTransport();
        var wireless = new StubTransport(FalchionDevice.Wireless) { Missing = true };
        var vm = new MainViewModel(wired, wireless);

        Assert.False(vm.HasSelfTestResult);
        Assert.False(vm.SelfTestFailed);
        Assert.Empty(wired.History);
        Assert.Contains("(not run)", vm.BuildDiagnosticsReportText());

        // Stage A runs read-only and logs entries.
        await vm.RunStageASelfTestCommand.ExecuteAsync(null);
        Assert.True(vm.HasSelfTestResult);
        Assert.True(vm.SelfTestOverallPassed);
        Assert.False(vm.SelfTestFailed);
        Assert.Equal(2, vm.LogCount);
        Assert.Empty(wired.History);

        // Request/cancel Stage B must never send 50 55.
        vm.RequestStageBSelfTestCommand.Execute(null);
        Assert.True(vm.IsStageBConfirmVisible);
        vm.CancelStageBSelfTestCommand.Execute(null);
        Assert.False(vm.IsStageBConfirmVisible);
        Assert.Empty(wired.History);

        // Confirm Stage B sends exactly one 50 55 commit frame and appends to diagnostics report.
        vm.RequestStageBSelfTestCommand.Execute(null);
        await vm.ConfirmStageBSelfTestCommand.ExecuteAsync(null);
        Assert.False(vm.IsStageBConfirmVisible);
        Assert.Single(wired.History);
        Assert.True(vm.SelfTestOverallPassed);
        Assert.Equal(4, vm.LogCount);

        var textReport = vm.BuildDiagnosticsReportText();
        Assert.Contains("--- Last Self-Test ---", textReport);
        Assert.Contains("50 55 Commit Echo", textReport);
        Assert.Contains("PASS", textReport);
    }

    private class StubTransport(int pid, bool forceSupportsWrites = false) : IFalchionCommandTransport
    {
        public bool Missing { get; set; }
        public Exception? QueryException { get; set; }
        public byte[] FirmwareReply { get; set; } = ValidWiredFirmware();
        public byte[] BatteryReply { get; set; } = ValidWiredBattery();
        public Func<VerifiedCommand, CommandExecutionResult>? ExecuteFactory { get; set; }
        public int ExecuteCalls { get; private set; }

        public string TransportName => "Stub";
        public bool SupportsWrites => forceSupportsWrites || pid == FalchionDevice.Wired;
        public bool IsSimulated => true;
        public int? ProductId => Missing ? null : pid;
        public HidCollection? LastDevice => null;

        public byte[] Query(StatusQuery query)
        {
            if (Missing)
                throw new IOException("No matching Falchion collection (MI_01, FF00, 65/65).");
            if (QueryException is not null)
                throw QueryException;
            return query == StatusQuery.Firmware ? FirmwareReply.ToArray() : BatteryReply.ToArray();
        }

        public CommandExecutionResult Execute(VerifiedCommand command, bool? commit = null)
        {
            ExecuteCalls++;
            if (ExecuteFactory is not null)
                return ExecuteFactory(command);
            var report = command.CopyReport65();
            return new CommandExecutionResult(command, false, false, true, false, report, null,
                DateTimeOffset.UtcNow.ToString("O"), null, 71, null);
        }
    }

    private sealed class TimedStubTransport(int pid, long elapsedMs)
        : StubTransport(pid), ITimedStatusQueryTransport
    {
        public TimedQueryResult QueryWithTiming(StatusQuery query) =>
            new(Query(query), elapsedMs);
    }
}
