using Falchion.Protocol;

namespace Falchion.Hid;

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
