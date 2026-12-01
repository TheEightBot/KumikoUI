using System.ComponentModel.DataAnnotations;
using System.Globalization;
using KumikoUI.Core.Components;
using KumikoUI.Core.Data;
using KumikoUI.Core.Editing;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.Core.Tests.Data;

namespace KumikoUI.Core.Tests.Editing;

// Models for the DataAnnotations validation tests (#352). [KumikoGridItem] types get generated validators; the others
// are validated through the reflection fallback. Each test class uses its own types: the registries are process-wide.

/// <summary>A custom rule: the value must be true.</summary>
[AttributeUsage(AttributeTargets.Property)]
internal sealed class MustBeTrueAttribute : ValidationAttribute
{
    public MustBeTrueAttribute() : base("{0} must be checked.") { }

    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext) =>
        value is true ? ValidationResult.Success : new ValidationResult(FormatErrorMessage(validationContext.DisplayName));
}

[KumikoGridItem]
internal sealed class AnnotatedProduct
{
    private int _quantity = 1;

    [Required(ErrorMessage = "A name is required.")]
    public string Name { get; set; } = "Widget";

    [StringLength(4)]
    public string Code { get; set; } = "A1";

    [Range(1, 100)]
    [Display(Name = "Quantity on hand")]
    public int Quantity
    {
        get => _quantity;
        set { _quantity = value; Writes++; }
    }

    [RegularExpression("^[A-Z]{3}$", ErrorMessage = "{0} is three capital letters.")]
    public string Currency { get; set; } = "USD";

    [MustBeTrue]
    [Display(Name = "Approved")]
    public bool Approved { get; set; } = true;

    public AnnotatedContact? Owner { get; set; } = new();

    public string Notes { get; set; } = "";

    public int Writes { get; private set; }
}

[KumikoGridItem]
internal sealed class AnnotatedContact
{
    [EmailAddress]
    public string Email { get; set; } = "a@b.c";
}

/// <summary>Not generated: validated through reflection while reflection property access is supported.</summary>
internal sealed class ReflectedProduct
{
    [Range(1, 10, ErrorMessage = "Between {1} and {2}.")]
    public int Quantity { get; set; } = 1;
}

/// <summary>Accessors from a hand-written provider that states the property has no rules.</summary>
internal sealed class DeclaredNoRulesProduct
{
    [Range(1, 10)]
    public int Quantity { get; set; } = 1;
}

/// <summary>Accessors from a hand-written provider that does not state the rules.</summary>
internal sealed class UndeclaredRulesProduct
{
    [Range(1, 10, ErrorMessage = "Between 1 and 10.")]
    public int Quantity { get; set; } = 1;
}

/// <summary>A hand-written provider for <see cref="DeclaredNoRulesProduct"/> and <see cref="UndeclaredRulesProduct"/>.</summary>
internal sealed class HandWrittenProvider : IKumikoAccessorProvider
{
    public KumikoPropertyAccessor? GetAccessor(Type itemType, string propertyName)
    {
        if (propertyName != "Quantity") return null;
        if (itemType == typeof(DeclaredNoRulesProduct))
            return new KumikoPropertyAccessor("Quantity", typeof(int),
                item => ((DeclaredNoRulesProduct)item).Quantity,
                (item, value) => ((DeclaredNoRulesProduct)item).Quantity = (int)value!,
                validator: null);
        if (itemType == typeof(UndeclaredRulesProduct))
            return new KumikoPropertyAccessor("Quantity", typeof(int),
                item => ((UndeclaredRulesProduct)item).Quantity,
                (item, value) => ((UndeclaredRulesProduct)item).Quantity = (int)value!);
        return null;
    }
}

