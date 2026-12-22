using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Threading;
using System.Threading.Tasks;

BootContext ctx = new BootContext();

// -------------------- ARG PARSE --------------------

foreach (var arg in args)
{
    if (arg.StartsWith("/mode:"))
        ctx.Mode = arg.Substring(6);
    else
        ctx.Flags.Add(arg);
}

var watchdogController = new WatchdogController();
_ = Task.Run(() => RunPipeServer(watchdogController.ReportHeartbeat));

// -------------------- MODE SWITCH --------------------

switch (ctx.Mode)
{
    case "ShellBoot":
        RunShellBoot(ctx);
        break;

    case "StartupBoot":
        RunStartupBoot(ctx);
        break;

    case "Recovery":
        RunRecovery(ctx);
        break;

    default:
        ShowError();
        return;
}

// -------------------- MODES --------------------

void RunShellBoot(BootContext ctx)
{
    watchdogController.StartMode(WatchdogMode.ShellBoot);
    watchdogController.WaitForDeneOSOrLaunch();
    watchdogController.StartMonitoring();
}

void RunStartupBoot(BootContext ctx)
{
    Process.Start(@"C:\DENEOS\core\deneOS.exe");
}

void RunRecovery(BootContext ctx)
{
    Process.Start("explorer.exe");
}

void ShowError()
{
    Console.WriteLine("Invalid mode specified.");
}

// -------------------- PIPE SERVER --------------------

async Task RunPipeServer(Action reportHeartbeat)
{
    const string PipeName = "deneos-heartbeat";

    while (true)
    {
        using var server = new NamedPipeServerStream(PipeName, PipeDirection.InOut);
        await server.WaitForConnectionAsync();

        using var reader = new StreamReader(server);
        using var writer = new StreamWriter(server) { AutoFlush = true };
        try
        {
            while (server.IsConnected)
            {
                var msg = await reader.ReadLineAsync();
                if (msg == null)
                    break;

                reportHeartbeat();
                await writer.WriteLineAsync("PONG");
            }
        }
        catch (IOException)
        {
            // The client disconnected; create a fresh pipe for the next connection.
        }
    }
}

// -------------------- CONTEXT --------------------

class BootContext
{
    public string Mode { get; set; } = "";
    public HashSet<string> Flags { get; set; } = new();
}

// -------------------- WATCHDOG --------------------

class WatchdogController
{
    private Process? deneOSProcess;
    private long lastHeartbeatUtcTicks;

    public void StartMode(WatchdogMode mode)
    {
        // future extension
    }

    public void WaitForDeneOSOrLaunch()
    {
        if (deneOSProcess == null && !TryAttachToRunningDeneOS())
            LaunchDeneOS();

        WaitForReadySignal(10000);
    }

    public void StartMonitoring()
    {
        while (true)
        {
            if (!IsProcessRunning("deneOS"))
                LaunchDeneOS();

            if (HasHeartbeatTimedOut() && deneOSProcess is { HasExited: false })
                RestartDeneOS();

            Thread.Sleep(1000);
        }
    }

    private void LaunchDeneOS()
    {
        if (IsProcessRunning("deneOS"))
        {
            TryAttachToRunningDeneOS();
            return;
        }

        deneOSProcess = Process.Start(@"C:\DENEOS\core\deneOS.exe");
    }

    public void ReportHeartbeat()
        => Interlocked.Exchange(ref lastHeartbeatUtcTicks, DateTime.UtcNow.Ticks);

    private void WaitForReadySignal(int timeout)
    {
        var start = DateTime.Now;

        while ((DateTime.Now - start).TotalMilliseconds < timeout)
        {
            if (IsDenesOSReady())
                return;

            Thread.Sleep(200);
        }

        if (!IsProcessRunning("deneOS"))
            LaunchDeneOS();
    }

    private bool IsProcessRunning(string name)
        => Process.GetProcessesByName(name).Length > 0;

    private bool IsDenesOSReady()
    {
        long ticks = Interlocked.Read(ref lastHeartbeatUtcTicks);
        return ticks != 0 && DateTime.UtcNow.Ticks - ticks <= TimeSpan.FromSeconds(5).Ticks;
    }

    private bool HasHeartbeatTimedOut()
    {
        long ticks = Interlocked.Read(ref lastHeartbeatUtcTicks);
        return ticks != 0 && DateTime.UtcNow.Ticks - ticks > TimeSpan.FromSeconds(5).Ticks;
    }

    private void RestartDeneOS()
    {
        try
        {
            if (deneOSProcess is { HasExited: false })
                deneOSProcess.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException)
        {
            // The process exited while the watchdog was preparing the restart.
        }

        deneOSProcess?.Dispose();
        deneOSProcess = null;
        Interlocked.Exchange(ref lastHeartbeatUtcTicks, 0);
        if (!IsProcessRunning("deneOS"))
            LaunchDeneOS();
    }

    private bool TryAttachToRunningDeneOS()
    {
        Process? process = Process.GetProcessesByName("deneOS").FirstOrDefault();
        if (process == null)
            return false;

        deneOSProcess = process;
        return true;
    }
}

// -------------------- ENUM --------------------

enum WatchdogMode
{
    ShellBoot,
    StartupBoot,
    Recovery
}
