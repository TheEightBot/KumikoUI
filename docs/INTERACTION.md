# Interaction timings and thresholds

Every timing, distance and target size the grid uses to read a gesture or play feedback, in one place (#101). Distances are in device-independent pixels (points on Apple platforms, dp on Android, DIPs on Windows and Uno); times are in milliseconds. "Core" means `KumikoUI.Core`, which both hosts share; host rows apply to the MAUI and Uno grids as named.

## Gestures

| What | Value | Where | Notes |
|---|---|---|---|
| Double tap / double click | 400 ms, 20 px | Hosts' shared `KumikoTapTracker` (`ThresholdMs`, `DistanceThreshold`) | The second press within the time and distance of the first reports `ClickCount` 2 on its press and release. A third tap starts over. |
| Long press | 500 ms, 15 px | Hosts' shared `KumikoLongPressTracker` (`ThresholdMs`, `MoveTolerance`) | Moving farther cancels it. On Uno, WinUI's `Holding` event is a fallback for touch; whichever fires first wins. A mouse long press is a slow click (the secondary button asks for the menu). |
| Pan threshold | 10 px | Core `KumikoInputController` (`PanThreshold`) | Movement from the press before a drag scrolls the grid. |
| Drag threshold | 8 px | Core `KumikoInputController` (`DragThreshold`) | Movement before a header drag reorders a column (mostly horizontal) or a mouse or pen drag on a cell reorders a row (mostly vertical, with `AllowRowDragDrop`). With `GridSelectionUnit` set to `Cell` or `RowOrCell` (#336), the same movement turns a mouse or pen press on a cell, or a finger's long press, into a range selection. |
| Drag handle slop | 2 px | Core `KumikoInputController` (`HandleDragSlop`) | A press on a row's drag handle starts the drag after this little movement, in any direction. |
| Press and release on the same target | — | Core | Header sorts, filter icons, grouping chips, group headers, tree grid chevrons and cell taps act on the release, only when the press started on the same target (a group header: the same header, chevron or row). |
| Stale pointer | 1000 ms | Core (`StalePointerMs`), both hosts | While one pointer is down, others are ignored, unless it has been silent this long (its release was lost). |
| Text box multi-click | 500 ms, 4 px | Core `DrawnTextBox` | Double click selects a word, triple click everything. |
| Scroll bar track press | one page, then every 50 ms after 400 ms | Core `KumikoInputController` (`ScrollBarPageDelayMs`, `ScrollBarPageRepeatMs`) | Mouse or pen. The first page is at once; the press repeats while held until the thumb reaches the pointer, pauses while the pointer is off the bar. A page is the scrolling rows' height (or the scrolling columns' width). A press on the thumb drags it instead. Neither selects, pans or drags a row. |
| Row swipe start | past the pan threshold, sideways more than 2 × up or down | Core `KumikoInputController.Swipe.cs` (`RowSwipe.DirectionRatio`) | Touch only, with `AllowSwiping`, toward a side that has items; anything else pans. The row stays under the finger from where it was pressed. |
| Row swipe open / close | half an item (36 px at the default 72), or a fling of 0.5 px/ms | Core (`SwipeItemWidth`, `RowSwipe.FlingVelocity`) | On release; a fling toward open opens and toward closed closes, whatever the distance. A finger that rested 100 ms before lifting does not fling. Past the items the row follows 30% of the pull (`RowSwipe.RubberBandFactor`). |
| Full swipe | 60% of the row's width | Core (`RowSwipe.FullSwipeFraction`, `FullSwipeMode`) | Past it the outermost item takes the uncovered space and lifting runs it; crossing the point either way asks for the `SwipeThreshold` haptic. Without a full swipe on that side the row rubber-bands instead. |
| Editor list drag | 6 px | Core `DrawnComboBox`, `DrawnFilterPopup`, `DrawnScrollPicker` | Movement before a press in a list scrolls it instead of picking. Year list in `DrawnDatePicker`: 4 px. |
| Tooltip delay | 600 ms | Core `KumikoInputController` (`TooltipDelay`, also on both hosts) | A mouse or pen resting on a cell or header, with `CellTooltipMode` or `HeaderTooltipMode` (#344). Moving within the same cell or header does not restart it. A finger shows it with a long press only when `ShowTooltipOnLongPress` is on. |
| Filter row typing pause | 300 ms | Core `KumikoInputController` (`FilterRowDelay`, also on both hosts) | With `ShowFilterRow` (#343), typing filters the column after this pause; Enter filters at once. |
| Pull to refresh | 64 px of indicator travel; half the finger's movement, at most 128 px | Core `KumikoInputController` (`PullToRefreshThreshold`), `PullToRefreshState` (`Resistance`, `MaxPullFactor`) | Finger or pen, with `IsPullToRefreshEnabled`. Only a pan that is mostly vertical past the pan threshold and starts with the grid at the top (within 0.5 px) pulls; moving back up shrinks the pull, then scrolls. A pan that starts lower, a fling, the wheel and a mouse never pull. Released at or past the threshold it refreshes; a canceled touch never does. Ignored while refreshing. |


### Multi-pointer gestures for other controls

The grid reads one pointer at a time (the stale pointer row above) unless `AllowZoomGestures` is on ([Zoom](#zoom)). A drawn control that wants pinch zoom or two-finger pan opts in (#448): its engine returns true from `IKumikoControlEngine.AcceptsMultiplePointers`, feeds every pointer event to the `Process` method of Core's `KumikoGestureRecognizer` and gets `KumikoGesture` steps through `IKumikoGestureHandler`.

Hosts read `AcceptsMultiplePointers` on the first press and then treat every pointer alike until the last one is up (the shared `KumikoMultiPointerInput` in `src/KumikoUI.Hosting`):

- Each pointer reaches the engine as one press, its moves, and one release or cancel, always with the same `PointerId`, its button and its modifier keys. On Uno each is captured. A move, release or cancel of a pointer that is not down is dropped, so the capture lost after a release does not cancel a fling.
- The host claims a press from the platform even when the engine leaves it unhandled; iOS and Android report nothing more of a touch nobody claimed.
- A double tap and a long press belong to a pointer pressed alone. A second pointer ends both.
- A cancel of one pointer cancels them all. A finger that was silent for 5 seconds when another one presses counts as lost and is canceled too.
- A trackpad pinch on Mac Catalyst and iPad arrives as a wheel scroll with Control held, as Windows and browsers report it.

An engine that does not opt in, such as the grid while `AllowZoomGestures` is off, gets what it always got: the first pointer with click counts and long press, and later pointers with their id and position only.

| What | Value | Where | Notes |
|---|---|---|---|
| Pan slop | 8 px | Core `KumikoGestureRecognizer.PanSlop` | One pointer moves this far before `PanStarted`; less is a tap and raises nothing. |
| Pinch | two pointers | Core | The second press raises `PinchStarted` about the midpoint; each move raises `Pinch` with the change of distance as `Scale` and the midpoint's movement as the delta (a two-finger pan). A third pointer takes no part until one of the two lifts. Lifting one of two pans on with the other without a jump. |
| Wheel | 48 px a notch | Core `KumikoGestureRecognizer.PixelsPerNotch` | A plain wheel or trackpad scroll raises `Pan`. |
| Wheel zoom | 1.1 a notch | Core `KumikoGestureRecognizer.ZoomPerNotch` | With Ctrl or Command held the wheel raises `Zoom` about the pointer; up zooms in. |
| Fling | the grid's `ScrollSettings` | Core `InertialScroller` | Lifting the last pointer while moving raises `Fling` with its velocity, then `Tick` raises `Pan` steps on the same physics as the grid's fling until it stops, then `Ended`. A press catches it. |

### Zoom

With `AllowZoomGestures` on (#412, off by default) the grid uses the recognizer above for pinches and for the wheel with Ctrl or Command. One finger, the mouse and the keyboard work as without it.

| What | Value | Where | Notes |
|---|---|---|---|
| Zoom limits | 0.5 to 3 | `MinZoom`, `MaxZoom` | Each can be 0.1 to 10. A pinch that overshoots a limit has to come back to it before the content changes again. |
| Wheel step | 1.1 per notch | `KumikoGestureRecognizer` | About the pointer. The wheel is consumed at a limit too, so it does not start to scroll there. |
| Second finger | Starts the pinch at once | `KumikoGridEngine` | Cancels the first finger's press or pan, with no tap, selection or fling. Ignored while a row, column, resize or scroll bar drag is in progress. |
| One finger left after a pinch | Pans | `KumikoGridEngine` | Without a fling when it lifts. |
| Over the header or a frozen pane | | `KumikoGridEngine` | The axis that does not scroll there keeps its first row or column. |

Distances in the other tables (drag thresholds, touch targets, edges) are in the grid's own units, so they grow and shrink with what is drawn.

## Targets

| What | Mouse or pen | Finger | Notes |
|---|---|---|---|
| Column resize grip | 12 px (`KumikoStyle.ColumnResizeGripWidth`) | 24 px (`KumikoStyle.TouchColumnResizeGripWidth`) | Centered on the column's right header edge; each half reaches at most a quarter of the column on that side for a mouse or pen (at least 3 px), a fifth for a finger (at least 8 px). A double click on it auto-fits the column. |
| Row resize grip (`AllowRowResize`) | 8 px (`KumikoStyle.RowResizeGripHeight`) | 20 px (`KumikoStyle.TouchRowResizeGripHeight`), in the drag handle column only | Centered on the bottom edge of the row's cells; each half reaches at most a third of the row. A double click on it fits the row to its content. |
| Filter icon | 10 px icon + 5 px each side | + 11 px each side (32 px) | The margin stops at the resize grip, but the icon itself wins over a finger's wide grip that reaches over it. Drawn left of the sort arrow on a sorted column. |
| Group header chevron | its pill + `CellPadding` after it | + `CellPadding` before and twice after | The whole group header row toggles the group too; the chevron gets the hand cursor and the hover highlight. |
| Tree grid chevron | its glyph + 4 px before and `CellPadding` after it | + `CellPadding` before and twice after | Full row height, clipped to the cell, only on rows with children. The same margins as a group header's chevron. The rest of the cell selects. |
| Grouping panel chip | the chip as drawn, + 2 px each side | as tall as the panel | Measured by the renderer while drawing (`KumikoRenderer.InputController`). Its right end (the remove button and its padding, about 25 px) removes the grouping. |
| Check box | 16 px box + 8 px each side | same | Inside the cell. |
| Row drag handle | `KumikoStyle.RowDragHandleWidth` (32 px) | same | Full row height. |
| Scroll bar | 10 px band (`KumikoStyle.ScrollBarExpandedThickness`) | none: a finger pans through it | Along the right edge of the scrolling rows and the bottom of the rows across the scrolling columns, over the cells (not the header, so resize grips stay reachable). Where both bars meet, each stops short of the other. `Never` leaves the band to the cells. |

## Scrolling and momentum

| What | Default | iOS preset | Android preset | Desktop preset | Notes |
|---|---|---|---|---|---|
| Friction (velocity kept per 16 ms) | 0.92 | 0.968 | 0.955 | 0.92 | `ScrollSettings.Friction`; integrated over the real frame time, so 60 Hz and 120 Hz coast alike. |
| Maximum fling speed | 8000 px/s | 8000 | 8000 | 6000 | `ScrollSettings.MaxVelocity`. |
| Stop speed | 0.5 px/s | 10 | 10 | 5 | `ScrollSettings.MinVelocity`. |
| Speed needed to fling | 5 px/s | 50 | 50 | 100 | `MinVelocity × FlingThresholdMultiplier`. |
| Hold before release that cancels the fling | 100 ms | same | same | same | `ScrollSettings.FlingHoldCutoffMs`. |
| Velocity smoothing | 0.3 | same | same | same | `ScrollSettings.VelocitySmoothing`. |
| Wheel notch | 3 rows | same | same | same | `ScrollSettings.WheelScrollMultiplier`; trackpads scroll by their pixels. Shift turns a vertical wheel horizontal. |
| Longest frame step integrated | 100 ms | | | | Core `InertialScroller`; the hosts' frame schedulers pass at most 50 ms. |
| Edge autoscroll band, speed | 40 px, 1200 px/s | same | same | same | `ScrollSettings.AutoScrollEdgeSize`, `AutoScrollMaxSpeed`; during a row drag (top and bottom bands) and a column header drag (left and right bands of the scrolling pane), linear from the band's inner edge. |

The MAUI grid picks the iOS preset on iPhone and iPad, Android on Android and Desktop on Mac Catalyst and Windows; the Uno grid picks iOS and Android on those heads, Android in a browser whose main pointer is a finger (CSS `pointer: coarse`), and Desktop elsewhere (`ScrollSettings.FromPreset`). Assigning `ScrollSettings` replaces the preset.

## Feedback and transitions

| What | Value | Notes |
|---|---|---|
| Hover highlight | `KumikoStyle.HoverOverlayColor` (black 6%, white 8% on Dark) | Mouse and pen only, on sortable headers, filter icons, grouping chips and their remove buttons, group and tree grid chevrons, check boxes and enabled action buttons. Redrawn only when the target under the pointer changes. |
| Pressed highlight | `KumikoStyle.PressedOverlayColor` (black 12%, white 16% on Dark) | Any pointer, while it stays on the pressed target; dropped once the press becomes a pan or a drag. |
| Group or tree node expand / collapse | 200 ms | The rows after the header (the node) slide by the rows added or removed (at most the height below the header). |
| Column header lift | 120 ms | The dragged header's shadow grows. |
| Column header drop | 180 ms | The header settles from where it was released into its slot (back to its old one when the drag is canceled). |
| Swiped row snap | 200 ms | The row settles open, or slides shut, from where the finger lifted (`InteractionAnimations.SwipeSnapMs`). The row counts as closed at once; it only slides. |
| Selection fade-in | 120 ms | The current row's highlight, when the current row shows another item. |
| Value flash | 600 ms | `KumikoStyle.ValueFlashDuration`, for a column with `ValueFlash` (#399). Off when animations are. |
| Skeleton pulse | 1600 ms a cycle, a frame every 100 ms | `ShowSkeletonRows` (#390); `KumikoRenderer.IsSkeletonAnimating` keeps a custom host's frames coming. Off when animations are: with `EnableAnimations` false or reduced motion the bars stay still. |
| Easing | ease-out cubic | All transitions. `KumikoStyle.EnableAnimations` = false, or the platform's reduced-motion setting, shows every change at once. |
| Scroll bar expand | 4 px to 10 px | `KumikoStyle.ScrollBarThickness`, `ScrollBarExpandedThickness`. Mouse and pen hover or a press on the bar; the track (`ScrollBarTrackColor`) shows while expanded. At once, no transition. |
| Scroll bar (`Auto`) hold and fade | 1000 ms, then 250 ms | Shown while the grid scrolls (any cause) or a mouse rests over the bar, held for 1000 ms after the last scroll or after the pointer leaves, then faded out linearly. With animations off it hides at once after the hold. Frames during the hold are not redrawn. |
| Pull-to-refresh indicator | 200 ms back, 150 ms to the hold, 200 ms in, 250 ms away; spinner 1 turn per 1000 ms | Core `PullToRefreshState` (`CancelMs`, `HoldMs`, `ShowMs`, `HideMs`, `SpinPeriodMs`). A pull released short of the threshold slides back out of sight; one released past it moves to the hold position (the threshold) and spins until `IsRefreshing` turns false, then slides away; `IsRefreshing` set in code slides it in. A held finger moves it directly. The frame loop runs only while it slides or spins; with animations off it moves at once and the spinner stands still, so no frames run. |
| Haptics | drag start, drop, long press, pull-to-refresh threshold, a swipe crossing the full-swipe point | `KumikoDataGrid.EnableHaptics` (off by default); finger and pen only. iOS `UIImpactFeedbackGenerator`, Android `PerformHapticFeedback`. |

## Editors and frame loop

| What | Value | Where |
|---|---|---|
| Caret blink | 530 ms on, 530 ms off | Core `DrawnTextBox`; the hosts redraw only at the transitions (`KumikoCaretBlink`, 8 ms slack). |
| Spin button repeat | 400 ms delay, then every 100 ms, speeding up to every 25 ms | `DrawnNumericUpDown.RepeatDelayMs`, `RepeatIntervalMs`, `MinRepeatIntervalMs`. |
| Spin key release / first repeat | 300 ms, 1500 ms | `DrawnNumericUpDown`: a held arrow key without key-up events. |
| Frame step | 16 ms nominal, 1 to 50 ms | Hosts' `KumikoFrameScheduler`: the measured time between frames, clamped. |
