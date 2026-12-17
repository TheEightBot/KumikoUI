using System.Diagnostics.CodeAnalysis;

namespace KumikoUI.Core.Models;

/// <summary>What a screen reader says for the column (#456).</summary>
public partial class KumikoColumn
{
    /// <summary>
    /// The column's name for assistive technology, or null (the default) for its <see cref="Header"/>. Set it when the header
    /// is empty, a symbol or an abbreviation. Only the accessibility tree uses it.
    /// </summary>
    [Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
    public string? AccessibleName
    {
        get => _accessibleName;
        set => SetField(ref _accessibleName, value);
    }
    private string? _accessibleName;
}
