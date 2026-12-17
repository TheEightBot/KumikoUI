// Finds public and protected members of KumikoUI types that have the same name as a member they inherit from a UI
// framework's type. `KumikoDataGrid.PreviewKeyDown` once hid `UIElement.PreviewKeyDown`: an app that attached a
// KeyEventHandler to the grid would have stopped compiling, and only the Windows build said so (CS0108), because Uno's
// UIElement and WinUI's do not have the same members. So the base types are read from each framework's own metadata:
// a KumikoUI.Uno assembly is compared with Uno and with WinUI whatever head it was built for, and a KumikoUI.Maui
// assembly with every target framework of MAUI.

using System.Collections.Immutable;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

internal sealed record HiddenMember(string Type, string Member, string BaseType, string Framework, bool Overload)
{
    public override string ToString() =>
        $"{Type}.{Member} {(Overload ? "overloads" : "hides")} {BaseType}.{Member} ({Framework})";
}

/// <summary>A UI framework: the metadata files that define its types, and a base type that must be among them.</summary>
internal sealed record Framework(string Label, string Sentinel, IReadOnlyList<string> Files);

internal sealed class HiddenMemberCheck : IDisposable
{
    // Members that keep a framework member's name on purpose: "Type.Member" without the namespace, and why.
    private static readonly Dictionary<string, string> Allowed = new(StringComparer.Ordinal)
    {
    };

    private readonly List<PEReader> _open = [];
    private readonly Dictionary<string, TypeEntry> _runtime;
    private readonly HashSet<string> _usedExceptions = new(StringComparer.Ordinal);

