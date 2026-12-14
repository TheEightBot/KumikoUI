using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
using Microsoft.Win32.SafeHandles;
using Windows.Win32;
using Windows.Win32.System.Com;
using Windows.Win32.System.JobObjects;
using Windows.Win32.UI.Shell;

namespace KumikoDriver;

/// <summary>Programs the run starts, without a window of their own. They end with the driver.</summary>
internal static class Processes
{
    private sealed record Job(Process Process, string? Log);

    private static readonly Dictionary<int, Job> s_jobs = [];
    private static SafeFileHandle? s_group;

    /// <summary>Starts a program. With <c>log</c>, its output goes to that file.</summary>
    public static int Start(JsonObject request)
    {
        string? log = (string?)request["log"];
        var info = new ProcessStartInfo((string)request["file"]!)
        {
            UseShellExecute = false, CreateNoWindow = log is not null,
            RedirectStandardOutput = log is not null, RedirectStandardError = log is not null,
            WorkingDirectory = (string?)request["cwd"] ?? "",
        };
        foreach (var arg in request["args"]?.AsArray() ?? []) info.ArgumentList.Add((string)arg!);
        foreach (var (name, value) in request["env"]?.AsObject() ?? []) info.Environment[name] = (string?)value;
        var process = Process.Start(info) ?? throw new DriverException($"{info.FileName} did not start");
        Own(process);
        if (log is not null && (bool?)request["quiet"] == true) process.PriorityClass = ProcessPriorityClass.BelowNormal; // and what it starts
        if (log is not null)
        {
            var writer = new StreamWriter(log) { AutoFlush = true };
            void Write(string? line)
            {
                if (line is null) return;
                lock (writer) writer.WriteLine(line);
            }
            process.OutputDataReceived += (_, e) => Write(e.Data);
            process.ErrorDataReceived += (_, e) => Write(e.Data);
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
        }
        s_jobs[process.Id] = new Job(process, log);
        return process.Id;
    }

    /// <summary>Starts an installed app by its application user model id, as the Start menu does.</summary>
    public static int Activate(string appId, string arguments)
    {
        var manager = (IApplicationActivationManager)new ApplicationActivationManager();
        manager.ActivateApplication(appId, arguments, ACTIVATEOPTIONS.AO_NONE, out uint pid);
        var process = Process.GetProcessById((int)pid);
        s_jobs[process.Id] = new Job(process, null);
        return process.Id;
    }

    /// <summary>Whether a started program still runs, and its exit code.</summary>
    public static JsonObject Poll(int pid)
    {
        if (!s_jobs.TryGetValue(pid, out var job)) throw new DriverException($"process {pid} was not started by this run");
        if (!job.Process.HasExited) return new JsonObject { ["running"] = true };
        int? code = null;
        try { code = job.Process.ExitCode; }
        catch (InvalidOperationException) { } // an activated app is not a child
        return new JsonObject { ["running"] = false, ["code"] = code };
    }

    /// <summary>Ends a program this run started: asks its window to close first.</summary>
    public static void Stop(int pid)
    {
        if (!s_jobs.Remove(pid, out var job) || job.Process.HasExited) return;
        try
        {
            if (job.Log is null && job.Process.CloseMainWindow() && job.Process.WaitForExit(4000)) return;
            job.Process.Kill(entireProcessTree: true);
            job.Process.WaitForExit(5000);
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception) { } // ended by itself
    }

    public static void StopAll()
    {
        foreach (int pid in s_jobs.Keys.ToArray()) Stop(pid);
    }

    public static bool IsOurs(int pid) => s_jobs.ContainsKey(pid);

    private static unsafe void Own(Process process)
    {
        if (s_group is null)
        {
            s_group = PInvoke.CreateJobObject(null, null);
            var limits = new JOBOBJECT_EXTENDED_LIMIT_INFORMATION();
            limits.BasicLimitInformation.LimitFlags = JOB_OBJECT_LIMIT.JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE;
            PInvoke.SetInformationJobObject(s_group, JOBOBJECTINFOCLASS.JobObjectExtendedLimitInformation,
                MemoryMarshal.AsBytes(new ReadOnlySpan<JOBOBJECT_EXTENDED_LIMIT_INFORMATION>(in limits)));
        }
        PInvoke.AssignProcessToJobObject(s_group, process.SafeHandle);
    }
}
