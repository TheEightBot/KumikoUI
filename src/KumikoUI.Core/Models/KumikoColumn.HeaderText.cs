using KumikoUI.Core.Layout;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Models;

// Wrapped column header text (#379).
public partial class KumikoColumn
{
    /// <summary>
    /// How this column's header text wraps when it is wider than the column; null (the default) uses
    /// <see cref="KumikoStyle.HeaderTextWrap"/>. A wrapped header shows up to <see cref="KumikoStyle.HeaderMaxLines"/>
    /// lines, and lets auto-fit make the column as narrow as those lines allow. <see cref="TextWrap"/> is the setting of
    /// the cells.
    /// </summary>
    public KumikoTextWrap? HeaderTextWrap
    {
        get => _headerTextWrap;
        set => SetField(ref _headerTextWrap, value);
    }
    private KumikoTextWrap? _headerTextWrap;

    /// <summary>The height this column's wrapped header needs, measured when something it depends on changes.</summary>
    internal readonly HeaderHeightMeasurement HeaderHeightMeasure = new();
}
