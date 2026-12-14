# uno-ios

The iOS head of `samples/SampleApp.Uno` (Release, with the app's end of the tests) on a simulator of its own,
`KumikoUI-Uno-iPhone-27`. The script creates it when it is missing, boots it without a window and shuts it down.

Needs: Node 22 or later, Xcode 27.0 and an iOS 27 simulator runtime. `/Applications/Xcode-27.0.0.app` is used when it is there,
for this process only.

Fingers, typing, the element tree and VoiceOver go through the XCUITest driver of `maui/apple-driver`, which the MAUI target uses
too; the system's settings and the clipboard go through `simctl`.

Notes:

- The app runs with the interpreter: compiling it ahead of time, as a release for a phone does, takes the better part of an hour.
- The clipboard checks are unavailable while the Simulator app is open and syncs its pasteboard with the Mac's, which no test may
  touch.

Unavailable: hardware keys (Uno 7.0.65 raises no `KeyDown` for them on iOS), everything that needs a pointer, announcements and
the actions of assistive technology (XCUITest hands over neither).

`base.*` are the checks that [docs/uno/verification.md](../../../docs/uno/verification.md) records as done by hand.