/// <summary>Edits of one item through an <see cref="EditSession"/>, recording what it reports.</summary>
internal sealed class AnnotationFixture<T> where T : class
{
    public AnnotationFixture(T item, params KumikoColumn[] columns)
    {
        Item = item;
        Source.SetColumns(columns);
        Source.SetItems(new[] { item });
        Session.ValidationFailed += (_, e) => Reported.Add(e);
        Session.CellValueChanged += (_, e) => Changed.Add(e);
        Session.CellEndEdit += (_, e) => Ended.Add(e);
    }

    public T Item { get; }
    public KumikoSource Source { get; } = new() { Culture = CultureInfo.InvariantCulture };
    public EditSession Session { get; } = new() { AnnotationValidation = KumikoAnnotationValidation.On };
    public List<CellValidationEventArgs> Reported { get; } = new();
    public List<CellValueChangedEventArgs> Changed { get; } = new();
    public List<CellEndEditEventArgs> Ended { get; } = new();

    /// <summary>Opens a text editor on <paramref name="column"/>, types <paramref name="text"/> and commits.</summary>
    public bool Commit(KumikoColumn column, string text)
    {
        int index = Source.Columns.ToList().IndexOf(column);
        Assert.True(Session.BeginEdit(0, index, column, Source, new KumikoRect(0, 30, 120, 30)));
        ((DrawnTextBox)Session.ActiveEditor!).Text = text;
        return Session.CommitEdit(Source);
    }

    public void Toggle(KumikoColumn column) =>
        Session.ToggleBooleanCell(0, Source.Columns.ToList().IndexOf(column), column, Source);
}

/// <summary>
/// DataAnnotations validation of commits and toggles (#352): with <see cref="EditSession.AnnotationValidation"/> on, the
/// property's validation attributes refuse an invalid value before the item is written, with the attribute's message.
/// </summary>
public class AnnotationValidationTests
{
    private static KumikoColumn Text(string path) => new() { Header = path, PropertyName = path };

    private static KumikoColumn Numeric(string path) =>
        new() { Header = path, PropertyName = path, ColumnType = KumikoColumnType.Numeric };

    [Fact]
    public void Off_IsTheDefault_AndCommitsAsBefore()
    {
        var quantity = Numeric(nameof(AnnotatedProduct.Quantity));
        var f = new AnnotationFixture<AnnotatedProduct>(new AnnotatedProduct(), quantity);
        f.Session.AnnotationValidation = KumikoAnnotationValidation.Off;

        Assert.Equal(KumikoAnnotationValidation.Off, new EditSession().AnnotationValidation);
        Assert.True(f.Commit(quantity, "500"));

        Assert.Equal(500, f.Item.Quantity);
        Assert.Empty(f.Reported);
        Assert.Single(f.Changed);
    }

    [Fact]
    public void Range_RefusesTheCommit_BeforeTheItemIsWritten_WithTheDisplayName()
    {
        var quantity = Numeric(nameof(AnnotatedProduct.Quantity));
        var f = new AnnotationFixture<AnnotatedProduct>(new AnnotatedProduct(), quantity);

        Assert.False(f.Commit(quantity, "500"));

        Assert.True(f.Session.IsEditing);
        const string message = "The field Quantity on hand must be between 1 and 100.";
        Assert.Equal(message, f.Session.CurrentValidation!.ErrorMessage);
        var report = Assert.Single(f.Reported);
        Assert.Equal(message, report.Message);
        Assert.Equal(ValidationSeverity.Error, report.Severity);
        Assert.False(report.Committed);
        Assert.Equal(500, report.Value); // the converted value
        Assert.Equal(1, f.Item.Quantity);
        Assert.Equal(0, f.Item.Writes); // never written, so nothing was rolled back
        Assert.Empty(f.Changed);

        // A valid value then commits
        ((DrawnTextBox)f.Session.ActiveEditor!).Text = "40";
        Assert.True(f.Session.CommitEdit(f.Source));
        Assert.Equal(40, f.Item.Quantity);
        Assert.Single(f.Changed);
    }

