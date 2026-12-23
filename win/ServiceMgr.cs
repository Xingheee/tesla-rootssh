using System;
using System.Diagnostics;
using System.IO;
using System.Security.Principal;

namespace TeslaRootSSH;

public static class ServiceMgr
{
    public static Process? Agent, Rev;

    public static bool IsAdmin()
    {
        try
        {
            using var id = WindowsIdentity.GetCurrent();
            var p = new WindowsPrincipal(id);
            return p.IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch { return false; }
    }

    public static string LocalIps()
    {
        var ips = new System.Collections.Generic.List<string>();
        foreach (var ni in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
        {
            if (ni.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up) continue;
            if (ni.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Loopback) continue;
            foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                if (ua.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                {
                    var s = ua.Address.ToString();
                    if (!s.StartsWith("169.254")) ips.Add(s);
                }
        }
        return string.Join(" ", ips);
    }

    public static void Start(out string msg)
    {
        Stop();
        if (!File.Exists(Backend.PythonExe)) { msg = "找不到内嵌 python：" + Backend.PythonExe; return; }
        try
        {
            Agent = Launch("agent_server.py", "agent.out");
            Rev = Launch("rev_ssh_server.py", "rev.out");
            msg = "后台服务已启动：HTTP 8000 / 反向 SSH 2222";
        }
        catch (Exception ex) { msg = "启动失败：" + ex.Message; }
    }

    private static Process Launch(string script, string logName)
    {
        var psi = new ProcessStartInfo
        {
            FileName = Backend.PythonExe,
            Arguments = "\"" + Path.Combine(Backend.ScriptsDir, script) + "\"",
            WorkingDirectory = Backend.ScriptsDir,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = false,
            RedirectStandardError = false
        };
        var p = Process.Start(psi)!;
        return p;
    }

    public static void Stop()
    {
        try { Agent?.Kill(true); } catch { }
        try { Rev?.Kill(true); } catch { }
        Agent = null; Rev = null;
    }

    // 以管理员身份重启自身（UAC 由用户确认）
    public static void RelaunchElevated()
    {
        var psi = new ProcessStartInfo
        {
            FileName = Environment.ProcessPath!,
            UseShellExecute = true,
            Verb = "runas",
            WorkingDirectory = AppContext.BaseDirectory
        };
        Process.Start(psi);
        System.Windows.Forms.Application.Exit();
    }

    public static bool PortUp(int port)
    {
        var (_, o) = Backend.RunShell($"netstat -ano | findstr LISTENING | findstr :{port}");
        return !string.IsNullOrWhiteSpace(o) && o.Contains(":" + port);
    }
}
