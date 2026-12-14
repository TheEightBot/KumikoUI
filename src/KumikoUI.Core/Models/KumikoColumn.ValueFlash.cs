namespace KumikoUI.Core.Models;

// Flash a cell when its value changes (#399).
public partial class KumikoColumn
{
    private KumikoValueFlashMode _valueFlash;

    /// <summary>
    /// Whether this column's cells flash briefly when an item changes the value they show (through
    /// <c>INotifyPropertyChanged</c>) while they are on screen: <see cref="KumikoValueFlashMode.None"/> (the default),
    /// <see cref="KumikoValueFlashMode.Changed"/> or <see cref="KumikoValueFlashMode.UpDown"/>. The flash fades over
    /// <see cref="KumikoStyle.ValueFlashDurationMs"/>, follows the item when its row moves, and is skipped for cells
    /// that are off screen, for values the grid's own editor wrote, and when animations are off
    /// (<see cref="KumikoStyle.EnableAnimations"/>, <see cref="Input.KumikoInputController.AnimationsEnabled"/>).
    /// </summary>
    public KumikoValueFlashMode ValueFlash
    {
        get => _valueFlash;
        set => SetField(ref _valueFlash, value);
    }
}