    [Fact]
    public void Required_StringLength_AndRegularExpression_RefuseWithTheAttributesMessage()
    {
        var name = Text(nameof(AnnotatedProduct.Name));
        var code = Text(nameof(AnnotatedProduct.Code));
        var currency = Text(nameof(AnnotatedProduct.Currency));
        var f = new AnnotationFixture<AnnotatedProduct>(new AnnotatedProduct(), name, code, currency);

        Assert.False(f.Commit(name, ""));
        Assert.Equal("A name is required.", f.Session.CurrentValidation!.ErrorMessage);
        f.Session.CancelEdit();
        Assert.Equal("Widget", f.Item.Name);

        Assert.False(f.Commit(code, "TOO-LONG"));
        Assert.Equal("The field Code must be a string with a maximum length of 4.", f.Session.CurrentValidation!.ErrorMessage);
        f.Session.CancelEdit();
        Assert.Equal("A1", f.Item.Code);

        Assert.False(f.Commit(currency, "usd"));
        Assert.Equal("Currency is three capital letters.", f.Session.CurrentValidation!.ErrorMessage);
        f.Session.CancelEdit();
        Assert.Equal("USD", f.Item.Currency);

        Assert.True(f.Commit(currency, "EUR"));
        Assert.Equal("EUR", f.Item.Currency);
        Assert.Equal(3, f.Reported.Count);
    }

    [Fact]
    public void ACustomAttribute_RefusesABooleanToggle_BeforeTheItemIsWritten()
    {
        var approved = new KumikoColumn { Header = "Approved", PropertyName = nameof(AnnotatedProduct.Approved), ColumnType = KumikoColumnType.Boolean };
        var f = new AnnotationFixture<AnnotatedProduct>(new AnnotatedProduct(), approved);

        f.Toggle(approved);

        Assert.True(f.Item.Approved);
        var report = Assert.Single(f.Reported);
        Assert.Equal("Approved must be checked.", report.Message);
        Assert.False(report.Committed);
        Assert.Equal(false, report.Value);
        Assert.False(Assert.Single(f.Ended).Committed);
        Assert.Empty(f.Changed);
    }

    [Fact]
    public void ToggleWithAnnotationValidationOff_WritesAsBefore()
    {
        var approved = new KumikoColumn { Header = "Approved", PropertyName = nameof(AnnotatedProduct.Approved), ColumnType = KumikoColumnType.Boolean };
        var f = new AnnotationFixture<AnnotatedProduct>(new AnnotatedProduct(), approved);
        f.Session.AnnotationValidation = KumikoAnnotationValidation.Off;

        f.Toggle(approved);

        Assert.False(f.Item.Approved);
        Assert.Empty(f.Reported);
        Assert.Single(f.Changed);
    }

    [Fact]
    public void TheGridsValidator_RunsFirst()
    {
        var quantity = Numeric(nameof(AnnotatedProduct.Quantity));
        var f = new AnnotationFixture<AnnotatedProduct>(new AnnotatedProduct(), quantity);
        f.Session.CellValidator = (_, _, _) => CellValidationResult.Error("The grid says no.");

        Assert.False(f.Commit(quantity, "500"));

        Assert.Equal("The grid says no.", Assert.Single(f.Reported).Message);
    }

    [Fact]
    public void AWarningFromTheGridsValidator_IsStillShown_WhenTheAttributesPass()
    {
        var quantity = Numeric(nameof(AnnotatedProduct.Quantity));
        var f = new AnnotationFixture<AnnotatedProduct>(new AnnotatedProduct(), quantity);
        f.Session.CellValidator = (_, _, _) => CellValidationResult.Warning("Unusual.");

        Assert.False(f.Commit(quantity, "50")); // the warning is shown once
        Assert.Equal("Unusual.", f.Session.CurrentValidation!.ErrorMessage);
        Assert.True(f.Session.CommitEdit(f.Source)); // and accepted the second time
        Assert.Equal(50, f.Item.Quantity);
    }

