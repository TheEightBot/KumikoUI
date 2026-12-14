using KumikoUI.Core.Kernel;
using KumikoUI.Core.Models;

namespace KumikoUI.Hosting.Tests;

/// <summary>System accessibility settings a test changes at will (#367).</summary>
internal sealed class FakeSystemAccessibilitySettings : ISystemAccessibilitySettings
{
    private Action? _changed;

    public bool HighContrast { get; set; }
    public double TextScale { get; set; } = 1;
    public bool IsSubscribed => _changed != null;
    public int Subscriptions { get; private set; }

    public void Subscribe(Action changed)
    {
        Assert.Null(_changed);
        _changed = changed;
        Subscriptions++;
    }

    public void Unsubscribe() => _changed = null;

    public void Change(bool? highContrast = null, double? textScale = null)
    {
        HighContrast = highContrast ?? HighContrast;
        TextScale = textScale ?? TextScale;
        _changed?.Invoke();
    }
}

/// <summary>Following the system's contrast and text size, as both hosts do (#367).</summary>
public class SystemAccessibilityFollowerTests
{
    private readonly FakeSystemAccessibilitySettings _settings = new();
    private int _changes;

    private SystemAccessibilityFollower Create() => new(_settings, () => _changes++);

    [Fact]
    public void Theme_IsHighContrast_WhileTheSystemAsksForIt()
    {
        var follower = Create();
        Assert.Equal(KumikoThemeMode.Light, follower.SystemTheme(dark: false));
        Assert.Equal(KumikoThemeMode.Dark, follower.SystemTheme(dark: true));

        _settings.HighContrast = true;
        Assert.Equal(KumikoThemeMode.HighContrast, follower.SystemTheme(dark: false));
        Assert.Equal(KumikoThemeMode.HighContrast, follower.SystemTheme(dark: true));

        follower.FollowContrast = false;
        Assert.Equal(KumikoThemeMode.Dark, follower.SystemTheme(dark: true));
    }

    [Fact]
    public void TextScale_IsTheAppsAlone_UntilTheSystemIsFollowed()
    {
        var follower = Create();
        var engine = new KumikoGridEngine(new KumikoSource());
        _settings.TextScale = 1.5;

        Assert.False(follower.ApplyTextScale(engine));
        Assert.Equal(1, engine.TextScale);

        follower.TextScale = 1.2;
        Assert.True(follower.ApplyTextScale(engine));
        Assert.Equal(1.2, engine.TextScale);

        follower.TextScaling = KumikoTextScaling.FollowSystem;
        Assert.True(follower.ApplyTextScale(engine));
        Assert.Equal(1.8, engine.TextScale, 6);
        Assert.False(follower.ApplyTextScale(engine));
    }

    [Fact]
    public void ListensToTheSystem_OnlyWhileAttachedAndFollowingSomething()
    {
        var follower = Create();
        Assert.False(_settings.IsSubscribed);

        follower.Attach();
        follower.Attach(); // a second load without an unload
        Assert.Equal(1, _settings.Subscriptions);
        _settings.Change(highContrast: true);
        Assert.Equal(1, _changes);

        follower.FollowContrast = false;
        Assert.False(_settings.IsSubscribed);
        follower.TextScaling = KumikoTextScaling.FollowSystem;
        Assert.True(_settings.IsSubscribed);

        follower.Detach();
        Assert.False(_settings.IsSubscribed);
        follower.Detach();
    }

    [Fact]
    public void ReplacingTheSettings_MovesTheSubscription()
    {
        var follower = Create();
        follower.Attach();
        var other = new FakeSystemAccessibilitySettings { HighContrast = true };

        follower.UseSettings(other);

        Assert.False(_settings.IsSubscribed);
        Assert.True(other.IsSubscribed);
        Assert.Equal(KumikoThemeMode.HighContrast, follower.SystemTheme(dark: false));
    }

    [Fact]
    public void AControlWithAThemeOfItsOwn_DoesNotListen()
    {
        var follower = Create();
        follower.Attach();
        follower.FollowTheme = false;
        Assert.False(_settings.IsSubscribed);

        follower.TextScaling = KumikoTextScaling.FollowSystem;
        Assert.True(_settings.IsSubscribed);
        follower.TextScaling = KumikoTextScaling.None;
        follower.FollowTheme = true;
        Assert.True(_settings.IsSubscribed);
    }

    [Fact]
    public void TheSystem_DoesNotKeepAControlAlive()
    {
        var control = Drop(_settings);
        for (int i = 0; i < 10 && control.IsAlive; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }
        Assert.False(control.IsAlive);
        Assert.True(_settings.IsSubscribed);
        _settings.Change(highContrast: true); // the next change ends the subscription
        Assert.False(_settings.IsSubscribed);

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static WeakReference Drop(ISystemAccessibilitySettings settings)
        {
            var control = new object[1];
            var follower = new SystemAccessibilityFollower(settings, () => control[0] = control);
            control[0] = follower;
            follower.Attach(); // and never detached
            return new WeakReference(control);
        }
    }
}
