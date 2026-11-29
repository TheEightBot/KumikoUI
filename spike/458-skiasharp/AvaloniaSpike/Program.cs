using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using KumikoUI.Core.Rendering;
using KumikoUI.SkiaSharp;
using SkiaSharp;

namespace AvaloniaSpike;

/// <summary>
/// Spike for #458. Draws through KumikoUI's SkiaDrawingContext inside an Avalonia custom draw operation that
/// leases the Skia canvas, prints the SkiaSharp and HarfBuzz versions loaded, and checks pixels.
/// Modes:
///   headless (default): Avalonia.Headless with real Skia drawing (UseHeadlessDrawing = false); captures the
///     rendered frame, which also holds an Avalonia TextBlock so Avalonia's own text stack is exercised.
///   desktop: a real window on the platform backend; saves a RenderTargetBitmap of the surface and exits.
/// Exit code 0 means every check passed.
/// </summary>
public static class Program
{
    public static string OutDir = ".";

    [STAThread]
    public static int Main(string[] args)
    {
        var mode = args.Length > 0 ? args[0] : "headless";
        OutDir = args.Length > 1 ? args[1] : AppContext.BaseDirectory;
        Report.Versions();
        try
        {
            if (mode == "desktop")
            {
                return AppBuilder.Configure<App>().UsePlatformDetect().WithInterFont()
                    .StartWithClassicDesktopLifetime(args.Skip(2).ToArray());
            }

            AppBuilder.Configure<App>()
                .UseSkia()
                .WithInterFont()
                .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
                .SetupWithoutStarting();

            var panel = new StackPanel();
            panel.Children.Add(new KumikoSurface { Height = 160 });
            panel.Children.Add(new TextBlock
            {
                Text = "Avalonia text",
                FontSize = 24,
                Foreground = Brushes.Black,
                Background = Brushes.White,
                Height = 40,
            });
            var window = new Window { Width = 320, Height = 200, Content = panel };
            window.Show();
            Dispatcher.UIThread.RunJobs();
            var frame = window.CaptureRenderedFrame();
            if (frame is null)
            {
                Console.WriteLine("FAIL no frame captured");
                return 4;
            }

            var path = Path.Combine(OutDir, "avalonia-headless-frame.png");
            frame.Save(path);
            Console.WriteLine($"LEASES {KumikoSurface.LeaseCount}");
            var kumikoOk = Report.CheckKumiko(path);
            var avaloniaInk = Report.CountDark(path, 160, 200);
            Console.WriteLine($"{(avaloniaInk > 50 ? "PASS" : "FAIL")} Avalonia TextBlock dark pixels {avaloniaInk}");
            return kumikoOk && avaloniaInk > 50 ? 0 : 2;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"FAIL exception: {ex}");
            return 3;
        }
    }
}

public sealed class App : Application
{
    public override void Initialize() => Styles.Add(new FluentTheme());

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime desktop)
        {
            var surface = new KumikoSurface();
            desktop.MainWindow = new Window { Title = "458 spike", Width = 320, Height = 160, Content = surface };
            DispatcherTimer.RunOnce(() =>
            {
                using var rtb = new Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize(320, 160));
                rtb.Render(surface);
                var path = Path.Combine(Program.OutDir, "avalonia-desktop-rtb.png");
                rtb.Save(path);
                Report.CheckKumiko(path);
                Console.WriteLine($"LEASES {KumikoSurface.LeaseCount} (window frames plus the render target)");
            }, TimeSpan.FromSeconds(2));
            DispatcherTimer.RunOnce(() => desktop.Shutdown(), TimeSpan.FromSeconds(6));
        }

        base.OnFrameworkInitializationCompleted();
    }
}

public sealed class KumikoSurface : Control
{
    public static int LeaseCount;

    public override void Render(DrawingContext context)
        => context.Custom(new KumikoDrawOperation(new Rect(Bounds.Size)));

    private sealed class KumikoDrawOperation(Rect bounds) : ICustomDrawOperation
    {
        public Rect Bounds => bounds;

        public bool HitTest(Point p) => bounds.Contains(p);

        public bool Equals(ICustomDrawOperation? other) => false;

        public void Dispose()
        {
        }

