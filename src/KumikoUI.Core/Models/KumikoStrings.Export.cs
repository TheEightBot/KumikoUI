namespace KumikoUI.Core.Models;

/// <summary>
/// The texts an export writes on its own (#340): the paged formats' group continuation and page footer, and the default
/// name of a print job (#386).
/// </summary>
public sealed partial record KumikoStrings
{
    /// <summary>
    /// The text added after a group header that is repeated at the top of a page because its group continues from the
    /// previous page. Default: "(continued)".
    /// </summary>
    public string ExportGroupContinued { get; init; } = "(continued)";

    /// <summary>
    /// The page footer of a paged export when the exporter's own footer is not set. <c>{page}</c> is the page number and
    /// <c>{pages}</c> the page count; <c>{date}</c> and <c>{title}</c> are also replaced. Default: "Page {page} of {pages}".
    /// </summary>
    public string ExportPageFooter { get; init; } = "Page {page} of {pages}";

    /// <summary>
    /// The page footer of a paged export when the page count is not known before the pages are written (rows whose
    /// height depends on wrapped text). Default: "Page {page}".
    /// </summary>
    public string ExportPageFooterWithoutCount { get; init; } = "Page {page}";

    /// <summary>
    /// The name of a print job started with the grid's <c>PrintAsync</c> (#386) when no job name is given and the PDF
    /// options carry no document title. Shown in the print dialog and the print queue. Default: "Data grid".
    /// </summary>
    public string PrintJobName { get; init; } = "Data grid";
}
