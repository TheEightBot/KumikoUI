# maui-ios

The MAUI sample on the simulator `KumikoUI-MAUI-iPhone-27`, which the run creates if it is missing, boots, and shuts down
if it booted it. Needs Xcode 27 with an iOS 27 simulator runtime. The run uses `/Applications/Xcode-27.0.0.app` if it is
there, for its own commands only, and leaves the Mac's choice of Xcode alone.

- `maui/apple-driver`: an XCUITest runner that the run builds. It stays in the simulator and takes commands: touches with
  one or more fingers, hardware keys, XCUITest's element tree, and the simulator's own VoiceOver. From iOS 27 on
  `XCUIDevice.voiceOverService` turns it on, moves it and gives its speech as text. Nothing is played or seen.
- Fingers are sent in steps of 50 ms. Of one long move the app gets only a part.
- The grid's elements are read in the app through UIKit's accessibility protocol, and one check compares them with what
  XCUITest sees from outside.
- Appearance, contrast and text size are set with `simctl ui`, and set back after each check. So is VoiceOver.

`maui-ipad` is the same runner on an iPad, with what an iPhone does not have: a click and a secondary click, the wheel, and
the bar of shortcuts that an iPad shows for a hardware keyboard.

Not available here:

- The wheel, the pointer and the secondary click on an iPhone, which has no pointer.
- A resting pointer (`feature.tooltips`, `feature.pointer-enter-exit`) and the wheel with a key held, on the iPad too:
  XCUITest's hover does not reach the app in the simulator, and its scroll comes without the key.
- `feature.cursors`: iPadOS draws its own pointer.
- `a11y.speech` on the iPad, where the simulator's VoiceOver turns on and then refuses every step. The run tries it for a
  minute, and checks it where it works.
