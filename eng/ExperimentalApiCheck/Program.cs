// Fails when a package-validation baseline suppression targets an API that is not experimental.
//
//   dotnet run --project eng/ExperimentalApiCheck -c Release [-- --package <Package>...]
//       Checks src/<Package>/CompatibilitySuppressions.xml of every shipped library (or only the named ones) against
//       the baseline package (PackageValidationBaselineVersion in Directory.Build.props) in the NuGet package folder.
//       Run it after `dotnet pack` of those packages, which downloads the baseline packages.
//   dotnet run --project eng/ExperimentalApiCheck -c Release -- <CompatibilitySuppressions.xml> <baseline package folder>
//       Checks one file against one extracted baseline package (used by Fixture/verify.sh).
//
// Exit codes: 0 every baseline suppression targets experimental API, 1 at least one does not, 2 bad usage or an
// unreadable file.
//
// An API is experimental when it, the property or event an accessor belongs to, a containing type, or its assembly
// carries System.Diagnostics.CodeAnalysis.ExperimentalAttribute with a diagnostic id starting with KUMIKOEXP, in the
// baseline assembly (what apps compiled against). The ids are listed in docs/VERSIONING.md. Roslyn resolves the
// documentation ids package validation writes (DocumentationCommentId), so nothing is loaded or executed.

using System.Collections.Immutable;
using System.Reflection;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

const string ExperimentalAttribute = "System.Diagnostics.CodeAnalysis.ExperimentalAttribute";
const string IdPrefix = "KUMIKOEXP";

List<string> packages = [];
bool explicitFile = args.Length == 2 && args[0] != "--package";
if (!explicitFile)
{
    for (int i = 0; i < args.Length; i++)
    {
        if (args[i] == "--package" && i + 1 < args.Length)
        {
            packages.Add(args[++i]);
        }
        else
        {
            packages.Clear();
            args = ["--help"];
            break;
        }
    }
}

if (args.Any(a => a is "-h" or "--help"))
{
    Console.Error.WriteLine("usage: ExperimentalApiCheck [--package <Package>]...");
    Console.Error.WriteLine("       ExperimentalApiCheck <CompatibilitySuppressions.xml> <baseline package folder>");
    return 2;
}

try
{
    List<(string File, string Baseline)> checks = [];
    if (explicitFile)
    {
        checks.Add((args[0], args[1]));
    }
    else
    {
        string root = FindRepositoryRoot();
        string packageRoot = Metadata("NuGetPackageRoot");
        string baselineVersion = Metadata("PackageValidationBaselineVersion");
        foreach (string project in Directory.GetDirectories(Path.Combine(root, "src")).Order(StringComparer.Ordinal))
        {
            string file = Path.Combine(project, "CompatibilitySuppressions.xml");
            if (packages.Count > 0 && !packages.Contains(Path.GetFileName(project), StringComparer.Ordinal))
            {
                continue;
            }

            if (!File.Exists(file))
            {
                continue;
            }

            // The package folder is only needed when the file has baseline suppressions (checked below).
            string id = Path.GetFileName(project);
            checks.Add((file, Path.Combine(packageRoot, id.ToLowerInvariant(), baselineVersion)));
        }

        if (checks.Count == 0)
        {
            Console.WriteLine("No CompatibilitySuppressions.xml under src/: nothing to check.");
            return 0;
        }
    }

    int failures = 0;
    int checkedCount = 0;
    foreach ((string file, string baseline) in checks)
    {
        foreach (XElement suppression in XDocument.Load(file).Root!.Elements("Suppression"))
        {
            if (!string.Equals((string?)suppression.Element("IsBaselineSuppression"), "true", StringComparison.OrdinalIgnoreCase))
            {
                continue; // Compares two target frameworks of the same package, not a change against the baseline.
            }

            string diagnostic = (string?)suppression.Element("DiagnosticId") ?? "?";
            string target = (string?)suppression.Element("Target") ?? "";
            string left = (string?)suppression.Element("Left") ?? "";
            checkedCount++;
            if (!Directory.Exists(baseline))
            {
                Console.Error.WriteLine($"{file}: baseline package folder {baseline} not found; run dotnet pack first, which downloads it.");
                return 2;
            }

            string? reason = Check(Path.Combine(baseline, left), target, out string? experimentalId);
            if (reason is null)
            {
                Console.WriteLine($"ok    {diagnostic} {target} ({experimentalId}, {left})");
            }
            else
            {
                failures++;
                Console.Error.WriteLine($"{file}: error: {diagnostic} {target} ({left}): {reason}");
            }
        }
    }

    Console.WriteLine($"{checkedCount} baseline suppression(s) checked, {failures} on API that is not experimental.");
    if (failures > 0)
    {
        Console.Error.WriteLine("Only API marked [Experimental(\"KUMIKOEXP...\")] in the baseline release may change in a minor release (docs/VERSIONING.md).");
    }

    return failures == 0 ? 0 : 1;
}
catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Xml.XmlException or InvalidOperationException)
{
    Console.Error.WriteLine(ex.Message);
    return 2;
}

