using System;
using System.Drawing;
using System.Windows.Forms;

namespace TeslaRootSSH;

public class MainForm : Form
{
    private readonly TabControl tabs = new();

    public MainForm()
    {
        Text = "Tesla 一键 Root + SSH 通道";
        Width = 1140;
        Height = 800;
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(1000, 700);
        Font = new Font("Microsoft YaHei UI", 9F);
        BackColor = Color.FromArgb(30, 31, 34);

        tabs.Dock = DockStyle.Fill;
        tabs.Font = new Font("Microsoft YaHei UI", 9.5F);

        tabs.TabPages.Add(Wrap("① U 盘 / SSH 通道", PageHome.Build()));
        tabs.TabPages.Add(Wrap("② 车机配置开关", PageConfig.Build()));
        tabs.TabPages.Add(Wrap("③ 自定义命令", PageCmd.Build()));
        tabs.TabPages.Add(Wrap("④ 文件管理", PageFiles.Build()));
        tabs.TabPages.Add(Wrap("⑤ AI 帮改", PageAI.Build()));
        Controls.Add(tabs);

        // TRS_PAGE=1..5 指定启动页（调试/截图用，同 macOS 版 ROOTSSH_PAGE）
        var env = Environment.GetEnvironmentVariable("TRS_PAGE");
        if (int.TryParse(env, out var pi) && pi >= 1 && pi <= tabs.TabPages.Count)
            tabs.SelectedIndex = pi - 1;
    }

    private static TabPage Wrap(string title, Control content)
    {
        var p = new TabPage(title)
        {
            Padding = new Padding(8),
            BackColor = Color.FromArgb(30, 31, 34),
            ForeColor = Color.Gainsboro
        };
        content.Dock = DockStyle.Fill;
        p.Controls.Add(content);
        return p;
    }
}

internal static class Ui
{
    public static readonly Color Bg = Color.FromArgb(30, 31, 34);
    public static readonly Color Card = Color.FromArgb(38, 40, 44);
    public static readonly Color Fg = Color.Gainsboro;
    public static readonly Color Sub = Color.FromArgb(160, 162, 168);
    public static readonly Color Accent = Color.FromArgb(76, 175, 120);

    public static Label H1(string t) => new() { Text = t, AutoSize = true, Font = new Font("Microsoft YaHei UI", 16F, FontStyle.Bold), ForeColor = Color.White };
    public static Label Sub1(string t) => new() { Text = t, AutoSize = true, ForeColor = Sub, Font = new Font("Microsoft YaHei UI", 9F) };
    public static Label Text(string t) => new() { Text = t, AutoSize = true, ForeColor = Fg };
    public static Label Group(string t) => new() { Text = t, AutoSize = true, ForeColor = Color.FromArgb(120, 190, 180), Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Bold) };
    public static Button Btn(string t, int w = 0) { var b = new Button { Text = t, AutoSize = w == 0, Height = 30, ForeColor = Color.White, BackColor = Color.FromArgb(58, 60, 66), FlatStyle = FlatStyle.Flat }; if (w > 0) b.Width = w; b.FlatAppearance.BorderColor = Color.FromArgb(80, 82, 88); return b; }
    public static Button Primary(string t, int w = 0) { var b = Btn(t, w); b.BackColor = Color.FromArgb(46, 160, 100); return b; }
}
