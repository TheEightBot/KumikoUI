namespace KumikoUI.Core.Data;

/// <summary>
/// Generates reflection-free accessors for the public properties of this type, so the grid can read
/// and write them under Native AOT and full trimming. The <c>KumikoUI.Core</c> package's source
/// generator emits the accessors and registers them with <c>KumikoAccessorRegistry</c> when the
/// assembly loads.
/// </summary>
/// <remarks>
/// Apply it to every type a column path walks through: for <c>PropertyName="Address.City"</c>, mark both
/// the row type and the type of <c>Address</c>. Generic, private and file-local types are not supported;
/// use <c>KumikoColumn.ValueAccessor</c> or an <c>IKumikoAccessorProvider</c> for them.
/// Spike (#457): moved from KumikoUI.Core, which forwards it here. The crefs to Core types became plain
/// code text because this assembly sits below Core and cannot reference it.
/// </remarks>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, Inherited = false, AllowMultiple = false)]
public sealed class KumikoGridItemAttribute : Attribute
{
}
