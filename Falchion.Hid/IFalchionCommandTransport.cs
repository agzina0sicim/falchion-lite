using Falchion.Protocol;

namespace Falchion.Hid;

public readonly record struct TimedQueryResult(byte[] Response, long ElapsedMs);

public interface ITimedStatusQueryTransport
{
    TimedQueryResult QueryWithTiming(StatusQuery query);
}

public sealed record DirectLedExecutionResult(
    bool IsDryRun,
    bool AckMatched,
    byte[]? AckReport65,
    long? ElapsedMs,
    string TimestampUtc,
    string? Error = null)
{
    public bool Succeeded => AckMatched && string.IsNullOrEmpty(Error);
}

public interface IDirectLedTransport
{
    DirectLedExecutionResult SendDirectLedFrame(DirectLedFrame frame);
}

public interface IFalchionCommandTransport
{
    string TransportName { get; }
    bool SupportsWrites { get; }
    bool IsSimulated { get; }
    int? ProductId { get; }
    HidCollection? LastDevice { get; }
    byte[] Query(StatusQuery query);
    CommandExecutionResult Execute(VerifiedCommand command, bool? commit = null);
}
