#if KUMIKO_DEVICE_TESTS && __ANDROID__
// Android lets an app listen on a port, also on the loopback address, only with this permission. The sample itself needs none.
[assembly: Android.App.UsesPermission(Android.Manifest.Permission.Internet)]
#endif
