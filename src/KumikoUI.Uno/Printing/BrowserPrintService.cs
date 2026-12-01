#if BROWSERWASM
using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using KumikoUI.Core.Export;

namespace KumikoUI.Uno.Printing;

/// <summary>
/// Prints a PDF from the WebAssembly head (#386): the document becomes a blob URL loaded in a hidden <c>iframe</c>, and
/// the frame's <c>print()</c> opens the browser's print dialog over the browser's own PDF viewer.
/// </summary>
/// <remarks>
/// The browser does not say whether the user printed or closed the dialog, so the result is
/// <see cref="KumikoPrintResult.Printed"/> once the dialog was opened. The frame and the blob URL are removed when the
/// page gets the focus back after the dialog (or after ten minutes). The script is a small module imported from a
/// <c>data:</c> URL, so the package ships no web asset; a Content Security Policy that blocks <c>data:</c> scripts makes
/// printing return <see cref="KumikoPrintResult.Failed"/>.
/// </remarks>
[SupportedOSPlatform("browser")]
internal sealed partial class BrowserPrintService : IKumikoPrintService
{
    private const string ModuleName = "kumikoui-print";

    private const string Script = """
        export function print(bytes, title) {
          return new Promise(resolve => {
            const url = URL.createObjectURL(new Blob([new Uint8Array(bytes)], { type: 'application/pdf' }));
            const frame = document.createElement('iframe');
            frame.title = title;
            frame.setAttribute('aria-hidden', 'true');
            frame.style.cssText = 'position:fixed;right:0;bottom:0;width:1px;height:1px;border:0;opacity:0;pointer-events:none';
            let removed = false;
            const remove = () => {
              if (removed) return;
              removed = true;
              window.removeEventListener('focus', onFocus);
              frame.remove();
              URL.revokeObjectURL(url);
            };
            const onFocus = () => setTimeout(remove, 1000);
            frame.onload = () => {
              try {
                frame.contentWindow.focus();
                frame.contentWindow.print();
                window.addEventListener('focus', onFocus);
                setTimeout(remove, 600000);
                resolve(true);
              } catch (e) {
                remove();
                resolve(false);
              }
            };
            frame.src = url;
            document.body.appendChild(frame);
          });
        }
        """;

    private static Task? s_import;

    public bool IsSupported => OperatingSystem.IsBrowser();

    public async Task<KumikoPrintResult> PrintPdfAsync(Stream pdf, string jobName, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!OperatingSystem.IsBrowser()) return KumikoPrintResult.NotSupported;

        try
        {
            byte[] bytes;
            using (var copy = new MemoryStream(pdf.CanSeek ? (int)Math.Min(pdf.Length, int.MaxValue) : 0))
            {
                await pdf.CopyToAsync(copy, cancellationToken);
                bytes = copy.ToArray();
            }

            await (s_import ??= JSHost.ImportAsync(ModuleName,
                "data:text/javascript;charset=utf-8," + Uri.EscapeDataString(Script), CancellationToken.None));
            cancellationToken.ThrowIfCancellationRequested();

            return await Print(bytes, jobName) ? KumikoPrintResult.Printed : KumikoPrintResult.Failed;
        }
        catch (Exception ex) when (ex is JSException or InvalidOperationException or NotSupportedException)
        {
            s_import = null; // try the import again next time
            return KumikoPrintResult.Failed;
        }
    }

    [JSImport("print", ModuleName)]
    [return: JSMarshalAs<JSType.Promise<JSType.Boolean>>]
    private static partial Task<bool> Print([JSMarshalAs<JSType.Array<JSType.Number>>] byte[] bytes, string title);
}
#endif
