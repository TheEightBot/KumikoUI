using System.Collections.Immutable;
using KumikoUI.Core.Data;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace KumikoUI.SourceGenerators.Tests;

public class KumikoGridItemGeneratorTests
{
    private static readonly ImmutableArray<MetadataReference> References =
        ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Where(p => Path.GetFileName(p).StartsWith("System.", StringComparison.Ordinal)
                        || Path.GetFileName(p) is "mscorlib.dll" or "netstandard.dll" or "Microsoft.CSharp.dll")
            .Select(p => (MetadataReference)MetadataReference.CreateFromFile(p))
            .Append(MetadataReference.CreateFromFile(typeof(KumikoAccessorRegistry).Assembly.Location))
            .ToImmutableArray();

    private static (Compilation Output, ImmutableArray<Diagnostic> GeneratorDiagnostics, GeneratorDriverRunResult Run) Generate(string source)
    {
        var compilation = CSharpCompilation.Create("Tests",
            new[] { CSharpSyntaxTree.ParseText(source, new CSharpParseOptions(LanguageVersion.Latest)) },
            References,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            new[] { new KumikoGridItemGenerator().AsSourceGenerator() },
            driverOptions: new GeneratorDriverOptions(IncrementalGeneratorOutputKind.None, trackIncrementalGeneratorSteps: true));
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var output, out var diagnostics);
        return (output, diagnostics, driver.GetRunResult());
    }

    private static string GeneratedFor(GeneratorDriverRunResult run, string typeName) =>
        run.Results.Single().GeneratedSources.Single(s => s.HintName.Contains(typeName, StringComparison.Ordinal)).SourceText.ToString();

    private static void AssertCompilesCleanly(Compilation output)
    {
        var problems = output.GetDiagnostics().Where(d => d.Severity >= DiagnosticSeverity.Warning).ToList();
        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    private const string Models = """
        using System;
        using System.Collections.Generic;
        using KumikoUI.Core.Data;

        namespace Demo;

        public class Base
        {
            public virtual string Label { get; set; } = "";
            public int Shared { get; set; }
            public int Hidden { get; set; }
        }

        [KumikoGridItem]
        public class Item : Base
        {
            public override string Label { get; set; } = "";
            public new string Hidden { get; set; } = "";
            public string? Nullable { get; set; }
            public int? MaybeNumber { get; set; }
            public List<string?> Tags { get; set; } = new();
            public (int A, string B) Pair { get; set; }
            public dynamic? Anything { get; set; }
            public string InitOnly { get; init; } = "";
            public string PrivateSet { get; private set; } = "";
            public string ProtectedGet { protected get; set; } = "";
            public string InternalSet { get; internal set; } = "";
            public string @class { get; set; } = "";
            public static string Static { get; set; } = "";
            public string this[int i] => "";
            [Obsolete("old")] public string Old { get; set; } = "";
            [Obsolete("gone", true)] public string Gone { get; set; } = "";
            internal string InternalProperty { get; set; } = "";
            private string Private { get; set; } = "";
        }

        [KumikoGridItem]
        public struct Point
        {
            public int X { get; set; }
            public readonly int Length => X;
        }

        [KumikoGridItem]
        public sealed record Line(string Code, int Quantity);

        internal static class Outer
        {
            [KumikoGridItem]
            internal class Nested
            {
                public string Value { get; set; } = "";
            }
        }
        """;

    [Fact]
    public void GeneratedCode_CompilesWithoutWarnings()
    {
        var (output, diagnostics, run) = Generate(Models);

        Assert.Empty(diagnostics);
        Assert.Equal(4, run.Results.Single().GeneratedSources.Length);
        AssertCompilesCleanly(output);
    }

    [Fact]
    public void PublicInstanceProperties_GetAccessors_ByUsableAccessor()
    {
        var code = GeneratedFor(Generate(Models).Run, "Demo_Item");

        foreach (var name in new[] { "Label", "Shared", "Hidden", "Nullable", "MaybeNumber", "Tags", "Pair", "Anything",
                     "InitOnly", "PrivateSet", "ProtectedGet", "InternalSet", "class", "Old" })
            Assert.Contains($"[\"{name}\"]", code);

        foreach (var name in new[] { "Static", "Gone", "InternalProperty", "Private", "Item" })
            Assert.DoesNotContain($"[\"{name}\"]", code);

        // Read-only for code outside the type: init-only and private setters.
        Assert.Contains("[\"InitOnly\"] = new global::KumikoUI.Core.Data.KumikoPropertyAccessor(\"InitOnly\", typeof(string),\n                    static item => ((global::Demo.Item)item).InitOnly,\n                    null,\n                    null)", Normalize(code));
        Assert.Contains("(\"PrivateSet\", typeof(string),\n                    static item => ((global::Demo.Item)item).PrivateSet,\n                    null,\n                    null)", Normalize(code));
        // Write-only for code outside the type: a protected getter.
        Assert.Contains("(\"ProtectedGet\", typeof(string),\n                    null,", Normalize(code));
        // Types are fully qualified, without nullable annotations; dynamic is object.
        Assert.Contains("typeof(global::System.Collections.Generic.List<string>)", code);
        Assert.Contains("typeof(int?)", code);
        Assert.Contains("(\"Anything\", typeof(object)", code);
        Assert.Contains("((global::Demo.Item)item).@class", code);
        // 'new' and override members resolve to the most-derived declaration.
        Assert.Contains("(\"Hidden\", typeof(string)", code);
    }

    [Fact]
    public void StructSetters_WriteThroughTheBox()
    {
        var code = GeneratedFor(Generate(Models).Run, "Demo_Point");

        Assert.Contains("global::System.Runtime.CompilerServices.Unsafe.Unbox<global::Demo.Point>(item).X = ", code);
        Assert.Contains("(\"Length\", typeof(int),\n                    static item => ((global::Demo.Point)item).Length,\n                    null,\n                    null)", Normalize(code));
    }

    [Fact]
    public void RegistersTheProviderAtModuleLoad()
    {
        var code = GeneratedFor(Generate(Models).Run, "Demo_Outer_Nested");

        Assert.Contains("[global::System.Runtime.CompilerServices.ModuleInitializer]", code);
        Assert.Contains("var provider = new __KumikoAccessors_Demo_Outer_Nested();", code);
        Assert.Contains("KumikoAccessorRegistry.Register(typeof(global::Demo.Outer.Nested), provider);", code);
        Assert.Contains("KumikoColumnMetadataRegistry.Register(typeof(global::Demo.Outer.Nested), provider);", code);
    }

    [Theory]
    [InlineData("[KumikoGridItem] public class Box<T> { public T? Value { get; set; } }", "KUMIKO001")]
    [InlineData("public class Host { [KumikoGridItem] private class Secret { public int A { get; set; } } }", "KUMIKO002")]
    [InlineData("public class Host { [KumikoGridItem] protected class Secret { public int A { get; set; } } }", "KUMIKO002")]
    [InlineData("[KumikoGridItem] file class Local { public int A { get; set; } }", "KUMIKO002")]
    public void UnsupportedTypes_ReportADiagnostic_AndGenerateNothing(string declaration, string id)
    {
        var (output, diagnostics, run) = Generate("using KumikoUI.Core.Data;\nnamespace Demo;\n" + declaration);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal(id, diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Empty(run.Results.Single().GeneratedSources);
        AssertCompilesCleanly(output);
    }

    [Fact]
    public void UnrelatedEdits_ReuseCachedOutput()
    {
        var compilation = CSharpCompilation.Create("Tests",
            new[] { CSharpSyntaxTree.ParseText(Models, new CSharpParseOptions(LanguageVersion.Latest)) },
            References,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            new[] { new KumikoGridItemGenerator().AsSourceGenerator() },
            driverOptions: new GeneratorDriverOptions(IncrementalGeneratorOutputKind.None, trackIncrementalGeneratorSteps: true));
        driver = driver.RunGenerators(compilation);

        var edited = compilation.AddSyntaxTrees(CSharpSyntaxTree.ParseText("namespace Demo; public class Unrelated { }",
            new CSharpParseOptions(LanguageVersion.Latest)));
        var outputs = driver.RunGenerators(edited).GetRunResult().Results.Single().TrackedOutputSteps
            .SelectMany(s => s.Value).SelectMany(s => s.Outputs);

        Assert.All(outputs, o => Assert.True(o.Reason is IncrementalStepRunReason.Cached or IncrementalStepRunReason.Unchanged, o.Reason.ToString()));
    }

    private const string AnnotatedModels = """
        using System.ComponentModel;
        using System.ComponentModel.DataAnnotations;
        using KumikoUI.Core.Data;

        namespace Demo;

        public enum Status { Open, Closed, Alias = 1 }

        internal static class Texts
        {
            public static string Title => "Localized";
        }

        public class Root
        {
            [Display(Name = "Base name")] public virtual string Name { get; set; } = "";
        }

        [KumikoGridItem]
        public class Annotated : Root
        {
            [Display(Name = "Order date", ShortName = "Date", Description = "When \"ordered\"", Order = 2)]
            public System.DateTime OrderDate { get; set; }
            [Display(Name = nameof(Texts.Title), ResourceType = typeof(Texts))] public string Localized { get; set; } = "";
            [Display(Name = "Missing", ResourceType = typeof(Texts))] public string NoSuchResource { get; set; } = "";
            [DisplayFormat(DataFormatString = "{0:C2}")] public decimal Total { get; set; }
            [Editable(false)] public string Locked { get; set; } = "";
            [ReadOnly(true)] public string Frozen { get; set; } = "";
            public string Computed => "";
            [Display(AutoGenerateField = false)] public string Hidden { get; set; } = "";
            [Browsable(false)] public string NotBrowsable { get; set; } = "";
            public Status State { get; set; }
            public Status? Previous { get; set; }
            public string WriteOnly { set { } }
            public override string Name { get; set; } = "";
        }
        """;

    [Fact]
    public void ColumnMetadata_IsEmittedFromDataAnnotations_AndCompilesCleanly()
    {
        var (output, diagnostics, run) = Generate(AnnotatedModels);

        Assert.Empty(diagnostics);
        AssertCompilesCleanly(output);
        string code = Normalize(GeneratedFor(run, "Annotated"));

        Assert.Contains("global::KumikoUI.Core.Data.IKumikoColumnMetadataProvider", code);
        Assert.Contains("KumikoColumnMetadataRegistry.Register(typeof(global::Demo.Annotated), provider);", code);
        // Base properties first; the override keeps the base position and inherits the base attribute
        int name = code.IndexOf("KumikoColumnMetadata(\"Name\"", StringComparison.Ordinal);
        int orderDate = code.IndexOf("KumikoColumnMetadata(\"OrderDate\"", StringComparison.Ordinal);
        Assert.True(name >= 0 && name < orderDate, "Name (from the base type) is listed first");
        Assert.Contains("new global::KumikoUI.Core.Data.KumikoColumnMetadata(\"Name\", typeof(string)) { DisplayName = \"Base name\" }", code);
        Assert.Contains("DisplayName = \"Order date\", ShortName = \"Date\", Description = \"When \\\"ordered\\\"\", Order = 2", code);
        Assert.Contains("DisplayName = global::Demo.Texts.Title", code);       // read from the resource type
        Assert.Contains("DisplayName = \"Missing\"", code);                    // no such resource: the literal
        Assert.Contains("Format = \"{0:C2}\"", code);
        Assert.Contains("KumikoColumnMetadata(\"Locked\", typeof(string)) { IsReadOnly = true }", code);
        Assert.Contains("KumikoColumnMetadata(\"Frozen\", typeof(string)) { IsReadOnly = true }", code);
        Assert.Contains("KumikoColumnMetadata(\"Computed\", typeof(string)) { IsReadOnly = true }", code);
        Assert.Contains("KumikoColumnMetadata(\"Hidden\", typeof(string)) { AutoGenerate = false }", code);
        Assert.Contains("KumikoColumnMetadata(\"NotBrowsable\", typeof(string)) { AutoGenerate = false }", code);
        Assert.Contains("EnumValues = new object[] { global::Demo.Status.Open, global::Demo.Status.Closed }", code);
        Assert.Contains("KumikoColumnMetadata(\"Previous\", typeof(global::Demo.Status?)) { EnumValues = new object[] { global::Demo.Status.Open, global::Demo.Status.Closed } }", code);
        Assert.DoesNotContain("KumikoColumnMetadata(\"WriteOnly\"", code); // nothing to show
    }

    private const string ValidatedModels = """
        using System;
        using System.ComponentModel.DataAnnotations;
        using KumikoUI.Core.Data;

        namespace Demo;

        public enum Mode { Lenient, Strict = 4 }

        internal static class Labels
        {
            public static string Title => "Localized title";
        }

        [AttributeUsage(AttributeTargets.Property)]
        public sealed class EvenAttribute : ValidationAttribute
        {
            public EvenAttribute(Mode mode, Type kind, params int[] except) { Mode = mode; Kind = kind; Except = except; }
            public Mode Mode { get; }
            public Type Kind { get; }
            public int[] Except { get; }
            public double Factor { get; set; } = 1;
            public char Marker { get; set; }
            protected override ValidationResult? IsValid(object? value, ValidationContext context) =>
                value is int n && n % 2 != 0 && Array.IndexOf(Except, n) < 0
                    ? new ValidationResult(FormatErrorMessage(context.DisplayName))
                    : ValidationResult.Success;
        }

        public class BaseRow
        {
            [Required, StringLength(10)] public virtual string Code { get; set; } = "";
        }

        [KumikoGridItem]
        public class Row : BaseRow
        {
            [Required(ErrorMessage = "A name is required.")]
            [StringLength(20, MinimumLength = 2)]
            [Display(Name = "Full name")]
            public string Name { get; set; } = "";

            [Range(1, 100, ErrorMessage = "{0} must be between {1} and {2}.")]
            [Display(Name = nameof(Labels.Title), ResourceType = typeof(Labels))]
            public int Quantity { get; set; }

            [RegularExpression(@"^[A-Z]{3}$")] public string Currency { get; set; } = "";

            [Even(Mode.Strict, typeof(int), 3, 5, Factor = -0.5, Marker = '\'', ErrorMessage = "{0} must be even.")]
            public int Count { get; set; }

            [MaxLength(5)] public string Short { get; set; } = "";

            [StringLength(4)] public override string Code { get; set; } = "";

            public string Plain { get; set; } = "";

            private sealed class SecretAttribute : ValidationAttribute { }
            [Secret, Required] public string Hidden { get; set; } = "";
        }
        """;

    [Fact]
    public void Validators_AreEmittedFromValidationAttributes_AndCompileCleanly()
    {
        var (output, diagnostics, run) = Generate(ValidatedModels);

        AssertCompilesCleanly(output);
        string code = Normalize(GeneratedFor(run, "Demo_Row"));

        // Constructor and named arguments, with the display name read from [Display(Name)]
        Assert.Contains("new global::KumikoUI.Core.Data.KumikoAnnotationValidator(\"Name\", static () => \"Full name\",", code);
        Assert.Contains("new global::System.ComponentModel.DataAnnotations.RequiredAttribute() { ErrorMessage = (string)(\"A name is required.\") }", code);
        Assert.Contains("new global::System.ComponentModel.DataAnnotations.StringLengthAttribute((int)(20)) { MinimumLength = (int)(2) }", code);
        // A display name from a resource type is read when a message is formatted, so it follows the culture
        Assert.Contains("KumikoAnnotationValidator(\"Quantity\", static () => global::Demo.Labels.Title,", code);
        Assert.Contains("new global::System.ComponentModel.DataAnnotations.RangeAttribute((int)(1), (int)(100))", code);
        Assert.Contains("KumikoAnnotationValidator(\"Currency\", null,", code);
        Assert.Contains("RegularExpressionAttribute((string)(\"^[A-Z]{3}$\"))", code);
        // Enum, typeof, params array, negative double and escaped char arguments
        Assert.Contains("new global::Demo.EvenAttribute((global::Demo.Mode)((global::Demo.Mode)(4)), (global::System.Type)(typeof(int)), (int[])new int[] { (int)(3), (int)(5) })", code);
        Assert.Contains("Factor = (double)(-0.5d)", code);
        Assert.Contains("Marker = (char)('\\'')", code);
        // An override's own attribute replaces the inherited one of the same type; the others are inherited
        Assert.Contains("KumikoAnnotationValidator(\"Code\", null,\n                        new global::System.ComponentModel.DataAnnotations.StringLengthAttribute((int)(4)),\n                        new global::System.ComponentModel.DataAnnotations.RequiredAttribute())", code);
        // No attributes: no validator
        Assert.Contains("static item => ((global::Demo.Row)item).Plain,\n                    static (item, value) => ((global::Demo.Row)item).Plain = value is null ? default! : (string)value,\n                    null)", code);
    }

    [Fact]
    public void AnAttributeThatNeedsUnreferencedCode_IsGuardedByTheReflectionSwitch()
    {
        var (_, diagnostics, run) = Generate(ValidatedModels);
        string code = GeneratedFor(run, "Demo_Row");

        Assert.Contains("global::KumikoUI.Core.Data.KumikoAccessorRegistry.IsReflectionPropertyAccessSupported ? new global::System.ComponentModel.DataAnnotations.MaxLengthAttribute((int)(5)) : null", code);
        var info = Assert.Single(diagnostics, d => d.Id == "KUMIKO004");
        Assert.Equal(DiagnosticSeverity.Info, info.Severity);
        Assert.Contains("[MaxLength] on 'Row.Short'", info.GetMessage(System.Globalization.CultureInfo.InvariantCulture));
    }

    [Fact]
    public void AnAttributeGeneratedCodeCannotName_IsLeftOut_WithAWarning()
    {
        var (output, diagnostics, run) = Generate(ValidatedModels);
        string code = Normalize(GeneratedFor(run, "Demo_Row"));

        var warning = Assert.Single(diagnostics, d => d.Id == "KUMIKO003");
        Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
        Assert.Contains("[Secret] on 'Row.Hidden'", warning.GetMessage(System.Globalization.CultureInfo.InvariantCulture));
        Assert.NotEqual(Location.None, warning.Location); // points at the attribute
        // The other attributes of the property are still emitted
        Assert.Contains("KumikoAnnotationValidator(\"Hidden\", null,\n                        new global::System.ComponentModel.DataAnnotations.RequiredAttribute())", code);
        Assert.Equal(2, diagnostics.Length);
        AssertCompilesCleanly(output);
    }

    [Fact]
    public void EmittedValidators_RunWithoutReflection()
    {
        var (output, _, _) = Generate(ValidatedModels);
        using var stream = new MemoryStream();
        var emit = output.Emit(stream);
        Assert.True(emit.Success, string.Join(Environment.NewLine, emit.Diagnostics));

        var context = new System.Runtime.Loader.AssemblyLoadContext("validators", isCollectible: true);
        try
        {
            var assembly = context.LoadFromStream(new MemoryStream(stream.ToArray()));
            var rowType = assembly.GetType("Demo.Row")!;
            var provider = (IKumikoAccessorProvider)Activator.CreateInstance(assembly.GetType("KumikoUI.Generated.__KumikoAccessors_Demo_Row")!)!;
            var row = Activator.CreateInstance(rowType)!;
            var strings = KumikoUI.Core.Models.KumikoStrings.Default;
            string? Check(string property, object? value) => provider.GetAccessor(rowType, property)!.Validator?.Validate(row, value, strings)?.ErrorMessage;

            Assert.Equal("A name is required.", Check("Name", ""));
            Assert.Equal("The field Full name must be a string with a minimum length of 2 and a maximum length of 20.", Check("Name", "x"));
            Assert.Null(Check("Name", "Ada"));
            Assert.Equal("Localized title must be between 1 and 100.", Check("Quantity", 0));
            Assert.Null(Check("Quantity", 50));
            Assert.Equal("The field Currency must match the regular expression '^[A-Z]{3}$'.", Check("Currency", "usd"));
            Assert.Equal("Count must be even.", Check("Count", 7));
            Assert.Null(Check("Count", 5)); // excepted by the params argument
            Assert.Equal("The Code field is required.", Check("Code", ""));
            Assert.Null(provider.GetAccessor(rowType, "Plain")!.Validator);
        }
        finally
        {
            context.Unload();
        }
    }

    private static string Normalize(string code) => code.Replace("\r\n", "\n");
}
