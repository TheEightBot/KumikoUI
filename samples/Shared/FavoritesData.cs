using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using KumikoUI.Core.Data;
using KumikoUI.Core.Models;

namespace SampleApp.Shared;

/// <summary>A row of the Favorites page (#356).</summary>
[KumikoGridItem]
public sealed class Quote
{
    /// <summary>The symbol.</summary>
    public string Symbol { get; init; } = "";

    /// <summary>The sector.</summary>
    public string Sector { get; init; } = "";

    /// <summary>The price.</summary>
    public decimal Price { get; init; }

    /// <summary>The change since yesterday, in percent.</summary>
    public double Change { get; init; }
}

/// <summary>
/// The view model of the Favorites page: 100,000 rows, the two lists the grid pins at the top and bottom, and a rule that
/// pins every row with a large change. The grid follows the lists and writes to them when a pinned row is dragged.
/// </summary>
public sealed class FavoritesViewModel : INotifyPropertyChanged
{
    private Quote? _selectedQuote;
    private bool _pinBigMoves;

    /// <summary>Creates the rows, with two favorites to start with.</summary>
    public FavoritesViewModel()
    {
        string[] sectors = { "Energy", "Health", "Software", "Retail", "Transport" };
        var random = new Random(356);
        Quotes = Enumerable.Range(0, 100_000).Select(i => new Quote
        {
            Symbol = $"KUM{i:D5}",
            Sector = sectors[i % sectors.Length],
            Price = Math.Round((decimal)(random.NextDouble() * 400 + 5), 2),
            Change = Math.Round((random.NextDouble() - 0.5) * 20, 3),
        }).ToList();
        Favorites.Add(Quotes[42]);
        Favorites.Add(Quotes[7]);
        PinToTopCommand = new Run(() => Pin(Favorites, Watched));
        PinToBottomCommand = new Run(() => Pin(Watched, Favorites));
        UnpinCommand = new Run(() =>
        {
            if (_selectedQuote is not { } quote) return;
            Favorites.Remove(quote);
            Watched.Remove(quote);
        });
    }

    /// <summary>The rows.</summary>
    public IReadOnlyList<Quote> Quotes { get; }

    /// <summary>The rows pinned to the top.</summary>
    public ObservableCollection<Quote> Favorites { get; } = new();

    /// <summary>The rows pinned to the bottom.</summary>
    public ObservableCollection<Quote> Watched { get; } = new();

    /// <summary>Pins the selected row to the top.</summary>
    public ICommand PinToTopCommand { get; }

    /// <summary>Pins the selected row to the bottom.</summary>
    public ICommand PinToBottomCommand { get; }

    /// <summary>Unpins the selected row.</summary>
    public ICommand UnpinCommand { get; }

    /// <summary>The selected row.</summary>
    public Quote? SelectedQuote
    {
        get => _selectedQuote;
        set
        {
            if (ReferenceEquals(_selectedQuote, value)) return;
            _selectedQuote = value;
            OnPropertyChanged();
        }
    }

    /// <summary>Whether <see cref="PinRule"/> pins the rows that rose more than 9.995%.</summary>
    public bool PinBigMoves
    {
        get => _pinBigMoves;
        set
        {
            if (_pinBigMoves == value) return;
            _pinBigMoves = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(PinRule));
        }
    }

    /// <summary>The grid's <c>PinnedItemSelector</c>; null while <see cref="PinBigMoves"/> is off.</summary>
    public Func<object, KumikoPinPosition>? PinRule => _pinBigMoves ? BigMoveToTop : null;

    /// <inheritdoc />
    public event PropertyChangedEventHandler? PropertyChanged;

    private static KumikoPinPosition BigMoveToTop(object item) =>
        item is Quote { Change: > 9.995 } ? KumikoPinPosition.Top : KumikoPinPosition.None;

    private void Pin(ObservableCollection<Quote> to, ObservableCollection<Quote> from)
    {
        if (_selectedQuote is not { } quote || to.Contains(quote)) return;
        from.Remove(quote);
        to.Add(quote);
    }

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    private sealed class Run(Action action) : ICommand
    {
        public event EventHandler? CanExecuteChanged { add { } remove { } }

        public bool CanExecute(object? parameter) => true;

        public void Execute(object? parameter) => action();
    }
}
