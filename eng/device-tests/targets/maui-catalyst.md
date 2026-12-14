# maui-catalyst

The MAUI sample on Mac Catalyst. Needs Xcode 27. The Mac stays usable: the app never comes to the front, its window is
invisible, and nothing moves the pointer, takes the keyboard, or touches the clipboard.

`maui/catalyst-hooks` is a library that the run compiles and loads into the app with `DYLD_INSERT_LIBRARIES`. Inside the
app's process it

- makes mouse, wheel, trackpad and key events and hands them to the app's window, from where they go through AppKit, UIKit
  and the grid's gesture recognizers as usual;
- gives the app a pasteboard of its own in place of the general one. The grid's code and UIKit's are the real ones; that
  the general pasteboard of macOS works is not checked;
- sets the appearance and the contrast that this app reads;
- records the pointer's shape.

Pictures are drawn by the grid on request, as an invisible window has no pixels to read.

The hooks are in the bundle, as the app's sandbox reads nothing else, and the app starts with `open -g`, which leaves the
app in use in front. The run stops if it comes to the front all the same.

Not available here:

- `feature.context-menu`: UIKit passes a secondary button that is made in the app to no gesture recognizer. `maui-ipad`
  checks the same code with XCUITest's. Menus are opened with Shift+F10 here.
- `a11y.speech`: VoiceOver is a setting of the Mac, which a run must not change.
- `os.text-size`: macOS has no text size that a Catalyst app follows.
- Checks with two free fingers: a Mac has no touch screen. `zoom.pinch` uses the trackpad's magnify event.
