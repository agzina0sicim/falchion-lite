using Falchion.Protocol;

namespace Falchion.Hid;

public interface IHidTransport
{
    int? ProductId { get; }
    byte[] Query(StatusQuery query);
}

public sealed class MockHidTransport(params byte[][] responses) : IHidTransport
{
    private readonly Queue<byte[]> _responses = new(responses.Select(r => r.ToArray()));
    private readonly List<byte[]> _requests = [];

    public int? ProductId { get; init; }
    public IReadOnlyList<byte[]> Requests => _requests;

    public byte[] Query(StatusQuery query)
    {
        _requests.Add(query.CreateReport());
        return _responses.TryDequeue(out var report)
            ? report
            : throw new TimeoutException("No more simulated responses available.");
    }
}
