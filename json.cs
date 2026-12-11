using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Drawing;
using System.Windows.Forms;

namespace BaJsonFix
{
    static class Native
    {
        [DllImport("kernel32.dll")] public static extern IntPtr GetConsoleWindow();
        [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
    }

    // ================= JSON (mini, key order preserving) =================
    sealed class JObject
    {
        public List<string> Order = new List<string>();
        public Dictionary<string, object> Map = new Dictionary<string, object>();
        public bool Has(string k) { return Map.ContainsKey(k); }
        public object Get(string k) { object v; return Map.TryGetValue(k, out v) ? v : null; }
        public void Set(string k, object v) { if (!Map.ContainsKey(k)) Order.Add(k); Map[k] = v; }
        public JObject Clone()
        {
            JObject o = new JObject();
            for (int i = 0; i < Order.Count; i++) o.Set(Order[i], Map[Order[i]]);
            return o;
        }
    }
    sealed class JArr { public List<object> Items = new List<object>(); }
    sealed class JNum { public string Raw; public JNum(string raw) { Raw = raw; } }
    sealed class JNull { public static readonly JNull Inst = new JNull(); }

    static class Json
    {
        public static object Parse(string s)
        {
            int i = 0;
            if (s.Length > 0 && s[0] == '\uFEFF') i = 1;
            object v = ParseValue(s, ref i);
            SkipWs(s, ref i);
            return v;
        }
        static void SkipWs(string s, ref int i)
        {
            while (i < s.Length) { char c = s[i]; if (c == ' ' || c == '\t' || c == '\n' || c == '\r') i++; else break; }
        }
        static object ParseValue(string s, ref int i)
        {
            SkipWs(s, ref i);
            if (i >= s.Length) throw new Exception("JSON 解析：文件意外结束");
            char c = s[i];
            if (c == '{') return ParseObject(s, ref i);
            if (c == '[') return ParseArray(s, ref i);
            if (c == '"') return ParseString(s, ref i);
            if (c == 't') { Expect(s, ref i, "true"); return true; }
            if (c == 'f') { Expect(s, ref i, "false"); return false; }
            if (c == 'n') { Expect(s, ref i, "null"); return JNull.Inst; }
            return ParseNumber(s, ref i);
        }
        static void Expect(string s, ref int i, string lit)
        {
            if (i + lit.Length > s.Length || s.Substring(i, lit.Length) != lit) throw new Exception("JSON 解析：期望 " + lit);
            i += lit.Length;
        }
        static JNum ParseNumber(string s, ref int i)
        {
            int start = i;
            while (i < s.Length)
            {
                char c = s[i];
                if ((c >= '0' && c <= '9') || c == '-' || c == '+' || c == '.' || c == 'e' || c == 'E') i++;
                else break;
            }
            if (i == start) throw new Exception("JSON 解析：位置 " + i + " 不是合法值");
            return new JNum(s.Substring(start, i - start));
        }
        static string ParseString(string s, ref int i)
        {
            StringBuilder sb = new StringBuilder();
            i++;
            while (i < s.Length)
            {
                char c = s[i++];
                if (c == '"') return sb.ToString();
                if (c == '\\')
                {
                    if (i >= s.Length) break;
                    char e = s[i++];
                    if (e == '"') sb.Append('"');
                    else if (e == '\\') sb.Append('\\');
                    else if (e == '/') sb.Append('/');
                    else if (e == 'b') sb.Append('\b');
                    else if (e == 'f') sb.Append('\f');
                    else if (e == 'n') sb.Append('\n');
                    else if (e == 'r') sb.Append('\r');
                    else if (e == 't') sb.Append('\t');
                    else if (e == 'u')
                    {
                        if (i + 4 > s.Length) throw new Exception("JSON 解析：\\u 截断");
                        sb.Append((char)int.Parse(s.Substring(i, 4), NumberStyles.HexNumber));
                        i += 4;
                    }
                    else throw new Exception("JSON 解析：坏转义 \\" + e);
                }
                else sb.Append(c);
            }
            throw new Exception("JSON 解析：字符串未闭合");
        }
        static JObject ParseObject(string s, ref int i)
        {
            JObject o = new JObject();
            i++;
            SkipWs(s, ref i);
            if (i < s.Length && s[i] == '}') { i++; return o; }
            while (true)
            {
                SkipWs(s, ref i);
                if (i >= s.Length || s[i] != '"') throw new Exception("JSON 解析：期望键名");
                string k = ParseString(s, ref i);
                SkipWs(s, ref i);
                if (i >= s.Length || s[i] != ':') throw new Exception("JSON 解析：期望 ':'");
                i++;
                o.Set(k, ParseValue(s, ref i));
                SkipWs(s, ref i);
                if (i < s.Length && s[i] == ',') { i++; continue; }
                if (i < s.Length && s[i] == '}') { i++; return o; }
                throw new Exception("JSON 解析：期望 ',' 或 '}'");
            }
        }
        static JArr ParseArray(string s, ref int i)
        {
            JArr a = new JArr();
            i++;
            SkipWs(s, ref i);
            if (i < s.Length && s[i] == ']') { i++; return a; }
            while (true)
            {
                a.Items.Add(ParseValue(s, ref i));
                SkipWs(s, ref i);
                if (i < s.Length && s[i] == ',') { i++; continue; }
                if (i < s.Length && s[i] == ']') { i++; return a; }
                throw new Exception("JSON 解析：期望 ',' 或 ']'");
            }
        }
        public static string Serialize(object v)
        {
            StringBuilder sb = new StringBuilder();
            Write(sb, v, 0);
            return sb.ToString();
        }
        static void Indent(StringBuilder sb, int d) { sb.Append('\r'); sb.Append('\n'); sb.Append(' ', d * 2); }
        static void Write(StringBuilder sb, object v, int d)
        {
            if (v == null || v is JNull) { sb.Append("null"); return; }
            if (v is bool) { sb.Append(((bool)v) ? "true" : "false"); return; }
            if (v is JNum) { sb.Append(((JNum)v).Raw); return; }
            if (v is string) { Escape(sb, (string)v); return; }
            if (v is JArr)
            {
                JArr a = (JArr)v;
                if (a.Items.Count == 0) { sb.Append("[]"); return; }
                sb.Append('[');
                for (int n = 0; n < a.Items.Count; n++) { if (n > 0) sb.Append(','); Indent(sb, d + 1); Write(sb, a.Items[n], d + 1); }
                Indent(sb, d); sb.Append(']');
                return;
            }
            if (v is JObject)
            {
                JObject o = (JObject)v;
                if (o.Order.Count == 0) { sb.Append("{}"); return; }
                sb.Append('{');
                for (int n = 0; n < o.Order.Count; n++)
                {
                    if (n > 0) sb.Append(',');
                    Indent(sb, d + 1);
                    Escape(sb, o.Order[n]);
                    sb.Append(':'); sb.Append(' ');
                    Write(sb, o.Map[o.Order[n]], d + 1);
                }
                Indent(sb, d); sb.Append('}');
                return;
            }
            throw new Exception("JSON 序列化：未知节点类型");
        }
        static void Escape(StringBuilder sb, string s)
        {
            sb.Append('"');
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '"') sb.Append("\\\"");
                else if (c == '\\') sb.Append("\\\\");
                else if (c == '\b') sb.Append("\\b");
                else if (c == '\f') sb.Append("\\f");
                else if (c == '\n') sb.Append("\\n");
                else if (c == '\r') sb.Append("\\r");
                else if (c == '\t') sb.Append("\\t");
                else if (c < ' ') sb.Append("\\u").Append(((int)c).ToString("x4"));
                else sb.Append(c);
            }
            sb.Append('"');
        }
    }
}
