using KumikoUI.Core.Data;
using KumikoUI.Core.Models;

namespace KumikoUI.Core.Tests.Virtualization;

/// <summary>A row of the fake table.</summary>
public sealed record VirtualRow(int Id, string Name);

/// <summary>
/// A table of any size that makes its rows when asked: at once (<see cref="Immediate"/>), or when the test completes the
/// recorded call.
/// </summary>
public sealed class FakeVirtualSource(int count) : IKumikoVirtualSource
{
    public int Count { get; set; } = count;
    public bool Immediate { get; set; } = true;
    public Func<int, object?> Item { get; set; } = static i => new VirtualRow(i, "Row " + i);
    public List<(KumikoQuery Query, CancellationToken Token, TaskCompletionSource<int> Completion)> Counts { get; } = new();
    public List<Range> Ranges { get; } = new();

    public IEnumerable<int> Starts => Ranges.Select(r => r.Start);

    public Task<int> GetCountAsync(KumikoQuery query, CancellationToken cancellationToken)
    {
        var completion = new TaskCompletionSource<int>();
        Counts.Add((query, cancellationToken, completion));
        if (Immediate) completion.SetResult(Count);
        return completion.Task;
    }

    public Task<IReadOnlyList<object>> GetRangeAsync(int start, int count, KumikoQuery query, CancellationToken cancellationToken)
    {
        var range = new Range(this, start, count, query, cancellationToken);
        Ranges.Add(range);
        if (Immediate) range.Return();
        return range.Completion.Task;
    }

    public sealed class Range(FakeVirtualSource owner, int start, int count, KumikoQuery query, CancellationToken token)
    {
        public int Start { get; } = start;
        public int Count { get; } = count;
        public KumikoQuery Query { get; } = query;
        public CancellationToken Token { get; } = token;
        public TaskCompletionSource<IReadOnlyList<object>> Completion { get; } = new();

        public void Return() => Completion.SetResult(
            Enumerable.Range(Start, Math.Max(0, Math.Min(Count, owner.Count - Start))).Select(i => owner.Item(i)!).ToArray());

        public void Fail(string message = "offline") => Completion.SetException(new InvalidOperationException(message));
    }
}
