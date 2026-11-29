using System.Diagnostics.CodeAnalysis;
using System.Dynamic;

namespace KumikoUI.Core.Data;

/// <summary>
/// Reads and writes the dynamic members of <see cref="DynamicObject"/> rows (property bags that override
/// <see cref="DynamicObject.TryGetMember"/> and <see cref="DynamicObject.TrySetMember"/>), so they bind by member name
/// with no app code. Built in: <see cref="KumikoAccessorRegistry"/> consults it after the dictionary provider, while
/// <see cref="KumikoAccessorRegistry.IsDictionaryRowAccessSupported"/> is true.
/// </summary>
/// <remarks>
/// <para>The provider calls <see cref="DynamicObject.TryGetMember"/> and <see cref="DynamicObject.TrySetMember"/>
/// directly, with binders that only carry the member name. It creates no call sites and runs no dynamic code, so it
/// works under Native AOT and full trimming; binders' fallback methods, which the language runtime would use to bind
/// ordinary members, are never invoked. A CLR property of the row type still wins where it can be found: through
/// generated accessors (<see cref="KumikoGridItemAttribute"/>), a registered provider, or reflection while
/// <see cref="KumikoAccessorRegistry.IsReflectionPropertyAccessSupported"/> is true.</para>
/// <para>Names are matched by the row first (the binder asks for a case-insensitive match, which many implementations
/// ignore), then against <see cref="DynamicObject.GetDynamicMemberNames"/> ignoring case. A member the row does not
/// have reads as null; a write the row refuses fails the edit. Accessors report <see cref="object"/> as their type:
/// set <see cref="Models.KumikoColumn.ValueType"/> to choose what edited text converts to.</para>
/// <para>Other <see cref="IDynamicMetaObjectProvider"/> implementations (for example objects from other dynamic
/// languages) need the dynamic language runtime's call sites, which need dynamic code, and are not supported: read
/// them with <see cref="Models.KumikoColumn.ValueAccessor"/> or copy them into dictionaries.</para>
/// </remarks>
public sealed class KumikoDynamicObjectAccessorProvider : IKumikoAccessorProvider
{
    internal KumikoDynamicObjectAccessorProvider()
    {
    }

    /// <summary>The provider the registry uses.</summary>
    public static KumikoDynamicObjectAccessorProvider Instance { get; } = new();

    /// <summary>
    /// Returns an accessor for the dynamic member <paramref name="propertyName"/> when <paramref name="itemType"/>
    /// derives from <see cref="DynamicObject"/>, otherwise null.
    /// </summary>
    public KumikoPropertyAccessor? GetAccessor(Type itemType, string propertyName)
    {
        ArgumentNullException.ThrowIfNull(itemType);
        ArgumentNullException.ThrowIfNull(propertyName);
        if (!Handles(itemType)) return null;

        var getBinder = new MemberGetBinder(propertyName);
        var setBinder = new MemberSetBinder(propertyName);
        return new KumikoPropertyAccessor(propertyName, typeof(object),
            item => GetMember((DynamicObject)item, getBinder),
            (item, value) => SetMember((DynamicObject)item, setBinder, value));
    }

    /// <summary>Whether rows of <paramref name="itemType"/> are dynamic objects this provider reads.</summary>
    internal static bool Handles(Type itemType) => typeof(DynamicObject).IsAssignableFrom(itemType);

    /// <summary>The dynamic members of <paramref name="row"/> with their values, in the row's own order. Allocates.</summary>
    internal static IEnumerable<KeyValuePair<string, object?>> GetEntries(DynamicObject row)
    {
        foreach (string name in row.GetDynamicMemberNames())
        {
            object? value = row.TryGetMember(new MemberGetBinder(name), out var result) ? result : null;
            yield return new KeyValuePair<string, object?>(name, value);
        }
    }

    private static object? GetMember(DynamicObject item, MemberGetBinder binder)
    {
        if (item.TryGetMember(binder, out var result)) return result;
        return FindName(item, binder.Name) is { } actual && item.TryGetMember(new MemberGetBinder(actual), out result)
            ? result
            : null;
    }

    private static void SetMember(DynamicObject item, MemberSetBinder binder, object? value)
    {
        // An existing member that differs only in case is written, rather than a second member added beside it.
        var target = FindName(item, binder.Name) is { } actual ? new MemberSetBinder(actual) : binder;
        if (!item.TrySetMember(target, value))
            throw new InvalidOperationException($"The row does not accept a value for '{binder.Name}'.");
    }

    /// <summary>
    /// The member name that equals <paramref name="name"/> ignoring case, when the row has no member of exactly that
    /// name; else null.
    /// </summary>
    private static string? FindName(DynamicObject item, string name)
    {
        string? match = null;
        foreach (string member in item.GetDynamicMemberNames())
        {
            if (string.Equals(member, name, StringComparison.Ordinal)) return null;
            if (match == null && string.Equals(member, name, StringComparison.OrdinalIgnoreCase)) match = member;
        }
        return match;
    }

    // The binder constructors are marked RequiresDynamicCode because a binder normally builds a call site, which
    // generates code. These binders never reach a call site: they only carry the member name into TryGetMember and
    // TrySetMember, which are ordinary virtual calls, and their Fallback methods throw. The constructors themselves
    // only store the name. eng/AotSmoke reads and writes a DynamicObject row in a Native AOT publish to prove it.
    private const string BinderJustification =
        "The binder is never used to create a call site; it only passes the member name to DynamicObject.TryGetMember/TrySetMember.";

    /// <summary>Carries the member name to <see cref="DynamicObject.TryGetMember"/>; never binds anything itself.</summary>
    private sealed class MemberGetBinder : GetMemberBinder
    {
        [UnconditionalSuppressMessage("AOT", "IL3050", Justification = BinderJustification)]
        public MemberGetBinder(string name) : base(name, ignoreCase: true)
        {
        }

        public override DynamicMetaObject FallbackGetMember(DynamicMetaObject target, DynamicMetaObject? errorSuggestion) =>
            throw new NotSupportedException("KumikoUI calls DynamicObject.TryGetMember directly and does not bind members.");
    }

    /// <summary>Carries the member name to <see cref="DynamicObject.TrySetMember"/>; never binds anything itself.</summary>
    private sealed class MemberSetBinder : SetMemberBinder
    {
        [UnconditionalSuppressMessage("AOT", "IL3050", Justification = BinderJustification)]
        public MemberSetBinder(string name) : base(name, ignoreCase: true)
        {
        }

        public override DynamicMetaObject FallbackSetMember(DynamicMetaObject target, DynamicMetaObject value, DynamicMetaObject? errorSuggestion) =>
            throw new NotSupportedException("KumikoUI calls DynamicObject.TrySetMember directly and does not bind members.");
    }
}
