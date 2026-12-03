using KumikoUI.SkiaSharp;
using KumikoUI.Uno;

namespace KumikoUI.Uno.Tests;

/// <summary>
/// Tests for <see cref="KumikoFonts"/>: app-package registration with an injected file opener, and the failure
/// report that makes a missing or unreadable font visible in Release builds (#540).
/// </summary>
[Collection("SkiaFontRegistrar")]
public class KumikoFontsTests : IDisposable
{
    private const string Family = "KumikoUnoFontsTestFamily";
    private const string Uri = "ms-appx:///Assets/Fonts/OpenSans-Regular.ttf";

    private static byte[] FontBytes()
    {
        using var resource = typeof(KumikoFontsTests).Assembly.GetManifestResourceStream("KumikoUI.Uno.Tests.OpenSans-Regular.ttf")
            ?? throw new InvalidOperationException("The embedded test font is missing.");
        using var copy = new MemoryStream();
        resource.CopyTo(copy);
        return copy.ToArray();
    }

    private static bool IsRegistered(string family) => SkiaFontRegistrar.TryGetTypeface(family, out _);

    public KumikoFontsTests() => SkiaFontRegistrar.Unregister(Family);

    public void Dispose() => SkiaFontRegistrar.Unregister(Family);

    [Fact]
    public async Task RegisterFromAppPackageAsync_RegistersTheFontUnderTheFamily()
    {
        string? opened = null;
        using var font = new MemoryStream(FontBytes());

        await KumikoFonts.RegisterFromAppPackageAsync(Family, Uri, uri =>
        {
            opened = uri;
            return Task.FromResult<Stream>(font);
        });

        Assert.Equal(Uri, opened);
        Assert.True(IsRegistered(Family));
    }

    [Fact]
    public async Task RegisterFromAppPackageAsync_MissingFile_IsReportedNotThrown()
    {
        var error = new DirectoryNotFoundException("not in the package");
        var raised = new List<(object? Sender, KumikoFontRegistrationFailedEventArgs Args)>();
        EventHandler<KumikoFontRegistrationFailedEventArgs> handler = (sender, e) => raised.Add((sender, e));
        KumikoFonts.RegistrationFailed += handler;
        try
        {
            await KumikoFonts.RegisterFromAppPackageAsync(Family, Uri, _ => Task.FromException<Stream>(error));
        }
        finally
        {
            KumikoFonts.RegistrationFailed -= handler;
        }

        Assert.False(IsRegistered(Family));
        var (sender, args) = Assert.Single(raised);
        Assert.Null(sender);
        Assert.Equal(Family, args.Family);
        Assert.Equal(Uri, args.Source);
        Assert.Same(error, args.Exception);
    }

    [Fact]
    public async Task RegisterFromAppPackageAsync_SynchronousThrow_IsReportedNotThrown()
    {
        KumikoFontRegistrationFailedEventArgs? raised = null;
        EventHandler<KumikoFontRegistrationFailedEventArgs> handler = (_, e) => raised = e;
        KumikoFonts.RegistrationFailed += handler;
        try
        {
            await KumikoFonts.RegisterFromAppPackageAsync(Family, Uri, _ => throw new FileNotFoundException("gone"));
        }
        finally
        {
            KumikoFonts.RegistrationFailed -= handler;
        }

        Assert.NotNull(raised);
        Assert.IsType<FileNotFoundException>(raised.Exception);
    }

    [Fact]
    public async Task RegisterFromAppPackageAsync_CorruptFont_IsReportedNotThrown()
    {
        using var corrupt = new MemoryStream([1, 2, 3, 4]);
        KumikoFontRegistrationFailedEventArgs? raised = null;
        EventHandler<KumikoFontRegistrationFailedEventArgs> handler = (_, e) => raised = e;
        KumikoFonts.RegistrationFailed += handler;
        try
        {
            await KumikoFonts.RegisterFromAppPackageAsync(Family, Uri, _ => Task.FromResult<Stream>(corrupt));
        }
        finally
        {
            KumikoFonts.RegistrationFailed -= handler;
        }

        Assert.False(IsRegistered(Family));
        Assert.NotNull(raised);
        Assert.IsType<InvalidOperationException>(raised.Exception);
    }

    [Fact]
    public async Task RegisterFromAppPackageAsync_Success_DoesNotRaiseRegistrationFailed()
    {
        using var font = new MemoryStream(FontBytes());
        int raised = 0;
        EventHandler<KumikoFontRegistrationFailedEventArgs> handler = (_, _) => raised++;
        KumikoFonts.RegistrationFailed += handler;
        try
        {
            await KumikoFonts.RegisterFromAppPackageAsync(Family, Uri, _ => Task.FromResult<Stream>(font));
        }
        finally
        {
            KumikoFonts.RegistrationFailed -= handler;
        }

        Assert.Equal(0, raised);
        Assert.True(IsRegistered(Family));
    }
}

/// <summary>Serializes the tests that touch the process-wide <see cref="SkiaFontRegistrar"/>.</summary>
[CollectionDefinition("SkiaFontRegistrar", DisableParallelization = true)]
public sealed class SkiaFontRegistrarCollection;
