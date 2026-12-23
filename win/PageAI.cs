using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Windows.Forms;

namespace TeslaRootSSH;

internal static class PageAI
{
    private static List<(string key, string desc, string module)> Pool()
    {
        var list = new List<(string, string, string)>();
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
                list.Add((a[0], a.Length > 3 ? a[3] : "", a.Length > 2 ? a[2] : ""));
            }
            break;
        }
        return list;
    }

    public static Control Build()
    {
        var root = new Panel { Dock = DockStyle.Fill, BackColor = Ui.Bg, AutoScroll = true };
        int y = 16;
        void Add(Control c) => root.Controls.Add(c);
        Label Lbl(string t, int x, int yy, bool grp = false)
        {
            var l = new Label { Text = t, AutoSize = true, ForeColor = grp ? Color.FromArgb(120, 190, 180) : Ui.Fg, Location = new Point(x, yy), Font = grp ? new Font("Microsoft YaHei UI", 9.5F, FontStyle.Bold) : new Font("Microsoft YaHei UI", 9F) };
            Add(l); return l;
        }

        var h1 = Ui.H1("AI 帮改"); h1.Location = new Point(20, y); Add(h1); y += 36;
        var sub = Ui.Sub1("用你自己的 OpenAI 兼容 API 中转。AI 只从内置候选里选可改项，写入仍走车机 sdv，并回读校验。"); sub.Location = new Point(20, y); Add(sub); y += 30;

        Lbl("API 配置（只保存在本机，不打包进 EXE，不上传）", 20, y, true); y += 24;
        Lbl("中转地址", 24, y + 4); var baseBox = new TextBox { Location = new Point(100, y), Width = 600, Text = "https://你的中转/v1" }; Add(baseBox); y += 30;
        Lbl("API Key", 24, y + 4); var keyBox = new TextBox { Location = new Point(100, y), Width = 600, Text = "" }; Add(keyBox); y += 30;
        Lbl("模型", 24, y + 4); var modelBox = new TextBox { Location = new Point(100, y), Width = 600, Text = "" }; Add(modelBox); y += 34;
        var bTest = Ui.Btn("测试连接", 90); bTest.Location = new Point(24, y); Add(bTest);
        var bDemo = Ui.Btn("填入示例", 90); bDemo.Location = new Point(122, y); Add(bDemo); y += 40;

        Lbl("需求", 24, y + 4); var req = new TextBox { Location = new Point(100, y), Width = 600 }; Add(req);
        var bMatch = Ui.Primary("匹配候选", 96); bMatch.Location = new Point(712, y); Add(bMatch); y += 34;
        Lbl("快捷：", 24, y + 4); int bx = 80;
        foreach (var q in new[] { "摄像头实时查看", "改成英文", "语音助手" })
        {
            var b = Ui.Btn(q, 110); b.Location = new Point(bx, y); Add(b);
            b.Click += (s, e) => { req.Text = q; };
            bx += 118;
        }
        y += 40;

        var hint = Ui.Sub1(""); hint.Location = new Point(24, y); Add(hint); y += 26;

        var cand = new CheckedListBox
        {
            Location = new Point(24, y), Width = 1000, Height = 220,
            CheckOnClick = true, BackColor = Color.FromArgb(24, 24, 26), ForeColor = Color.Gainsboro,
            BorderStyle = BorderStyle.FixedSingle
        };
        Add(cand); y += 232;
        var bWrite = Ui.Primary("确认写入（选中项）", 160); bWrite.Location = new Point(24, y); Add(bWrite);

        var pool = Pool();
        var shown = new List<(string key, string desc, string module)>();
        bMatch.Click += (s, e) =>
        {
            var q = req.Text.Trim();
            if (q == "") return;
            var words = new List<string>(q.ToLower().Split(new[] { ' ', ',', '，', ';', '；', '/', '、' }, StringSplitOptions.RemoveEmptyEntries));
            // 中文长词切成二元组，避免「摄像头实时查看」整串命中不了
            foreach (var w in words.ToList())
                for (int i = 0; i + 2 <= w.Length; i++)
                    if (w.Length > 2 && IsCjk(w[i])) words.Add(w.Substring(i, 2));
            IEnumerable<(string key, string desc, string module)> hits = pool.Where(it =>
            {
                var hay = (it.key + " " + it.desc + " " + it.module).ToLower();
                if (words.Any(w => w.Length >= 2 && hay.Contains(w))) return true;
                if (q.Contains("摄像头") && it.key.ToLower().Contains("camera")) return true;
                if (q.Contains("语音") && it.desc.Contains("语音")) return true;
                if (q.Contains("召唤") && it.desc.Contains("召唤")) return true;
                if ((q.Contains("英文") || q.Contains("语言") || q.Contains("中文")) &&
                    (it.key.ToLower().Contains("lang") || it.desc.Contains("语言") || it.desc.Contains("英文"))) return true;
                return false;
            });
            shown = hits.ToList();
            cand.Items.Clear();
            foreach (var it in shown) cand.Items.Add($"{it.key}   {it.desc}");
            hint.Text = $"匹配到 {shown.Count} 个候选";
        };
        bTest.Click += async (s, e) =>
        {
            var b = baseBox.Text.Trim().TrimEnd('/');
            var k = keyBox.Text.Trim();
            var m = modelBox.Text.Trim();
            if (b == "" || k == "" || m == "") { hint.Text = "先填中转地址 / Key / 模型"; return; }
            hint.Text = "测试连接中…";
            try
            {
                using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
                http.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", k);
                var body = "{\"model\":\"" + m + "\",\"messages\":[{\"role\":\"user\",\"content\":\"ping\"}],\"max_tokens\":8}";
                var r = await http.PostAsync(b + "/chat/completions", new StringContent(body, Encoding.UTF8, "application/json"));
                var t = await r.Content.ReadAsStringAsync();
                hint.Text = r.IsSuccessStatusCode ? "连接成功（模型可用）" : $"连接失败 HTTP {(int)r.StatusCode}：{Trim(t, 160)}";
            }
            catch (Exception ex) { hint.Text = "连接异常：" + ex.Message; }
        };
        bDemo.Click += (s, e) => { baseBox.Text = "https://你的中转/v1"; keyBox.Text = "sk-填你自己的"; hint.Text = "示例仅用于看界面，请换成真实配置"; };
        bWrite.Click += async (s, e) =>
        {
            var picked = cand.CheckedIndices;
            if (picked.Count == 0) { MessageBox.Show("请先勾选候选", "Tesla Root SSH"); return; }
            if (!ServiceMgr.PortUp(2200)) { MessageBox.Show("隧道未连通：先在①页启动 SSH 通道", "Tesla Root SSH"); return; }
            if (MessageBox.Show($"将写入 {picked.Count} 项到车机（写前自动记录原值，可回滚）。继续？", "确认写入",
                    MessageBoxButtons.OKCancel) != DialogResult.OK) return;
            bWrite.Enabled = false;
            var okN = 0; var failN = 0; var lines = new List<string>();
            try
            {
                foreach (var oi in picked)
                {
                    var i = (int)oi!;
                    var key = shown[i].key;
                    var desc = shown[i].desc;
                    hint.Text = $"写入 {key}…（{okN + failN + 1}/{picked.Count}）";
                    var v = Suggest(key, desc);
                    var (rc, o) = Backend.RunPython("car_config.py", $"--write \"{key}\" \"{v}\"");
                    var good = rc == 0 && o.Contains("\"ok\": true");
                    if (good) okN++; else failN++;
                    lines.Add($"{key} = {v} → {(good ? "成功" : "失败：" + Trim(o, 120))}");
                }
                hint.Text = $"写入完成：成功 {okN}，失败 {failN}";
                using var f = new Form
                {
                    Text = "写入结果", Width = 780, Height = 460,
                    BackColor = Color.FromArgb(30, 31, 34), StartPosition = FormStartPosition.CenterParent
                };
                var tb = new TextBox
                {
                    Multiline = true, ReadOnly = true, Dock = DockStyle.Fill, ScrollBars = ScrollBars.Both,
                    BackColor = Color.FromArgb(20, 20, 22), ForeColor = Color.Gainsboro,
                    Font = new Font("Consolas", 9F), Text = string.Join("\r\n", lines)
                };
                f.Controls.Add(tb);
                f.ShowDialog(root.FindForm());
            }
            catch (Exception ex) { hint.Text = "写入异常：" + ex.Message; }
            finally { bWrite.Enabled = true; }
        };
        return root;
    }

    private static bool IsCjk(char c) => c >= 0x4E00 && c <= 0x9FFF;

    // 按项性质推断要写入的值：语言项写 en_US，禁用类写 false，其余写 true
    private static string Suggest(string key, string desc)
    {
        var k = key.ToLower();
        if (k.Contains("lang") || desc.Contains("语言")) return "en_US";
        if (k.StartsWith("disable") || k.Contains("disabled") || desc.StartsWith("禁用")) return "false";
        return "true";
    }

    private static string Trim(string s, int n) => s.Length <= n ? s : s.Substring(0, n) + "…";
}
