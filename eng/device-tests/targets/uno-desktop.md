# uno-desktop

The Skia desktop head of `samples/SampleApp.Uno` on macOS, built with `-p:KumikoDeviceTests=true`.

Needs: Node 22 or later and the Xcode command line tools (`clang`).

The app never appears: a small library (`uno/desktop/hooks.m`), loaded into the app's process, keeps its window
transparent and the app inactive, and gives it a pasteboard of its own, `KumikoUI-device-tests`. Mouse, wheel and key
events are `NSEvent`s sent to the app's own window, so the Mac's pointer, keyboard focus and clipboard are not touched
and no privacy permission is needed. Dark appearance, increased contrast and the text size are changed for this process
only. A finger comes from Uno's input injector, because a Mac has no touch screen.

Notes:

- The app starts again before each check that reads the platform's accessibility tree: Uno's macOS bridge loses the tree
  of the whole window after a page change (docs/uno/verification.md, F4, #277).
- The Linux and Windows desktop heads are not driven from here.

Unavailable: the per-cell checks (Uno exposes the grid as one `AXTable`, checked by `a11y.tree`), VoiceOver (it can only
be turned on in the Mac's settings), a soft keyboard, and another display scale.

`base.*` are the checks that [docs/uno/verification.md](../../../docs/uno/verification.md) records as done by hand.
