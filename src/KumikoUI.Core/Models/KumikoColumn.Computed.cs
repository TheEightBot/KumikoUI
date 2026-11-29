using System.Runtime.CompilerServices;
using KumikoUI.Core.Data;
using KumikoUI.Core.Data.Expressions;

namespace KumikoUI.Core.Models;

// Computed and unbound columns (#378): a value computer, an expression, or per-item storage kept in the column.
public partial class KumikoColumn
{
    /// <summary>
    /// A computation of the cell value, typically a shared XAML resource:
    /// <c>ValueComputer="{StaticResource AgeFromBirthDate}"</c>. It is used for display, sorting, grouping,
    /// filtering, searching, summaries, copying and export, after <see cref="ValueAccessor"/> and before
    /// <see cref="Expression"/>, <see cref="IsUnbound"/> storage and <see cref="PropertyName"/>. Edits are written
    /// through <see cref="IKumikoValueComputer.TrySetValue"/> when <see cref="IKumikoValueComputer.CanSetValue"/>
    /// allows it (a <see cref="ValueSetter"/> takes precedence); otherwise the column is read-only, unless it is
    /// also unbound, in which case the edit is stored in the column.
    /// </summary>
    public IKumikoValueComputer? ValueComputer
    {
        get => _valueComputer;
        set
        {
            if (ReferenceEquals(_valueComputer, value)) return;
            _valueComputer = value;
            RebuildComputedAccessor();
            RaisePropertyChanged(nameof(ValueComputer));
        }
    }
    private IKumikoValueComputer? _valueComputer;

    /// <summary>
    /// An expression over the item's properties that computes the cell value, for example
    /// <c>Quantity * UnitPrice</c>, <c>FirstName + ' ' + LastName</c> or <c>Stock &lt; 10 ? 'Reorder' : 'OK'</c>.
    /// Null or empty (the default) means none.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Supported: property paths (<c>Address.City</c>, or <c>[Address.City]</c> in brackets for a name that is also a
    /// keyword), numeric literals (invariant culture), string literals in single or double quotes, <c>true</c>,
    /// <c>false</c>, <c>null</c>, parentheses, and the operators below, from highest to lowest precedence:
    /// unary <c>-</c> <c>+</c> <c>!</c>/<c>not</c>; <c>*</c> <c>/</c> <c>%</c>; <c>+</c> <c>-</c>;
    /// <c>&lt;</c> <c>&lt;=</c> <c>&gt;</c> <c>&gt;=</c>; <c>==</c> (or <c>=</c>) <c>!=</c> (or <c>&lt;&gt;</c>);
    /// <c>&amp;&amp;</c>/<c>and</c>; <c>||</c>/<c>or</c>; <c>??</c>; <c>?:</c>. In XAML, write <c>&lt;</c> as
    /// <c>&amp;lt;</c> and <c>&amp;&amp;</c> as <c>and</c>. Method calls are not supported.
    /// </para>
    /// <para>
    /// Numbers of any type mix: arithmetic is exact (<see cref="decimal"/>) when both operands are integral or
    /// decimal, and <see cref="double"/> when either is floating-point. Arithmetic with null gives null;
    /// <c>+</c> with a string operand concatenates (null as empty, other values in the invariant culture). Dates
    /// subtract to a <see cref="TimeSpan"/> and take a <see cref="TimeSpan"/> added or subtracted. Comparisons give
    /// a Boolean (an ordering comparison with null is false); <c>&amp;&amp;</c>, <c>||</c>, <c>!</c> and <c>?:</c>
    /// take Booleans, with null as false.
    /// </para>
    /// <para>
    /// Properties are read through <see cref="KumikoAccessorRegistry"/> and resolved once per item type, and the
    /// expression is evaluated by walking its parsed tree, with no runtime code generation, so it works under Native
    /// AOT and full trimming. A syntax error throws <see cref="KumikoExpressionException"/> when the expression is
    /// assigned. An error while evaluating it for an item (an unknown property, a type mismatch, a division by zero)
    /// is not thrown: the cell reads as null and the error is reported through
    /// <see cref="KumikoSource.UnboundValueRequested"/>, whose handler may supply the value.
    /// </para>
    /// <para>
    /// The cells of an item refresh when it raises <c>PropertyChanged</c> for a property the expression reads, and
    /// only then; a sort, filter or grouping by the column is reapplied at the same time. Expression columns are
    /// read-only unless a <see cref="ValueSetter"/> or <see cref="ValueComputer"/> write-back is set. The precedence
    /// of value sources is <see cref="ValueAccessor"/>, <see cref="ValueComputer"/>, <see cref="Expression"/>,
    /// <see cref="IsUnbound"/> storage, then <see cref="PropertyName"/>.
    /// </para>
    /// </remarks>
    /// <exception cref="KumikoExpressionException">The expression has a syntax error.</exception>
    public string? Expression
    {
        get => _expressionText;
        set
        {
            if (string.Equals(_expressionText, value, StringComparison.Ordinal)) return;
            var parsed = string.IsNullOrWhiteSpace(value) ? null : ColumnExpression.Parse(value); // throws before any change
            _expressionText = value;
            _expression = parsed;
            RebuildComputedAccessor();
            RaisePropertyChanged(nameof(Expression));
        }
    }
    private string? _expressionText;
    private ColumnExpression? _expression;

