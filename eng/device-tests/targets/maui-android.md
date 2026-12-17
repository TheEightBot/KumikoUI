# maui-android

The MAUI sample on the emulator `KumikoUI-MAUI-Android`, which the run boots and shuts down (port 5590). Needs the Android
SDK with platform-tools and build tools, and JDK 17 or later.

Three parts work together:

- `maui/android-driver`: a small instrumentation, built by the run. It sends touches with one or more fingers, reads the
  nodes that accessibility services get and performs their actions, has an input method of its own for composition, and a
  text-to-speech engine that writes down what it is asked to say.
- `samples/SampleApp.Maui/DevFlow/DeviceTest*.cs`: the page under test, in Debug builds only. It sets the grid up and
  reports its state, its nodes, its texts and its events.
- The emulator's console sends the mouse events from which the real TalkBack gets its gestures.

Text size, dark theme, input method and TalkBack are set back after each check, and at the start of a run in case an
earlier one was killed.

Not available here:

- `os.contrast`: the system image has no high contrast setting that an app can read.
- `feature.cursors`: the control leaves the pointer's shape to Android.

After the checks the run starts `eng/devflow/verify.sh` and reports its checks as `suite.devflow`.
