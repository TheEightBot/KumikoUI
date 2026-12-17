using System.ComponentModel;
using System.Runtime.CompilerServices;
using KumikoUI.Core.Data;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace SampleApp.Shared;

/// <summary>A row of the Row Details page (#341).</summary>
[KumikoGridItem]
public sealed class SupportTicket
{
    /// <summary>The ticket number.</summary>
    public int Id { get; init; }

    /// <summary>What it is about.</summary>
    public string Title { get; init; } = "";

    /// <summary>Who takes care of it.</summary>
    public string Owner { get; init; } = "";

    /// <summary>The customer's address; a hidden column.</summary>
    public string Address { get; init; } = "";

    /// <summary>When it was opened; a hidden column.</summary>
    public DateTime Opened { get; init; }

    /// <summary>The notes, of any length. Empty: the note panel has nothing to show.</summary>
    public string Note { get; init; } = "";
}

/// <summary>The view model of the Row Details page: 50,000 tickets, and the choice between two panel renderers.</summary>
public sealed class RowDetailsViewModel : INotifyPropertyChanged
{
    private readonly KumikoFieldListRowDetails _fields = new() { FieldColumns = 2, LabelWidth = 80 };
    private readonly TicketNotePanel _note = new();
    private bool _showNotes;

    /// <summary>Creates the tickets.</summary>
    public RowDetailsViewModel()
    {
        string[] titles = { "Cannot sign in", "Wrong total on the invoice", "Export stops halfway", "Slow first start" };
        string[] owners = { "Aiko", "Ben", "Carla", "Dmitri", "Elif" };
        const string Sentence = "The customer called again and described what happened in more detail. ";
        Tickets = Enumerable.Range(1, 50_000).Select(i => new SupportTicket
        {
            Id = i,
            Title = titles[i % titles.Length],
            Owner = owners[i % owners.Length],
            Address = $"{i % 200 + 1} Harbor Street, Building {(char)('A' + i % 6)}, Springfield",
            Opened = new DateTime(2026, 1, 1).AddMinutes(i * 7.0),
            Note = string.Concat(Enumerable.Repeat(Sentence, i % 5)).TrimEnd(),
        }).ToList();
    }

    /// <summary>The rows.</summary>
    public List<SupportTicket> Tickets { get; }

    /// <summary>Whether the panels show the note, drawn by <see cref="TicketNotePanel"/>, instead of the hidden columns.</summary>
    public bool ShowNotes
    {
        get => _showNotes;
        set
        {
            if (_showNotes == value) return;
            _showNotes = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(Renderer));
            OnPropertyChanged(nameof(HasDetails));
        }
    }

    /// <summary>What draws the panels.</summary>
    public IKumikoRowDetailsRenderer Renderer => _showNotes ? _note : _fields;

    /// <summary>A ticket without a note has no chevron while the notes are shown.</summary>
    public Func<object, bool>? HasDetails => _showNotes ? static o => ((SupportTicket)o).Note.Length > 0 : null;

    /// <inheritdoc />
    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

/// <summary>A panel renderer of the app's own: the ticket's note, wrapped to the width of the grid.</summary>
public sealed class TicketNotePanel : IKumikoRowDetailsRenderer
{
    private const float Margin = 14f;
    private readonly KumikoPaint _text = new();

    /// <inheritdoc />
    public float Measure(IDrawingContext ctx, in KumikoRowDetailsContext context)
    {
        _text.Font = context.Style.CellFont;
        return 2 * Margin + ctx.MeasureText(((SupportTicket)context.DataItem).Note, _text,
            Math.Max(1, context.Bounds.Width - 2 * Margin), KumikoTextWrap.Word).Height;
    }

    /// <inheritdoc />
    public void Render(IDrawingContext ctx, in KumikoRowDetailsContext context)
    {
        _text.Font = context.Style.CellFont;
        _text.Color = context.Style.CellTextColor;
        ctx.DrawTextInRect(((SupportTicket)context.DataItem).Note, context.Bounds.Inflate(-Margin, -Margin), _text,
            KumikoTextAlignment.Left, KumikoVerticalAlignment.Top, clip: true, KumikoTextWrap.Word);
    }

    /// <inheritdoc />
    public string? GetAccessibleText(in KumikoRowDetailsContext context) => ((SupportTicket)context.DataItem).Note;
}
