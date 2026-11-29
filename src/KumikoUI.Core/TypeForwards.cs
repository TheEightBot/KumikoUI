using System.Runtime.CompilerServices;

// Spike (#457): these public types shipped in KumikoUI.Core 1.0.0 and now live in KumikoUI.Kernel.Spike.
// The forwards let assemblies compiled against 1.0.0 resolve them from their new home.
[assembly: TypeForwardedTo(typeof(KumikoUI.Core.Models.KumikoSortDirection))]
[assembly: TypeForwardedTo(typeof(KumikoUI.Core.Data.KumikoGridItemAttribute))]
