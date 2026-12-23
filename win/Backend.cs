using System;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace TeslaRootSSH;

// 调用外部进程 / python 后端
public static class Backend
{
    public static string BaseDir = AppContext.BaseDirectory;

    // 后端脚本目录（py 后端 + runtime，运行 exe 时释放到 BaseDir）
    public static string ScriptsDir => Path.Combine(BaseDir, "scripts");
    public static string RuntimeDir => Path.Combine(ScriptsDir, "runtime");

    // python 可执行（优先内嵌 runtime，其次系统）
    public static string PythonExe
    {
        get
        {
            var embedded = Path.Combine(RuntimeDir, "python.exe");
            if (File.Exists(embedded)) return embedded;
            return "python";
        }
    }

    public static (int code, string output) RunShell(string cmd, string? env = null, int timeoutMs = 30000)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "cmd.exe",
                Arguments = "/c " + cmd,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };
            if (env != null) psi.EnvironmentVariables["PYTHONPATH"] = env;
            using var p = Process.Start(psi)!;
            string o = p.StandardOutput.ReadToEnd();
            string e = p.StandardError.ReadToEnd();
            if (!p.WaitForExit(timeoutMs)) { try { p.Kill(true); } catch { } return (124, o + e); }
            return (p.ExitCode, o + e);
        }
        catch (Exception ex) { return (1, ex.Message); }
    }

    public static (int code, string output) RunPython(string script, string args = "")
    {
        var psi = new ProcessStartInfo
        {
            FileName = PythonExe,
            Arguments = "\"" + Path.Combine(ScriptsDir, script) + "\" " + args,
            WorkingDirectory = ScriptsDir,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        try
        {
            psi.EnvironmentVariables["PYTHONUTF8"] = "1";
            psi.EnvironmentVariables["PYTHONIOENCODING"] = "utf-8";
            using var p = Process.Start(psi)!;
            string o = p.StandardOutput.ReadToEnd();
            string e = p.StandardError.ReadToEnd();
            p.WaitForExit(60000);
            return (p.ExitCode, string.IsNullOrWhiteSpace(o) ? e : o);
        }
        catch (Exception ex) { return (1, ex.Message); }
    }

    // ── 车机 SSH（隧道端口 2200）──
    public static string SshExe
    {
        get
        {
            var sys = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "OpenSSH", "ssh.exe");
            return File.Exists(sys) ? sys : "ssh.exe";
        }
    }

    public static string TeslaKey => Path.Combine(ScriptsDir, "ssh", "id_tesla");

    public static (int code, string output) SshRun(string command, int timeoutMs = 30000)
    {
        var psi = new ProcessStartInfo
        {
            FileName = SshExe,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        foreach (var a in new[]
        {
            "-i", TeslaKey, "-p", "2200",
            "-o", "StrictHostKeyChecking=no",
            "-o", "UserKnownHostsFile=NUL",
            "-o", "ConnectTimeout=6",
            "-o", "BatchMode=yes",
            "root@127.0.0.1", command
        }) psi.ArgumentList.Add(a);
        try
        {
            using var p = Process.Start(psi)!;
            var o = p.StandardOutput.ReadToEndAsync();
            var e = p.StandardError.ReadToEndAsync();
            if (!p.WaitForExit(timeoutMs)) { try { p.Kill(true); } catch { } return (124, "执行超时"); }
            var txt = o.Result + e.Result;
            return (p.ExitCode, txt);
        }
        catch (Exception ex) { return (1, ex.Message); }
    }

    // 异步执行（UI 不卡）
    public static Task<(int code, string output)> SshRunAsync(string command, int timeoutMs = 30000)
        => Task.Run(() => SshRun(command, timeoutMs));

    // scp 上传/下载（文件管理页）
    public static (int code, string output) Scp(string src, string dst, bool up)
    {
        var scp = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "OpenSSH", "scp.exe");
        var psi = new ProcessStartInfo
        {
            FileName = File.Exists(scp) ? scp : "scp.exe",
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        foreach (var a in new[]
        {
            "-i", TeslaKey, "-P", "2200",
            "-o", "StrictHostKeyChecking=no",
            "-o", "UserKnownHostsFile=NUL",
            "-o", "ConnectTimeout=6",
            src, dst
        }) psi.ArgumentList.Add(a);
        try
        {
            using var p = Process.Start(psi)!;
            var o = p.StandardOutput.ReadToEnd();
            var e = p.StandardError.ReadToEnd();
            p.WaitForExit(120000);
            return (p.ExitCode, o + e);
        }
        catch (Exception ex) { return (1, ex.Message); }
    }
}