static string? Check(string assemblyPath, string target, out string? experimentalId)
{
    experimentalId = null;
    if (!File.Exists(assemblyPath))
    {
        return $"baseline assembly {assemblyPath} not found";
    }

    Compilation compilation = CreateCompilation(assemblyPath, out IAssemblySymbol? baselineAssembly);
    if (baselineAssembly is null)
    {
        return $"{assemblyPath} could not be read as an assembly";
    }

    // Attribute-level diagnostics write "<member id>:[<attribute id>]"; the member is what was changed.
    string id = target;
    int attributePart = id.IndexOf(":[", StringComparison.Ordinal);
    if (attributePart >= 0)
    {
        id = id[..attributePart];
    }

    ISymbol? symbol = Resolve(id, compilation, baselineAssembly);

    // A member whose signature names a type the compilation cannot resolve (a host package's framework types)
    // is not found by its id; its containing type still is, and a control is marked experimental as a whole.
    symbol ??= Resolve(ContainingTypeId(id), compilation, baselineAssembly);
    if (symbol is null)
    {
        return "the API was not found in the baseline assembly";
    }

    experimentalId = FindExperimentalId(symbol);
    return experimentalId is null ? "the API is not marked [Experimental] with a KUMIKOEXP id in the baseline" : null;
}

static ISymbol? Resolve(string? id, Compilation compilation, IAssemblySymbol assembly)
{
    if (string.IsNullOrEmpty(id))
    {
        return null;
    }

    ImmutableArray<ISymbol> symbols = DocumentationCommentId.GetSymbolsForDeclarationId(id, compilation);
    return symbols.FirstOrDefault(s => SymbolEqualityComparer.Default.Equals(s.ContainingAssembly, assembly));
}

static string? ContainingTypeId(string id)
{
    if (id.Length < 3 || id[1] != ':' || id[0] == 'T' || id[0] == 'N')
    {
        return null;
    }

    string name = id[2..];
    int parameters = name.IndexOf('(');
    if (parameters >= 0)
    {
        name = name[..parameters];
    }

    int lastDot = name.LastIndexOf('.');
    return lastDot > 0 ? "T:" + name[..lastDot] : null;
}

static string? FindExperimentalId(ISymbol symbol)
{
    List<ISymbol> chain = [symbol];
    if (symbol is IMethodSymbol { AssociatedSymbol: { } associated })
    {
        chain.Add(associated);
    }

    for (INamedTypeSymbol? type = symbol as INamedTypeSymbol ?? symbol.ContainingType; type is not null; type = type.ContainingType)
    {
        chain.Add(type);
    }

    chain.Add(symbol.ContainingAssembly);
    chain.Add(symbol.ContainingModule);

    foreach (ISymbol candidate in chain)
    {
        foreach (AttributeData attribute in candidate.GetAttributes())
        {
            if (attribute.AttributeClass?.ToDisplayString() == ExperimentalAttribute
                && attribute.ConstructorArguments is [{ Value: string diagnosticId }]
                && diagnosticId.StartsWith(IdPrefix, StringComparison.Ordinal))
            {
                return diagnosticId;
            }
        }
    }

    return null;
}

static Compilation CreateCompilation(string assemblyPath, out IAssemblySymbol? baselineAssembly)
{
    // The baseline assembly, the other assemblies of the same package folder, and the running runtime's assemblies,
    // so signatures that use BCL types or the package's own types resolve.
    string full = Path.GetFullPath(assemblyPath);
    HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);
    List<MetadataReference> references = [];
    PortableExecutableReference baseline = MetadataReference.CreateFromFile(full);
    references.Add(baseline);
    seen.Add(Path.GetFileName(full));
    foreach (string sibling in Directory.GetFiles(Path.GetDirectoryName(full)!, "*.dll"))
    {
        if (seen.Add(Path.GetFileName(sibling)))
        {
            references.Add(MetadataReference.CreateFromFile(sibling));
        }
    }

    string platform = (string?)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") ?? "";
    foreach (string path in platform.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
    {
        if (seen.Add(Path.GetFileName(path)))
        {
            references.Add(MetadataReference.CreateFromFile(path));
        }
    }

    CSharpCompilation compilation = CSharpCompilation.Create("ExperimentalApiCheck", references: references);
    baselineAssembly = compilation.GetAssemblyOrModuleSymbol(baseline) as IAssemblySymbol;
    return compilation;
}

static string FindRepositoryRoot()
{
    for (DirectoryInfo? dir = new(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
    {
        if (File.Exists(Path.Combine(dir.FullName, "KumikoUI.sln")))
        {
            return dir.FullName;
        }
    }

    throw new InvalidOperationException("KumikoUI.sln not found above " + AppContext.BaseDirectory);
}

static string Metadata(string key) =>
    typeof(Program).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a => a.Key == key)?.Value
    ?? throw new InvalidOperationException($"Assembly metadata {key} missing; build the tool with its csproj.");
