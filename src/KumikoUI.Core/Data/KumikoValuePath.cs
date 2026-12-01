namespace KumikoUI.Core.Data;

/// <summary>
/// A property path (<c>"Name"</c>, <c>"Address.City"</c>) resolved for one root item type. Segments whose
/// declaring type is known up front are resolved once; the rest are resolved per call from the runtime
/// type of the intermediate value. A null intermediate value reads as null and cannot be written.
/// </summary>
internal sealed class KumikoValuePath
{
    private readonly string[] _names;
    private readonly KumikoPropertyAccessor?[] _accessors;

    public KumikoValuePath(Type rootType, string path)
    {
        RootType = rootType;
        Path = path;
        Version = KumikoAccessorRegistry.Version;
        _names = string.IsNullOrEmpty(path) ? Array.Empty<string>() : path.Split('.');
        _accessors = new KumikoPropertyAccessor?[_names.Length];

        Type? declaringType = rootType;
        for (int i = 0; i < _names.Length && declaringType != null; i++)
        {
            var accessor = KumikoAccessorRegistry.GetSegmentAccessor(declaringType, _names[i]);
            _accessors[i] = accessor;
            // A value typed as object or an interface may be anything; resolve the next segment per call.
            declaringType = accessor?.PropertyType is { } next && next != typeof(object) && !next.IsInterface
                ? next
                : null;
        }
    }

    /// <summary>The item type the path was resolved for.</summary>
    public Type RootType { get; }

    /// <summary>The path this instance resolves.</summary>
    public string Path { get; }

    /// <summary>The <see cref="KumikoAccessorRegistry.Version"/> the path was resolved under.</summary>
    public int Version { get; }

    /// <summary>Whether this resolution still applies to <paramref name="itemType"/> and <paramref name="path"/>.</summary>
    public bool IsCurrentFor(Type itemType, string path) =>
        RootType == itemType && Version == KumikoAccessorRegistry.Version && string.Equals(Path, path, StringComparison.Ordinal);

    /// <summary>
    /// The declared type of the last segment when it is known up front, otherwise null. An empty path
    /// (the item itself) has no value type.
    /// </summary>
    public Type? ValueType => _names.Length > 0 ? _accessors[^1]?.PropertyType : null;

    /// <summary>Reads the value at the path; the item itself for an empty path.</summary>
    public object? GetValue(object item)
    {
        object? current = item;
        for (int i = 0; i < _names.Length; i++)
        {
            if (current is null) return null;
            var accessor = Accessor(i, current);
            if (accessor is null) return null;
            current = accessor.GetValue(current);
        }
        return current;
    }

    /// <summary>
    /// Writes <paramref name="value"/> at the path, converting it to the property type when needed.
    /// Returns false when the path cannot be written (unknown or read-only property, null intermediate
    /// value, empty path, a value that does not convert, or a setter that throws).
    /// </summary>
    public bool TrySetValue(object item, object? value) =>
        TrySetValue(item, value, System.Globalization.CultureInfo.InvariantCulture, out _);

    /// <summary>
    /// Writes <paramref name="value"/> at the path, converting it to the property type with
    /// <see cref="KumikoValueConverter"/> in <paramref name="culture"/>. On failure <paramref name="error"/>
    /// says why: the conversion's message, the setter's exception message, or null when the path cannot be
    /// written at all (unknown or read-only property, null intermediate value, empty path).
    /// </summary>
    public bool TrySetValue(object item, object? value, System.Globalization.CultureInfo culture, out string? error) =>
        TrySetValue(item, value, culture, KumikoUI.Core.Models.KumikoStrings.Default, out error);

    /// <summary>
    /// Writes <paramref name="value"/> at the path like
    /// <see cref="TrySetValue(object, object?, System.Globalization.CultureInfo, out string?)"/>, with the
    /// conversion's messages taken from <paramref name="strings"/>.
    /// </summary>
    public bool TrySetValue(object item, object? value, System.Globalization.CultureInfo culture, KumikoUI.Core.Models.KumikoStrings strings, out string? error) =>
        TrySetValue(item, value, valueType: null, culture, strings, out error);

