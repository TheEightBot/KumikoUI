using KumikoUI.Core.Components;
using KumikoUI.Core.Data;
using KumikoUI.Core.Layout;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Input;

/// <summary>
/// The pager's input (#345): the pointer over the bar below the rows, the paging shortcuts (Ctrl+PageDown and
/// Ctrl+PageUp, Alt+Home and Alt+End) and the keyboard focus, which Tab moves from the last cell to the pager.
/// </summary>
public sealed partial class KumikoInputController
{
    private DrawnPager? _pagerBar;          // the bar the handlers are attached to
    private bool _pagerPressed;             // a press that started on the bar, until it ends
    private DrawnMenu? _pageSizeMenu;

    // What the bar's handlers act on: the arguments of the call being handled.
    private ScrollState? _pagerScroll;
    private KumikoSelectionModel? _pagerSelection;
    private KumikoStyle? _pagerStyle;
    private KumikoSource? _pagerSource;

    /// <summary>Whether the keyboard is on the pager.</summary>
    internal bool IsPagerFocused => _pagerBar is { IsFocused: true };

    /// <summary>The open page-size menu, or null.</summary>
    internal DrawnMenu? PageSizeMenu => _pageSizeMenu;

    /// <summary>The bar shown for <paramref name="dataSource"/>, with its handlers attached; null without one.</summary>
    private DrawnPager? PreparePager(ScrollState scroll, KumikoSelectionModel selection, KumikoStyle style, KumikoSource dataSource)
    {
        PagerLayout.Apply(scroll, dataSource, style);
        var bar = scroll.PagerHeight > 0 ? dataSource.PagingOrNull?.Component : null;
        if (!ReferenceEquals(bar, _pagerBar))
        {
            if (_pagerBar is { } old)
            {
                old.IsFocused = false;
                old.ClearHover();
                old.RedrawRequested -= OnPagerRedraw;
                old.PageSizeMenuRequested -= OnPageSizeMenuRequested;
                old.AnnouncementRequested -= Announce;
                old.BeforeChange = null;
            }
            _pagerBar = bar;
            _pagerPressed = false;
            if (bar != null)
            {
                bar.RedrawRequested += OnPagerRedraw;
                bar.PageSizeMenuRequested += OnPageSizeMenuRequested;
                bar.AnnouncementRequested += Announce;
                bar.BeforeChange = CommitBeforePageChange;
            }
        }
        _pagerScroll = scroll;
        _pagerSelection = selection;
        _pagerStyle = style;
        _pagerSource = dataSource;
        return bar;
    }

    private void OnPagerRedraw(object? sender, EventArgs e) => Redraw();

    private bool CommitBeforePageChange() =>
        _pagerSource == null || _pagerSelection == null || CommitEditBeforeViewChange(_pagerSource, _pagerSelection);

    /// <summary>The pager takes the pointer over it, and the rest of a press that started on it.</summary>
    private bool HandlePagerPointer(KumikoPointerEventArgs e, InputAction action, ScrollState scroll,
        KumikoSelectionModel selection, KumikoStyle style, KumikoSource dataSource)
    {
        var bar = PreparePager(scroll, selection, style, dataSource);
        if (bar == null) return false;
        bool over = e.Y >= scroll.ViewportHeight && e.Y < scroll.SurfaceHeight;
        switch (action)
        {
            case InputAction.Pressed:
                if (!over)
                {
                    bar.IsFocused = false; // the press puts the keyboard back on the rows
                    return false;
                }
                _pagerPressed = true;
                bar.OnPointerDown(e);
                break;
            case InputAction.Moved or InputAction.Released or InputAction.LongPress when !_pagerPressed:
            case InputAction.Cancelled when !_pagerPressed:
                return false;
            case InputAction.Moved:
                bar.OnPointerMove(e);
                break;
            case InputAction.Released:
                _pagerPressed = false;
                bar.OnPointerUp(e);
                break;
            case InputAction.Cancelled:
                _pagerPressed = false;
                bar.OnPointerCancel(e);
                break;
            case InputAction.Hover when over:
                bar.OnPointerMove(e);
                SetCursor(bar.IsActionAt(e.X, e.Y) ? KumikoCursor.Hand : KumikoCursor.Default);
                if (_feedback.ClearHover()) Redraw();
                UpdateScrollBarHover(HitRegion.None, e.DeviceType);
                EndTooltipTarget(); // #344
                EndCellHover(e.X, e.Y, e.DeviceType); // #397
                break;
            case InputAction.Hover:
                bar.ClearHover();
                return false;
            case InputAction.Scroll when over:
                return false; // the wheel over the pager is the page's
            case InputAction.LongPress:
                break;
            default:
                if (!over) return false;
                break;
        }
        e.Handled = true;
        return true;
    }

