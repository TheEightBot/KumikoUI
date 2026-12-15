#if KUMIKO_DEVICE_TESTS && BROWSERWASM
using System.Runtime.InteropServices.JavaScript;

namespace SampleApp.Uno.DeviceTests;

/// <summary>In the browser the driver calls <c>Call</c> through the runtime's exports.</summary>
public static partial class DeviceTestBridge
{
    [JSExport]
    public static string Call(string json) => DeviceTestHost.Execute(json);
}
#endif