    public HiddenMemberCheck()
    {
        string trusted = (string?)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")
            ?? throw new InvalidOperationException("The runtime does not say where its assemblies are.");
        _runtime = Index(trusted.Split(Path.PathSeparator).Where(f => f.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)));
    }

    /// <summary>How many types were compared with at least one inherited member, to show that the check did something.</summary>
    public int CheckedTypes { get; private set; }

    /// <summary>The exceptions that matched nothing in the assemblies checked.</summary>
    public IEnumerable<string> UnusedExceptions(IReadOnlySet<string> checkedTypes) =>
        Allowed.Keys.Where(k => checkedTypes.Contains(k[..k.IndexOf('.')]) && !_usedExceptions.Contains(k));

    /// <summary>Compares the types of <paramref name="kumikoAssemblies"/> with the base types <paramref name="framework"/> gives them.</summary>
    public IReadOnlyList<HiddenMember> Find(IReadOnlyList<string> kumikoAssemblies, Framework? framework)
    {
        var kumiko = Index(kumikoAssemblies);
        var platform = framework is null ? [] : Index(framework.Files);
        if (framework is not null && !platform.ContainsKey(framework.Sentinel))
            throw new InvalidOperationException($"{framework.Sentinel} is not in the metadata of {framework.Label}; the package layout probably changed.");

        TypeEntry? Resolve(string name) =>
            kumiko.GetValueOrDefault(name) ?? platform.GetValueOrDefault(name) ?? _runtime.GetValueOrDefault(name);

        var found = new List<HiddenMember>();
        foreach (var type in kumiko.Values.Where(t => t.IsVisibleClass))
        {
            var declared = type.Members().Where(m => !m.IsOverride).ToList();
            if (declared.Count == 0) continue;
            CheckedTypes++;

            string? baseName = type.BaseName;
            while (baseName is not null)
            {
                var ancestor = Resolve(baseName) ?? throw new InvalidOperationException(
                    $"{baseName}, a base type of {type.Name}, is not in the metadata of {framework?.Label ?? "the .NET runtime"}.");
                foreach (var inherited in ancestor.Members().GroupBy(m => m.Name, StringComparer.Ordinal))
                {
                    foreach (var mine in declared.Where(m => m.Name == inherited.Key))
                    {
                        string id = $"{type.Name[(type.Name.LastIndexOf('.') + 1)..]}.{mine.Name}";
                        if (Allowed.ContainsKey(id))
                        {
                            _usedExceptions.Add(id);
                            continue;
                        }
                        // A method hides a method only with the same parameters; with others it joins its overloads.
                        bool overload = mine.Signature is not null && inherited.All(m => m.Signature is not null && m.Signature != mine.Signature);
                        // Equals(T) beside Object.Equals(object) is what IEquatable<T> asks for, and every record has it.
                        if (overload && ancestor.Name == "System.Object") continue;
                        found.Add(new HiddenMember(type.Name, mine.Name, ancestor.Name, framework?.Label ?? ".NET", overload));
                    }
                }
                baseName = ancestor.BaseName;
            }
        }
        return found.Distinct().ToList();
    }

    public void Dispose()
    {
        foreach (var reader in _open) reader.Dispose();
    }

    /// <summary>The assemblies a file references, by simple name.</summary>
    public static IReadOnlySet<string> References(string path)
    {
        using var pe = new PEReader(File.OpenRead(path));
        var reader = pe.GetMetadataReader();
        return reader.AssemblyReferences.Select(h => reader.GetString(reader.GetAssemblyReference(h).Name)).ToHashSet(StringComparer.Ordinal);
    }

    private Dictionary<string, TypeEntry> Index(IEnumerable<string> files)
    {
        var types = new Dictionary<string, TypeEntry>(StringComparer.Ordinal);
        foreach (string file in files)
        {
            var pe = new PEReader(File.OpenRead(file));
            _open.Add(pe);
            if (!pe.HasMetadata) continue;
            var reader = pe.GetMetadataReader();
            foreach (var handle in reader.TypeDefinitions)
            {
                var entry = new TypeEntry(reader, handle);
                types.TryAdd(entry.Name, entry);
            }
        }
        return types;
    }

    /// <summary>A member visible outside its assembly; <paramref name="Signature"/> is a method's parameters, null for other members.</summary>
    private readonly record struct Member(string Name, string? Signature, bool IsOverride);

    private sealed class TypeEntry(MetadataReader reader, TypeDefinitionHandle handle)
    {
        private List<Member>? _members;

        public string Name { get; } = Names.Of(reader, handle);

        /// <summary>The base class; null for System.Object and for an interface.</summary>
        public string? BaseName => Names.Of(reader, reader.GetTypeDefinition(handle).BaseType);

        /// <summary>A class an app can use: public, and so is every type around it.</summary>
        public bool IsVisibleClass
        {
            get
            {
                if (BaseName is null or "System.ValueType" or "System.Enum" or "System.MulticastDelegate") return false;
                for (var h = handle; !h.IsNil; h = reader.GetTypeDefinition(h).GetDeclaringType())
                {
                    var visibility = reader.GetTypeDefinition(h).Attributes & TypeAttributes.VisibilityMask;
                    if (visibility is not (TypeAttributes.Public or TypeAttributes.NestedPublic or TypeAttributes.NestedFamily or TypeAttributes.NestedFamORAssem))
                        return false;
                }
                return true;
            }
        }

        public IReadOnlyList<Member> Members() => _members ??= Read();

        private List<Member> Read()
        {
            var type = reader.GetTypeDefinition(handle);
            var members = new List<Member>();
            foreach (var h in type.GetMethods())
            {
                var method = reader.GetMethodDefinition(h);
                string name = reader.GetString(method.Name);
                if (!IsVisible(method.Attributes) || name is ".ctor" or ".cctor" or "Finalize") continue;
                if ((method.Attributes & MethodAttributes.SpecialName) != 0) continue; // accessors are read with their property or event
                var signature = method.DecodeSignature(Names.Provider, null);
                members.Add(new Member(name, $"`{signature.GenericParameterCount}({string.Join(",", signature.ParameterTypes)})", IsOverride(method.Attributes)));
            }
            foreach (var h in type.GetProperties())
            {
                var property = reader.GetPropertyDefinition(h);
                var accessors = property.GetAccessors();
                Add(reader.GetString(property.Name), accessors.Getter, accessors.Setter);
            }
            foreach (var h in type.GetEvents())
            {
                var e = reader.GetEventDefinition(h);
                Add(reader.GetString(e.Name), e.GetAccessors().Adder, default);
            }
            foreach (var h in type.GetFields())
            {
                var field = reader.GetFieldDefinition(h);
                if ((field.Attributes & FieldAttributes.FieldAccessMask) is FieldAttributes.Public or FieldAttributes.Family or FieldAttributes.FamORAssem)
                    members.Add(new Member(reader.GetString(field.Name), null, false));
            }
            return members;

            void Add(string name, MethodDefinitionHandle first, MethodDefinitionHandle second)
            {
                foreach (var accessor in new[] { first, second })
                {
                    if (accessor.IsNil) continue;
                    var attributes = reader.GetMethodDefinition(accessor).Attributes;
                    if (!IsVisible(attributes)) continue;
                    members.Add(new Member(name, null, IsOverride(attributes)));
                    return;
                }
            }
        }

        private static bool IsVisible(MethodAttributes attributes) =>
            (attributes & MethodAttributes.MemberAccessMask) is MethodAttributes.Public or MethodAttributes.Family or MethodAttributes.FamORAssem;

        private static bool IsOverride(MethodAttributes attributes) =>
            (attributes & (MethodAttributes.Virtual | MethodAttributes.NewSlot)) == MethodAttributes.Virtual;
    }

    /// <summary>Full type names, the same whichever assembly defines the type (nested types as Outer+Inner).</summary>
    private static class Names
    {
        public static readonly SignatureNames Provider = new();

        public static string Of(MetadataReader reader, TypeDefinitionHandle handle)
        {
            var type = reader.GetTypeDefinition(handle);
            string name = reader.GetString(type.Name);
            var outer = type.GetDeclaringType();
            return outer.IsNil ? Join(reader.GetString(type.Namespace), name) : Of(reader, outer) + "+" + name;
        }

        public static string Of(MetadataReader reader, TypeReferenceHandle handle)
        {
            var type = reader.GetTypeReference(handle);
            string name = reader.GetString(type.Name);
            return type.ResolutionScope.Kind == HandleKind.TypeReference
                ? Of(reader, (TypeReferenceHandle)type.ResolutionScope) + "+" + name
                : Join(reader.GetString(type.Namespace), name);
        }

        public static string? Of(MetadataReader reader, EntityHandle handle) => handle.Kind switch
        {
            _ when handle.IsNil => null,
            HandleKind.TypeDefinition => Of(reader, (TypeDefinitionHandle)handle),
            HandleKind.TypeReference => Of(reader, (TypeReferenceHandle)handle),
            // A constructed generic base: its definition has the members.
            HandleKind.TypeSpecification => reader.GetTypeSpecification((TypeSpecificationHandle)handle).DecodeSignature(Provider, null) is var name
                && name.IndexOf('<') is >= 0 and var bracket ? name[..bracket] : name,
            _ => throw new BadImageFormatException($"Unexpected base type {handle.Kind}."),
        };

        private static string Join(string ns, string name) => ns.Length == 0 ? name : ns + "." + name;
    }

    private sealed class SignatureNames : ISignatureTypeProvider<string, object?>
    {
        public string GetArrayType(string elementType, ArrayShape shape) => $"{elementType}[{shape.Rank}]";
        public string GetByReferenceType(string elementType) => elementType + "&";
        public string GetFunctionPointerType(MethodSignature<string> signature) => "fn*";
        public string GetGenericInstantiation(string genericType, ImmutableArray<string> typeArguments) => $"{genericType}<{string.Join(",", typeArguments)}>";
        public string GetGenericMethodParameter(object? genericContext, int index) => "!!" + index;
        public string GetGenericTypeParameter(object? genericContext, int index) => "!" + index;
        public string GetModifiedType(string modifier, string unmodifiedType, bool isRequired) => unmodifiedType;
        public string GetPinnedType(string elementType) => elementType;
        public string GetPointerType(string elementType) => elementType + "*";
        public string GetPrimitiveType(PrimitiveTypeCode typeCode) => typeCode.ToString();
        public string GetSZArrayType(string elementType) => elementType + "[]";
        public string GetTypeFromDefinition(MetadataReader reader, TypeDefinitionHandle handle, byte rawTypeKind) => Names.Of(reader, handle);
        public string GetTypeFromReference(MetadataReader reader, TypeReferenceHandle handle, byte rawTypeKind) => Names.Of(reader, handle);
        public string GetTypeFromSpecification(MetadataReader reader, object? genericContext, TypeSpecificationHandle handle, byte rawTypeKind) =>
            reader.GetTypeSpecification(handle).DecodeSignature(this, genericContext);
    }
}
