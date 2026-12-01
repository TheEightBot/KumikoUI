namespace KumikoUI.Core.Models;

/// <summary>
/// Provides data for the hosts' <c>LayoutStateError</c> event: a failure of the automatic layout save and restore
/// that was caught instead of being thrown into the UI loop (#411).
/// </summary>
public sealed class KumikoLayoutStateErrorEventArgs : EventArgs
{
    /// <summary>Initializes a new instance of the <see cref="KumikoLayoutStateErrorEventArgs"/> class.</summary>
    /// <param name="operation">The step that failed.</param>
    /// <param name="key">The <c>LayoutStateKey</c> in use.</param>
    /// <param name="exception">What went wrong.</param>
    public KumikoLayoutStateErrorEventArgs(KumikoLayoutStateOperation operation, string key, Exception exception)
    {
        Operation = operation;
        Key = key;
        Exception = exception;
    }

    /// <summary>The step that failed.</summary>
    public KumikoLayoutStateOperation Operation { get; }

    /// <summary>The <c>LayoutStateKey</c> the step used.</summary>
    public string Key { get; }

    /// <summary>What went wrong, for example the <see cref="System.Text.Json.JsonException"/> of a corrupt saved layout.</summary>
    public Exception Exception { get; }
}
