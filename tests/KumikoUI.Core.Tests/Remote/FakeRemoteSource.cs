using KumikoUI.Core.Data;

namespace KumikoUI.Core.Tests.Remote;

/// <summary>An order row a fake server returns.</summary>
public sealed class Order(int id, string region, decimal amount)
{
    public int Id { get; } = id;
    public string Region { get; set; } = region;
    public decimal Amount { get; set; } = amount;
    public override string ToString() => $"#{Id}";
}

/// <summary>
/// A remote source whose requests the test completes by hand (latency), so it can check what is in flight, complete
/// requests out of order, fail them, and see their cancellation.
/// </summary>
public sealed class FakeRemoteSource(KumikoRemoteCapabilities capabilities) : IKumikoRemoteSource
{
    public KumikoRemoteCapabilities Capabilities { get; set; } = capabilities;

    public List<Call> Calls { get; } = new();

    public Call Last => Calls[^1];

    public Task<KumikoRemoteResult> QueryAsync(KumikoRemoteRequest request, CancellationToken cancellationToken)
    {
        var call = new Call(request, cancellationToken);
        Calls.Add(call);
        return call.Completion.Task;
    }

    public sealed class Call(KumikoRemoteRequest request, CancellationToken token)
    {
        public KumikoRemoteRequest Request { get; } = request;
        public CancellationToken Token { get; } = token;
        public TaskCompletionSource<KumikoRemoteResult> Completion { get; } = new();

        public void Return(IReadOnlyList<object> items, int? total = null, IReadOnlyDictionary<string, object?>? summaries = null) =>
            Completion.SetResult(new KumikoRemoteResult { Items = items, TotalCount = total, Summaries = summaries });

        public void ReturnGroups(params KumikoRemoteGroup[] groups) =>
            Completion.SetResult(new KumikoRemoteResult { Groups = groups });

        public void Fail(Exception error) => Completion.SetException(error);
    }
}
