namespace KumikoUI.Core.Models;

/// <summary>The sides of a cell or row a border (#400) is drawn on. Combine with <c>|</c>.</summary>
[Flags]
public enum KumikoBorderSides
{
    /// <summary>No side: no border is drawn.</summary>
    None = 0,

    /// <summary>The left edge.</summary>
    Left = 1,

    /// <summary>The top edge.</summary>
    Top = 2,

    /// <summary>The right edge.</summary>
    Right = 4,

    /// <summary>The bottom edge.</summary>
    Bottom = 8,

    /// <summary>All four edges.</summary>
    All = Left | Top | Right | Bottom
}