    /// <summary>
    /// Writes <paramref name="value"/> at the path like
    /// <see cref="TrySetValue(object, object?, System.Globalization.CultureInfo, KumikoUI.Core.Models.KumikoStrings, out string?)"/>.
    /// When the last segment's accessor reports <see cref="object"/> (dictionary, dynamic and data rows), the value is
    /// converted to <paramref name="valueType"/> (the column's <see cref="KumikoUI.Core.Models.KumikoColumn.ValueType"/>)
    /// when it is set, else to the runtime type of the current value, else stored as it is; null is stored as it is.
    /// </summary>
    public bool TrySetValue(object item, object? value, Type? valueType, System.Globalization.CultureInfo culture, KumikoUI.Core.Models.KumikoStrings strings, out string? error)
    {
        error = null;
        if (_names.Length == 0) return false;

        object? parent = item;
        for (int i = 0; i < _names.Length - 1; i++)
        {
            if (parent is null) return false;
            var accessor = Accessor(i, parent);
            if (accessor is null) return false;
            parent = accessor.GetValue(parent);
        }
        if (parent is null) return false;

        var last = Accessor(_names.Length - 1, parent);
        if (last is null || !last.CanWrite) return false;

        // An object-typed slot (a dictionary entry, a dynamic member) takes null as it is, and converts other values
        // to the column's ValueType, else to the type of the value it holds, else stores them as they are.
        var targetType = last.PropertyType;
        if (targetType == typeof(object) && value is not null)
            targetType = valueType ?? (last.CanRead ? last.GetValue(parent)?.GetType() : null) ?? typeof(object);

        if (!(value is null ? !targetType.IsValueType || Nullable.GetUnderlyingType(targetType) != null
                            : targetType.IsInstanceOfType(value)))
        {
            if (!KumikoValueConverter.TryConvert(value, targetType, culture, strings, out value, out error))
                return false;
        }

        try
        {
            return last.SetValue(parent, value);
        }
        catch (Exception ex) when (ex is not (OutOfMemoryException or InsufficientExecutionStackException))
        {
            // A throwing setter (validation in the item, a wrong-typed value) leaves the item unchanged;
            // its message is the reason the edit is refused.
            error = (ex as System.Reflection.TargetInvocationException)?.InnerException?.Message ?? ex.Message;
            return false;
        }
    }

    /// <summary>
    /// Finds the object that declares the last segment and its accessor (for <c>"Address.City"</c>, the address and
    /// the <c>City</c> accessor). False for an empty path, a null intermediate value or an unknown property.
    /// </summary>
    public bool TryGetLastSegment(object item, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out object? target,
        [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out KumikoPropertyAccessor? accessor)
    {
        target = null;
        accessor = null;
        if (_names.Length == 0) return false;

        object? parent = item;
        for (int i = 0; i < _names.Length - 1; i++)
        {
            if (parent is null) return false;
            var segment = Accessor(i, parent);
            if (segment is null) return false;
            parent = segment.GetValue(parent);
        }
        if (parent is null) return false;

        accessor = Accessor(_names.Length - 1, parent);
        if (accessor is null) return false;
        target = parent;
        return true;
    }

    /// <summary>
    /// Whether <see cref="TrySetValue(object, object?)"/> can write the path on <paramref name="item"/>: the path is not
    /// empty, every intermediate value is set and the last property has a setter.
    /// </summary>
    public bool CanWrite(object item)
    {
        if (_names.Length == 0) return false;
        object? parent = item;
        for (int i = 0; i < _names.Length - 1; i++)
        {
            if (parent is null) return false;
            var accessor = Accessor(i, parent);
            if (accessor is null) return false;
            parent = accessor.GetValue(parent);
        }
        return parent is not null && Accessor(_names.Length - 1, parent) is { CanWrite: true };
    }

    private KumikoPropertyAccessor? Accessor(int index, object instance) =>
        _accessors[index] ?? KumikoAccessorRegistry.GetSegmentAccessor(instance.GetType(), _names[index]);
}
