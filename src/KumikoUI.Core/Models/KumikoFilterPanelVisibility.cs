namespace KumikoUI.Core.Models;

/// <summary>When a grid shows its filter panel, the bar at the bottom that says what is filtered (<see cref="KumikoStyle.FilterPanelVisibility"/>).</summary>
public enum KumikoFilterPanelVisibility
{
    /// <summary>The panel is not shown.</summary>
    Never,

    /// <summary>The panel is shown while something filters the rows (<see cref="KumikoSource.IsFiltered"/>).</summary>
    WhenFiltered,

    /// <summary>The panel is always shown; without a filter it says so.</summary>
    Always,
}
