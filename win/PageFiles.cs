using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace TeslaRootSSH;

internal static class PageFiles
{
    private static string curPath = "/home/tesla";
    private static string? openedFile;

    public static Control Build()
    {
        var root = new Panel { Dock = DockStyle.Fill, BackColor = Ui.Bg };
        int y = 12;
        void Add(Control c) => root.Controls.Add(c);

        var h1 = Ui.H1("文件管理"); h1.Location = new Point(16, y); Add(h1); y += 36;
        var sub = Ui.Sub1("浏览 / 编辑 / 导出 / 上传车机文件（需隧道连通）。保存前自动生成 .bak 备份。"); sub.Location = new Point(16, y); Add(sub); y += 28;

        var up = Ui.Btn("↑ 上一级", 84); up.Location = new Point(16, y); Add(up);
        var refresh = Ui.Btn("刷新", 64); refresh.Location = new Point(106, y); Add(refresh);
        var path = new TextBox { Location = new Point(176, y), Width = 520, Text = curPath }; Add(path);
        var go = Ui.Btn("前往", 64); go.Location = new Point(702, y); Add(go);
        var export = Ui.Btn("导出选中", 90); export.Location = new Point(772, y); Add(export);
        var upload = Ui.Btn("上传文件…", 90); upload.Location = new Point(868, y); Add(upload);
        y += 36;

        var split = new SplitContainer
        {
            Location = new Point(16, y), Width = 1052, Height = 500,
            Orientation = Orientation.Vertical, SplitterDistance = 340, BackColor = Ui.Bg
        };
        var list = new ListView
        {
            Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, GridLines = true,
            BackColor = Color.FromArgb(24, 24, 26), ForeColor = Color.Gainsboro, BorderStyle = BorderStyle.FixedSingle
        };
        list.Columns.Add("名称", 250); list.Columns.Add("类型", 80); list.Columns.Add("大小", 90);
        split.Panel1.Controls.Add(list);

        var editor = new TextBox
        {
            Dock = DockStyle.Fill, Multiline = true, ScrollBars = ScrollBars.Both,
            BackColor = Color.FromArgb(20, 20, 22), ForeColor = Color.Gainsboro,
            Font = new Font("Consolas", 9.5F), WordWrap = false, AcceptsReturn = true
        };
        split.Panel2.Controls.Add(editor);
        Add(split);
        y += 508;

        var save = Ui.Primary("保存（先备份 .bak）", 160); save.Location = new Point(16, y); Add(save);
        var revert = Ui.Btn("还原 .bak", 90); revert.Location = new Point(186, y); Add(revert);
        var status = Ui.Sub1(""); status.Location = new Point(290, y + 7); Add(status);
        y += 42;
        var opened = Ui.Sub1("未打开文件"); opened.Location = new Point(16, y); Add(opened);

        void SetStatus(string t) => status.Text = t;

        async void LoadDir()
        {
            var p = path.Text.Trim();
            if (p == "") p = "/";
            list.Items.Clear();
            SetStatus("读取中…");
            var (rc, o) = await Backend.SshRunAsync($"ls -la {Shq(p)} 2>&1", 20000);
            list.Items.Clear();
            if (rc != 0 || o.Contains("Permission denied") || o.Contains("Connection refused") || o.Contains("No such file"))
            {
                var msg = o.Replace("\r", "").Split('\n').FirstOrDefault(l => l.Trim() != "") ?? "";
                SetStatus(rc == 124 ? "读取超时（隧道未连通？）" : "读取失败（检查隧道是否连通）");
                list.Items.Add(new ListViewItem(new[] { msg.Trim(), "", "" }));
                return;
            }
            foreach (var raw in o.Replace("\r", "").Split('\n'))
            {
                var line = raw.TrimEnd();
                if (line == "" || line.StartsWith("total ")) continue;
                var f = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (f.Length < 9) continue;
                var name = string.Join(" ", f, 8, f.Length - 8);
                if (name == "." || name == "..") continue;
                var isDir = line[0] == 'd' || line[0] == 'l';
                var size = f[4];
                var it = new ListViewItem(new[] { name, isDir ? "目录" : "文件", size });
                it.Tag = name;
                list.Items.Add(it);
            }
            curPath = p;
            SetStatus($"{list.Items.Count} 项");
        }

        async void OpenFile(string name)
        {
            var full = curPath.TrimEnd('/') + "/" + name;
            openedFile = full;
            opened.Text = "已打开：" + full;
            SetStatus("载入中…");
            var (rc, o) = await Backend.SshRunAsync($"cat {Shq(full)}", 30000);
            if (rc != 0) { SetStatus("读取失败"); editor.Text = o; return; }
            editor.Text = o.Replace("\r\n", "\n").Replace("\n", "\r\n");
            SetStatus($"{o.Length} 字节");
        }

        up.Click += (s, e) =>
        {
            var p = path.Text.TrimEnd('/');
            var i = p.LastIndexOf('/');
            path.Text = i > 0 ? p.Substring(0, i) : "/";
            LoadDir();
        };
        refresh.Click += (s, e) => LoadDir();
        go.Click += (s, e) => LoadDir();
        path.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; LoadDir(); } };

        list.DoubleClick += (s, e) =>
        {
            if (list.SelectedItems.Count == 0) return;
            var it = list.SelectedItems[0];
            var name = it.Tag as string ?? it.Text;
            if (it.SubItems[1].Text == "目录")
            {
                path.Text = curPath.TrimEnd('/') + "/" + name;
                LoadDir();
            }
            else OpenFile(name);
        };

        save.Click += async (s, e) =>
        {
            if (openedFile == null) { SetStatus("先双击打开一个文件"); return; }
            if (!ServiceMgr.PortUp(2200)) { SetStatus("隧道未连通"); return; }
            SetStatus("保存中…");
            var tmp = Path.Combine(Path.GetTempPath(), "trs_edit_" + Guid.NewGuid().ToString("N") + ".txt");
            try
            {
                File.WriteAllText(tmp, editor.Text, new UTF8Encoding(false));
                var (rc, o) = Backend.Scp(tmp, $"root@127.0.0.1:{openedFile}.trs_new", true);
                if (rc != 0) { SetStatus("上传失败：" + o.Trim()); return; }
                var cmd = $"cp -a {Shq(openedFile)} {Shq(openedFile + ".bak")} 2>/dev/null; mv -f {Shq(openedFile + ".trs_new")} {Shq(openedFile)} && echo __OK__";
                var (rc2, o2) = await Backend.SshRunAsync(cmd, 30000);
                SetStatus(o2.Contains("__OK__") ? "已保存（原文件备份为 .bak）" : "保存失败：" + o2.Trim());
            }
            finally { try { File.Delete(tmp); } catch { } }
        };

        revert.Click += async (s, e) =>
        {
            if (openedFile == null) { SetStatus("先打开文件"); return; }
            var (rc, o) = await Backend.SshRunAsync(
                $"if [ -f {Shq(openedFile + ".bak")} ]; then cp -a {Shq(openedFile + ".bak")} {Shq(openedFile)} && echo __OK__; else echo __NOBAK__; fi", 30000);
            SetStatus(o.Contains("__OK__") ? "已还原 .bak" : "没有 .bak 备份");
            if (o.Contains("__OK__")) OpenFile(Path.GetFileName(openedFile));
        };

        export.Click += (s, e) =>
        {
            if (list.SelectedItems.Count == 0) { SetStatus("先选中一个文件"); return; }
            var name = list.SelectedItems[0].Tag as string ?? list.SelectedItems[0].Text;
            if (list.SelectedItems[0].SubItems[1].Text == "目录") { SetStatus("目录不能导出"); return; }
            var full = curPath.TrimEnd('/') + "/" + name;
            using var dlg = new SaveFileDialog { FileName = name };
            if (dlg.ShowDialog() != DialogResult.OK) return;
            var (rc, o) = Backend.Scp($"root@127.0.0.1:{full}", dlg.FileName, false);
            SetStatus(rc == 0 ? "已导出到 " + dlg.FileName : "导出失败：" + o.Trim());
        };

        upload.Click += (s, e) =>
        {
            using var dlg = new OpenFileDialog { Multiselect = false };
            if (dlg.ShowDialog() != DialogResult.OK) return;
            var name = Path.GetFileName(dlg.FileName);
            var (rc, o) = Backend.Scp(dlg.FileName, $"root@127.0.0.1:{curPath.TrimEnd('/')}/{name}", true);
            SetStatus(rc == 0 ? "已上传 " + name : "上传失败：" + o.Trim());
            if (rc == 0) LoadDir();
        };

        // 首次进入自动读一次
        LoadDir();
        return root;
    }

    private static string Shq(string s) => "'" + s.Replace("'", "'\\''") + "'";
}
