using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;

namespace KumikoUI.Core.Data;

/// <summary>
/// Resolves how the grid reads and writes item properties named by a path such as
/// <c>"Name"</c> or <c>"Address.City"</c>.
/// </summary>
/// <remarks>
/// Each path segment is resolved, in order, from:
/// <list type="number">
/// <item>providers registered for the item's type or one of its base types (<see cref="Register"/>),
/// including the ones the <c>[KumikoGridItem]</c> source generator registers;</item>
/// <item>providers added for every type (<see cref="AddProvider"/>);</item>
/// <item>the built-in row providers, while <see cref="IsDictionaryRowAccessSupported"/> is true: dictionary entries by
/// key (<see cref="KumikoDictionaryAccessorProvider"/>), then the dynamic members of a <see cref="System.Dynamic.DynamicObject"/>
/// (<see cref="KumikoDynamicObjectAccessorProvider"/>; a CLR property that reflection finds comes first for those);</item>
/// <item>reflection, when <see cref="IsReflectionPropertyAccessSupported"/> is true.</item>
/// </list>
/// A column's <see cref="Models.KumikoColumn.ValueAccessor"/> and <see cref="Models.KumikoColumn.ValueSetter"/>
/// take precedence over all of these.
/// </remarks>
public static class KumikoAccessorRegistry
{
    /// <summary>
    /// The <see cref="AppContext"/> switch (and <c>RuntimeHostConfigurationOption</c>) that turns the
    /// reflection fallback off. The KumikoUI.Core package sets it to false for Native AOT and
    /// <c>TrimMode=full</c> publishes; override it with the <c>KumikoReflectionPropertyAccess</c>
    /// MSBuild property.
    /// </summary>
    public const string ReflectionSwitchName = "KumikoUI.Core.IsReflectionPropertyAccessSupported";

    /// <summary>
    /// The <see cref="AppContext"/> switch (and <c>RuntimeHostConfigurationOption</c>) that turns the built-in
    /// dictionary and <see cref="System.Dynamic.DynamicObject"/> row providers off. They are on by default; set the
    /// <c>KumikoDictionaryRowAccess</c> MSBuild property to false to bind a dictionary type's own CLR properties (such as
    /// <c>Count</c>) instead of its entries.
    /// </summary>
    public const string DictionaryRowsSwitchName = "KumikoUI.Core.IsDictionaryRowAccessSupported";

    private static readonly object s_gate = new();
    private static readonly Dictionary<Type, IKumikoAccessorProvider> s_typeProviders = new();
    private static readonly List<IKumikoAccessorProvider> s_globalProviders = new();
    private static readonly ConcurrentDictionary<(Type Type, string Name), KumikoPropertyAccessor?> s_segments = new();
    private static readonly ConcurrentDictionary<(Type Type, string Path), KumikoValuePath> s_paths = new();
    private static readonly ConcurrentDictionary<(Type Type, string Name), bool> s_reportedMissing = new();
    private static readonly ConcurrentDictionary<(Type Type, string Name), IKumikoPropertyValidator?> s_validators = new();
    private static readonly ConcurrentDictionary<Type, bool> s_reportedNoValidators = new();
    private static int s_version;

    /// <summary>
    /// Whether properties without a registered accessor are read and written through reflection.
    /// True unless the <see cref="ReflectionSwitchName"/> switch is false. When it is false, such a
    /// property reads as null, cannot be written, and a warning is traced once per type and property.
    /// </summary>
    [FeatureSwitchDefinition(ReflectionSwitchName)]
    [FeatureGuard(typeof(RequiresUnreferencedCodeAttribute))]
    [UnconditionalSuppressMessage("Trimming", "IL4000",
        Justification = "The KumikoUI.Core build targets set this switch to false (RuntimeHostConfigurationOption, " +
                        "Trim=true) for Native AOT and TrimMode=full, so the trimmer removes the reflection path; " +
                        "partial trimming keeps app types' metadata, which the reflection path reads.")]
    public static bool IsReflectionPropertyAccessSupported =>
        !AppContext.TryGetSwitch(ReflectionSwitchName, out bool enabled) || enabled;

    /// <summary>
    /// Whether rows that are string-keyed dictionaries (including <see cref="System.Dynamic.ExpandoObject"/>) or
    /// <see cref="System.Dynamic.DynamicObject"/>s are read by key through <see cref="KumikoDictionaryAccessorProvider"/>
    /// and <see cref="KumikoDynamicObjectAccessorProvider"/>. True unless the <see cref="DictionaryRowsSwitchName"/>
    /// switch is false. Both providers are reflection-free, so they answer whatever
    /// <see cref="IsReflectionPropertyAccessSupported"/> is.
    /// </summary>
    [FeatureSwitchDefinition(DictionaryRowsSwitchName)]
    public static bool IsDictionaryRowAccessSupported =>
        !AppContext.TryGetSwitch(DictionaryRowsSwitchName, out bool enabled) || enabled;

    /// <summary>
    /// Registers the accessor provider for <paramref name="itemType"/> and the types derived from it.
    /// The last registration for a type wins.
    /// </summary>
    public static void Register(Type itemType, IKumikoAccessorProvider provider)
    {
        ArgumentNullException.ThrowIfNull(itemType);
        ArgumentNullException.ThrowIfNull(provider);
        lock (s_gate)
        {
            s_typeProviders[itemType] = provider;
            ClearCaches();
        }
    }