    [Fact]
    public void ANestedPath_IsValidatedOnTheObjectThatDeclaresTheProperty()
    {
        var email = Text("Owner.Email");
        var f = new AnnotationFixture<AnnotatedProduct>(new AnnotatedProduct(), email);

        Assert.False(f.Commit(email, "not an address"));

        Assert.Equal("The Email field is not a valid e-mail address.", f.Session.CurrentValidation!.ErrorMessage);
        Assert.Equal("a@b.c", f.Item.Owner!.Email);
    }

    [Fact]
    public void AColumnWrittenThroughADelegate_IsNotChecked()
    {
        var quantity = new KumikoColumn
        {
            Header = "Qty", PropertyName = nameof(AnnotatedProduct.Quantity), ColumnType = KumikoColumnType.Numeric,
            ValueAccessor = item => ((AnnotatedProduct)item).Quantity,
            ValueSetter = (item, value) => ((AnnotatedProduct)item).Quantity = Convert.ToInt32(value, CultureInfo.InvariantCulture),
        };
        var f = new AnnotationFixture<AnnotatedProduct>(new AnnotatedProduct(), quantity);

        Assert.True(f.Commit(quantity, "500"));

        Assert.Equal(500, f.Item.Quantity);
        Assert.Empty(f.Reported);
    }

    [Fact]
    public void APropertyWithoutAttributes_Commits()
    {
        var notes = Text(nameof(AnnotatedProduct.Notes));
        var f = new AnnotationFixture<AnnotatedProduct>(new AnnotatedProduct(), notes);

        Assert.True(f.Commit(notes, "anything"));

        Assert.Equal("anything", f.Item.Notes);
    }

    [Fact]
    public void GeneratedAccessors_CarryTheValidator()
    {
        var path = KumikoAccessorRegistry.GetPath(typeof(AnnotatedProduct), nameof(AnnotatedProduct.Quantity));
        Assert.True(path.TryGetLastSegment(new AnnotatedProduct(), out _, out var accessor));

        var validator = Assert.IsType<KumikoAnnotationValidator>(accessor.Validator);
        Assert.Equal("Quantity", validator.MemberName);
        Assert.Equal("Quantity on hand", validator.DisplayName);
        Assert.IsType<RangeAttribute>(Assert.Single(validator.Attributes));
    }

    [Fact]
    public void TypesWithoutTheGenerator_AreValidatedThroughReflection()
    {
        var quantity = Numeric(nameof(ReflectedProduct.Quantity));
        var f = new AnnotationFixture<ReflectedProduct>(new ReflectedProduct(), quantity);

        Assert.False(f.Commit(quantity, "11"));

        Assert.Equal("Between 1 and 10.", f.Session.CurrentValidation!.ErrorMessage);
        Assert.Equal(1, f.Item.Quantity);
    }

    [Fact]
    public void AnAccessorThatStatesNoRules_IsNotCheckedThroughReflection()
    {
        KumikoAccessorRegistry.Register(typeof(DeclaredNoRulesProduct), new HandWrittenProvider());
        var quantity = Numeric(nameof(DeclaredNoRulesProduct.Quantity));
        var f = new AnnotationFixture<DeclaredNoRulesProduct>(new DeclaredNoRulesProduct(), quantity);

        Assert.True(f.Commit(quantity, "11"));

        Assert.Equal(11, f.Item.Quantity);
    }

    [Fact]
    public void AValidatorThatThrows_DoesNotBlockTheEdit()
    {
        KumikoAccessorRegistry.Register(typeof(ThrowingRuleProduct), new ThrowingRuleProvider());
        var quantity = Numeric(nameof(ThrowingRuleProduct.Quantity));
        var f = new AnnotationFixture<ThrowingRuleProduct>(new ThrowingRuleProduct(), quantity);

        Assert.True(f.Commit(quantity, "7"));

        Assert.Equal(7, f.Item.Quantity);
        Assert.Empty(f.Reported);
    }

