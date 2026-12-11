using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace BaJsonFix
{
    static class Program
    {
        [STAThread]
        static int Main(string[] argv)
        {
            List<string> args = new List<string>();
            for (int i = 0; i < argv.Length; i++) args.Add(argv[i]);
            if (args.Count > 0 && args[0] == "/smoke")
            {
                try
                {
                    Application.EnableVisualStyles();
                    Application.SetCompatibleTextRenderingDefault(false);
                    MainForm f = new MainForm();
                    for (int i = 0; i < 20; i++) { Application.DoEvents(); Thread.Sleep(50); }
                    Console.WriteLine("GUI-SMOKE-OK prefilled game=" + f.PrefillGame + " dump=" + f.PrefillDump);
                    f.Dispose();
                    return 0;
                }
                catch (Exception ex) { Console.WriteLine("GUI-SMOKE-FAIL: " + ex.Message); return 1; }
            }
            if (args.Count > 0 && args[0] != "/gui")
            {
                return Cli(args);
            }
            // GUI 模式：藏掉控制台窗口
            try { Native.ShowWindow(Native.GetConsoleWindow(), 0); } catch (Exception) { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
            return 0;
        }

        static string Get(List<string> a, string key)
        {
            int i = a.IndexOf(key);
            if (i >= 0 && i + 1 < a.Count) return a[i + 1];
            return "";
        }

        static int Cli(List<string> a)
        {
            try { Console.OutputEncoding = Encoding.UTF8; } catch (Exception) { }
            if (a.Contains("--help") || a.Contains("-h"))
            {
                Console.WriteLine("断箭模组 JSON 修复器 — 把旧格式模组包升级成当前游戏期望的结构");
                Console.WriteLine("");
                Console.WriteLine("用法:");
                Console.WriteLine("  BA-json修复器.exe --mod <json文件或文件夹> [--mod <更多>] [--game <游戏目录>]");
                Console.WriteLine("                    [--dump <UABEADump.exe>] [--out <输出目录>]");
                Console.WriteLine("                    [--shell <已提取的外壳json>] [--force-extract]");
                Console.WriteLine("");
                Console.WriteLine("  --game   BrokenArrow 根目录或 BrokenArrow_Data（默认从启动器/工坊配置猜）");
                Console.WriteLine("  --mod    工坊导出的 DataBaseCompiled*.json 单文件，或含这类 json 的文件夹（分表会被自动跳过）");
                Console.WriteLine("  --out    默认输出到模组同目录下的 修复输出\\");
                Console.WriteLine("  --shell  跳过 extract，直接用给定外壳（--shell 里 m_Script 必须来自收模组的这台机的游戏）");
                Console.WriteLine("  不带参数运行 = 图形界面。");
                return 0;
            }
            List<string> mods = new List<string>();
            int idx = 0;
            while ((idx = a.IndexOf("--mod", idx)) >= 0)
            {
                if (idx + 1 < a.Count) { mods.Add(a[idx + 1]); idx += 2; }
                else idx++;
            }
            if (mods.Count == 0)
            {
                string self = Path.GetDirectoryName(Application.ExecutablePath);
                Console.WriteLine("没有 --mod。示例:");
                Console.WriteLine("  \"" + Path.Combine(self, Application.ProductName + ".exe") + "\" --mod \"D:\\游戏\\Mods\\Mods\\xxx.json\"");
                return 1;
            }
            string game = Get(a, "--game");
            if (game.Length == 0) game = Engine.GuessGameDir();
            return Engine.RunJob(Engine.NormalizeDir(game), Engine.NormalizeDir(Get(a, "--dump")), mods,
                                 Engine.NormalizeDir(Get(a, "--out")), a.Contains("--force-extract"),
                                 Engine.NormalizeDir(Get(a, "--shell")),
                                 delegate(string s) { Console.WriteLine(s); });
        }
    }

    class MainForm : Form
    {
        TextBox txtGame, txtDump, txtMods, txtOut;
        public string PrefillGame { get { return txtGame.Text; } }
        public string PrefillDump { get { return txtDump.Text; } }
        Button btnFix;
        RichTextBox txtLog;
        Label lblHint;
        bool busy;

        public MainForm()
        {
            Text = "断箭模组 JSON 修复器  v1.0";
            ClientSize = new Size(820, 560);
            MinimumSize = new Size(720, 480);
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Microsoft YaHei UI", 9f);
            AllowDrop = true;
            DragEnter += delegate(object s, DragEventArgs e)
            {
                if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy;
            };
            DragDrop += delegate(object s, DragEventArgs e)
            {
                string[] files = (string[])e.Data.GetData(DataFormats.FileDrop);
                AppendModPaths(files);
            };

            int y = 14;
            AddRow("游戏目录（BrokenArrow 根或 BrokenArrow_Data）:", ref y, out txtGame, "选…",
                delegate { PickFolder(txtGame); });
            AddRow("UABEADump.exe（留空自动找）:", ref y, out txtDump, "选…",
                delegate { PickFile(txtDump, "UABEADump 程序|UABEADump.exe|所有文件|*.exe"); });
            AddRow("模组 json（分号分隔，或把文件/文件夹拖进来）:", ref y, out txtMods, "选…",
                delegate { PickFiles(txtMods); });
            AddRow("输出目录（留空 = 模组旁 修复输出\\）:", ref y, out txtOut, "选…",
                delegate { PickFolder(txtOut); });

            lblHint = new Label();
            lblHint.SetBounds(16, y + 4, ClientSize.Width - 32, 34);
            lblHint.ForeColor = Color.FromArgb(110, 110, 110);
            lblHint.Text = "原理：从本机游戏 data.unity3d 提取当前 DataBaseCompiled 外壳（含 MainBuildDatabase 字段、正确的 m_Script 引用），\r\n把模组里 24 张加密表原样搬进去 —— 不碰 AES 数据，不写游戏文件。修好的 json 直接丢给「BA模组启动器」即可。";
            Controls.Add(lblHint);
            y += 44;

            btnFix = new Button();
            btnFix.Text = "🔧 修 复";
            btnFix.SetBounds(16, y, 130, 34);
            btnFix.Click += delegate { StartFix(); };
            Controls.Add(btnFix);

            txtLog = new RichTextBox();
            txtLog.SetBounds(16, y + 44, ClientSize.Width - 32, ClientSize.Height - y - 60);
            txtLog.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            txtLog.ReadOnly = true;
            txtLog.BackColor = Color.FromArgb(24, 24, 27);
            txtLog.ForeColor = Color.Gainsboro;
            txtLog.Font = new Font("Consolas", 9.5f);
            Controls.Add(txtLog);

            // 预填
            string game = Engine.GuessGameDir();
            if (game.Length > 0) txtGame.Text = game;
            if (game.Length > 0)
            {
                string d = Engine.FindDumpExe(game);
                if (d != null) txtDump.Text = d;
            }
            LoadPrefs();
            LogLine("就绪。" + (txtGame.Text.Length > 0 ? "已自动定位游戏：" + txtGame.Text : "请先选择游戏目录。"));
        }

        void AddRow(string caption, ref int y, out TextBox box, string btnText, EventHandler onClick)
        {
            Label lbl = new Label();
            lbl.Text = caption;
            lbl.SetBounds(16, y, 320, 20);
            Controls.Add(lbl);
            y += 22;
            box = new TextBox();
            box.SetBounds(16, y, ClientSize.Width - 120, 24);
            box.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            Controls.Add(box);
            Button b = new Button();
            b.Text = btnText;
            b.SetBounds(ClientSize.Width - 96, y - 1, 80, 26);
            b.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            b.Click += onClick;
            Controls.Add(b);
            y += 32;
        }

        void PickFolder(TextBox target)
        {
            using (FolderBrowserDialog fbd = new FolderBrowserDialog())
                if (fbd.ShowDialog() == DialogResult.OK) target.Text = fbd.SelectedPath;
        }
        void PickFile(TextBox target, string filter)
        {
            using (OpenFileDialog ofd = new OpenFileDialog())
            {
                ofd.Filter = filter;
                if (ofd.ShowDialog() == DialogResult.OK) target.Text = ofd.FileName;
            }
        }
        void PickFiles(TextBox target)
        {
            using (OpenFileDialog ofd = new OpenFileDialog())
            {
                ofd.Filter = "模组 json|*.json|所有文件|*.*";
                ofd.Multiselect = true;
                if (ofd.ShowDialog() == DialogResult.OK) AppendModPaths(ofd.FileNames);
            }
        }
        void AppendModPaths(string[] files)
        {
            List<string> cur = new List<string>();
            if (txtMods.Text.Trim().Length > 0) cur.AddRange(txtMods.Text.Split(';'));
            foreach (string f in files)
            {
                bool dup = false;
                foreach (string c in cur) if (Engine.NormalizeDir(c) == Engine.NormalizeDir(f)) { dup = true; break; }
                if (!dup) cur.Add(Engine.NormalizeDir(f));
            }
            txtMods.Text = string.Join(";", cur.ToArray());
        }

        void StartFix()
        {
            if (busy) return;
            List<string> mods = new List<string>();
            if (txtMods.Text.Trim().Length == 0) { LogLine("请先选择模组 json（或把文件拖进窗口）"); return; }
            foreach (string s in txtMods.Text.Split(';')) if (s.Trim().Length > 0) mods.Add(s.Trim());
            string game = Engine.NormalizeDir(txtGame.Text);
            string dump = Engine.NormalizeDir(txtDump.Text);
            string outDir = Engine.NormalizeDir(txtOut.Text);
            busy = true;
            btnFix.Enabled = false;
            btnFix.Text = "…处理中";
            Thread th = new Thread(delegate()
            {
                int code = 2;
                try
                {
                    code = Engine.RunJob(game, dump, mods, outDir, false, "", delegate(string s) { LogLine(s); });
                }
                catch (Exception ex) { LogLine("异常：" + ex.Message); }
                finally
                {
                    LogLine(code == 0 ? "✔ 全部完成。把 修复输出\\ 里的 json 拿去启动器安装即可。" : "✖ 有失败项（见上），或输出目录为空");
                    BeginInvoke((MethodInvoker)delegate { busy = false; btnFix.Enabled = true; btnFix.Text = "🔧 修 复"; });
                }
            });
            th.IsBackground = true;
            th.Start();
        }

        void LogLine(string s)
        {
            if (InvokeRequired) { try { BeginInvoke((MethodInvoker)delegate { LogLine(s); }); } catch (Exception) { } return; }
            txtLog.SelectionStart = txtLog.TextLength;
            txtLog.SelectionLength = 0;
            Color c = Color.Gainsboro;
            if (s.StartsWith("  !") || s.Contains("失败") || s.Contains("异常")) c = Color.FromArgb(240, 130, 100);
            else if (s.StartsWith("完成") || s.Contains("修复完成") || s.StartsWith("✔")) c = Color.FromArgb(130, 220, 140);
            txtLog.SelectionColor = c;
            txtLog.AppendText(s + "\n");
            txtLog.ScrollToCaret();
        }

        string PrefPath() { return Path.Combine(Engine.CacheDir(), "gui.ini"); }
        void LoadPrefs()
        {
            try
            {
                if (!File.Exists(PrefPath())) return;
                foreach (string line in File.ReadAllLines(PrefPath(), Encoding.UTF8))
                {
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string k = line.Substring(0, eq), v = line.Substring(eq + 1);
                    if (k == "game" && txtGame.Text.Length == 0) txtGame.Text = v;
                    if (k == "dump" && txtDump.Text.Length == 0) txtDump.Text = v;
                    if (k == "out") txtOut.Text = v;
                }
            }
            catch (Exception) { }
        }
        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            try
            {
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("game=" + txtGame.Text);
                sb.AppendLine("dump=" + txtDump.Text);
                sb.AppendLine("out=" + txtOut.Text);
                File.WriteAllText(PrefPath(), sb.ToString(), Encoding.UTF8);
            }
            catch (Exception) { }
            base.OnFormClosed(e);
        }
    }
}
