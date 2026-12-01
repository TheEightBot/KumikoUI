using KumikoUI.Core.Data;
using KumikoUI.Core.Models;

namespace SampleApp.Shared;

/// <summary>An item that has a hire date; the sample Employee types of both apps implement it.</summary>
public interface IHasHireDate
{
    /// <summary>The date the person was hired.</summary>
    DateTime HireDate { get; }
}

/// <summary>
/// A value computer (#378) declared once as a page resource and used by a column through
/// <c>ValueComputer="{StaticResource TenureYears}"</c>: the whole years since the hire date. It reads only the item, so
/// it is safe to call from a background view build. Shared by the MAUI and Uno samples.
/// </summary>
public sealed class TenureYearsComputer : IKumikoValueComputer
{
    /// <inheritdoc />
    public object? Compute(object item, KumikoColumn column)
    {
        if (item is not IHasHireDate hired) return null;
        var today = DateTime.Today;
        int years = today.Year - hired.HireDate.Year;
        if (hired.HireDate.Date > today.AddYears(-years)) years--;
        return Math.Max(0, years);
    }
}
