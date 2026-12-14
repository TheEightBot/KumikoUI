using KumikoUI.Core.Input;

namespace KumikoUI.Uno.Tests;

/// <summary>
/// The Uno clipboard says whether the text arrived (#387): <c>SetContent</c> returns before the platform has it and only
/// logs a failure, so a cut that trusted it would empty cells whose text is nowhere.
/// </summary>
public class UnoClipboardTests
{
    private static readonly TimeSpan s_timeout = TimeSpan.FromMilliseconds(200);

    [Fact]
    public async Task WithoutAPlatformClipboard_TheTextIsNotConfirmed()
    {
        // The plain net10.0 head has no clipboard: SetContent does nothing, without an error
        IKumikoClipboard clipboard = new KumikoControlHost.UnoKumikoClipboard();
        Assert.False(await clipboard.SetTextAsync("a\r\n"));
    }

    [Fact]
    public async Task TheText_IsConfirmed_WhenItArrivesLater_WhateverItsLineEnds()
    {
        int reads = 0;
        Assert.True(await KumikoControlHost.UnoKumikoClipboard.ConfirmAsync("a\r\nb\r\n",
            () => Task.FromResult<string?>(++reads < 3 ? "before" : "a\nb\n"), TimeSpan.FromSeconds(10)));
        Assert.Equal(3, reads);
    }

    [Fact]
    public async Task OtherText_OrAClipboardThatNeverAnswers_IsAFailure()
    {
        Assert.False(await KumikoControlHost.UnoKumikoClipboard.ConfirmAsync("a", () => Task.FromResult<string?>("b"), s_timeout));
        Assert.False(await KumikoControlHost.UnoKumikoClipboard.ConfirmAsync("a", () => new TaskCompletionSource<string?>().Task, s_timeout));
    }
}