    [Fact]
    public void TheValidator_RunsRequiredFirst_AndSkipsNullEntries()
    {
        var validator = new KumikoAnnotationValidator("Name", () => "Label",
            new StringLengthAttribute(2), null, new RequiredAttribute());

        Assert.IsType<RequiredAttribute>(validator.Attributes[0]);
        Assert.Equal(2, validator.Attributes.Count);
        Assert.Equal("The Label field is required.", validator.Validate(new object(), null, KumikoStrings.Default)!.ErrorMessage);
        Assert.Null(validator.Validate(new object(), "ok", KumikoStrings.Default));
    }

    private sealed class ThrowingRuleProduct
    {
        public int Quantity { get; set; } = 1;
    }

    /// <summary>A misconfigured rule, like a <c>[RegularExpression]</c> with an invalid pattern.</summary>
    private sealed class ThrowingValidator : IKumikoPropertyValidator
    {
        public CellValidationResult? Validate(object item, object? value, KumikoStrings strings) =>
            throw new InvalidOperationException("misconfigured");
    }

    private sealed class ThrowingRuleProvider : IKumikoAccessorProvider
    {
        public KumikoPropertyAccessor? GetAccessor(Type itemType, string propertyName) =>
            propertyName == "Quantity"
                ? new KumikoPropertyAccessor("Quantity", typeof(int), item => ((ThrowingRuleProduct)item).Quantity,
                    (item, value) => ((ThrowingRuleProduct)item).Quantity = (int)value!, new ThrowingValidator())
                : null;
    }
}

/// <summary>Annotation validation with the reflection fallback switched off (the default for Native AOT and full trimming).</summary>
[Collection(nameof(ReflectionSwitchCollection))]
public sealed class AnnotationValidationWithoutReflectionTests : IDisposable
{
    public AnnotationValidationWithoutReflectionTests() =>
        AppContext.SetSwitch(KumikoAccessorRegistry.ReflectionSwitchName, false);

    public void Dispose() =>
        AppContext.SetSwitch(KumikoAccessorRegistry.ReflectionSwitchName, true);

    [Fact]
    public void GeneratedValidators_StillRun()
    {
        var quantity = new KumikoColumn { PropertyName = nameof(AnnotatedProduct.Quantity), ColumnType = KumikoColumnType.Numeric };
        var f = new AnnotationFixture<AnnotatedProduct>(new AnnotatedProduct(), quantity);

        Assert.False(f.Commit(quantity, "0"));

        Assert.Equal("The field Quantity on hand must be between 1 and 100.", f.Session.CurrentValidation!.ErrorMessage);
    }

    [Fact]
    public void AttributesOfATypeWithoutGeneratedValidators_AreIgnored_WithOneTraceWarning()
    {
        KumikoAccessorRegistry.Register(typeof(UndeclaredRulesProduct), new HandWrittenProvider());
        var listener = new CapturingListener();
        System.Diagnostics.Trace.Listeners.Add(listener);
        try
        {
            var quantity = new KumikoColumn { PropertyName = nameof(UndeclaredRulesProduct.Quantity), ColumnType = KumikoColumnType.Numeric };
            var f = new AnnotationFixture<UndeclaredRulesProduct>(new UndeclaredRulesProduct(), quantity);

            Assert.True(f.Commit(quantity, "11"));
            Assert.True(f.Commit(quantity, "12"));

            Assert.Equal(12, f.Item.Quantity);
            Assert.Empty(f.Reported);
        }
        finally
        {
            System.Diagnostics.Trace.Listeners.Remove(listener);
        }
        Assert.Single(listener.Messages, m => m.Contains(nameof(UndeclaredRulesProduct), StringComparison.Ordinal)
                                              && m.Contains("validation attributes", StringComparison.Ordinal));
    }

    private sealed class CapturingListener : System.Diagnostics.TraceListener
    {
        public List<string> Messages { get; } = new();
        public override void Write(string? message) { }
        public override void WriteLine(string? message) { if (message != null) lock (Messages) Messages.Add(message); }
    }
}
