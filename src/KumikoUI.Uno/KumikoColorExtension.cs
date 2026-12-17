using KumikoUI.Core.Rendering;
using Microsoft.UI.Xaml.Markup;

namespace KumikoUI.Uno;

/// <summary>
/// A XAML markup extension that supplies a <see cref="KumikoColor"/>, for setting the color properties of KumikoUI's
/// Core objects (such as <c>KumikoCellStyle.BorderColor</c> or <c>KumikoColorScaleRule.MinColor</c>) from XAML on
/// every Uno head.
/// </summary>
/// <remarks>
/// <para>
/// Uno's XAML parser does not apply the <see cref="KumikoColorTypeConverter"/> that MAUI's does, so
/// <c>BorderColor="#CC1A1A"</c> does not convert on a plain .NET object. The extension hands the parser a value that is
/// already a <see cref="KumikoColor"/>. It takes every notation the converter does (<c>R,G,B</c>,
/// <c>rgba(220, 53, 69, 0.5)</c>, <c>#RRGGBB</c>, <c>#AARRGGBB</c>, CSS color names); markup extensions take named
/// arguments only:
/// </para>
/// <code><![CDATA[
/// <core:KumikoCellStyle BorderColor="{kumiko:KumikoColor Value='#CC1A1A'}" />
/// ]]></code>
/// </remarks>
[MarkupExtensionReturnType(ReturnType = typeof(KumikoColor))]
public sealed partial class KumikoColorExtension : MarkupExtension
{
    /// <summary>Gets or sets the color text, in any notation <see cref="KumikoColorTypeConverter"/> reads.</summary>
    public string Value { get; set; } = string.Empty;

    /// <summary>Returns the color <see cref="Value"/> names.</summary>
    /// <returns>A boxed <see cref="KumikoColor"/>.</returns>
    /// <exception cref="FormatException"><see cref="Value"/> is not a color.</exception>
    protected override object ProvideValue() => ToColor(Value);

    internal static object ToColor(string text) =>
        new KumikoColorTypeConverter().ConvertFromInvariantString(text)
            ?? throw new FormatException($"'{text}' is not a color.");
}
