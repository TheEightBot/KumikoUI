#if IOS || MACCATALYST
using CoreGraphics;
using Foundation;
using KumikoUI.Core.Export;
using UIKit;

namespace KumikoUI.Printing;

/// <summary>
/// Prints a PDF with <c>UIPrintInteractionController</c> on iOS and Mac Catalyst (#386). Shared by the MAUI and Uno
/// hosts (linked from <c>src/Shared/Printing</c>). On iPad and the Mac the print panel opens from an anchor rectangle (the
/// grid's bounds); on iPhone it is a sheet.
/// </summary>
internal sealed class ApplePrintService : IKumikoPrintService
{
    private readonly Func<(UIView View, CGRect Rect)?> _anchor;

    /// <param name="anchor">The view and rectangle (in that view's coordinates) the print panel opens from, or null when the grid is not on screen.</param>
    public ApplePrintService(Func<(UIView View, CGRect Rect)?> anchor)
    {
        _anchor = anchor;
    }

    public bool IsSupported => UIPrintInteractionController.PrintingAvailable;

    public Task<KumikoPrintResult> PrintPdfAsync(Stream pdf, string jobName, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!UIPrintInteractionController.PrintingAvailable) return Task.FromResult(KumikoPrintResult.NotSupported);

        var completion = new TaskCompletionSource<KumikoPrintResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        try
        {
            var printInfo = UIPrintInfo.PrintInfo;
            printInfo.JobName = jobName;
            printInfo.OutputType = UIPrintInfoOutputType.General;

            var controller = UIPrintInteractionController.SharedPrintController;
            controller.PrintInfo = printInfo;
            // A file is read by the print system as it needs it; any other stream is copied into memory
            NSObject? item = pdf is FileStream { Name: var path } && File.Exists(path)
                ? NSUrl.FromFilename(path)
                : NSData.FromStream(pdf);
            if (item is null) return Task.FromResult(KumikoPrintResult.Failed);
            controller.PrintingItem = item;

            void Completed(UIPrintInteractionController? c, bool completed, NSError? error)
            {
                if (c is not null) c.PrintingItem = null!; // the shared controller would keep the document alive
                completion.TrySetResult(error is not null ? KumikoPrintResult.Failed
                    : completed ? KumikoPrintResult.Printed
                    : KumikoPrintResult.Canceled);
            }

            bool shown = UIDevice.CurrentDevice.UserInterfaceIdiom != UIUserInterfaceIdiom.Phone && _anchor() is { } anchor
                ? controller.PresentFromRectInView(anchor.Rect, anchor.View, true, Completed)
                : controller.Present(true, Completed);
            if (!shown) completion.TrySetResult(KumikoPrintResult.Failed);
        }
        catch (Exception ex) when (ex is ObjCRuntime.ObjCException or InvalidOperationException or ArgumentException or IOException)
        {
            completion.TrySetResult(KumikoPrintResult.Failed);
        }

        return completion.Task;
    }
}
#endif
