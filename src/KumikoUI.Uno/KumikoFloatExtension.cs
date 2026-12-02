using Microsoft.UI.Xaml.Markup;

namespace KumikoUI.Uno;

/// <summary>
/// A XAML markup extension that supplies a <see cref="float"/> value, for setting the <see cref="float"/> properties of
/// KumikoUI's Core objects (such as <c>KumikoColumn.Width</c>) from XAML on every Uno head.
/// </summary>
/// <remarks>
/// <para>
/// The Windows App SDK head uses WinUI's own XAML parser, which cannot convert attribute text to a
/// <see cref="float"/> on a plain .NET object: <c>&lt;core:KumikoColumn Width="120" /&gt;</c> fails to load there
/// with a <c>XamlParseException</c> ("Failed to create a 'Windows.Foundation.Single' from the text"), while Uno's
/// parser on the other heads accepts it. The extension hands the parser a value that is already a
/// <see cref="float"/>, so the same XAML loads everywhere (#538). WinUI markup extensions take named arguments only:
/// </para>
/// <code><![CDATA[
/// <core:KumikoColumn Header="Name" PropertyName="Name" Width="{kumiko:KumikoFloat Value=120}" />
/// ]]></code>
/// <para>
/// Nullable <see cref="float"/> properties such as <c>KumikoColumn.StarWeight</c> take it too. Apps that do not ship
/// the Windows App SDK head can keep plain numbers, and code can always assign the property directly.
/// </para>
/// </remarks>
[MarkupExtensionReturnType(ReturnType = typeof(float))]
public sealed partial class KumikoFloatExtension : MarkupExtension
{
    /// <summary>Gets or sets the value to supply, converted to <see cref="float"/>.</summary>
    public double Value { get; set; }

    /// <summary>Returns <see cref="Value"/> as a boxed <see cref="float"/>.</summary>
    /// <returns>The value as a <see cref="float"/>.</returns>
    protected override object ProvideValue() => ToSingle(Value);

    internal static object ToSingle(double value) => (float)value;
}