    /// <summary>
    /// Whether the column keeps its own value per item (by reference) instead of reading the item: a scratch column
    /// the user types into, such as a note that is not part of the model. Unbound values are editable, survive
    /// sorting, filtering and regrouping, and are read and written from code with <see cref="GetUnboundValue"/> and
    /// <see cref="SetUnboundValue"/> (to save them with the app's own data; a saved <see cref="KumikoLayoutState"/>
    /// does not include them).
    /// </summary>
    /// <remarks>
    /// <para>
    /// Values are held weakly by item: an item that is removed and collected drops its value, and replacing the
    /// items (<see cref="KumikoSource.SetItems"/>) keeps the values of the items that remain. Value-type (struct)
    /// items have no stable identity and cannot hold unbound values. An item with no value yet reads as null,
    /// unless a <see cref="KumikoSource.UnboundValueRequested"/> handler supplies one, which is then stored.
    /// </para>
    /// <para>
    /// An unbound column has no property: give it a <see cref="Key"/>, which names it in saved layouts, group
    /// descriptions (<see cref="GroupDescription.PropertyName"/>) and summary descriptions
    /// (<see cref="SummaryColumnDescription.PropertyName"/>). Edits convert to the type of the value they replace, or
    /// else to the type <see cref="ColumnType"/> implies (Numeric: <see cref="decimal"/>, Date: <see cref="DateTime"/>,
    /// Boolean: <see cref="bool"/>), and raise <c>CellValueChanged</c> like any edit. A
    /// <see cref="ValueAccessor"/>, <see cref="ValueComputer"/> or <see cref="Expression"/> takes precedence over the
    /// stored value when reading.
    /// </para>
    /// </remarks>
    public bool IsUnbound
    {
        get => _isUnbound;
        set
        {
            if (_isUnbound == value) return;
            _isUnbound = value;
            RebuildComputedAccessor();
            RaisePropertyChanged(nameof(IsUnbound));
        }
    }
    private bool _isUnbound;

    // Unbound values by item reference. ConditionalWeakTable is safe to read from a background build.
    private readonly ConditionalWeakTable<object, StrongBox<object?>> _unboundValues = new();

    /// <summary>
    /// The unbound value stored for <paramref name="item"/>, or null when it has none. Reads only the column's
    /// storage, whatever <see cref="IsUnbound"/> is.
    /// </summary>
    /// <param name="item">The row item.</param>
    /// <returns>The stored value, or null.</returns>
    public object? GetUnboundValue(object item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return _unboundValues.TryGetValue(item, out var box) ? box.Value : null;
    }

    /// <summary>
    /// Whether an unbound value is stored for <paramref name="item"/> (a stored null counts).
    /// </summary>
    /// <param name="item">The row item.</param>
    /// <returns>True when <see cref="SetUnboundValue"/> stored a value for the item.</returns>
    public bool HasUnboundValue(object item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return _unboundValues.TryGetValue(item, out _);
    }

    /// <summary>
    /// Stores <paramref name="value"/> as the unbound value of <paramref name="item"/> and refreshes the grid that
    /// shows the column: its cells, and the sort, filter, grouping and summaries that read the column. Call it on the
    /// grid's UI thread. The value is stored as given, without conversion.
    /// </summary>
    /// <param name="item">The row item (a reference type).</param>
    /// <param name="value">The value, or null.</param>
    /// <exception cref="ArgumentException"><paramref name="item"/> is a value type.</exception>
    public void SetUnboundValue(object item, object? value)
    {
        StoreUnboundValue(item, value);
        UnboundValueChanged?.Invoke(this, item);
    }

