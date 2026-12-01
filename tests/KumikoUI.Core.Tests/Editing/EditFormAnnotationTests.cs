using System.ComponentModel.DataAnnotations;
using System.Globalization;
using KumikoUI.Core.Data;
using KumikoUI.Core.Editing;
using KumikoUI.Core.Models;

namespace KumikoUI.Core.Tests.Editing;

[KumikoGridItem]
internal sealed class FormAnnotatedOrder
{
    [Range(1, 10)]
    [Display(Name = "Quantity ordered")]
    public int Quantity { get; set; } = 2;

    [Required(ErrorMessage = "A code is required.")]
    public string Code { get; set; } = "A";
}

/// <summary>The edit form (#364) applies the DataAnnotations rules (#352) when the session turns them on.</summary>
public class EditFormAnnotationTests
{
    private static (KumikoSource Source, EditSession Session, FormAnnotatedOrder Order) Create(KumikoAnnotationValidation mode)
    {
        var order = new FormAnnotatedOrder();
        var source = new KumikoSource { Culture = CultureInfo.InvariantCulture };
        source.SetColumns(new[]
        {
            new KumikoColumn { Header = "Qty", PropertyName = nameof(FormAnnotatedOrder.Quantity), ColumnType = KumikoColumnType.Numeric },
            new KumikoColumn { Header = "Code", PropertyName = nameof(FormAnnotatedOrder.Code) },
        });
        source.SetItems(new List<FormAnnotatedOrder> { order });
        return (source, new EditSession { AnnotationValidation = mode }, order);
    }

    [Fact]
    public void TryCommit_RefusesAFieldItsAttributesReject_BeforeAnythingIsWritten()
    {
        var (source, session, order) = Create(KumikoAnnotationValidation.On);
        var form = session.CreateEditForm(source, order, isNewItem: false);
        form["Quantity"]!.Value = 50;
        form["Code"]!.Value = "";

        Assert.False(form.TryCommit(out var invalid));
        Assert.Equal(2, invalid.Count);
        Assert.Contains("Quantity ordered", form["Quantity"]!.Error);
        Assert.Equal("A code is required.", form["Code"]!.Error);
        Assert.Equal(2, order.Quantity);
        Assert.Equal("A", order.Code);
    }

    [Fact]
    public void TryCommit_IgnoresTheAttributes_WhenAnnotationValidationIsOff()
    {
        var (source, session, order) = Create(KumikoAnnotationValidation.Off);
        var form = session.CreateEditForm(source, order, isNewItem: false);
        form["Quantity"]!.Value = 50;

        Assert.True(form.TryCommit());
        Assert.Equal(50, order.Quantity);
    }
}
