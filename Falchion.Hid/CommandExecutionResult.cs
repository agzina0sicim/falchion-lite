using Falchion.Protocol;

namespace Falchion.Hid;

public sealed record CommandExecutionResult(
    VerifiedCommand Command,
    bool IsDryRun,
    bool CommitSent,
    bool EchoMatched,
    bool CommitEchoMatched,
    byte[]? Response65,
    byte[]? CommitResponse65,
    string TimestampUtc,
    string? Error = null,
    long? EchoElapsedMs = null,
    long? CommitElapsedMs = null)
{
    public bool Succeeded => Error is null && EchoMatched && (!CommitSent || CommitEchoMatched);
}
