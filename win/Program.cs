using System;
using System.IO;
using System.Windows.Forms;

namespace TeslaRootSSH;

static class Program
{
    [STAThread]
    static void Main()
    {
        try
        {
            ApplicationConfiguration.Initialize();
            Application.ThreadException += (s, e) => Log(e.Exception);
            AppDomain.CurrentDomain.UnhandledException += (s, e) => Log(e.ExceptionObject as Exception);
            Application.Run(new MainForm());
        }
        catch (Exception ex) { Log(ex); }
    }

    static void Log(Exception? ex)
    {
        try
        {
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TeslaRootSSH");
            Directory.CreateDirectory(dir);
            File.AppendAllText(Path.Combine(dir, "crash.log"),
                DateTime.Now.ToString("s") + "\n" + (ex?.ToString() ?? "(null)") + "\n\n");
        }
        catch { }
    }
}
