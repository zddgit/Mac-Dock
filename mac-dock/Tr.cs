// Simplified-Chinese UI translation applied at the text-drawing boundary.
//
// Nothing outside the drawing layer changes: every string keeps its English form for config
// keys, dock.txt directives, registry names and ids. Tr.S() maps an exact label through
// zh.txt (an embedded "English<TAB>Chinese" table) and a few regex rules for composed values
// such as "3 items" or "12 min". Misses fall through unchanged, so a missing entry shows
// English instead of breaking layout.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace MacDock
{
    static class Tr
    {
        public static bool Enabled = true; // Settings > General can flip this later
        static string lang; // resolved UI language: "zh" or "en" (null: not asked yet)
        static int state; // 0 = not loaded, 1 = loaded
        static readonly Dictionary<string, string> zh = new Dictionary<string, string>(StringComparer.Ordinal);
        static readonly List<KeyValuePair<Regex, string>> rules = new List<KeyValuePair<Regex, string>>();

        static void Load()
        {
            if (state != 0) return;
            state = 1;
            try
            {
                Assembly asm = Assembly.GetExecutingAssembly();
                Stream st = null;
                foreach (string n in asm.GetManifestResourceNames())
                    if (n == "zh.txt" || n.EndsWith(".zh.txt", StringComparison.OrdinalIgnoreCase)) { st = asm.GetManifestResourceStream(n); break; }
                if (st != null)
                    using (var rd = new StreamReader(st, Encoding.UTF8, true))
                    {
                        string line;
                        while ((line = rd.ReadLine()) != null)
                        {
                            if (line.Length < 3 || line[0] == '#') continue;
                            int tab = line.IndexOf('\t'); if (tab <= 0) tab = line.IndexOf("\\t", StringComparison.Ordinal);
                            if (tab <= 0 || tab == line.Length - 1) continue;
                            string k = line.Substring(0, tab);
                            string v = line.Substring(tab + (line[tab] == '\t' ? 1 : 2));
                            if (!zh.ContainsKey(k)) zh[k] = v;
                        }
                    }
            }
            catch { }
            Add(@"^(\d+) items?$", "$1 项");
            Add(@"^(\d+) apps?$", "$1 个应用");
            Add(@"^(\d+) windows?$", "$1 个窗口");
            Add(@"^(\d+) files?$", "$1 个文件");
            Add(@"^(\d+) folders?$", "$1 个文件夹");
            Add(@"^(\d+) photos?$", "$1 张照片");
            Add(@"^(\d+) videos?$", "$1 个视频");
            Add(@"^(\d+) notifications?$", "$1 条通知");
            Add(@"^(\d+) min(?:ute)?s?$", "$1 分钟");
            Add(@"^(\d+) sec(?:ond)?s?$", "$1 秒");
            Add(@"^(\d+) hours?$", "$1 小时");
            Add(@"^(\d+) days?$", "$1 天");
            Add(@"^(\d+) (?:more|others?)$", "还有 $1 项");
            Add(@"^(\d+)% used$", "已用 $1%");
            Add(@"^(\d+)% free$", "可用 $1%");
        }

        static void Add(string pattern, string replacement)
        {
            rules.Add(new KeyValuePair<Regex, string>(new Regex(pattern, RegexOptions.CultureInvariant), replacement));
        }

        // The UI language: @lang in dock.txt (auto | en | zh); auto follows the Windows display language.
        static string Resolve()
        {
            if (lang != null) return lang;
            string v = (SetCfg.Get("lang") ?? "auto").Trim().ToLowerInvariant();
            if (v != "zh" && v != "en") v = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "zh" ? "zh" : "en";
            return lang = v;
        }
        public static bool IsChinese { get { return Resolve() == "zh"; } }
        public static void Reload() { lang = null; }

        // The translated label for s; original when there is no entry.
        public static string S(string s)
        {
            if (!Enabled || string.IsNullOrEmpty(s) || s.Length < 2 || !IsChinese) return s;
            Load();
            string r;
            if (zh.TryGetValue(s, out r)) return r;
            for (int i = 0; i < rules.Count; i++)
            {
                Match m = rules[i].Key.Match(s);
                if (m.Success) return m.Result(rules[i].Value);
            }
            return s;
        }

        // True when s contains characters that the Latin UI faces cannot draw.
        public static bool HasCjk(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if ((c >= '\u2E80' && c <= '\u9FFF') || (c >= '\uF900' && c <= '\uFAFF') || (c >= '\uFF00' && c <= '\uFFEF') || c == '\u3000' || (c >= '\u3001' && c <= '\u303F'))
                    return true;
            }
            return false;
        }

        // Same call shapes as TextRenderer.DrawText at the few sites that use GDI directly.
        public static void DrawText(IDeviceContext dc, string text, Font f, Rectangle r, Color c, Color back, TextFormatFlags flags)
        {
            TextRenderer.DrawText(dc, S(text), f, r, c, back, flags);
        }
        public static void DrawText(IDeviceContext dc, string text, Font f, Rectangle r, Color c, Color back) { TextRenderer.DrawText(dc, S(text), f, r, c, back); }
        public static void DrawText(IDeviceContext dc, string text, Font f, Rectangle r, Color c, TextFormatFlags flags)
        {
            TextRenderer.DrawText(dc, S(text), f, r, c, flags);
        }
        public static void DrawText(IDeviceContext dc, string text, Font f, Point p, Color c)
        {
            TextRenderer.DrawText(dc, S(text), f, p, c);
        }
        public static void DrawText(IDeviceContext dc, string text, Font f, Rectangle r, Color c)
        {
            TextRenderer.DrawText(dc, S(text), f, r, c);
        }
    }
}
