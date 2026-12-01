using KumikoUI.Hosting;

namespace KumikoUI.Uno.Input;

/// <summary>An <see cref="ILongPressTimer"/> backed by a WinUI <see cref="Microsoft.UI.Xaml.DispatcherTimer"/>.</summary>
internal sealed class DispatcherLongPressTimer : ILongPressTimer
{
    private readonly Microsoft.UI.Xaml.DispatcherTimer _timer = new();
    private Action? _tick;

    /// <summary>Creates the timer; it is idle until <see cref="Start"/>.</summary>
    internal DispatcherLongPressTimer() => _timer.Tick += OnTick;

    /// <inheritdoc />
    public void Start(TimeSpan interval, Action tick)
    {
        _timer.Stop();
        _tick = tick;
        _timer.Interval = interval;
        _timer.Start();
    }

    /// <inheritdoc />
    public void Stop()
    {
        _timer.Stop();
        _tick = null;
    }

    private void OnTick(object? sender, object e)
    {
        var tick = _tick;
        _timer.Stop();
        _tick = null;
        tick?.Invoke();
    }
}
