# uno-android

The Android head of `samples/SampleApp.Uno` (Release, with the app's end of the tests) on the emulator
`KumikoUI-Uno-Android`, which runs without a window. The script starts it and shuts it down, unless it already runs.

Needs: Node 22 or later, the Android SDK (`ANDROID_HOME`, else `~/Library/Android/sdk`) and the emulator:

```bash
avdmanager create avd -n KumikoUI-Uno-Android -k "system-images;android-35;google_apis_playstore;arm64-v8a" -d pixel_7
```

The mouse, keys, the accessibility tree, the clipboard, a test input method and TalkBack's speech go through the
instrumentation of `maui/android-driver`, which the MAUI target uses too.

Notes:

- Fingers go through the emulator's own touchscreen (`uno/emulator-touch.mjs`, the emulator's gRPC port). An event that the
  instrumentation injects has the device id -1, and Uno forms the id of a pointer from the finger and the device id, so two
  injected fingers are one finger to a Uno app. An emulator that runs already must have been started with `-grpc <its port + 3000>`.
- A tap does not give the keyboard to the grid, so that it does not raise the soft keyboard. Checks of hardware keys press with
  the mouse instead.
- Only test builds have the INTERNET permission, which Android asks for even to listen on the loopback address.

Unavailable: the wheel (Uno 7.0.65 drops Android's `ACTION_SCROLL`), a high-contrast setting, pointer shapes, and a change of the
display scale while the app runs.

`base.*` are the checks that [docs/uno/verification.md](../../../docs/uno/verification.md) records as done by hand.
