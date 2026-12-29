using Falchion.Protocol;

namespace Falchion.Hid;

/// <summary>
/// Read-only safety wrapper that logs every <see cref="VerifiedCommand"/> without ever sending write packets to hardware.
/// When constructed with an inner <see cref="IHidTransport"/> (e.g. HidSharpTransport), battery/firmware queries stay live.
/// </summary>
public sealed class DryRunCommandTransport(IHidTransport? readTransport = null)
    : IFalchionCommandTransport, IDirectLedTransport
{
    private readonly object _gate = new();
    private readonly List<CommandExecutionResult> _history = [];
    private readonly MockCommandTransport? _offlineFallback = readTransport is null ? new MockCommandTransport() : null;

    public string TransportName => readTransport is null
        ? "Dry-Run (offline, no hardware writes)"
        : "Dry-Run (live reads, no hardware writes)";

    public bool SupportsWrites => false;
    public bool IsSimulated => readTransport is null;
    public int? ProductId => readTransport is not null ? readTransport.ProductId : _offlineFallback!.ProductId;
    public HidCollection? LastDevice => readTransport switch
    {
        HidSharpTransport hs => hs.LastDevice,
        null => _offlineFallback!.LastDevice,
        _ => null
    };

    public IReadOnlyList<CommandExecutionResult> History
    {
        get
        {
            lock (_gate)
                return _history.ToArray();
        }
    }

    public void ClearHistory()
    {
        lock (_gate)
            _history.Clear();
    }

    public byte[] Query(StatusQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        return readTransport is not null ? readTransport.Query(query) : _offlineFallback!.Query(query);
    }

    public CommandExecutionResult Execute(VerifiedCommand command, bool? commit = null)
    {
        ArgumentNullException.ThrowIfNull(command);
        var shouldCommit = commit ?? command.RequiresCommit;
        var result = new CommandExecutionResult(
            command,
            IsDryRun: true,
            CommitSent: shouldCommit,
            EchoMatched: true,
            CommitEchoMatched: shouldCommit,
            Response65: command.CopyReport65(),
            CommitResponse65: shouldCommit ? VerifiedCommands.Commit() : null,
            TimestampUtc: DateTimeOffset.UtcNow.ToString("O"));

        lock (_gate)
            _history.Add(result);
        return result;
    }

    public DirectLedExecutionResult SendDirectLedFrame(DirectLedFrame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        var ack = new byte[StatusQuery.ReportSize];
        ack[1] = 0xC0;
        ack[2] = 0x82;
        ack[3] = 0x90;
        return new DirectLedExecutionResult(
            IsDryRun: true,
            AckMatched: true,
            AckReport65: ack,
            ElapsedMs: 0,
            TimestampUtc: DateTimeOffset.UtcNow.ToString("O"));
    }
}
