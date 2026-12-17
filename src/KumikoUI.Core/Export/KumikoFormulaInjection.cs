namespace KumikoUI.Core.Export;

/// <summary>How the CSV exporter, and the text the grid copies, treat text a spreadsheet would read as a formula.</summary>
public enum KumikoFormulaInjection
{
    /// <summary>A text value starting with <c>=</c>, <c>+</c>, <c>-</c>, <c>@</c>, a tab or a carriage return gets a leading apostrophe (the default of the CSV exporter).</summary>
    Prefix,

    /// <summary>Values are written as they are (the default of copied text).</summary>
    None,
}
