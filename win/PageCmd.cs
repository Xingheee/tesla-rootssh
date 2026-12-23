using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace TeslaRootSSH;

internal static class PageCmd
{
    public static Control Build()
    {
        var root = new Panel { Dock = DockStyle.Fill, BackColor = Ui.Bg, AutoScroll = true };
        int y = 16;
        void Add(Control c) => root.Controls.Add(c);

        var h1 = Ui.H1("自定义命令"); h1.Location = new Point(20, y); Add(h1); y += 36;
        var sub = Ui.Sub1("输入任意单行 Linux 命令，按 Enter 或点「发送 (Enter)」，通过 SSH 在车机上执行，输出/报错实时显示。"); sub.Location = new Point(20, y); Add(sub); y += 30;

        Add(new Label { Text = "快捷填入：", AutoSize = true, ForeColor = Ui.Sub, Location = new Point(20, y + 4) });
        var input = new TextBox { Location = new Point(20, y + 28), Width = 760 };
        int bx = 100;
        foreach (var (t, c) in new[]
        {
            ("系统信息", "cat /proc/version"), ("磁盘空间", "df"),
            ("内存信息", "cat /proc/meminfo"), ("配置表", "/usr/local/bin/ldvs | head -n 30")
        })
        {
            var b = Ui.Btn(t, 84); b.Location = new Point(bx, y); Add(b);
            b.Click += (s, e) => { input.Text = c; input.Focus(); input.SelectionStart = c.Length; };
            bx += 90;
        }
        y += 28; Add(input);
        var send = Ui.Primary("发送 (Enter)", 110); send.Location = new Point(790, y); Add(send);
        var stop = Ui.Btn("停止", 70); stop.Location = new Point(908, y); Add(stop);
        var clr = Ui.Btn("清屏", 70); clr.Location = new Point(984, y); Add(clr);
        y += 40;

        var output = new TextBox
        {
            Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both,
            Location = new Point(20, y), Width = 1044, Height = 420,
            BackColor = Color.FromArgb(20, 20, 22), ForeColor = Color.Gainsboro,
            Font = new Font("Consolas", 9F), WordWrap = false
        };
        Add(output);
        y += 428;
        var hint = Ui.Sub1("通道未连通时会提示 ssh 报错；先在①页点「一键制作」或「只启动 SSH 通道」。");
        hint.Location = new Point(20, y); Add(hint);

        var history = new List<string>();
        var hpos = 0;
        var cts = new CancellationTokenSource();
        var running = false;

        void Print(string t) => output.AppendText(t.Replace("\r\n", "\n").Replace("\n", "\r\n"));

        async void Send()
        {
            var c = input.Text.Trim();
            if (c == "" || running) return;
            history.Add(c); hpos = history.Count;
            Print($"\r\n$ {c}\r\n");
            input.Clear();
            running = true; send.Enabled = false;
            try
            {
                var (rc, o) = await Backend.SshRunAsync(c, 60000);
                if (cts.IsCancellationRequested) { Print("[已停止]\r\n"); }
                else
                {
                    Print(o);
                    if (!o.EndsWith("\n")) Print("\r\n");
                    if (rc != 0) Print($"[退出码 {rc}]\r\n");
                }
            }
            catch (Exception ex) { Print("[异常] " + ex.Message + "\r\n"); }
            finally { running = false; send.Enabled = true; cts = new CancellationTokenSource(); }
        }

        send.Click += (s, e) => Send();
        input.KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Send(); }
            else if (e.KeyCode == Keys.Up && history.Count > 0)
            {
                e.SuppressKeyPress = true;
                hpos = Math.Max(0, hpos - 1);
                input.Text = history[hpos]; input.SelectionStart = input.Text.Length;
            }
            else if (e.KeyCode == Keys.Down && history.Count > 0)
            {
                e.SuppressKeyPress = true;
                hpos = Math.Min(history.Count, hpos + 1);
                input.Text = hpos < history.Count ? history[hpos] : "";
                input.SelectionStart = input.Text.Length;
            }
        };
        stop.Click += (s, e) => { cts.Cancel(); Print("\r\n[已请求停止]\r\n"); };
        clr.Click += (s, e) => output.Clear();
        return root;
    }
}
