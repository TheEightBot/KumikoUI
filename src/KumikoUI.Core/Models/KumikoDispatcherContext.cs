namespace KumikoUI.Core.Models;

/// <summary>
/// A <see cref="SynchronizationContext"/> over a grid host's UI dispatcher (MAUI <c>IDispatcher</c>, Uno
/// <c>DispatcherQueue</c>), which the host gives its <see cref="KumikoSource"/> as
/// <see cref="KumikoSource.HostContext"/> so cross-thread updates reach the UI thread even when that thread has no
/// synchronization context of its own (#410).
/// </summary>
internal sealed class KumikoDispatcherContext : SynchronizationContext
{
    private readonly Func<Action, bool> _post;

    /// <param name="post">Queue an action on the UI thread; false when the dispatcher is gone.</param>
    public KumikoDispatcherContext(Func<Action, bool> post) => _post = post;

    /// <inheritdoc/>
    public override void Post(SendOrPostCallback d, object? state) => _post(() => d(state));

    /// <inheritdoc/>
    public override void Send(SendOrPostCallback d, object? state) => throw new NotSupportedException();

    /// <inheritdoc/>
    public override SynchronizationContext CreateCopy() => this;
}