    /// <summary>
    /// Removes every stored unbound value and refreshes the grid that shows the column.
    /// </summary>
    public void ClearUnboundValues()
    {
        _unboundValues.Clear();
        UnboundValuesCleared?.Invoke(this);
    }

    /// <summary>Raised by <see cref="SetUnboundValue"/> for the source that holds the column.</summary>
    internal event Action<KumikoColumn, object>? UnboundValueChanged;

    /// <summary>Raised by <see cref="ClearUnboundValues"/> for the source that holds the column.</summary>
    internal event Action<KumikoColumn>? UnboundValuesCleared;

    private void StoreUnboundValue(object item, object? value)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (item.GetType().IsValueType)
            throw new ArgumentException("Unbound values need a reference-type item; a struct has no stable identity.", nameof(item));
        _unboundValues.AddOrUpdate(item, new StrongBox<object?>(value));
    }

    // ── Internal read path ────────────────────────────────────────

    /// <summary>
    /// The source that holds the column and raises <see cref="KumikoSource.UnboundValueRequested"/> for it, set when
    /// the column is added to a source and cleared when it is removed.
    /// </summary>
    internal KumikoSource? Owner;

    private Func<object, object?>? _computedAccessor;

    /// <summary>
    /// The delegate every read of the column goes through (cells, sorting, grouping, filtering, search, summaries,
    /// clipboard and export): <see cref="ValueAccessor"/>, else the computer, expression or unbound reader, else null
    /// to read <see cref="PropertyName"/>. Built when one of those settings changes, so the same instance is returned
    /// until then and a cache can compare it by reference. Safe to call from a background build.
    /// </summary>
    internal Func<object, object?>? EffectiveAccessor => _valueAccessor ?? _computedAccessor;

    /// <summary>Whether the column computes or stores its value rather than reading <see cref="PropertyName"/>.</summary>
    internal bool HasComputedValue => _valueComputer != null || _expression != null || _isUnbound;

    /// <summary>The parsed <see cref="Expression"/> when it is the column's value source (no accessor or computer).</summary>
    internal ColumnExpression? ActiveExpression =>
        _valueAccessor == null && _valueComputer == null ? _expression : null;

    /// <summary>Whether the stored unbound value is the column's value source (no accessor, computer or expression).</summary>
    internal bool ReadsUnboundStorage =>
        _isUnbound && _valueAccessor == null && _valueComputer == null && _expression == null;

    /// <summary>
    /// The name group and summary descriptions and the column menu know the column by: <see cref="PropertyName"/>,
    /// else <see cref="Key"/>, else empty.
    /// </summary>
    internal string ValueName => !string.IsNullOrEmpty(PropertyName) ? PropertyName : Key ?? string.Empty;

    /// <summary>Whether the column answers to <paramref name="name"/> (ignoring case) as <see cref="ValueName"/>.</summary>
    internal bool HasValueName(string name) =>
        string.Equals(PropertyName, name, StringComparison.OrdinalIgnoreCase)
        || string.IsNullOrEmpty(PropertyName) && !string.IsNullOrEmpty(Key) && string.Equals(Key, name, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Whether a change of the item property <paramref name="changed"/> can change the column's value, for refreshing
    /// cached cells: always for a delegate, a computer or a column showing the item itself; for an expression, when it
    /// reads the property; for unbound storage, when <paramref name="changed"/> is the column's own name (the name an
    /// unbound value change is reported under).
    /// </summary>
    internal bool ValueDependsOn(string changed)
    {
        if (_valueAccessor != null || _valueComputer != null) return true;
        if (_expression is { } expression) return ExpressionReads(expression, changed);
        if (_isUnbound) return string.Equals(ValueName, changed, StringComparison.OrdinalIgnoreCase);
        return string.IsNullOrEmpty(PropertyName) || PathAffected(PropertyName, changed);
    }

    /// <summary>
    /// Whether a change of <paramref name="changed"/> must reapply a sort, filter or grouping by the column: for an
    /// expression, when it reads the property; for unbound storage, a change of its own value; otherwise when the
    /// property path is affected (a delegate or computer column is reapplied on the next rebuild).
    /// </summary>
    internal bool OrderDependsOn(string changed)
    {
        if (ActiveExpression is { } expression) return ExpressionReads(expression, changed);
        if (ReadsUnboundStorage) return string.Equals(ValueName, changed, StringComparison.OrdinalIgnoreCase);
        return PathAffected(PropertyName, changed);
    }

    private static bool ExpressionReads(ColumnExpression expression, string changed)
    {
        foreach (var path in expression.Paths)
            if (PathAffected(path, changed)) return true;
        return false;
    }

    /// <summary>Whether a change of <paramref name="changed"/> affects the value at <paramref name="path"/>: the same property, or a parent of a dotted path.</summary>
    internal static bool PathAffected(string path, string changed) =>
        path.Length >= changed.Length &&
        path.StartsWith(changed, StringComparison.OrdinalIgnoreCase) &&
        (path.Length == changed.Length || path[changed.Length] == '.');

    /// <summary>
    /// Whether the column can never take an edit of <paramref name="item"/>: an expression without a write-back, or a
    /// computer that refuses it (and no unbound storage behind it). Edits of such cells do not start.
    /// </summary>
    internal bool IsComputedReadOnly(object item)
    {
        if (_valueSetter != null) return false;
        if (_valueComputer != null) return !_valueComputer.CanSetValue(item, this) && !_isUnbound;
        if (_expression != null) return true;
        return _isUnbound && item.GetType().IsValueType;
    }

    /// <summary>Whether an edit is written through <see cref="PropertyName"/> (nothing computed or stored takes it).</summary>
    internal bool WritesToPropertyPath =>
        _valueSetter == null && _valueComputer == null && _expression == null && !_isUnbound
        && !string.IsNullOrEmpty(PropertyName);

    /// <summary>Whether an edit has somewhere to go: a setter, a computer, unbound storage or a property path.</summary>
    internal bool HasWriteTarget =>
        _valueSetter != null || _valueComputer != null || _isUnbound
        || _expression == null && !string.IsNullOrEmpty(PropertyName);

    /// <summary>
    /// Writes an edited value through the column's computed write path: the computer's write-back, else unbound
    /// storage. Returns null when neither applies (the caller writes the property path), else whether it was written.
    /// The caller has already tried <see cref="ValueSetter"/>.
    /// </summary>
    internal bool? TryWriteComputed(object item, object? value, out string? error)
    {
        error = null;
        if (_valueComputer != null)
        {
            try
            {
                if (_valueComputer.CanSetValue(item, this) && _valueComputer.TrySetValue(item, this, value)) return true;
            }
            catch (Exception ex) when (ex is not (OutOfMemoryException or InsufficientExecutionStackException))
            {
                error = ex.Message;
                return false;
            }
            if (!_isUnbound) return false;
        }
        else if (_expression != null)
        {
            return false; // read-only
        }
        if (!_isUnbound) return null;
        if (item.GetType().IsValueType) return false;
        SetUnboundValue(item, value);
        return true;
    }

    private void RebuildComputedAccessor()
    {
        if (_valueComputer is { } computer)
            _computedAccessor = item => ReadComputer(computer, item);
        else if (_expression is { } expression)
            _computedAccessor = item => ReadExpression(expression, item);
        else if (_isUnbound)
            _computedAccessor = ReadUnbound;
        else
            _computedAccessor = null;
    }

    private object? ReadComputer(IKumikoValueComputer computer, object item)
    {
        try
        {
            return computer.Compute(item, this);
        }
        catch (Exception ex) when (ex is not (OutOfMemoryException or InsufficientExecutionStackException))
        {
            return Owner is { } owner && owner.RequestUnboundValue(this, item, ex.Message, out var supplied) ? supplied : null;
        }
    }

    private object? ReadExpression(ColumnExpression expression, object item)
    {
        var value = expression.Evaluate(item, out var error);
        if (error == null) return value;
        return Owner is { } owner && owner.RequestUnboundValue(this, item, error, out var supplied) ? supplied : null;
    }

    private object? ReadUnbound(object item)
    {
        if (_unboundValues.TryGetValue(item, out var box)) return box.Value;
        if (Owner is { } owner && !item.GetType().IsValueType && owner.RequestUnboundValue(this, item, null, out var supplied))
        {
            // Stored, so the handler is asked once per item; no change is reported (nothing changed).
            _unboundValues.AddOrUpdate(item, new StrongBox<object?>(supplied));
            return supplied;
        }
        return null;
    }
}
