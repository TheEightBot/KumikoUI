namespace KumikoUI.Maui;

/// <summary>An <see cref="ILongPressTimer"/> backed by a one-shot MAUI dispatcher timer, for the shared <see cref="KumikoLongPressTracker"/>.</summary>
internal sealed class MauiLongPressTimer : ILongPressTimer
{
    private readonly IDispatcher _dispatcher;
    private IDispatcherTimer? _timer;
    private Action? _tick;

    /// <summary>Creates the timer on <paramref name="dispatcher"/>; it is idle until <see cref="Start"/>.</summary>
    /// <param name="dispatcher">The grid's dispatcher.</param>
    internal MauiLongPressTimer(IDispatcher dispatcher) => _dispatcher = dispatcher;

    /// <inheritdoc/>
    public void Start(TimeSpan interval, Action tick)
    {
        if (_timer is null)
        {
            _timer = _dispatcher.CreateTimer();
            _timer.IsRepeating = false;
            _timer.Tick += OnTick;
        }

        _timer.Stop();
        _tick = tick;
        _timer.Interval = interval;
        _timer.Start();
    }

    /// <inheritdoc/>
    public void Stop()
    {
        _timer?.Stop();
        _tick = null;
    }

    private void OnTick(object? sender, EventArgs e)
    {
        var tick = _tick;
        _timer?.Stop();
        _tick = null;
        tick?.Invoke();
    }
}
