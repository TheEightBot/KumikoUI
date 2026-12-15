# uno-browser

The WebAssembly head of `samples/SampleApp.Uno`, published as CI does (`PublishTrimmed`, `TrimMode=full`) with the app's
end of the tests (`-p:KumikoDeviceTests=true`), in the installed Google Chrome.

Needs: Google Chrome, Node 22 or later, the `wasm-tools` workload. Nothing is downloaded and no package is installed.

Chrome runs headless (`--headless=new`) with a temporary profile that is deleted afterwards; your own profile is never
used. The driver (`uno/browser.mjs`) speaks the DevTools protocol: real touch, wheel and key events, input-method
composition, the emulated color scheme, `prefers-contrast` and `forced-colors`, and the accessibility tree that Chrome
gives to assistive technology. The clipboard is the one of the headless browser, not the Mac's.

Notes:

- Uno builds its accessibility tree only after a press on its hidden "Enable accessibility" button. A check that reads
  the tree presses it, and the page is loaded again after such a check.
- The browser's text size is read when a grid loads, as documented: the text-size check loads the grid again.

Unavailable: the per-cell checks (Uno exposes the grid as one `role="grid"` element, checked by `a11y.tree`), a real
screen reader, and a soft keyboard.

`base.*` are the checks that [docs/uno/verification.md](../../../docs/uno/verification.md) records as done by hand.
