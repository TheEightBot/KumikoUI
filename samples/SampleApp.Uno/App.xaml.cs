using System;
using KumikoUI.Data;
using KumikoUI.Uno;
using Microsoft.Extensions.Logging;
using Uno.Resizetizer;

namespace SampleApp.Uno;

public partial class App : Application
{
    /// <summary>
    /// Initializes the singleton application object. This is the first line of authored code
    /// executed, and as such is the logical equivalent of main() or WinMain().
    /// </summary>
    public App()
    {
        StartupTrace.Mark("App ctor");
        this.InitializeComponent();
        StartupTrace.Mark("App InitializeComponent done");
    }

    protected Window? MainWindow { get; private set; }

    /// <summary>The app's window, for pickers that need it (the Windows save picker).</summary>
    internal static Window? CurrentWindow { get; private set; }

    protected override async void OnLaunched(LaunchActivatedEventArgs args)
    {
        // ── Register custom SkiaSharp typefaces before the first grid renders ──
        // The demo fonts live under Assets/Fonts/ (marked Content in the csproj) and are
        // resolved via the ms-appx:/// scheme. KumikoUI.Uno stays font-agnostic — the app
        // registers them here so KumikoStyle / IconFontCellRenderer can resolve them by
        // family name. Awaited before Activate() so the very first paint already sees the
        // typefaces (no flash of fallback/tofu glyphs). Registration is non-fatal: a missing
        // font is logged and the grid falls back to the system default.
        // See docs/uno/plan/05-fonts-and-assets.md and docs/uno/plan/06-sample-app.md §3.
        StartupTrace.Mark("OnLaunched start");
        // DataTable / DataView rows (KumikoUI.Data, #362): registers the DataRowView accessor once, before any grid binds one.
        KumikoDataTable.Use();
        // Registration never throws; report a font that could not be loaded, also in Release builds (#540).
        KumikoFonts.RegistrationFailed += (_, e) =>
            Console.Error.WriteLine($"[KumikoUI] Could not register font '{e.Family}' from '{e.Source}': {e.Exception.Message}");
        await KumikoFonts.RegisterFromAppPackageAsync(new[]
        {
            ("NotoSansJP", "ms-appx:///Assets/Fonts/NotoSansJP-Regular.ttf"),
            ("MaterialIcons", "ms-appx:///Assets/Fonts/MaterialIcons-Regular.ttf"),
        });

        StartupTrace.Mark("fonts registered");
        MainWindow = new Window();
        CurrentWindow = MainWindow;
#if DEBUG
        MainWindow.UseStudio();
#endif


        // Do not repeat app initialization when the Window already has content,
        // just ensure that the window is active
        if (MainWindow.Content is not Frame rootFrame)
        {
            // Create a Frame to act as the navigation context and navigate to the first page
            rootFrame = new Frame();

            // Place the frame in the current Window
            MainWindow.Content = rootFrame;

            rootFrame.NavigationFailed += OnNavigationFailed;
        }

        if (rootFrame.Content == null)
        {
            // Navigate to the navigation shell that hosts the demo pages
            // (mirrors SampleApp.Maui's AppShell tabs).
            rootFrame.Navigate(typeof(MainShell), args.Arguments);
        }

        MainWindow.SetWindowIcon();
        // Ensure the current window is active
        MainWindow.Activate();
        StartupTrace.Mark("Window.Activate done");
#if KUMIKO_DEVICE_TESTS
        DeviceTests.DeviceTestHost.Start(MainWindow, rootFrame);
#endif
    }

    /// <summary>
    /// Invoked when Navigation to a certain page fails
    /// </summary>
    /// <param name="sender">The Frame which failed navigation</param>
    /// <param name="e">Details about the navigation failure</param>
    void OnNavigationFailed(object sender, NavigationFailedEventArgs e)
    {
        throw new InvalidOperationException($"Failed to load {e.SourcePageType.FullName}: {e.Exception}");
    }

    /// <summary>
    /// Configures global Uno Platform logging
    /// </summary>
    public static void InitializeLogging()
    {
#if DEBUG
        // Logging is disabled by default for release builds, as it incurs a significant
        // initialization cost from Microsoft.Extensions.Logging setup. If startup performance
        // is a concern for your application, keep this disabled. If you're running on the web or
        // desktop targets, you can use URL or command line parameters to enable it.
        //
        // For more performance documentation: https://platform.uno/docs/articles/Uno-UI-Performance.html

        var factory = LoggerFactory.Create(builder =>
        {
#if __WASM__
            builder.AddProvider(new global::Uno.Extensions.Logging.WebAssembly.WebAssemblyConsoleLoggerProvider());
#elif __IOS__
            builder.AddProvider(new global::Uno.Extensions.Logging.OSLogLoggerProvider());

            // Log to the Visual Studio Debug console
            builder.AddConsole();
#else
            builder.AddConsole();
#endif

            // Exclude logs below this level
            builder.SetMinimumLevel(LogLevel.Information);

            // Default filters for Uno Platform namespaces
            builder.AddFilter("Uno", LogLevel.Warning);
            builder.AddFilter("Windows", LogLevel.Warning);
            builder.AddFilter("Microsoft", LogLevel.Warning);

            // Generic Xaml events
            // builder.AddFilter("Microsoft.UI.Xaml", LogLevel.Debug );
            // builder.AddFilter("Microsoft.UI.Xaml.VisualStateGroup", LogLevel.Debug );
            // builder.AddFilter("Microsoft.UI.Xaml.StateTriggerBase", LogLevel.Debug );
            // builder.AddFilter("Microsoft.UI.Xaml.UIElement", LogLevel.Debug );
            // builder.AddFilter("Microsoft.UI.Xaml.FrameworkElement", LogLevel.Trace );

            // Layouter specific messages
            // builder.AddFilter("Microsoft.UI.Xaml.Controls", LogLevel.Debug );
            // builder.AddFilter("Microsoft.UI.Xaml.Controls.Layouter", LogLevel.Debug );
            // builder.AddFilter("Microsoft.UI.Xaml.Controls.Panel", LogLevel.Debug );

            // builder.AddFilter("Windows.Storage", LogLevel.Debug );

            // Binding related messages
            // builder.AddFilter("Microsoft.UI.Xaml.Data", LogLevel.Debug );
            // builder.AddFilter("Microsoft.UI.Xaml.Data", LogLevel.Debug );

            // Binder memory references tracking
            // builder.AddFilter("Uno.UI.DataBinding.BinderReferenceHolder", LogLevel.Debug );

            // DevServer and HotReload related
            // builder.AddFilter("Uno.UI.RemoteControl", LogLevel.Information);

            // Debug JS interop
            // builder.AddFilter("Uno.Foundation.WebAssemblyRuntime", LogLevel.Debug );
        });

        global::Uno.Extensions.LogExtensionPoint.AmbientLoggerFactory = factory;

#if HAS_UNO
        global::Uno.UI.Adapter.Microsoft.Extensions.Logging.LoggingAdapter.Initialize();
#endif
#endif
    }
}
