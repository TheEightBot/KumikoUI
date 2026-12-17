namespace SampleApp.Shared;

/// <summary>One product's sales in one region, per quarter and channel, for the Quarterly Sales page (#346).</summary>
public sealed class QuarterlySales
{
    public string Product { get; init; } = string.Empty;
    public string Region { get; init; } = string.Empty;
    public decimal Q1Online { get; init; }
    public decimal Q1Stores { get; init; }
    public decimal Q2Online { get; init; }
    public decimal Q2Stores { get; init; }
    public decimal Total => Q1Online + Q1Stores + Q2Online + Q2Stores;
}

/// <summary>The rows of the Quarterly Sales page.</summary>
public static class QuarterlySalesData
{
    private static readonly string[] Products = { "Bolt", "Nut", "Washer", "Gear", "Spring", "Bearing", "Hinge", "Bracket" };
    private static readonly string[] Regions = { "North", "South", "East", "West" };

    /// <summary>The same <paramref name="count"/> rows on every run.</summary>
    public static List<QuarterlySales> Rows(int count = 100_000)
    {
        var random = new Random(346);
        var rows = new List<QuarterlySales>(count);
        for (int i = 0; i < count; i++)
        {
            rows.Add(new QuarterlySales
            {
                Product = $"{Products[i % Products.Length]} {1 + i / Products.Length}",
                Region = Regions[random.Next(Regions.Length)],
                Q1Online = random.Next(100, 10_000),
                Q1Stores = random.Next(100, 10_000),
                Q2Online = random.Next(100, 10_000),
                Q2Stores = random.Next(100, 10_000),
            });
        }
        return rows;
    }
}
