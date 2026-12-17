namespace KumikoUI.Core.Models;

/// <summary>What a call that selects rows or columns does with what is selected already.</summary>
public enum KumikoSelectionOperation
{
    /// <summary>The new rows or columns are the whole selection.</summary>
    Replace,

    /// <summary>The new rows or columns join the selection. In <see cref="KumikoSelectionMode.Single"/> mode they replace it.</summary>
    Add,
}