    /// <summary>The paging shortcuts, and every key while the pager has the keyboard.</summary>
    private bool HandlePagerKey(KumikoKeyEventArgs e, ScrollState scroll, KumikoSelectionModel selection, KumikoStyle style,
        KumikoSource dataSource)
    {
        if (dataSource.PagingOrNull is not { IsActive: true } pager)
        {
            if (_pagerBar != null) PreparePager(scroll, selection, style, dataSource);
            return false;
        }
        var bar = PreparePager(scroll, selection, style, dataSource);

        // The shortcuts work with the app's own pager too
        const KumikoPageChangeReason user = KumikoPageChangeReason.User;
        var command = CommandAlsoDuringEdit(e);
        if (command is KumikoKeyCommand.NextPage or KumikoKeyCommand.PreviousPage or KumikoKeyCommand.FirstPage or KumikoKeyCommand.LastPage)
        {
            if (CommitEditBeforeViewChange(dataSource, selection))
            {
                _ = command switch
                {
                    KumikoKeyCommand.NextPage => pager.Step(1, user),
                    KumikoKeyCommand.PreviousPage => pager.Step(-1, user),
                    KumikoKeyCommand.FirstPage => pager.GoTo(0, user),
                    _ => pager.Last(user),
                };
                Redraw();
            }
            e.Handled = true;
            return true;
        }

        if (bar is not { IsFocused: true }) return false;
        if (e.Key == KumikoKey.Tab)
        {
            bar.IsFocused = false;
            Redraw();
            // Shift+Tab goes back to the cell the focus came from; Tab goes on to whatever follows the grid.
            e.Handled = e.HasShift && selection.CurrentCell.IsValid;
            return true;
        }
        if (e.Key == KumikoKey.Escape)
        {
            bar.IsFocused = false;
            e.Handled = true;
            return true;
        }
        if (bar.OnKeyDown(e))
        {
            e.Handled = true;
            return true;
        }
        // Up, Down and typing act on the cells, which have the keyboard again.
        if (!e.HasCommand && !e.HasAlt) bar.IsFocused = false;
        return false;
    }

    /// <summary>Tab past the last cell moves to the pager.</summary>
    private bool TryFocusPager(KumikoKeyEventArgs e, KumikoSource dataSource)
    {
        if (e.HasShift || !CanFocusPager(dataSource)) return false;
        dataSource.Paging.Component.IsFocused = true;
        e.Handled = true;
        Redraw();
        return true;
    }

    private bool CanFocusPager(KumikoSource dataSource) =>
        (_pagerStyle ?? _editSession?.Style) is { } style && PagerLayout.GetHeight(dataSource, style) > 0;

    // ── Page size ────────────────────────────────────────────────

    private void OnPageSizeMenuRequested(object? sender, EventArgs e)
    {
        if (_pagerBar is not { } bar || _pagerSource is not { } source || _pagerScroll is not { } scroll ||
            _pagerStyle is not { } style) return;
        var pager = source.Paging;
        var menu = new DrawnMenu();
        menu.ApplyTheme(style);
        foreach (int size in pager.PageSizeOptions)
        {
            int value = size;
            menu.Items.Add(new DrawnMenuItem($"pageSize{value}", value.ToString("N0", source.CultureOrCurrent), () =>
            {
                if (CommitBeforePageChange()) pager.SetPageSize(value);
                Redraw();
            })
            {
                IsChecked = value == pager.PageSize ? true : null,
            });
        }

        if (_popupManager.HasActivePopups) _popupManager.CloseAll();
        menu.RedrawRequested += (_, _) => Redraw();
        menu.CloseRequested += m => _popupManager.Close(m);
        _popupManager.PopupClosed -= OnPageSizeMenuClosed;
        _popupManager.PopupClosed += OnPageSizeMenuClosed;

        KumikoRect Anchor()
        {
            // The menu may cover the pager: it is placed in the whole surface, above the button.
            var viewport = new KumikoRect(0, 0, scroll.ViewportWidth, scroll.SurfaceHeight);
            _popupManager.Viewport = viewport;
            var anchor = bar.PageSizeBounds;
            menu.MaxHeight = PopupLayout.RoomFor(anchor, viewport) - ColumnMenuViewportMargin;
            return anchor;
        }

        _pageSizeMenu = menu;
        _popupManager.Show(menu, Anchor, PopupPlacement.Above);
        if (bar.IsFocused) menu.HighlightFirst();
        Announce(source.Strings.PagerPageSize);
        Redraw();
    }

    private void OnPageSizeMenuClosed(DrawnComponent popup)
    {
        if (!ReferenceEquals(popup, _pageSizeMenu)) return;
        _pageSizeMenu = null;
        ((DrawnMenu)popup).OnClosed();
        Redraw();
    }
}
