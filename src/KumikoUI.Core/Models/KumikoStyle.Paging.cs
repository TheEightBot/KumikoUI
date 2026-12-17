using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Models;

/// <summary>The look of the pager, the bar below the rows while paging is on (#345).</summary>
public sealed partial class KumikoStyle
{
    /// <summary>The height of the pager in pixels. Default 40. 0 hides it, like <see cref="Data.KumikoPagerPosition.None"/>.</summary>
    public float PagerHeight { get; set => Set(ref field, value); } = 40f;

    /// <summary>Background color of the pager. <c>null</c> (the default) uses <see cref="HeaderBackgroundColor"/>.</summary>
    public KumikoColor? PagerBackgroundColor { get; set => Set(ref field, value); }

    /// <summary>Color of the pager's texts and arrows. <c>null</c> (the default) uses <see cref="HeaderTextColor"/>.</summary>
    public KumikoColor? PagerTextColor { get; set => Set(ref field, value); }

    /// <summary>
    /// Color of the current page's button, the retry button and the focus outline. <c>null</c> (the default) uses
    /// <see cref="AccentColor"/>.
    /// </summary>
    public KumikoColor? PagerAccentColor { get; set => Set(ref field, value); }

    /// <summary>Font of the pager's texts. <c>null</c> (the default) uses <see cref="CellFont"/>.</summary>
    public KumikoFont? PagerFont { get; set => Set(ref field, value); }

    /// <summary>Color of the pager's message when a page could not be loaded. <c>null</c> (the default) uses <see cref="LoadMoreErrorTextColor"/>.</summary>
    public KumikoColor? PagerErrorTextColor { get; set => Set(ref field, value); }
}
