using System.Collections;
using KumikoUI.Core.Data;

namespace SampleApp.Shared;

/// <summary>An office: the lookup behind the main pages' City column, shown with three columns in its drop-down.</summary>
[KumikoGridItem]
public sealed class Office
{
    /// <summary>The office code.</summary>
    public string Code { get; init; } = "";

    /// <summary>The city, which is the value the cell stores and shows.</summary>
    public string City { get; init; } = "";

    /// <summary>The state.</summary>
    public string State { get; init; } = "";

    /// <summary>The offices of the sample data, one per city it uses.</summary>
    public static IReadOnlyList<Office> All { get; } = new[]
    {
        new Office { Code = "NYC-01", City = "New York", State = "New York" },
        new Office { Code = "SFO-02", City = "San Francisco", State = "California" },
        new Office { Code = "AUS-03", City = "Austin", State = "Texas" },
        new Office { Code = "SEA-04", City = "Seattle", State = "Washington" },
        new Office { Code = "CHI-05", City = "Chicago", State = "Illinois" },
        new Office { Code = "DEN-06", City = "Denver", State = "Colorado" },
        new Office { Code = "BOS-07", City = "Boston", State = "Massachusetts" },
    };
}

/// <summary>A person in the pretend company directory searched by the main pages' Mentor column.</summary>
[KumikoGridItem]
public sealed class DirectoryPerson
{
    /// <summary>The person's name: the value the cell stores.</summary>
    public string Name { get; init; } = "";

    /// <summary>The person's team.</summary>
    public string Team { get; init; } = "";

    /// <summary>The person's office code.</summary>
    public string Office { get; init; } = "";
}

/// <summary>
/// A pretend remote directory for the auto-complete column, shared by the MAUI and Uno samples: thousands of people,
/// too many to load into a drop-down, searched after a short delay like a server call.
/// </summary>
public sealed class PeopleDirectory
{
    private static readonly string[] First = { "Ada", "Alan", "Barbara", "Claude", "Dennis", "Edsger", "Frances", "Grace", "Hedy", "Ivan", "Jean", "Ken", "Linus", "Margaret", "Niklaus", "Radia", "Tim", "Vint" };
    private static readonly string[] Last = { "Allen", "Backus", "Cerf", "Dijkstra", "Engelbart", "Hamilton", "Hopper", "Kay", "Knuth", "Lamarr", "Liskov", "Lovelace", "Perlman", "Ritchie", "Shannon", "Sutherland", "Thompson", "Turing", "Wirth" };
    private static readonly string[] Teams = { "Platform", "Mobile", "Data", "Design", "Security", "Support" };

    private readonly List<DirectoryPerson> _people = new();

    /// <summary>Builds the directory: every first and last name combination, in several offices.</summary>
    public PeopleDirectory()
    {
        int n = 0;
        foreach (var first in First)
            foreach (var last in Last)
                for (int office = 0; office < 6; office++, n++)
                    _people.Add(new DirectoryPerson
                    {
                        Name = office == 0 ? $"{first} {last}" : $"{first} {last} ({Office.All[office].Code})",
                        Team = Teams[n % Teams.Length],
                        Office = Office.All[office].Code,
                    });
    }

    /// <summary>How many people the directory holds.</summary>
    public int Count => _people.Count;

    /// <summary>The simulated network latency.</summary>
    public TimeSpan Latency { get; set; } = TimeSpan.FromMilliseconds(400);

    /// <summary>
    /// The items provider of the Mentor column: the first 50 people whose name contains <paramref name="text"/>, after the
    /// latency. Typing again cancels <paramref name="cancellationToken"/>.
    /// </summary>
    public async Task<IEnumerable> SearchAsync(string text, CancellationToken cancellationToken)
    {
        await Task.Delay(Latency, cancellationToken).ConfigureAwait(false); // the search runs off the UI thread
        return _people
            .Where(p => p.Name.Contains(text, StringComparison.CurrentCultureIgnoreCase))
            .Take(50)
            .ToList();
    }
}
