namespace KumikoUI.Core.Models;

/// <summary>The texts of the new-item row (#348).</summary>
public sealed partial record KumikoStrings
{
    /// <summary>The text in the new-item row while no item is being added. Default: "Tap here to add a new row".</summary>
    public string NewRowPlaceholder { get; init; } = "Tap here to add a new row";

    /// <summary>The announcement when the new-item row becomes current. Default: "New row".</summary>
    public string AnnounceNewRow { get; init; } = "New row";

    /// <summary>The announcement after the new item was added to the collection. Default: "Row added".</summary>
    public string AnnounceRowAdded { get; init; } = "Row added";
}
