using System.Diagnostics.CodeAnalysis;

namespace KumikoUI.Fixture;

/// <summary>Stable API: covered by the compatibility promise.</summary>
public sealed class FixtureStable
{
    /// <summary>A stable member.</summary>
    public int Value { get; set; }
}

/// <summary>Experimental API, as a new control family is marked (docs/VERSIONING.md).</summary>
[Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
public sealed class FixtureChart
{
#if FIXTURE_1_1
    /// <summary>1.1.0 turns the property into a method: a binary break that package validation reports.</summary>
    /// <param name="maxLength">The longest title returned.</param>
    /// <returns>The title.</returns>
    public string Title(int maxLength) => "";
#else
    /// <summary>The chart title.</summary>
    public string Title { get; set; } = "";
#endif
}
