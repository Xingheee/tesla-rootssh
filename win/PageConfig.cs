using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace TeslaRootSSH;

internal static class PageConfig
{
    private sealed record Row(string key, string kind, string module, string desc, string def);
    private static readonly List<Row> catalog = new();

    public static Control Build()
    {
        var root = new Panel { Dock = DockStyle.Fill, BackColor = Ui.Bg, AutoScroll = true };
        int y = 16;
        void Add(Control c) => root.Controls.Add(c);
        

        var h1 = Ui.H1("车机配置开关"); h1.Location = new Point(20, y); Add(h1); y += 36;
        var sub = Ui.Sub1("SSH 通道连通后自动读取车机全量配置表并生成可改开关。"); sub.Location = new Point(20, y); Add(sub); y += 30;

        var search = new TextBox { Location = new Point(70, y), Width = 210 }; Add(new Label { Text = "搜索", AutoSize = true, ForeColor = Ui.Fg, Location = new Point(24, y + 4) }); Add(search);
        var kind = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(300, y), Width = 110 }; Add(kind);
        var mod = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(420, y), Width = 150 }; Add(mod);
        var onlyEdit = new CheckBox { Text = "只看可改", Checked = true, AutoSize = true, ForeColor = Ui.Fg, Location = new Point(585, y) }; Add(onlyEdit);
        var reload = Ui.Btn("重新读取", 90); reload.Location = new Point(690, y); Add(reload);
        y += 34;

        var status = Ui.Sub1("离线：内置配置表已载入，SSH 通道连通后自动读取车机当前值"); status.Location = new Point(20, y); Add(status);
        var countLbl = Ui.Sub1(""); countLbl.Location = new Point(860, y); Add(countLbl); y += 24;

        var grid = new DataGridView
        {
            Location = new Point(20, y), Width = 1044, Height = 300,
            AllowUserToAddRows = false, ReadOnly = true,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            BackgroundColor = Color.FromArgb(24, 24, 26), ForeColor = Ui.Fg,
            GridColor = Color.FromArgb(60, 60, 64), BorderStyle = BorderStyle.FixedSingle,
            RowHeadersVisible = false, EnableHeadersVisualStyles = false
        };
        grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(40, 40, 44);
        grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.Gainsboro;
        grid.DefaultCellStyle.BackColor = Color.FromArgb(30, 31, 34);
        grid.DefaultCellStyle.ForeColor = Color.Gainsboro;
        grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(46, 120, 90);
        grid.Columns.Add("edit", "可改"); grid.Columns.Add("key", "原始键名"); grid.Columns.Add("cur", "当前值");
        grid.Columns.Add("desc", "中文说明"); grid.Columns.Add("mod", "模块");
        grid.Columns[0].FillWeight = 30; grid.Columns[1].FillWeight = 190;
        grid.Columns[2].FillWeight = 55; grid.Columns[3].FillWeight = 220; grid.Columns[4].FillWeight = 70;
        Add(grid); y += 312;

        var detail = Ui.Sub1("选中上方任意一项，即可改开关 / 还原 / 导出。"); detail.Location = new Point(20, y); detail.MaximumSize = new Size(1044, 0); Add(detail); y += 30;
        var bTrue = Ui.Primary("✓ 已打开 (true)", 120); bTrue.Location = new Point(20, y); Add(bTrue);
        var bFalse = Ui.Btn("关闭 (false)", 120); bFalse.Location = new Point(150, y); Add(bFalse);
        var bRestore = Ui.Btn("还原此项初读值", 130); bRestore.Location = new Point(280, y); Add(bRestore);
        var bRestoreAll = Ui.Btn("一键还原初读值", 130); bRestoreAll.Location = new Point(420, y); Add(bRestoreAll);
        var bExport = Ui.Btn("导出当前表", 110); bExport.Location = new Point(560, y); Add(bExport);
        y += 40;
        var note = Ui.Sub1("改动前自动记录旧值，初读值保存在 backups；部分派生开关重启后可能自动恢复。"); note.Location = new Point(20, y); Add(note);

        LoadCatalog();
        kind.Items.Add("全部大类"); foreach (var k in catalog.Select(r => r.kind).Distinct()) kind.Items.Add(k); kind.SelectedIndex = 0;
        mod.Items.Add("全部模块"); foreach (var m in catalog.Select(r => r.module).Distinct().OrderBy(x => x)) mod.Items.Add(m); mod.SelectedIndex = 0;

        void Refresh()
        {
            string q = search.Text.Trim().ToLower();
            var rows = catalog.Where(r =>
                (kind.SelectedIndex <= 0 || r.kind == (string)kind.SelectedItem!) &&
                (mod.SelectedIndex <= 0 || r.module == (string)mod.SelectedItem!) &&
                (q == "" || r.key.ToLower().Contains(q) || r.desc.Contains(q) || r.module.Contains(q)));
            grid.Rows.Clear();
            foreach (var r in rows) grid.Rows.Add("是", r.key, BoolText(r.def), r.desc, r.module);
            countLbl.Text = $"显示 {grid.Rows.Count}/{catalog.Count}";
        }
        search.TextChanged += (s, e) => Refresh();
        kind.SelectedIndexChanged += (s, e) => Refresh();
        mod.SelectedIndexChanged += (s, e) => Refresh();
        onlyEdit.CheckedChanged += (s, e) => Refresh();
        reload.Click += (s, e) =>
        {
            status.Text = "读取中…";
            LoadCatalog(); Refresh();
            status.Text = ServiceMgr.PortUp(2200)
                ? "已连通：当前值为车机真实值"
                : "离线：内置配置表已载入，SSH 通道连通后自动读取车机当前值";
        };
        grid.SelectionChanged += (s, e) =>
        {
            if (grid.SelectedRows.Count > 0)
            {
                var r = grid.SelectedRows[0];
                detail.Text = $"{r.Cells[1].Value}   [{r.Cells[4].Value}]   {r.Cells[3].Value}";
            }
        };
        void WriteSel(string value)
        {
            if (grid.SelectedRows.Count == 0) { Msg("先选中一行"); return; }
            var key = grid.SelectedRows[0].Cells[1].Value?.ToString() ?? "";
            if (!ServiceMgr.PortUp(2200)) { Msg("隧道未连通：先在①页启动 SSH 通道"); return; }
            var (rc, o) = Backend.RunPython("car_config.py", $"--write \"{key}\" \"{value}\"");
            var good = rc == 0 && o.Contains("\"ok\": true");
            Msg(good ? $"{key} = {value} 写入成功（已回读校验）" : $"写入失败：{o.Trim()}");
            if (good) grid.SelectedRows[0].Cells[2].Value = BoolText(value);
        }

        bTrue.Click += (s, e) => WriteSel("true");
        bFalse.Click += (s, e) => WriteSel("false");
        bRestore.Click += (s, e) =>
        {
            if (grid.SelectedRows.Count == 0) { Msg("先选中一行"); return; }
            var key = grid.SelectedRows[0].Cells[1].Value?.ToString() ?? "";
            if (!ServiceMgr.PortUp(2200)) { Msg("隧道未连通：先在①页启动 SSH 通道"); return; }
            var (rc, o) = Backend.RunPython("car_config.py", $"--restore \"{key}\"");
            Msg(rc == 0 && o.Contains("\"ok\": true") ? $"已还原 {key} 初读值" : $"还原失败：{o.Trim()}");
            Refresh();
        };
        bRestoreAll.Click += (s, e) =>
        {
            if (!ServiceMgr.PortUp(2200)) { Msg("隧道未连通：先在①页启动 SSH 通道"); return; }
            if (MessageBox.Show("把所有已改动项还原为初读值？", "确认", MessageBoxButtons.OKCancel) != DialogResult.OK) return;
            var keys = catalog.Select(r => r.key).ToList();
            int ok = 0, bad = 0;
            foreach (var k in keys)
            {
                var (rc, o) = Backend.RunPython("car_config.py", $"--restore \"{k}\"");
                if (rc == 0 && o.Contains("\"ok\": true")) ok++; else bad++;
            }
            Msg($"还原完成：成功 {ok}，失败 {bad}");
            Refresh();
        };
        bExport.Click += (s, e) => Export(grid);
        Refresh();
        return root;
    }

    private static string BoolText(string v)
    {
        var l = (v ?? "").ToLower();
        if (l == "true" || l == "1") return "开 (true)";
        if (l == "false" || l == "0") return "关 (false)";
        return v ?? "";
    }
    private static void Msg(string t) => MessageBox.Show(t, "Tesla Root SSH", MessageBoxButtons.OK, MessageBoxIcon.Information);

    private static void LoadCatalog()
    {
        catalog.Clear();
        // 先试车机真实 dump（隧道连通时 current 为真机当前值）
        try
        {
            var (rc, o) = Backend.RunPython("car_config.py", "--dump");
            if (rc == 0 && o.Contains("\"items\""))
            {
                using var doc = System.Text.Json.JsonDocument.Parse(o);
                foreach (var it in doc.RootElement.GetProperty("items").EnumerateArray())
                {
                    string G(string k) => it.TryGetProperty(k, out var v) && v.ValueKind == System.Text.Json.JsonValueKind.String ? (v.GetString() ?? "") : "";
                    var cur = G("current");
                    if (cur == "") cur = G("default");
                    catalog.Add(new Row(G("key"), G("kind"), G("module"), G("desc"), cur));
                }
                if (catalog.Count > 0) return;
            }
        }
        catch { }

        var candidates = new[]
        {
            Path.Combine(Backend.ScriptsDir, "catalog.tsv"),
            Path.Combine(AppContext.BaseDirectory, "catalog.tsv"),
            "catalog.tsv",
            "/Users/zhaoyueyin/tesla-rootssh-win/catalog.tsv",
            "/Users/zhaoyueyin/tesla-rootssh-mac/catalog.tsv"
        };
        foreach (var p in candidates)
        {
            if (!File.Exists(p)) continue;
            foreach (var line in File.ReadAllLines(p, System.Text.Encoding.UTF8))
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                var a = line.Split('\t');
                if (a.Length < 4) continue;
                catalog.Add(new Row(a[0], a.Length > 1 ? a[1] : "", a.Length > 2 ? a[2] : "", a.Length > 3 ? a[3] : "", a.Length > 4 ? a[4] : "false"));
            }
            break;
        }
    }

    private static void Export(DataGridView grid)
    {
        var sfd = new SaveFileDialog { FileName = "车机配置表.csv", Filter = "CSV|*.csv" };
        if (sfd.ShowDialog() == DialogResult.OK)
        {
            using var w = new StreamWriter(sfd.FileName, false, new UTF8Encoding(true));
            w.WriteLine("可改,原始键名,当前值,中文说明,模块");
            foreach (DataGridViewRow r in grid.Rows)
                w.WriteLine($"{r.Cells[0].Value},{r.Cells[1].Value},{r.Cells[2].Value},{r.Cells[3].Value},{r.Cells[4].Value}");
            Msg("已导出：" + sfd.FileName);
        }
    }
}
