namespace KumikoUI.Core.Input;

/// <summary>Data for <see cref="KumikoInputController.CheckAllToggled"/>.</summary>
public sealed class KumikoCheckAllToggledEventArgs : EventArgs
{
    /// <summary>Creates the arguments.</summary>
    /// <param name="isAllSelected">Whether every row is selected now.</param>
    public KumikoCheckAllToggledEventArgs(bool isAllSelected)
    {
        IsAllSelected = isAllSelected;
    }

    /// <summary>Whether every row is selected now: <c>true</c> when the box selected them, <c>false</c> when it cleared the selection.</summary>
    public bool IsAllSelected { get; }
}
