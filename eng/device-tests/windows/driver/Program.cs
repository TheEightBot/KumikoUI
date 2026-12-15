using System.Text.Json;
using System.Text.Json.Nodes;
using Windows.Win32;
using Windows.Win32.System.Power;

namespace KumikoDriver;

/// <summary>
/// Answers the commands of the test run on the Mac. A command is a file "&lt;number&gt;.req" with one JSON object in the mailbox folder,
/// its answer "&lt;number&gt;.res" with <c>ok</c> or <c>error</c>. The folder is a shared folder of the virtual machine: prlctl gives a
/// program without a console neither stdin nor stdout, and a program with one opens a terminal window on the user's desktop.
/// </summary>
internal static class Program
{
    /// <summary>The run on the Mac sends something every few seconds. After this long without it, the driver cleans up and ends.</summary>
    private static readonly TimeSpan Orphaned = TimeSpan.FromSeconds(90);

    [MTAThread]
    private static int Main(string[] args)
    {
        string mailbox = args[0], work = args[1];
        // Counts as activity, for this process only: the virtual machine pauses itself when nobody uses it
        PInvoke.SetThreadExecutionState(EXECUTION_STATE.ES_CONTINUOUS | EXECUTION_STATE.ES_SYSTEM_REQUIRED | EXECUTION_STATE.ES_DISPLAY_REQUIRED);
        PInvoke.timeBeginPeriod(1);
        try
        {
            Directory.CreateDirectory(work);
            Settings.Open(Path.Combine(work, "settings-to-restore.json"));
            Settings.RestoreAll(); // what a run that was cut off left behind
            File.WriteAllText(Path.Combine(mailbox, "ready"), Environment.ProcessId.ToString());
            Serve(mailbox);
            return 0;
        }
        catch (Exception ex)
        {
            File.WriteAllText(Path.Combine(mailbox, "failed"), ex.ToString());
            return 1;
        }
        finally
        {
            try { Input.ReleaseAll(); }
            finally { Processes.StopAll(); Settings.RestoreAll(); }
        }
    }

    private static void Serve(string mailbox)
    {
        var last = DateTime.UtcNow;
        for (int number = 1; ; number++)
        {
            string path = Path.Combine(mailbox, $"{number}.req"), json;
            while (true)
            {
                try
                {
                    json = File.ReadAllText(path);
                    break;
                }
                catch (FileNotFoundException) when (DateTime.UtcNow - last < Orphaned) { Thread.Sleep(1); }
                catch (IOException) when (DateTime.UtcNow - last < Orphaned) { Thread.Sleep(5); }
            }
            last = DateTime.UtcNow;
            string command = "";
            JsonObject answer;
            try
            {
                var request = JsonNode.Parse(json)!.AsObject();
                command = (string)request["cmd"]!;
                answer = new JsonObject { ["ok"] = command == "quit" ? true : Commands.Run(command, request) };
            }
            catch (Exception ex)
            {
                answer = new JsonObject { ["error"] = ex is DriverException ? ex.Message : ex.ToString(), ["kind"] = ex is InUseException ? "in-use" : "error" };
            }
            string answerPath = Path.Combine(mailbox, $"{number}.res");
            File.WriteAllText(answerPath + ".tmp", answer.ToJsonString());
            File.Move(answerPath + ".tmp", answerPath);
            if (command == "quit") return;
        }
    }
}

/// <summary>A failure whose message says it all.</summary>
internal class DriverException(string message) : Exception(message);

/// <summary>Somebody else uses the machine: the run must stop.</summary>
internal sealed class InUseException(string message) : DriverException(message);