        public void Render(ImmediateDrawingContext context)
        {
            var leaseFeature = context.TryGetFeature<ISkiaSharpApiLeaseFeature>();
            if (leaseFeature is null)
            {
                Console.WriteLine("FAIL no ISkiaSharpApiLeaseFeature");
                return;
            }

            using var lease = leaseFeature.Lease();
            Interlocked.Increment(ref LeaseCount);
            using var dc = new SkiaDrawingContext(lease.SkCanvas);

            // Left half red, right half blue, then text with an emoji modifier sequence, which KumikoUI
            // shapes with HarfBuzz (GlyphShaper), on white at the bottom.
            dc.FillRect(new KumikoRect(0, 0, 160, 100), new KumikoPaint { Color = KumikoColor.FromRgb(255, 0, 0) });
            dc.FillRect(new KumikoRect(160, 0, 160, 100), new KumikoPaint { Color = KumikoColor.FromRgb(0, 0, 255) });
            dc.FillRect(new KumikoRect(0, 100, 320, 60), new KumikoPaint { Color = KumikoColor.White });
            dc.DrawText("Kumiko \U0001F44D\U0001F3FD", 8, 140,
                new KumikoPaint { Color = KumikoColor.Black, Font = new KumikoFont("Arial", 24) });
        }
    }
}

public static class Report
{
    public static void Versions()
    {
        var skia = typeof(SKCanvas).Assembly;
        Console.WriteLine($"OS {System.Runtime.InteropServices.RuntimeInformation.OSDescription} {System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture}");
        Console.WriteLine($"SkiaSharp managed assembly {skia.GetName().Version} file {System.Diagnostics.FileVersionInfo.GetVersionInfo(skia.Location).FileVersion}");
        var avaloniaSkia = typeof(SkiaPlatform).Assembly;
        Console.WriteLine($"Avalonia.Skia assembly {avaloniaSkia.GetName().Version}; compiled against SkiaSharp {avaloniaSkia.GetReferencedAssemblies().First(a => a.Name == "SkiaSharp").Version}");
        var kumiko = typeof(SkiaDrawingContext).Assembly;
        Console.WriteLine($"KumikoUI.SkiaSharp assembly {kumiko.GetName().Version}; compiled against SkiaSharp {kumiko.GetReferencedAssemblies().First(a => a.Name == "SkiaSharp").Version}");
        try
        {
            Console.WriteLine($"SkiaSharpVersion.Native {SkiaSharpVersion.Native}  NativeMinimum {SkiaSharpVersion.NativeMinimum}");
            Console.WriteLine($"CheckNativeLibraryCompatible {SkiaSharpVersion.CheckNativeLibraryCompatible(false)}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"SkiaSharp native check threw {ex.GetType().Name}: {ex.Message}");
        }

        var hb = typeof(HarfBuzzSharp.Buffer).Assembly;
        Console.WriteLine($"HarfBuzzSharp managed assembly {hb.GetName().Version} file {System.Diagnostics.FileVersionInfo.GetVersionInfo(hb.Location).FileVersion}");
        try
        {
            using var buffer = new HarfBuzzSharp.Buffer();
            buffer.AddUtf16("a");
            Console.WriteLine($"HarfBuzz native OK (buffer length {buffer.Length})");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"HarfBuzz native FAILED {ex.GetType().Name}: {ex.Message}");
        }
    }

    public static bool CheckKumiko(string path)
    {
        using var bmp = SKBitmap.Decode(path);
        var left = bmp.GetPixel(bmp.Width / 4, 40);
        var right = bmp.GetPixel(bmp.Width * 3 / 4, 40);
        var textInk = CountDark(path, 105, 160);
        var ok = left.Red > 200 && left.Blue < 50 && right.Blue > 200 && right.Red < 50 && textInk > 50;
        Console.WriteLine($"{(ok ? "PASS" : "FAIL")} Kumiko pixels {Path.GetFileName(path)}: {bmp.Width}x{bmp.Height} left={left} right={right} darkTextPixels={textInk}");
        return ok;
    }

    public static int CountDark(string path, int fromY, int toY)
    {
        using var bmp = SKBitmap.Decode(path);
        var ink = 0;
        for (var y = fromY; y < Math.Min(toY, bmp.Height); y++)
        {
            for (var x = 0; x < bmp.Width; x++)
            {
                var c = bmp.GetPixel(x, y);
                if (c.Alpha > 128 && c.Red < 100 && c.Green < 100 && c.Blue < 100)
                {
                    ink++;
                }
            }
        }

        return ink;
    }
}