    /// <summary>
    /// Adds a provider consulted for every item type after the type-specific ones, for example one
    /// that reads dictionary entries.
    /// </summary>
    public static void AddProvider(IKumikoAccessorProvider provider)
    {
        ArgumentNullException.ThrowIfNull(provider);
        lock (s_gate)
        {
            s_globalProviders.Add(provider);
            ClearCaches();
        }
    }

    /// <summary>Changes whenever registrations change, invalidating paths cached outside the registry.</summary>
    internal static int Version => Volatile.Read(ref s_version);

    /// <summary>Returns the resolved path for <paramref name="itemType"/>, cached.</summary>
    internal static KumikoValuePath GetPath(Type itemType, string path) =>
        s_paths.GetOrAdd((itemType, path), static key => new KumikoValuePath(key.Type, key.Path));

    /// <summary>Returns the accessor for one path segment of <paramref name="type"/>, or null; cached.</summary>
    internal static KumikoPropertyAccessor? GetSegmentAccessor(Type type, string name) =>
        s_segments.GetOrAdd((type, name), static key => ResolveSegment(key.Type, key.Name));

    /// <summary>Forgets every resolved accessor (after a registration, or in tests).</summary>
    internal static void ClearCaches()
    {
        s_segments.Clear();
        s_paths.Clear();
        s_reportedMissing.Clear();
        s_validators.Clear();
        s_reportedNoValidators.Clear();
        Interlocked.Increment(ref s_version);
    }

    /// <summary>
    /// The validator of the property <paramref name="accessor"/> reads on <paramref name="type"/>, or null: the one
    /// the accessor states (generated accessors always do), else one built from the property's DataAnnotations
    /// attributes through reflection when <see cref="IsReflectionPropertyAccessSupported"/>; cached. With reflection
    /// off, such a type's attributes are not checked and a warning is traced once per type.
    /// </summary>
    internal static IKumikoPropertyValidator? GetValidator(Type type, KumikoPropertyAccessor accessor)
    {
        if (accessor.DeclaresValidator) return accessor.Validator;
        return s_validators.GetOrAdd((type, accessor.Name), static key => ResolveValidator(key.Type, key.Name));
    }

    private static IKumikoPropertyValidator? ResolveValidator(Type type, string name)
    {
        if (IsReflectionPropertyAccessSupported)
            return ReflectionValidatorFactory.Create(type, name);

        if (s_reportedNoValidators.TryAdd(type, true))
        {
            Trace.TraceWarning(
                $"KumikoUI: the DataAnnotations validation attributes of {type.FullName} are not checked: its accessors " +
                $"state no validators and reflection property access is disabled ({ReflectionSwitchName}=false, the " +
                "default for Native AOT and full trimming). Mark the type with [KumikoGridItem], or create its accessors " +
                "with a KumikoAnnotationValidator.");
        }
        return null;
    }

    private static KumikoPropertyAccessor? ResolveSegment(Type type, string name)
    {
        IKumikoAccessorProvider[] globals;
        List<IKumikoAccessorProvider>? typed = null;
        lock (s_gate)
        {
            for (var t = type; t != null; t = t.BaseType)
            {
                if (s_typeProviders.TryGetValue(t, out var provider))
                    (typed ??= new()).Add(provider);
            }
            globals = s_globalProviders.ToArray();
        }

        if (typed != null)
        {
            foreach (var provider in typed)
            {
                if (provider.GetAccessor(type, name) is { } accessor)
                    return accessor;
            }
        }

        foreach (var provider in globals)
        {
            if (provider.GetAccessor(type, name) is { } accessor)
                return accessor;
        }

        if (IsDictionaryRowAccessSupported)
        {
            if (KumikoDictionaryAccessorProvider.Instance.GetAccessor(type, name) is { } entry)
                return entry;

            if (KumikoDynamicObjectAccessorProvider.Handles(type))
            {
                // As with the language runtime, an ordinary member of the dynamic object wins over a dynamic one.
                if (IsReflectionPropertyAccessSupported && ReflectionAccessorFactory.Create(type, name) is { } clr)
                    return clr;
                return KumikoDynamicObjectAccessorProvider.Instance.GetAccessor(type, name);
            }
        }

        if (IsReflectionPropertyAccessSupported)
            return ReflectionAccessorFactory.Create(type, name);

        ReportMissing(type, name);
        return null;
    }

    private static void ReportMissing(Type type, string name)
    {
        if (!s_reportedMissing.TryAdd((type, name), true)) return;
        if (typeof(System.Dynamic.IDynamicMetaObjectProvider).IsAssignableFrom(type) &&
            !KumikoDynamicObjectAccessorProvider.Handles(type))
        {
            Trace.TraceWarning(
                $"KumikoUI: no accessor for member '{name}' of {type.FullName}: dynamic objects other than " +
                "System.Dynamic.DynamicObject need the dynamic language runtime, which is not used. Set " +
                "KumikoColumn.ValueAccessor/ValueSetter, copy the rows into dictionaries, or register an IKumikoAccessorProvider.");
            return;
        }
        Trace.TraceWarning(
            $"KumikoUI: no accessor for property '{name}' of {type.FullName}, and reflection property access is " +
            $"disabled ({ReflectionSwitchName}=false, the default for Native AOT and full trimming). Mark the type " +
            "with [KumikoGridItem], set KumikoColumn.ValueAccessor/ValueSetter, or register an IKumikoAccessorProvider.");
    }
}
