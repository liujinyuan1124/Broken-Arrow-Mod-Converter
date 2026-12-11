using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace BaJsonFix
{
    static class Engine
    {
        public const string MARKER = "ZmhrM3Mw";   // base64("fhk3s0g3") 前 8 字符

        public static bool IsMarker(object v) { return v is string && ((string)v).StartsWith(MARKER); }

        public static string AppDir() { return Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location); }

        // ---------- 路径探测 ----------
        public static string NormalizeDir(string d)
        {
            if (string.IsNullOrEmpty(d)) return "";
            d = d.Trim().Trim('"');
            try { d = Path.GetFullPath(d); } catch (Exception) { }
            return d.TrimEnd('\\', '/');
        }

        // 输入游戏根目录或 BrokenArrow_Data，返回 data.unity3d 全路径；找不到返回 null
        public static string FindUnity3d(string gameDir)
        {
            gameDir = NormalizeDir(gameDir);
            if (gameDir.Length == 0 || !Directory.Exists(gameDir)) return null;
            string c1 = Path.Combine(gameDir, "BrokenArrow_Data", "data.unity3d");
            if (File.Exists(c1)) return c1;
            string c2 = Path.Combine(gameDir, "data.unity3d");
            if (File.Exists(c2)) return c2;
            // 也接受选中 data.unity3d 本身
            if (gameDir.EndsWith(".unity3d", StringComparison.OrdinalIgnoreCase) && File.Exists(gameDir)) return gameDir;
            return null;
        }

        public static string GameDataDirOf(string unity3d) { return NormalizeDir(Path.GetDirectoryName(unity3d)); }
        public static string GameRootOf(string unity3d)
        {
            string data = NormalizeDir(Path.GetDirectoryName(unity3d));
            if (Path.GetFileName(data).Equals("BrokenArrow_Data", StringComparison.OrdinalIgnoreCase)) return NormalizeDir(Path.GetDirectoryName(data));
            return data;
        }

        // 找 UABEADump.exe：显式 > 启动器/工坊 prefs > 常见位置
        public static string FindDumpExe(string gameDir)
        {
            List<string> cands = new List<string>();
            foreach (string prefsJson in PrefFiles())
            {
                try
                {
                    JObject p = (JObject)Json.Parse(File.ReadAllText(prefsJson, Encoding.UTF8));
                    object v = p.Get("uabeadumpPath");
                    if (v is string && ((string)v).Length > 0)
                    {
                        string raw = (string)v;
                        if (File.Exists(raw)) return raw;
                        if (!Path.IsPathRooted(raw) && gameDir.Length > 0)
                        {
                            string abs = NormalizeDir(Path.Combine(AppDir(), raw));
                            if (File.Exists(abs)) return abs;
                        }
                    }
                }
                catch (Exception) { }
            }
            if (gameDir.Length > 0)
            {
                string root = "";
                string u = FindUnity3d(gameDir);
                root = u != null ? GameRootOf(u) : NormalizeDir(gameDir);
                string parent = NormalizeDir(Path.GetDirectoryName(root));
                cands.Add(Path.Combine(root, "ModLoader", "UABEADump", "UABEADump.exe"));
                cands.Add(Path.Combine(root, "UABEADump", "UABEADump.exe"));
                if (parent.Length > 0)
                {
                    cands.Add(Path.Combine(parent, "ModLoader", "UABEADump", "UABEADump.exe"));
                    cands.Add(Path.Combine(parent, "Database_Editor_v0.1.6", "_internal", "UABEADump", "UABEADump.exe"));
                    cands.Add(Path.Combine(parent, "BA模组启动器", "UABEADump", "UABEADump.exe"));
                }
                // 游戏盘根目录常见命名（浅搜一层）
                try
                {
                        string driveRoot = Path.GetPathRoot(root);
                    foreach (string sub in new string[] { "Broken Arrow", "BrokenArrow", "断箭" })
                    {
                        string guess = Path.Combine(driveRoot, sub + "-v1.2.2", "ModLoader", "UABEADump", "UABEADump.exe");
                        cands.Add(guess);
                        cands.Add(Path.Combine(driveRoot, sub, "ModLoader", "UABEADump", "UABEADump.exe"));
                    }
                }
                catch (Exception) { }
            }
            cands.Add(Path.Combine(AppDir(), "UABEADump", "UABEADump.exe"));
            cands.Add(Path.Combine(AppDir(), "UABEADump.exe"));
            foreach (string c in cands) { try { if (File.Exists(c)) return c; } catch (Exception) { } }
            return null;
        }

        static IEnumerable<string> PrefFiles()
        {
            string appdata = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            yield return Path.Combine(appdata, "BA模组启动器", "prefs.json");
            yield return Path.Combine(appdata, "断箭模组工坊", "prefs.json");
            yield return Path.Combine(appdata, "ba-mod-launcher", "prefs.json");
            yield return Path.Combine(appdata, "ba-mod-workshop", "prefs.json");
        }
        // 从某个文件路径向上找 data.unity3d（模组 json 常放在游戏目录树里）
        static string UpFindUnity(string path)
        {
            if (string.IsNullOrEmpty(path)) return "";
            string d = Path.GetDirectoryName(path);
            for (int i = 0; i < 4 && !string.IsNullOrEmpty(d); i++)
            {
                string u = FindUnity3d(d);
                if (u != null) return GameRootOf(u);
                d = Path.GetDirectoryName(d);
            }
            return "";
        }

        // 从 prefs 猜游戏目录（GUI 预填用）
        // 从 prefs 猜游戏目录（GUI 预填用）
        public static string GuessGameDir()
        {
            foreach (string prefsJson in PrefFiles())
            {
                try
                {
                    JObject p = (JObject)Json.Parse(File.ReadAllText(prefsJson, Encoding.UTF8));
                    foreach (string key in new string[] { "unity3dPath", "gameDataDir", "gameRoot" })
                    {
                        object v = p.Get(key);
                        if (v is string && ((string)v).Length > 0)
                        {
                            string s = (string)v;
                            string u = FindUnity3d(s);
                            if (u != null) return GameRootOf(u);
                            if (File.Exists(s)) { string up2 = UpFindUnity(s); if (up2.Length > 0) return up2; }
                        }
                    }
                    object last = p.Get("lastShellPath");
                    if (last is string && ((string)last).Length > 0)
                    {
                        string up = UpFindUnity((string)last);
                        if (up.Length > 0) return up;
                    }
                    object rec = p.Get("recentDumps");
                    JArr arr = rec as JArr;
                    if (arr != null && arr.Items.Count > 0 && arr.Items[0] is string)
                    {
                        string up = UpFindUnity((string)arr.Items[0]);
                        if (up.Length > 0) return up;
                    }
                }
                catch (Exception) { }
            }
            string up3 = UpFindUnity(Path.Combine(AppDir(), "x"));
            if (up3.Length > 0) return up3;
            return "";
        }

        // ---------- 外壳提取（带缓存） ----------
        public static string CacheDir()
        {
            string env = Environment.GetEnvironmentVariable("BAJSONFIX_HOME");
            string[] bases = new string[] {
                env ?? "",
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                AppDir(),
                Path.GetTempPath(),
            };
            for (int i = 0; i < bases.Length; i++)
            {
                if (bases[i].Length == 0) continue;
                string d = Path.Combine(bases[i], "BAModJsonFixer");
                try { if (!Directory.Exists(d)) Directory.CreateDirectory(d); return d; }
                catch (Exception) { }
                try { Directory.CreateDirectory(d); return d; } catch (Exception) { }
            }
            return Path.GetTempPath();
        }

        public static int RunCapture(string exe, string args, Action<string> log, int timeoutSec)
        {
            ProcessStartInfo psi = new ProcessStartInfo();
            psi.FileName = exe;
            psi.Arguments = args;
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            try { psi.StandardOutputEncoding = Encoding.UTF8; psi.StandardErrorEncoding = Encoding.UTF8; } catch (Exception) { }
            Process proc = new Process();
            proc.StartInfo = psi;
            List<string> tail = new List<string>();
            DataReceivedEventHandler h = delegate(object s, DataReceivedEventArgs e)
            {
                if (e.Data == null) return;
                lock (tail) { tail.Add(e.Data); if (tail.Count > 400) tail.RemoveAt(0); }
            };
            proc.OutputDataReceived += h;
            proc.ErrorDataReceived += h;
            try { proc.Start(); }
            catch (Exception ex) { if (log != null) log("无法启动 " + Path.GetFileName(exe) + "：" + ex.Message); return -1; }
            proc.BeginOutputReadLine();
            proc.BeginErrorReadLine();
            if (!proc.WaitForExit(timeoutSec * 1000))
            {
                try { proc.Kill(); } catch (Exception) { }
                if (log != null) log("超时（" + timeoutSec + " 秒），已终止");
                return -2;
            }
            int code = proc.ExitCode;
            if (log != null)
            {
                lock (tail)
                {
                    int from = Math.Max(0, tail.Count - 8);
                    for (int i = from; i < tail.Count; i++) log("  | " + tail[i]);
                }
            }
            return code;
        }

        // 返回壳 JObject；失败返回 null（原因写入 log）
        public static JObject GetShell(string dumpExe, string unity3d, bool force, Action<string> log)
        {
            FileInfo fi = new FileInfo(unity3d);
            string cache = Path.Combine(CacheDir(), "shell_" + fi.Length.ToString() + "_" + fi.LastWriteTimeUtc.Ticks.ToString() + ".json");
            if (!force && File.Exists(cache))
            {
                try
                {
                    JObject s = Json.Parse(File.ReadAllText(cache, Encoding.UTF8)) as JObject;
                    if (s != null && ValidateShell(s, null))
                    {
                        log("复用缓存外壳：" + Path.GetFileName(cache) + "（若游戏刚更新过，请加 --force-extract 重新提取）");
                        return s;
                    }
                }
                catch (Exception) { }
            }
            log("正在从游戏提取当前外壳（UABEADump extract，只读游戏文件，约 10~60 秒）...");
            string args = "extract \"" + unity3d + "\" --game \"" + GameDataDirOf(unity3d) + "\" -o \"" + cache + "\"";
            int code = RunCapture(dumpExe, args, log, 300);
            if (code != 0 || !File.Exists(cache)) { log("extract 失败（退出码 " + code + "）"); return null; }
            JObject shell;
            try { shell = Json.Parse(File.ReadAllText(cache, Encoding.UTF8)) as JObject; }
            catch (Exception ex) { log("extract 输出解析失败：" + ex.Message); return null; }
            if (shell == null || !ValidateShell(shell, log)) return null;
            log("外壳提取成功：" + shell.Order.Count + " 个键，MainBuildDatabase=" + ShellFlag(shell) + "，m_Script=" + ScriptRef(shell));
            return shell;
        }

        static string ShellFlag(JObject shell)
        {
            object v = shell.Get("MainBuildDatabase");
            if (v is JNum) return ((JNum)v).Raw;
            if (v is bool) return ((bool)v) ? "true" : "false";
            return v == null || v is JNull ? "无" : "?";
        }
        static string ScriptRef(JObject shell)
        {
            object ms = shell.Get("m_Script");
            JObject o = ms as JObject;
            if (o == null) return "?";
            return "{" + (o.Get("m_FileID") is JNum ? ((JNum)o.Get("m_FileID")).Raw : "?") + "," + (o.Get("m_PathID") is JNum ? ((JNum)o.Get("m_PathID")).Raw : "?") + "}";
        }

        public static bool ValidateShell(JObject shell, Action<string> log)
        {
            Action<string> say = log ?? delegate(string s) { };
            if (shell == null) { say("外壳不是 JSON 对象"); return false; }
            object nm = shell.Get("m_Name");
            if (nm is string && (string)nm == "DataBaseCompiled") { }
            else { say("外壳 m_Name 不是 DataBaseCompiled"); return false; }
            int markers = 0;
            for (int i = 0; i < shell.Order.Count; i++) if (IsMarker(shell.Get(shell.Order[i]))) markers++;
            if (markers < 20) { say("外壳里加密表字段太少（" + markers + "），像是空壳，检查 --game 是否指向正确的游戏数据目录"); return false; }
            if (!shell.Has("MainBuildDatabase")) say("注意：当前游戏外壳里没有 MainBuildDatabase 字段（旧版游戏？仍可继续）");
            return true;
        }

        public static bool LooksLikeDump(JObject o)
        {
            if (o == null) return false;
            object nm = o.Get("m_Name");
            if (nm is string && (string)nm == "DataBaseCompiled") return true;
            for (int i = 0; i < o.Order.Count; i++) if (IsMarker(o.Get(o.Order[i]))) return true;
            return false;
        }

        // ---------- 核心修复 ----------
        public class FixResult
        {
            public bool Ok;
            public int Applied;
            public int Total;      // 外壳里的加密表字段数
            public List<string> MissingInMod = new List<string>();
            public List<string> ExtraInMod = new List<string>();
            public string OutPath;
            public string Error;
        }

        public static FixResult FixOne(JObject shell, string modPath, string outDir, Action<string> log)
        {
            FixResult r = new FixResult();
            JObject mod;
            try { mod = Json.Parse(File.ReadAllText(modPath, Encoding.UTF8)) as JObject; }
            catch (Exception ex) { r.Error = "解析失败：" + ex.Message; return r; }
            if (!LooksLikeDump(mod)) { r.Error = "不是 DataBaseCompiled dump（没有 m_Name=DataBaseCompiled，也没有加密表字段），已跳过"; return r; }

            JObject outp = shell.Clone();
            for (int i = 0; i < shell.Order.Count; i++)
            {
                string k = shell.Order[i];
                if (!IsMarker(outp.Get(k))) continue;
                r.Total++;
                if (mod.Has(k) && IsMarker(mod.Get(k))) { outp.Set(k, mod.Get(k)); r.Applied++; }
                else r.MissingInMod.Add(k);
            }
            for (int i = 0; i < mod.Order.Count; i++)
            {
                string k = mod.Order[i];
                if (IsMarker(mod.Get(k)) && !shell.Has(k)) r.ExtraInMod.Add(k);
            }

            try
            {
                Directory.CreateDirectory(outDir);
                r.OutPath = Path.Combine(outDir, Path.GetFileName(modPath));
                using (StreamWriter w = new StreamWriter(r.OutPath, false, new UTF8Encoding(false)))
                    w.Write(Json.Serialize(outp));
                // 自校验
                JObject back = Json.Parse(File.ReadAllText(r.OutPath, Encoding.UTF8)) as JObject;
                bool okBack = back != null && back.Order.Count == shell.Order.Count && LooksLikeDump(back);
                if (okBack) for (int i = 0; i < shell.Order.Count; i++)
                {
                    string k = shell.Order[i];
                    if (IsMarker(outp.Get(k)) && !EqualsObj(back.Get(k), outp.Get(k))) { okBack = false; break; }
                }
                r.Ok = okBack;
                if (!okBack) r.Error = "写出后自校验未通过";
            }
            catch (Exception ex) { r.Error = "写出失败：" + ex.Message; }
            return r;
        }

        static bool EqualsObj(object a, object b)
        {
            if (a is string || b is string) return a is string && b is string && (string)a == (string)b;
            if (a is JNum || b is JNum) return a is JNum && b is JNum && ((JNum)a).Raw == ((JNum)b).Raw;
            if (a is bool || b is bool) return a is bool && b is bool && (bool)a == (bool)b;
            if (a == null || a is JNull) return b == null || b is JNull;
            return ReferenceEquals(a, b);   // 复杂对象直接复用同一实例，引用相等即可
        }

        // ---------- 批量入口（GUI / CLI 共用） ----------
        public static int RunJob(string gameDir, string dumpExe, List<string> modInputs, string outDir, bool force, string shellFile, Action<string> log)
        {
            try { Console.OutputEncoding = Encoding.UTF8; } catch (Exception) { }
            string unity3d = gameDir.Length > 0 ? FindUnity3d(gameDir) : null;
            JObject shell = null;
            if (!string.IsNullOrEmpty(shellFile))
            {
                log("使用指定外壳：" + shellFile);
                try { shell = Json.Parse(File.ReadAllText(shellFile, Encoding.UTF8)) as JObject; } catch (Exception ex) { log("外壳解析失败：" + ex.Message); return 1; }
                if (!ValidateShell(shell, log)) return 1;
            }
            else
            {
                if (unity3d == null) { log("找不到 data.unity3d，请检查游戏目录（选 BrokenArrow 根目录或 BrokenArrow_Data 都行）"); return 1; }
                if (string.IsNullOrEmpty(dumpExe)) dumpExe = FindDumpExe(gameDir);
                if (string.IsNullOrEmpty(dumpExe) || !File.Exists(dumpExe)) { log("找不到 UABEADump.exe（在启动器目录的 UABEADump\\ 下），请手动指定"); return 1; }
                log("游戏包体：" + unity3d);
                log("UABEADump：" + dumpExe);
                shell = GetShell(dumpExe, unity3d, force, log);
                if (shell == null) return 1;
            }

            List<string> files = new List<string>();
            foreach (string inp in modInputs)
            {
                string p = NormalizeDir(inp);
                if (File.Exists(p)) files.Add(p);
                else if (Directory.Exists(p))
                {
                    log("扫描文件夹：" + p);
                    foreach (string f in Directory.GetFiles(p, "*.json")) files.Add(f);
                }
                else log("路径不存在，已跳过：" + inp);
            }
            if (files.Count == 0) { log("没有可处理的 json 文件"); return 1; }

            int done = 0, skipped = 0, failed = 0;
            foreach (string f in files)
            {
                string od = string.IsNullOrEmpty(outDir) ? Path.Combine(Path.GetDirectoryName(f), "修复输出") : outDir;
                log("");
                log("▶ " + Path.GetFileName(f));
                FixResult r = FixOne(shell, f, od, log);
                if (r.Ok)
                {
                    done++;
                    log("  修复完成：" + r.OutPath);
                    log("  替换加密表 " + r.Applied + "/" + r.Total + "；m_Script 已校正为 " + ScriptRef(shell) + "，MainBuildDatabase=" + ShellFlag(shell));
                    if (r.MissingInMod.Count > 0) log("  ! 模组缺这些表（保留游戏原值）：" + string.Join(", ", r.MissingInMod.ToArray()));
                    if (r.ExtraInMod.Count > 0) log("  ! 模组多出的字段（当前游戏没有，已忽略）：" + string.Join(", ", r.ExtraInMod.ToArray()));
                }
                else if (r.Error != null && r.Error.Contains("不是 DataBaseCompiled")) { skipped++; log("  跳过：" + r.Error); }
                else { failed++; log("  失败：" + r.Error); }
            }
            log("");
            log("完成：成功 " + done + "，跳过 " + skipped + "，失败 " + failed);
            return failed > 0 || done == 0 ? 1 : 0;
        }
    }
}
