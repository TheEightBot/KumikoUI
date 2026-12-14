using ObjCRuntime;
using UIKit;

namespace SampleApp.Maui;

public class Program
{
	// This is the main entry point of the application.
	static void Main(string[] args)
	{
		// if you want to use a different Application Delegate class from "AppDelegate"
		// you can specify it here.
#if KUMIKO_DEVFLOW
		UIApplication.Main(args, typeof(DeviceTestApplication), typeof(AppDelegate));
#else
		UIApplication.Main(args, null, typeof(AppDelegate));
#endif
	}
}
