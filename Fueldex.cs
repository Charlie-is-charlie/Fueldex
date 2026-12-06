using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Fueldex")]
[assembly: AssemblyDescription("Lightweight AI Quota & Relay Switcher Tray Gauge")]
[assembly: AssemblyProduct("Fueldex")]
[assembly: AssemblyCompany("Charlie")]
[assembly: AssemblyCopyright("Copyright © 2026 Charlie. MIT License.")]
[assembly: AssemblyVersion("1.1.0.0")]
[assembly: AssemblyFileVersion("1.1.0.0")]

namespace Fueldex
{
    static class Program
    {
        private static Mutex _mutex;

        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [STAThread]
        static void Main()
        {
            try { SetProcessDPIAware(); } catch { }
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls12;

            bool createdNew;
            _mutex = new Mutex(true, "Fueldex_SingleInstance_Mutex_v1", out createdNew);
            if (!createdNew)
            {
                MessageBox.Show("Fueldex is already running in the system tray.\nFueldex 油表已在系统托盘中运行。", "Fueldex", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new TrayAppContext());
            GC.KeepAlive(_mutex);
        }
    }

    // =========================================================================
    // Zero-dependency lightweight JSON parser/serializer
    // =========================================================================
    public static class MiniJson
    {
        public static object Parse(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            int idx = 0;
            return ParseValue(json, ref idx);
        }

        private static void SkipWs(string s, ref int i)
        {
            while (i < s.Length && char.IsWhiteSpace(s[i])) i++;
        }

        private static object ParseValue(string s, ref int i)
        {
            SkipWs(s, ref i);
            if (i >= s.Length) return null;
            char c = s[i];
            if (c == '{') return ParseObject(s, ref i);
            if (c == '[') return ParseArray(s, ref i);
            if (c == '"') return ParseString(s, ref i);
            if (c == 't') { i += 4; return true; }
            if (c == 'f') { i += 5; return false; }
            if (c == 'n') { i += 4; return null; }
            return ParseNumber(s, ref i);
        }

        private static Dictionary<string, object> ParseObject(string s, ref int i)
        {
            var d = new Dictionary<string, object>();
            i++;
            while (i < s.Length)
            {
                SkipWs(s, ref i);
                if (i < s.Length && s[i] == '}') { i++; break; }
                string key = ParseString(s, ref i);
                SkipWs(s, ref i);
                if (i < s.Length && s[i] == ':') i++;
                d[key] = ParseValue(s, ref i);
                SkipWs(s, ref i);
                if (i < s.Length && s[i] == ',') { i++; continue; }
                if (i < s.Length && s[i] == '}') { i++; break; }
            }
            return d;
        }

        private static List<object> ParseArray(string s, ref int i)
        {
            var list = new List<object>();
            i++;
            while (i < s.Length)
            {
                SkipWs(s, ref i);
                if (i < s.Length && s[i] == ']') { i++; break; }
                list.Add(ParseValue(s, ref i));
                SkipWs(s, ref i);
                if (i < s.Length && s[i] == ',') { i++; continue; }
                if (i < s.Length && s[i] == ']') { i++; break; }
            }
            return list;
        }

        private static string ParseString(string s, ref int i)
        {
            var sb = new StringBuilder();
            if (i < s.Length && s[i] == '"') i++;
            while (i < s.Length)
            {
                char c = s[i++];
                if (c == '"') break;
                if (c == '\\' && i < s.Length)
                {
                    char esc = s[i++];
                    if (esc == '"' || esc == '\\' || esc == '/') sb.Append(esc);
                    else if (esc == 'b') sb.Append('\b');
                    else if (esc == 'f') sb.Append('\f');
                    else if (esc == 'n') sb.Append('\n');
                    else if (esc == 'r') sb.Append('\r');
                    else if (esc == 't') sb.Append('\t');
                    else if (esc == 'u' && i + 4 <= s.Length)
                    {
                        int code;
                        if (int.TryParse(s.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out code))
                            sb.Append((char)code);
                        i += 4;
                    }
                }
                else sb.Append(c);
            }
            return sb.ToString();
        }

        private static object ParseNumber(string s, ref int i)
        {
            int start = i;
            while (i < s.Length && "0123456789+-.eE".IndexOf(s[i]) >= 0) i++;
            double d;
            return double.TryParse(s.Substring(start, i - start), NumberStyles.Float, CultureInfo.InvariantCulture, out d) ? d : 0.0;
        }

        public static string Serialize(object obj)
        {
            var sb = new StringBuilder();
            WriteVal(obj, sb);
            return sb.ToString();
        }

        private static void WriteVal(object o, StringBuilder sb)
        {
            if (o == null) { sb.Append("null"); return; }
            if (o is bool) { sb.Append(((bool)o) ? "true" : "false"); return; }
            if (o is string) { WriteStr((string)o, sb); return; }
            if (o is int || o is long || o is double || o is float) { sb.Append(Convert.ToString(o, CultureInfo.InvariantCulture)); return; }
            if (o is Dictionary<string, object>)
            {
                sb.Append('{'); bool first = true;
                foreach (var kv in (Dictionary<string, object>)o)
                {
                    if (!first) sb.Append(','); first = false;
                    WriteStr(kv.Key, sb); sb.Append(':'); WriteVal(kv.Value, sb);
                }
                sb.Append('}'); return;
            }
            if (o is List<object>)
            {
                sb.Append('['); bool first = true;
                foreach (var item in (List<object>)o)
                {
                    if (!first) sb.Append(','); first = false;
                    WriteVal(item, sb);
                }
                sb.Append(']'); return;
            }
            WriteStr(o.ToString(), sb);
        }

        private static void WriteStr(string s, StringBuilder sb)
        {
            sb.Append('"');
            foreach (char c in s)
            {
                if (c == '"') sb.Append("\\\"");
                else if (c == '\\') sb.Append("\\\\");
                else if (c == '\n') sb.Append("\\n");
                else if (c == '\r') sb.Append("\\r");
                else if (c == '\t') sb.Append("\\t");
                else sb.Append(c);
            }
            sb.Append('"');
        }
    }

    // =========================================================================
    // Multi-Theme Palette System
    // =========================================================================
    public class ThemePalette
    {
        public string Id;
        public bool IsLight;
        public Color WindowBg, CardBg, Border, Divider, PillBg, PillHoverBg;
        public Color TextPrimary, TextSecondary, TextDim, TrackBg, InputBg, MenuBg, MenuHover, AccentPlus;

        public static ThemePalette Get(string id)
        {
            switch ((id ?? "silver").ToLowerInvariant())
            {
                case "dark":
                    return new ThemePalette
                    {
                        Id = "dark", IsLight = false,
                        WindowBg = Color.FromArgb(22, 23, 27), CardBg = Color.FromArgb(30, 32, 38),
                        Border = Color.FromArgb(44, 47, 56), Divider = Color.FromArgb(38, 40, 48),
                        PillBg = Color.FromArgb(38, 41, 49), PillHoverBg = Color.FromArgb(52, 56, 68),
                        TextPrimary = Color.FromArgb(243, 244, 246), TextSecondary = Color.FromArgb(161, 161, 170),
                        TextDim = Color.FromArgb(113, 113, 122), TrackBg = Color.FromArgb(46, 49, 58),
                        InputBg = Color.FromArgb(22, 23, 27), MenuBg = Color.FromArgb(26, 28, 34),
                        MenuHover = Color.FromArgb(45, 49, 60), AccentPlus = Color.FromArgb(16, 185, 129)
                    };
                case "navy":
                    return new ThemePalette
                    {
                        Id = "navy", IsLight = false,
                        WindowBg = Color.FromArgb(15, 23, 42), CardBg = Color.FromArgb(30, 41, 59),
                        Border = Color.FromArgb(51, 65, 85), Divider = Color.FromArgb(38, 50, 71),
                        PillBg = Color.FromArgb(39, 52, 74), PillHoverBg = Color.FromArgb(56, 72, 100),
                        TextPrimary = Color.FromArgb(241, 245, 249), TextSecondary = Color.FromArgb(148, 163, 184),
                        TextDim = Color.FromArgb(100, 116, 139), TrackBg = Color.FromArgb(51, 65, 85),
                        InputBg = Color.FromArgb(15, 23, 42), MenuBg = Color.FromArgb(22, 32, 54),
                        MenuHover = Color.FromArgb(42, 56, 84), AccentPlus = Color.FromArgb(16, 185, 129)
                    };
                case "paper":
                    return new ThemePalette
                    {
                        Id = "paper", IsLight = true,
                        WindowBg = Color.FromArgb(246, 243, 236), CardBg = Color.FromArgb(255, 253, 249),
                        Border = Color.FromArgb(228, 221, 208), Divider = Color.FromArgb(233, 227, 216),
                        PillBg = Color.FromArgb(237, 232, 222), PillHoverBg = Color.FromArgb(226, 219, 206),
                        TextPrimary = Color.FromArgb(41, 37, 36), TextSecondary = Color.FromArgb(108, 100, 92),
                        TextDim = Color.FromArgb(150, 142, 132), TrackBg = Color.FromArgb(231, 225, 214),
                        InputBg = Color.FromArgb(255, 255, 255), MenuBg = Color.FromArgb(253, 251, 247),
                        MenuHover = Color.FromArgb(238, 233, 223), AccentPlus = Color.FromArgb(5, 150, 105)
                    };
                default:
                    return new ThemePalette
                    {
                        Id = "silver", IsLight = true,
                        WindowBg = Color.FromArgb(244, 245, 248), CardBg = Color.FromArgb(255, 255, 255),
                        Border = Color.FromArgb(226, 229, 236), Divider = Color.FromArgb(231, 234, 240),
                        PillBg = Color.FromArgb(234, 236, 241), PillHoverBg = Color.FromArgb(221, 225, 233),
                        TextPrimary = Color.FromArgb(24, 24, 27), TextSecondary = Color.FromArgb(82, 82, 91),
                        TextDim = Color.FromArgb(138, 144, 156), TrackBg = Color.FromArgb(229, 231, 235),
                        InputBg = Color.FromArgb(255, 255, 255), MenuBg = Color.FromArgb(255, 255, 255),
                        MenuHover = Color.FromArgb(238, 240, 245), AccentPlus = Color.FromArgb(5, 150, 105)
                    };
            }
        }
    }

    // =========================================================================
    // Data Models & Settings
    // =========================================================================
    public class ProviderConfig
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string BaseUrl { get; set; }
        public string ApiKey { get; set; }
        public string DefaultModel { get; set; }
        public string QuotaMode { get; set; }
        public string ColorHex { get; set; }
        public bool SupportsWebSockets { get; set; }
        public bool EnableLocalBudget { get; set; }
        public string BudgetCurrency { get; set; }
        public double InitialBudget { get; set; }
        public double PriceInputPerM { get; set; }
        public double PriceCacheHitPerM { get; set; }
        public double PriceOutputPerM { get; set; }

        public ProviderConfig()
        {
            Id = ""; Name = ""; BaseUrl = ""; ApiKey = "";
            DefaultModel = "gpt-6.2-sol"; QuotaMode = "auto"; ColorHex = "#3B82F6";
            SupportsWebSockets = false;
            EnableLocalBudget = false; BudgetCurrency = "¥"; InitialBudget = 10.0;
            PriceInputPerM = 0.25; PriceCacheHitPerM = 0.03; PriceOutputPerM = 1.25;
        }
    }

    public class MetricPrefs
    {
        public bool ShowTokens = true;
        public bool ShowRequests = true;
        public bool ShowSpent = true;
        public bool ShowCacheHit = true;
        public bool ShowLiveSpeed = false;
        public bool ShowModelTag = false;
        public bool ShowPlusResetCredits = true;
    }

    public class AppSettings
    {
        public string Language = "zh";             // "zh" or "en"
        public string Theme = "silver";            // "silver", "dark", "navy", "paper"
        public string FontFamily = "Microsoft YaHei UI";
        public float FontSize = 9.0f;              // 8.0 .. 13.0
        public bool LinkScaleToFont = true;
        public double UiScale = 1.0;               // 0.9, 1.0, 1.15, 1.3
        public int RefreshMinutes = 5;
        public double LowBalanceAlertUsd = 1.0;
        public double LowFuelPercentAlert = 15.0;
        public bool ConfirmBeforeSwitch = true;
        public string ToggleHotkey = "Ctrl+Alt+F";
        public int WindowX = int.MinValue;
        public int WindowY = int.MinValue;
        public MetricPrefs Metrics = new MetricPrefs();
        public List<ProviderConfig> Providers = new List<ProviderConfig>();

        public double EffectiveScale()
        {
            double s = LinkScaleToFont ? (FontSize / 9.0) : UiScale;
            return Math.Max(0.88, Math.Min(1.45, s));
        }

        public bool IsEn() { return string.Equals(Language, "en", StringComparison.OrdinalIgnoreCase); }
        public string T(string zh, string en) { return IsEn() ? en : zh; }

        public Font MakeFont(float relScale, FontStyle style)
        {
            float sz = Math.Max(7.0f, FontSize * relScale);
            try { return new Font(FontFamily, sz, style); }
            catch { return new Font("Microsoft YaHei UI", sz, style); }
        }
    }

    public class PlusQuotaData
    {
        public bool Available;
        public string Error;
        public int PrimaryUsedPercent;
        public long PrimaryResetsAt;
        public int SecondaryUsedPercent;
        public long SecondaryResetsAt;
        public int ResetCreditsAvailable;
        public bool RateLimitReached;
    }

    public class ProviderQuotaResult
    {
        public string ProviderId;
        public bool Available;
        public bool HasFuelGauge;
        public double RemainingPercent;
        public string Currency;
        public double RemainingAmount;
        public double TotalAmount;
        public double SpentAmount;
        public bool IsEstimatedBudget;
        public int RequestCount;
        public long InputTokens;
        public long OutputTokens;
        public double CacheHitRate;
        public double LiveTps;
        public string DefaultModel;
        public string StatusNote;
        public string Error;
    }

    public static class FuelHelper
    {
        public static readonly string CodexDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".codex");
        public static readonly string ConfigPath = Path.Combine(CodexDir, "config.toml");
        public static readonly string BackupPath = Path.Combine(CodexDir, "config.toml.bak");
        public static readonly string SettingsPath = Path.Combine(CodexDir, "fueldex-settings.json");

        // 6 common Chinese fonts + 2 common English fonts
        public static readonly string[] FontChoices =
        {
            "Microsoft YaHei UI",
            "SimHei",
            "SimSun",
            "KaiTi",
            "FangSong",
            "DengXian",
            "Times New Roman",
            "Arial"
        };

        public static readonly string[] FontLabelsZh =
        {
            "微软雅黑 (Microsoft YaHei UI)",
            "黑体 (SimHei)",
            "宋体 (SimSun)",
            "楷体 (KaiTi)",
            "仿宋 (FangSong)",
            "等线 (DengXian)",
            "Times New Roman (新罗马)",
            "Arial"
        };

        public static readonly string[] FontLabelsEn =
        {
            "Microsoft YaHei UI",
            "SimHei (Chinese Sans)",
            "SimSun (Chinese Serif)",
            "KaiTi (Chinese Kai)",
            "FangSong (Chinese FangSong)",
            "DengXian (Chinese Modern)",
            "Times New Roman",
            "Arial"
        };

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetProcessWorkingSetSize(IntPtr hProcess, IntPtr dwMinimumWorkingSetSize, IntPtr dwMaximumWorkingSetSize);

        public static void TrimMemory()
        {
            try
            {
                GC.Collect(2, GCCollectionMode.Forced, true);
                GC.WaitForPendingFinalizers();
                GC.Collect(2, GCCollectionMode.Forced, true);
                SetProcessWorkingSetSize(Process.GetCurrentProcess().Handle, (IntPtr)(-1), (IntPtr)(-1));
            }
            catch { }
        }

        public static Color ParseHexColor(string hex, Color fallback)
        {
            try { if (!string.IsNullOrEmpty(hex)) return ColorTranslator.FromHtml(hex); } catch { }
            return fallback;
        }

        public static AppSettings LoadSettings()
        {
            var s = new AppSettings();
            try
            {
                if (File.Exists(SettingsPath))
                {
                    var root = MiniJson.Parse(File.ReadAllText(SettingsPath, Encoding.UTF8)) as Dictionary<string, object>;
                    if (root != null)
                    {
                        s.Language = ToStrDef(root, "Language", "zh");
                        s.Theme = ToStrDef(root, "Theme", "silver");
                        s.FontFamily = ToStrDef(root, "FontFamily", "Microsoft YaHei UI");
                        s.FontSize = (float)Math.Max(8.0, Math.Min(13.0, ToDoubleDef(root, "FontSize", 9.0)));
                        s.LinkScaleToFont = ToBoolDef(root, "LinkScaleToFont", true);
                        s.UiScale = ToDoubleDef(root, "UiScale", 1.0);
                        s.RefreshMinutes = ToIntDef(root, "RefreshMinutes", 5);
                        s.LowBalanceAlertUsd = ToDoubleDef(root, "LowBalanceAlertUsd", 1.0);
                        s.LowFuelPercentAlert = ToDoubleDef(root, "LowFuelPercentAlert", 15.0);
                        s.ConfirmBeforeSwitch = ToBoolDef(root, "ConfirmBeforeSwitch", true);
                        s.ToggleHotkey = ToStrDef(root, "ToggleHotkey", "Ctrl+Alt+F");
                        s.WindowX = ToIntDef(root, "WindowX", int.MinValue);
                        s.WindowY = ToIntDef(root, "WindowY", int.MinValue);

                        if (root.ContainsKey("Metrics") && root["Metrics"] is Dictionary<string, object>)
                        {
                            var m = (Dictionary<string, object>)root["Metrics"];
                            s.Metrics.ShowTokens = ToBoolDef(m, "ShowTokens", true);
                            s.Metrics.ShowRequests = ToBoolDef(m, "ShowRequests", true);
                            s.Metrics.ShowSpent = ToBoolDef(m, "ShowSpent", true);
                            s.Metrics.ShowCacheHit = ToBoolDef(m, "ShowCacheHit", true);
                            s.Metrics.ShowLiveSpeed = ToBoolDef(m, "ShowLiveSpeed", false);
                            s.Metrics.ShowModelTag = ToBoolDef(m, "ShowModelTag", false);
                            s.Metrics.ShowPlusResetCredits = ToBoolDef(m, "ShowPlusResetCredits", true);
                        }

                        if (root.ContainsKey("Providers") && root["Providers"] is List<object>)
                        {
                            foreach (var item in (List<object>)root["Providers"])
                            {
                                var d = item as Dictionary<string, object>;
                                if (d == null) continue;
                                string name = ToStr(d, "Name");
                                if (name == "星渡 StarPass") name = "StarPass";
                                s.Providers.Add(new ProviderConfig
                                {
                                    Id = ToStr(d, "Id"), Name = name,
                                    BaseUrl = ToStr(d, "BaseUrl"), ApiKey = ToStr(d, "ApiKey"),
                                    DefaultModel = ToStrDef(d, "DefaultModel", "gpt-6.2-sol"),
                                    QuotaMode = ToStrDef(d, "QuotaMode", "auto"),
                                    ColorHex = ToStrDef(d, "ColorHex", "#3B82F6"),
                                    SupportsWebSockets = ToBoolDef(d, "SupportsWebSockets", false),
                                    EnableLocalBudget = ToBoolDef(d, "EnableLocalBudget", false),
                                    BudgetCurrency = ToStrDef(d, "BudgetCurrency", "¥"),
                                    InitialBudget = ToDoubleDef(d, "InitialBudget", 10.0),
                                    PriceInputPerM = ToDoubleDef(d, "PriceInputPerM", 0.25),
                                    PriceCacheHitPerM = ToDoubleDef(d, "PriceCacheHitPerM", 0.03),
                                    PriceOutputPerM = ToDoubleDef(d, "PriceOutputPerM", 1.25)
                                });
                            }
                        }
                        return s;
                    }
                }
            }
            catch { }

            s.Providers = ImportProvidersFromConfigToml();
            SaveSettings(s);
            return s;
        }

        public static void SaveSettings(AppSettings s)
        {
            try
            {
                if (!Directory.Exists(CodexDir)) Directory.CreateDirectory(CodexDir);
                var plist = new List<object>();
                foreach (var p in s.Providers)
                {
                    plist.Add(new Dictionary<string, object>
                    {
                        { "Id", p.Id }, { "Name", p.Name }, { "BaseUrl", p.BaseUrl }, { "ApiKey", p.ApiKey },
                        { "DefaultModel", p.DefaultModel }, { "QuotaMode", p.QuotaMode }, { "ColorHex", p.ColorHex },
                        { "SupportsWebSockets", p.SupportsWebSockets }, { "EnableLocalBudget", p.EnableLocalBudget },
                        { "BudgetCurrency", p.BudgetCurrency }, { "InitialBudget", p.InitialBudget },
                        { "PriceInputPerM", p.PriceInputPerM }, { "PriceCacheHitPerM", p.PriceCacheHitPerM }, { "PriceOutputPerM", p.PriceOutputPerM }
                    });
                }
                var root = new Dictionary<string, object>
                {
                    { "Language", s.Language }, { "Theme", s.Theme },
                    { "FontFamily", s.FontFamily }, { "FontSize", (double)s.FontSize },
                    { "LinkScaleToFont", s.LinkScaleToFont }, { "UiScale", s.UiScale },
                    { "RefreshMinutes", s.RefreshMinutes }, { "LowBalanceAlertUsd", s.LowBalanceAlertUsd },
                    { "LowFuelPercentAlert", s.LowFuelPercentAlert },
                    { "ConfirmBeforeSwitch", s.ConfirmBeforeSwitch },
                    { "ToggleHotkey", s.ToggleHotkey ?? "None" },
                    { "WindowX", s.WindowX },
                    { "WindowY", s.WindowY },
                    { "Metrics", new Dictionary<string, object>
                        {
                            { "ShowTokens", s.Metrics.ShowTokens }, { "ShowRequests", s.Metrics.ShowRequests },
                            { "ShowSpent", s.Metrics.ShowSpent }, { "ShowCacheHit", s.Metrics.ShowCacheHit },
                            { "ShowLiveSpeed", s.Metrics.ShowLiveSpeed }, { "ShowModelTag", s.Metrics.ShowModelTag },
                            { "ShowPlusResetCredits", s.Metrics.ShowPlusResetCredits }
                        }
                    },
                    { "Providers", plist }
                };
                File.WriteAllText(SettingsPath, MiniJson.Serialize(root), new UTF8Encoding(false));
            }
            catch { }
        }

        private static List<ProviderConfig> ImportProvidersFromConfigToml()
        {
            var list = new List<ProviderConfig>();
            if (!File.Exists(ConfigPath)) return list;
            string[] palette = { "#3B82F6", "#8B5CF6", "#F59E0B", "#EC4899", "#06B6D4", "#14B8A6" };
            int colorIdx = 0;
            ProviderConfig cur = null;

            foreach (string raw in File.ReadAllLines(ConfigPath, Encoding.UTF8))
            {
                string line = raw.Trim();
                if (string.IsNullOrEmpty(line) || line.StartsWith("#")) continue;
                var mSec = Regex.Match(line, "^\\[model_providers\\.([A-Za-z0-9_\\-]+)\\]$");
                if (mSec.Success)
                {
                    string id = mSec.Groups[1].Value;
                    cur = new ProviderConfig
                    {
                        Id = id, Name = id, QuotaMode = "auto",
                        ColorHex = palette[colorIdx++ % palette.Length],
                        DefaultModel = "gpt-6.2-sol", SupportsWebSockets = false,
                        EnableLocalBudget = id.ToLowerInvariant().Contains("star")
                    };
                    list.Add(cur); continue;
                }
                else if (line.StartsWith("[") && line.EndsWith("]")) { cur = null; continue; }

                if (cur != null)
                {
                    var mName = Regex.Match(line, "^name\\s*=\\s*\"([^\"]+)\"");
                    if (mName.Success) cur.Name = mName.Groups[1].Value;
                    var mUrl = Regex.Match(line, "^base_url\\s*=\\s*\"([^\"]+)\"");
                    if (mUrl.Success) cur.BaseUrl = mUrl.Groups[1].Value;
                    var mKey = Regex.Match(line, "^experimental_bearer_token\\s*=\\s*\"([^\"]+)\"");
                    if (mKey.Success) cur.ApiKey = mKey.Groups[1].Value;
                    var mWs = Regex.Match(line, "^supports_websockets\\s*=\\s*(true|false)");
                    if (mWs.Success) cur.SupportsWebSockets = (mWs.Groups[1].Value == "true");
                }
            }
            return list;
        }

        public static string ReadActiveProviderId()
        {
            if (!File.Exists(ConfigPath)) return "plus";
            foreach (string raw in File.ReadAllLines(ConfigPath, Encoding.UTF8))
            {
                string line = raw.Trim();
                if (line.StartsWith("[") && line.EndsWith("]")) break;
                var m = Regex.Match(line, "^model_provider\\s*=\\s*\"([^\"]+)\"");
                if (m.Success)
                {
                    string val = m.Groups[1].Value.Trim();
                    return string.Equals(val, "openai", StringComparison.OrdinalIgnoreCase) ? "plus" : val;
                }
            }
            return "plus";
        }

        public static void SyncProvidersToConfigTomlOnly(List<ProviderConfig> providers)
        {
            string activeId = ReadActiveProviderId();
            bool exists = (activeId == "plus");
            foreach (var p in providers)
                if (string.Equals(p.Id, activeId, StringComparison.OrdinalIgnoreCase)) exists = true;
            if (!exists) activeId = "plus";
            WriteConfigToml(activeId, providers);
        }

        private static void WriteConfigToml(string activeId, List<ProviderConfig> providers)
        {
            if (File.Exists(ConfigPath)) File.Copy(ConfigPath, BackupPath, true);
            string[] lines = File.Exists(ConfigPath) ? File.ReadAllLines(ConfigPath, Encoding.UTF8) : new string[0];
            var filtered = new List<string>();
            bool inHeader = true, skipSection = false;

            foreach (string raw in lines)
            {
                string trimmed = raw.Trim();
                if (trimmed.StartsWith("[") && trimmed.EndsWith("]"))
                {
                    inHeader = false;
                    if (trimmed.StartsWith("[model_providers.")) { skipSection = true; continue; }
                    else skipSection = false;
                }
                if (skipSection) continue;
                if (inHeader && (Regex.IsMatch(trimmed, "^model_provider\\s*=") || Regex.IsMatch(trimmed, "^model\\s*="))) continue;
                filtered.Add(raw);
            }

            while (filtered.Count > 0 && string.IsNullOrWhiteSpace(filtered[0])) filtered.RemoveAt(0);
            while (filtered.Count > 0 && string.IsNullOrWhiteSpace(filtered[filtered.Count - 1])) filtered.RemoveAt(filtered.Count - 1);

            var finalLines = new List<string>();
            if (activeId == "plus") finalLines.Add("model = \"gpt-6.2-sol\"");
            else
            {
                ProviderConfig active = null;
                foreach (var p in providers)
                    if (string.Equals(p.Id, activeId, StringComparison.OrdinalIgnoreCase)) { active = p; break; }
                if (active != null)
                {
                    finalLines.Add("model_provider = \"" + active.Id + "\"");
                    finalLines.Add("model = \"" + (string.IsNullOrEmpty(active.DefaultModel) ? "gpt-6.2-sol" : active.DefaultModel) + "\"");
                }
                else finalLines.Add("model = \"gpt-6.2-sol\"");
            }

            finalLines.AddRange(filtered);
            foreach (var p in providers)
            {
                if (string.IsNullOrWhiteSpace(p.Id) || string.IsNullOrWhiteSpace(p.BaseUrl)) continue;
                finalLines.Add("");
                finalLines.Add("[model_providers." + p.Id + "]");
                finalLines.Add("name = \"" + EscapeToml(string.IsNullOrEmpty(p.Name) ? p.Id : p.Name) + "\"");
                finalLines.Add("base_url = \"" + EscapeToml(p.BaseUrl.Trim().TrimEnd('/')) + "\"");
                finalLines.Add("wire_api = \"responses\"");
                finalLines.Add("experimental_bearer_token = \"" + EscapeToml(p.ApiKey ?? "") + "\"");
                finalLines.Add("requires_openai_auth = false");
                finalLines.Add("supports_websockets = " + (p.SupportsWebSockets ? "true" : "false"));
            }

            File.WriteAllText(ConfigPath, string.Join("\r\n", finalLines) + "\r\n", new UTF8Encoding(false));
        }

        private static string EscapeToml(string s) { return (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\""); }

        public static bool IsCodexRunning()
        {
            string[] names = { "ChatGPT", "Codex", "codex" };
            foreach (string n in names)
            {
                try { if (Process.GetProcessesByName(n).Length > 0) return true; } catch { }
            }
            return false;
        }

        public static void SwitchChannelAndRestart(string targetId, List<ProviderConfig> providers)
        {
            string[] names = { "ChatGPT", "Codex", "codex", "codex-computer-use", "node_repl" };
            foreach (string n in names)
                try { foreach (var p in Process.GetProcessesByName(n)) { try { p.Kill(); } catch { } } } catch { }

            for (int i = 0; i < 15; i++)
            {
                bool anyAlive = false;
                foreach (string n in names) { try { if (Process.GetProcessesByName(n).Length > 0) { anyAlive = true; break; } } catch { } }
                if (!anyAlive) break;
                Thread.Sleep(400);
            }
            Thread.Sleep(1800);
            WriteConfigToml(targetId, providers);
            Thread.Sleep(800);
            Process.Start("explorer.exe", "shell:AppsFolder\\OpenAI.Codex_2p2nqsd0c76g0!App");
        }

        private static string GetOrigin(string baseUrl)
        {
            try { return new Uri(baseUrl.Trim()).GetLeftPart(UriPartial.Authority); }
            catch { return (baseUrl ?? "").Trim().TrimEnd('/'); }
        }

        private static string TryHttpGet(string url, string apiKey, out string err)
        {
            err = null;
            try
            {
                var req = (HttpWebRequest)WebRequest.Create(url);
                req.Method = "GET"; req.Timeout = 10000; req.ReadWriteTimeout = 10000; req.Accept = "application/json";
                if (!string.IsNullOrEmpty(apiKey)) req.Headers["Authorization"] = "Bearer " + apiKey;
                using (var resp = (HttpWebResponse)req.GetResponse())
                using (var reader = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                    return reader.ReadToEnd();
            }
            catch (Exception ex) { err = ex.Message; return null; }
        }

        public static ProviderQuotaResult FetchProviderQuota(ProviderConfig p, bool isEn)
        {
            var res = new ProviderQuotaResult { ProviderId = p.Id, CacheHitRate = -1, LiveTps = -1, DefaultModel = p.DefaultModel };
            string mode = (p.QuotaMode ?? "auto").ToLowerInvariant();
            if (mode == "none") { res.Available = true; res.StatusNote = isEn ? "Switch only" : "仅切换供油"; return res; }

            string origin = GetOrigin(p.BaseUrl);
            string lastErr = null;

            if (mode == "auto" || mode == "usage_usd" || mode == "openai_billing" || mode == "wokey")
            {
                string err1;
                var root = MiniJson.Parse(TryHttpGet(origin + "/api/usage/token", p.ApiKey, out err1)) as Dictionary<string, object>;
                if (err1 != null) lastErr = err1;
                if (root != null && root.ContainsKey("data") && root["data"] is Dictionary<string, object>)
                {
                    var d = (Dictionary<string, object>)root["data"];
                    if (d.ContainsKey("total_available") || d.ContainsKey("total_granted"))
                    {
                        double granted = ToDouble(d, "total_granted") / 500000.0;
                        double avail = ToDouble(d, "total_available") / 500000.0;
                        double used = ToDouble(d, "total_used") / 500000.0;
                        bool unlimited = ToBool(d, "unlimited_quota");

                        res.Available = true; res.HasFuelGauge = true; res.Currency = "$";
                        res.TotalAmount = granted; res.RemainingAmount = avail; res.SpentAmount = used;
                        res.RemainingPercent = unlimited ? 100 : (granted > 0 ? Math.Max(0, Math.Min(100, (avail / granted) * 100.0)) : 0);

                        string err2;
                        var u = MiniJson.Parse(TryHttpGet(origin + "/v1/usage", p.ApiKey, out err2)) as Dictionary<string, object>;
                        if (u != null && u.ContainsKey("requestCount"))
                        {
                            res.SpentAmount = ToDouble(u, "totalUsd");
                            res.RequestCount = ToInt(u, "requestCount");
                            res.InputTokens = ToLong(u, "inputTokens");
                            res.OutputTokens = ToLong(u, "outputTokens");
                        }
                        return res;
                    }
                }
            }

            if (mode == "auto" || mode == "usage_budget" || mode == "starpass")
            {
                string err3;
                var u = MiniJson.Parse(TryHttpGet(origin + "/v1/usage", p.ApiKey, out err3)) as Dictionary<string, object>;
                if (err3 != null) lastErr = err3;
                if (u != null && u.ContainsKey("today") && u["today"] is Dictionary<string, object>)
                {
                    var scope = (u.ContainsKey("last_30d") && u["last_30d"] is Dictionary<string, object>)
                        ? (Dictionary<string, object>)u["last_30d"] : (Dictionary<string, object>)u["today"];

                    int reqs = ToInt(scope, "requests");
                    long totalTok = ToLong(scope, "tokens");
                    long hitTok = ToLong(scope, "cache_hit_tokens");
                    long missTok = ToLong(scope, "cache_miss_tokens");
                    long outTok = Math.Max(0, totalTok - hitTok - missTok);

                    res.Available = true; res.RequestCount = reqs;
                    res.InputTokens = hitTok + missTok; res.OutputTokens = outTok;
                    res.CacheHitRate = ToDouble(scope, "hit_rate") * 100.0;

                    if (u.ContainsKey("live") && u["live"] is Dictionary<string, object>)
                        res.LiveTps = ToDouble((Dictionary<string, object>)u["live"], "tokens_per_second");

                    if (p.EnableLocalBudget && p.InitialBudget > 0)
                    {
                        double spent = (missTok / 1000000.0) * p.PriceInputPerM
                                     + (hitTok / 1000000.0) * p.PriceCacheHitPerM
                                     + (outTok / 1000000.0) * p.PriceOutputPerM;
                        double rem = Math.Max(0, p.InitialBudget - spent);
                        res.HasFuelGauge = true; res.IsEstimatedBudget = true;
                        res.Currency = string.IsNullOrEmpty(p.BudgetCurrency) ? "¥" : p.BudgetCurrency;
                        res.TotalAmount = p.InitialBudget; res.SpentAmount = spent; res.RemainingAmount = rem;
                        res.RemainingPercent = Math.Max(0, Math.Min(100, (rem / p.InitialBudget) * 100.0));
                    }
                    else res.StatusNote = isEn ? "No local budget" : "未设本地预算";
                    return res;
                }
            }

            if (mode == "auto" || mode == "openai_billing")
            {
                string err4;
                var sub = MiniJson.Parse(TryHttpGet(origin + "/v1/dashboard/billing/subscription", p.ApiKey, out err4)) as Dictionary<string, object>;
                if (err4 != null) lastErr = err4;
                if (sub != null && (sub.ContainsKey("hard_limit_usd") || sub.ContainsKey("soft_limit_usd")))
                {
                    double limit = ToDouble(sub, "hard_limit_usd");
                    if (limit <= 0) limit = ToDouble(sub, "soft_limit_usd");
                    double usedUsd = 0;
                    string start = DateTime.UtcNow.AddDays(-90).ToString("yyyy-MM-dd");
                    string end = DateTime.UtcNow.AddDays(1).ToString("yyyy-MM-dd");
                    string err5;
                    var useObj = MiniJson.Parse(TryHttpGet(origin + "/v1/dashboard/billing/usage?start_date=" + start + "&end_date=" + end, p.ApiKey, out err5)) as Dictionary<string, object>;
                    if (useObj != null)
                    {
                        if (useObj.ContainsKey("totalUsageUsd")) usedUsd = ToDouble(useObj, "totalUsageUsd");
                        else if (useObj.ContainsKey("total_usage")) usedUsd = ToDouble(useObj, "total_usage") / 100.0;
                    }
                    double rem = Math.Max(0, limit - usedUsd);
                    res.Available = true; res.HasFuelGauge = true; res.Currency = "$";
                    res.TotalAmount = limit; res.RemainingAmount = rem; res.SpentAmount = usedUsd;
                    res.RemainingPercent = limit > 0 ? Math.Max(0, Math.Min(100, (rem / limit) * 100.0)) : 0;
                    return res;
                }
            }

            string errM;
            if (!string.IsNullOrEmpty(TryHttpGet(origin + "/v1/models", p.ApiKey, out errM)))
            {
                res.Available = true;
                res.StatusNote = isEn ? "Online (no balance API)" : "油路在线（无余额接口）";
                return res;
            }

            res.Available = false;
            res.Error = ShortErr(lastErr ?? errM ?? (isEn ? "Connection failed" : "连接失败"));
            return res;
        }

        public static PlusQuotaData FetchPlusQuota(bool isEn)
        {
            var data = new PlusQuotaData();
            Process proc = null;
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "cmd.exe",
                    Arguments = "/c codex -c model_provider=\"openai\" app-server --listen stdio://",
                    UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true,
                    RedirectStandardError = true, CreateNoWindow = true, StandardOutputEncoding = Encoding.UTF8
                };
                proc = Process.Start(psi);
                if (proc == null) { data.Error = isEn ? "codex CLI unavailable" : "无法启动 codex CLI"; return data; }

                proc.StandardInput.WriteLine("{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"initialize\",\"params\":{\"clientInfo\":{\"name\":\"Fueldex\",\"version\":\"1.1.0\"}}}");
                proc.StandardInput.Flush(); Thread.Sleep(450);
                proc.StandardInput.WriteLine("{\"jsonrpc\":\"2.0\",\"method\":\"initialized\",\"params\":{}}");
                proc.StandardInput.WriteLine("{\"jsonrpc\":\"2.0\",\"id\":2,\"method\":\"account/rateLimits/read\",\"params\":{}}");
                proc.StandardInput.Flush();

                string targetLine = null;
                Task.Run(() =>
                {
                    while (!proc.StandardOutput.EndOfStream)
                    {
                        string line = proc.StandardOutput.ReadLine();
                        if (line != null && line.Contains("\"id\":2")) { targetLine = line; break; }
                    }
                }).Wait(9000);

                var root = MiniJson.Parse(targetLine) as Dictionary<string, object>;
                if (root != null && root.ContainsKey("result") && root["result"] is Dictionary<string, object>)
                {
                    var res = (Dictionary<string, object>)root["result"];
                    if (res.ContainsKey("rateLimits") && res["rateLimits"] is Dictionary<string, object>)
                    {
                        var rl = (Dictionary<string, object>)res["rateLimits"];
                        string reached = ToStr(rl, "rateLimitReachedType");
                        data.RateLimitReached = !string.IsNullOrEmpty(reached) && reached != "none";
                        if (rl.ContainsKey("primary") && rl["primary"] is Dictionary<string, object>)
                        {
                            var pri = (Dictionary<string, object>)rl["primary"];
                            data.PrimaryUsedPercent = ToInt(pri, "usedPercent");
                            data.PrimaryResetsAt = ToLong(pri, "resetsAt");
                        }
                        if (rl.ContainsKey("secondary") && rl["secondary"] is Dictionary<string, object>)
                        {
                            var sec = (Dictionary<string, object>)rl["secondary"];
                            data.SecondaryUsedPercent = ToInt(sec, "usedPercent");
                            data.SecondaryResetsAt = ToLong(sec, "resetsAt");
                        }
                        data.Available = true;
                    }
                    if (res.ContainsKey("rateLimitResetCredits") && res["rateLimitResetCredits"] is Dictionary<string, object>)
                        data.ResetCreditsAvailable = ToInt((Dictionary<string, object>)res["rateLimitResetCredits"], "availableCount");
                }
                if (!data.Available) data.Error = isEn ? "Plus quota unavailable" : "未获取到 Plus 油量";
            }
            catch (Exception ex) { data.Available = false; data.Error = ShortErr(ex.Message); }
            finally { try { if (proc != null && !proc.HasExited) proc.Kill(); } catch { } }
            return data;
        }

        public static bool IsAutoStartEnabled()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Run", false))
                    return key != null && !string.IsNullOrEmpty(key.GetValue("Fueldex") as string);
            }
            catch { return false; }
        }

        public static void SetAutoStart(bool enable)
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Run", true))
                {
                    if (key == null) return;
                    if (enable) key.SetValue("Fueldex", "\"" + Application.ExecutablePath + "\"");
                    else key.DeleteValue("Fueldex", false);
                }
            }
            catch { }
        }

        public static string FormatTokens(long t)
        {
            if (t >= 1000000) return (t / 1000000.0).ToString("F2") + "M";
            if (t >= 1000) return (t / 1000.0).ToString("F1") + "K";
            return t.ToString();
        }

        public static string FormatResetShort(long unixSec, bool isEn)
        {
            if (unixSec <= 0) return "--";
            var rt = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(unixSec).ToLocalTime();
            var diff = rt - DateTime.Now;
            if (diff.TotalSeconds <= 0) return isEn ? "resetting" : "即将重置";
            if (diff.TotalHours < 1) return string.Format(isEn ? "{0}m reset" : "{0}m 重置", Math.Ceiling(diff.TotalMinutes));
            if (diff.TotalHours < 24) return string.Format(isEn ? "{0}h{1:D2}m reset" : "{0}h{1:D2}m 重置", (int)diff.TotalHours, diff.Minutes);
            return string.Format(isEn ? "{0:MM-dd HH:mm}" : "{0:MM-dd HH:mm} 重置", rt);
        }

        private static double ToDouble(Dictionary<string, object> d, string k) { double v; return (d != null && d.ContainsKey(k) && d[k] != null && double.TryParse(Convert.ToString(d[k], CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out v)) ? v : 0; }
        private static double ToDoubleDef(Dictionary<string, object> d, string k, double def) { double v; return (d != null && d.ContainsKey(k) && d[k] != null && double.TryParse(Convert.ToString(d[k], CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out v)) ? v : def; }
        private static int ToInt(Dictionary<string, object> d, string k) { return (int)Math.Round(ToDouble(d, k)); }
        private static int ToIntDef(Dictionary<string, object> d, string k, int def) { return (d != null && d.ContainsKey(k) && d[k] != null) ? ToInt(d, k) : def; }
        private static long ToLong(Dictionary<string, object> d, string k) { return (long)Math.Round(ToDouble(d, k)); }
        private static bool ToBool(Dictionary<string, object> d, string k) { return d != null && d.ContainsKey(k) && d[k] is bool && (bool)d[k]; }
        private static bool ToBoolDef(Dictionary<string, object> d, string k, bool def) { return (d != null && d.ContainsKey(k) && d[k] is bool) ? (bool)d[k] : def; }
        private static string ToStr(Dictionary<string, object> d, string k) { return (d != null && d.ContainsKey(k) && d[k] != null) ? d[k].ToString() : ""; }
        private static string ToStrDef(Dictionary<string, object> d, string k, string def) { string s = ToStr(d, k); return string.IsNullOrEmpty(s) ? def : s; }
        private static string ShortErr(string msg) { return string.IsNullOrEmpty(msg) ? "Error" : (msg.Length > 42 ? msg.Substring(0, 42) + "..." : msg); }
    }

    // =========================================================================
    // Custom Theme-Aware Minimal Controls
    // =========================================================================
    public static class GfxUtil
    {
        public static GraphicsPath RoundedRect(RectangleF r, float radius)
        {
            float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
            var path = new GraphicsPath();
            if (d <= 0) { path.AddRectangle(r); return path; }
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    public class RoundedCard : Panel
    {
        public Color FillColor { get; set; }
        public Color BorderColor { get; set; }
        public int CornerRadius { get; set; }

        public RoundedCard() { DoubleBuffered = true; CornerRadius = 11; }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : BackColor);
            var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (var path = GfxUtil.RoundedRect(rect, CornerRadius))
            using (var b = new SolidBrush(FillColor))
            using (var p = new Pen(BorderColor, 1f))
            {
                g.FillPath(b, path);
                g.DrawPath(p, path);
            }
        }
    }

    public class PillButton : Control
    {
        public Color PillBg { get; set; }
        public Color PillHoverBg { get; set; }
        public Color PillFg { get; set; }
        public Color PillBorder { get; set; }
        public int CornerRadius { get; set; }
        private bool _hover;

        public PillButton() { DoubleBuffered = true; Cursor = Cursors.Hand; CornerRadius = 7; PillBorder = Color.Transparent; }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : BackColor);
            var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (var path = GfxUtil.RoundedRect(rect, CornerRadius))
            using (var b = new SolidBrush(_hover && Enabled ? PillHoverBg : PillBg))
            {
                g.FillPath(b, path);
                if (PillBorder != Color.Transparent)
                    using (var p = new Pen(PillBorder, 1f)) g.DrawPath(p, path);
            }
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            using (var tb = new SolidBrush(Enabled ? PillFg : Color.FromArgb(148, 163, 184)))
                g.DrawString(Text, Font, tb, new RectangleF(0, 0, Width, Height), sf);
        }
    }

    public class PillBar : Control
    {
        public double Percent { get; set; }
        public Color FillColor { get; set; }
        public Color TrackColor { get; set; }

        public PillBar() { DoubleBuffered = true; Height = 6; }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : BackColor);
            float r = Height / 2f;
            using (var track = GfxUtil.RoundedRect(new RectangleF(0, 0, Width - 0.5f, Height - 0.5f), r))
            using (var tb = new SolidBrush(TrackColor)) g.FillPath(tb, track);

            double pct = Math.Max(0, Math.Min(100, Percent));
            float fw = (float)(Width * (pct / 100.0));
            if (fw >= 2)
            {
                using (var fill = GfxUtil.RoundedRect(new RectangleF(0, 0, fw, Height - 0.5f), r))
                using (var fb = new SolidBrush(FillColor)) g.FillPath(fb, fill);
            }
        }
    }

    public class ThemeMenuRenderer : ToolStripProfessionalRenderer
    {
        private ThemePalette _t;
        public ThemeMenuRenderer(ThemePalette t) : base(new ThemeMenuColors(t)) { _t = t; }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? _t.TextPrimary : _t.TextDim;
            base.OnRenderItemText(e);
        }
    }

    public class ThemeMenuColors : ProfessionalColorTable
    {
        private ThemePalette _t;
        public ThemeMenuColors(ThemePalette t) { _t = t; }
        public override Color ToolStripDropDownBackground { get { return _t.MenuBg; } }
        public override Color MenuBorder { get { return _t.Border; } }
        public override Color MenuItemBorder { get { return _t.Border; } }
        public override Color MenuItemSelected { get { return _t.MenuHover; } }
        public override Color ImageMarginGradientBegin { get { return _t.MenuBg; } }
        public override Color ImageMarginGradientMiddle { get { return _t.MenuBg; } }
        public override Color ImageMarginGradientEnd { get { return _t.MenuBg; } }
        public override Color SeparatorDark { get { return _t.Divider; } }
        public override Color SeparatorLight { get { return _t.Divider; } }
    }

    // =========================================================================
    // Main Tray Controller
    // =========================================================================
    public class TrayAppContext : ApplicationContext
    {
        private NotifyIcon _trayIcon;
        private DashboardForm _form;
        private System.Windows.Forms.Timer _refreshTimer;
        private HotkeyWindow _hotkeyWin;
        public AppSettings Settings { get; private set; }
        public ThemePalette Theme { get; private set; }
        public string ActiveProviderId { get; private set; }

        private bool _isRefreshing = false;
        private bool _isSwitching = false;
        private HashSet<string> _alertedProviders = new HashSet<string>();

        private PlusQuotaData _plusData = new PlusQuotaData();
        private Dictionary<string, ProviderQuotaResult> _providerResults = new Dictionary<string, ProviderQuotaResult>();
        private DateTime _lastUpdated = DateTime.MinValue;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool DestroyIcon(IntPtr hIcon);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        private sealed class HotkeyWindow : NativeWindow, IDisposable
        {
            private const int WM_HOTKEY = 0x0312;
            private const int HOTKEY_ID = 0x4655;
            private Action _onPressed;
            private bool _registered;

            public HotkeyWindow(Action onPressed)
            {
                _onPressed = onPressed;
                CreateHandle(new CreateParams());
            }

            public bool Register(string spec)
            {
                Unregister();
                if (string.IsNullOrWhiteSpace(spec) || string.Equals(spec, "None", StringComparison.OrdinalIgnoreCase))
                    return true;

                uint mods = 0x4000; // MOD_NOREPEAT
                uint vk = 0;
                foreach (string raw in spec.Split('+'))
                {
                    string part = raw.Trim().ToUpperInvariant();
                    if (part == "ALT") mods |= 0x0001;
                    else if (part == "CTRL" || part == "CONTROL") mods |= 0x0002;
                    else if (part == "SHIFT") mods |= 0x0004;
                    else if (part == "WIN") mods |= 0x0008;
                    else if (part.Length == 1 && part[0] >= 'A' && part[0] <= 'Z') vk = (uint)part[0];
                    else if (part.Length == 1 && part[0] >= '0' && part[0] <= '9') vk = (uint)part[0];
                }
                if (vk == 0 || mods == 0x4000) return false;
                _registered = RegisterHotKey(Handle, HOTKEY_ID, mods, vk);
                return _registered;
            }

            public void Unregister()
            {
                if (_registered && Handle != IntPtr.Zero)
                {
                    try { UnregisterHotKey(Handle, HOTKEY_ID); } catch { }
                    _registered = false;
                }
            }

            protected override void WndProc(ref Message m)
            {
                if (m.Msg == WM_HOTKEY && m.WParam.ToInt32() == HOTKEY_ID)
                {
                    if (_onPressed != null) _onPressed();
                    return;
                }
                base.WndProc(ref m);
            }

            public void Dispose()
            {
                Unregister();
                if (Handle != IntPtr.Zero) DestroyHandle();
            }
        }

        public TrayAppContext()
        {
            Settings = FuelHelper.LoadSettings();
            Theme = ThemePalette.Get(Settings.Theme);
            ActiveProviderId = FuelHelper.ReadActiveProviderId();

            _trayIcon = new NotifyIcon
            {
                Icon = CreateFuelRingIcon(ActiveProviderId, 100),
                Text = "Fueldex",
                Visible = true
            };

            RebuildContextMenu();
            _trayIcon.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) ToggleDashboard(); };

            _form = new DashboardForm(this);
            _hotkeyWin = new HotkeyWindow(() => ToggleDashboard());
            ApplyHotkey(false);

            _refreshTimer = new System.Windows.Forms.Timer();
            _refreshTimer.Tick += (s, e) => TriggerRefresh();
            ApplyRefreshInterval();

            ShowDashboard();
            TriggerRefresh();
        }

        public void ApplyHotkey(bool notifyOnFailure)
        {
            if (_hotkeyWin == null) return;
            bool ok = _hotkeyWin.Register(Settings.ToggleHotkey);
            if (!ok && notifyOnFailure)
            {
                _trayIcon.ShowBalloonTip(3500,
                    Settings.T("Fueldex 快捷键冲突", "Fueldex Hotkey Conflict"),
                    Settings.T("快捷键 " + Settings.ToggleHotkey + " 已被其他程序占用，请在设置中更换。", "Hotkey " + Settings.ToggleHotkey + " is in use by another app. Please choose another in Settings."),
                    ToolTipIcon.Warning);
            }
        }

        public void ResetDashboardPosition()
        {
            Settings.WindowX = int.MinValue;
            Settings.WindowY = int.MinValue;
            FuelHelper.SaveSettings(Settings);
            if (_form != null)
            {
                var wa = Screen.PrimaryScreen.WorkingArea;
                _form.Location = new Point(wa.Right - _form.Width - 12, wa.Bottom - _form.Height - 12);
            }
        }

        public ProviderConfig FindProvider(string id)
        {
            foreach (var p in Settings.Providers)
                if (string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase)) return p;
            return null;
        }

        public void ApplySettingsAndRebuild(bool providersChanged)
        {
            Theme = ThemePalette.Get(Settings.Theme);
            FuelHelper.SaveSettings(Settings);
            if (providersChanged)
            {
                FuelHelper.SyncProvidersToConfigTomlOnly(Settings.Providers);
                ActiveProviderId = FuelHelper.ReadActiveProviderId();
            }
            _alertedProviders.Clear();
            ApplyHotkey(true);
            RebuildContextMenu();
            UpdateTrayVisuals();
            _form.RebuildAll();
            _form.UpdateData(ActiveProviderId, _plusData, _providerResults, _lastUpdated);
            if (providersChanged) TriggerRefresh();
            else FuelHelper.TrimMemory();
        }

        public void RebuildContextMenu()
        {
            var s = Settings;
            var menu = new ContextMenuStrip { Renderer = new ThemeMenuRenderer(Theme), ShowImageMargin = true };

            var miOpen = new ToolStripMenuItem(s.T("打开 Fueldex 油表", "Open Fueldex"));
            miOpen.Font = s.MakeFont(1.0f, FontStyle.Bold);
            miOpen.Click += (sender, e) => ShowDashboard();

            var miRefresh = new ToolStripMenuItem(s.T("立即测油量（刷新）", "Refresh Quotas Now"));
            miRefresh.Click += (sender, e) => TriggerRefresh();

            var miSettings = new ToolStripMenuItem(s.T("设置（外观 / 指标 / 接口）...", "Settings (Theme / Metrics / APIs)..."));
            miSettings.Click += (sender, e) => OpenSettings(0);

            menu.Items.Add(miOpen);
            menu.Items.Add(miRefresh);
            menu.Items.Add(miSettings);
            menu.Items.Add(new ToolStripSeparator());

            var miPlus = new ToolStripMenuItem(s.T("切换供油：ChatGPT Plus", "Fuel: ChatGPT Plus")) { Checked = ActiveProviderId == "plus" };
            miPlus.Click += (sender, e) => TriggerSwitch("plus");
            menu.Items.Add(miPlus);

            foreach (var p in Settings.Providers)
            {
                var cap = p;
                var mi = new ToolStripMenuItem(s.T("切换供油：", "Fuel: ") + (string.IsNullOrEmpty(p.Name) ? p.Id : p.Name))
                {
                    Checked = string.Equals(ActiveProviderId, p.Id, StringComparison.OrdinalIgnoreCase)
                };
                mi.Click += (sender, e) => TriggerSwitch(cap.Id);
                menu.Items.Add(mi);
            }

            menu.Items.Add(new ToolStripSeparator());

            var miAuto = new ToolStripMenuItem(s.T("开机自动启动", "Launch at Startup")) { Checked = FuelHelper.IsAutoStartEnabled() };
            miAuto.Click += (sender, e) => { FuelHelper.SetAutoStart(!miAuto.Checked); miAuto.Checked = FuelHelper.IsAutoStartEnabled(); };
            menu.Items.Add(miAuto);

            var miResetPos = new ToolStripMenuItem(s.T("重置油表窗口位置", "Reset Window Position"));
            miResetPos.Click += (sender, e) => { ResetDashboardPosition(); ShowDashboard(); };
            menu.Items.Add(miResetPos);

            var miDir = new ToolStripMenuItem(s.T("打开 .codex 配置目录", "Open .codex Folder"));
            miDir.Click += (sender, e) => { try { Process.Start("explorer.exe", FuelHelper.CodexDir); } catch { } };
            menu.Items.Add(miDir);

            menu.Items.Add(new ToolStripSeparator());

            var miExit = new ToolStripMenuItem(s.T("退出 Fueldex", "Quit Fueldex"));
            miExit.Click += (sender, e) => { if (_hotkeyWin != null) _hotkeyWin.Dispose(); _trayIcon.Visible = false; _trayIcon.Dispose(); Application.Exit(); };
            menu.Items.Add(miExit);

            _trayIcon.ContextMenuStrip = menu;
        }

        public void OpenSettings(int initialTab)
        {
            _form.SuppressAutoHide = true;
            try
            {
                using (var dlg = new UnifiedSettingsForm(Settings, Theme, initialTab))
                {
                    if (dlg.ShowDialog() == DialogResult.OK)
                    {
                        ApplySettingsAndRebuild(dlg.ProvidersChanged);
                    }
                }
            }
            finally
            {
                _form.SuppressAutoHide = false;
                ShowDashboard();
            }
        }

        public void ApplyRefreshInterval()
        {
            _refreshTimer.Stop();
            if (Settings.RefreshMinutes > 0)
            {
                _refreshTimer.Interval = Settings.RefreshMinutes * 60 * 1000;
                _refreshTimer.Start();
            }
            FuelHelper.SaveSettings(Settings);
            if (_form != null) _form.UpdateIntervalLabel();
        }

        private void ToggleDashboard()
        {
            if (_form.Visible) { _form.Hide(); FuelHelper.TrimMemory(); }
            else ShowDashboard();
        }

        public void ShowDashboard()
        {
            if (Settings.WindowX != int.MinValue && Settings.WindowY != int.MinValue)
            {
                var savedRect = new Rectangle(Settings.WindowX, Settings.WindowY, _form.Width, 60);
                bool onScreen = false;
                foreach (var scr in Screen.AllScreens)
                {
                    if (scr.WorkingArea.IntersectsWith(savedRect)) { onScreen = true; break; }
                }
                if (onScreen)
                {
                    _form.Location = new Point(Settings.WindowX, Settings.WindowY);
                }
                else
                {
                    var wa = Screen.PrimaryScreen.WorkingArea;
                    _form.Location = new Point(wa.Right - _form.Width - 12, wa.Bottom - _form.Height - 12);
                }
            }
            else
            {
                var wa = Screen.PrimaryScreen.WorkingArea;
                _form.Location = new Point(wa.Right - _form.Width - 12, wa.Bottom - _form.Height - 12);
            }
            _form.Show();
            _form.Activate();
            try { SetForegroundWindow(_form.Handle); } catch { }
        }

        public void TriggerRefresh()
        {
            if (_isRefreshing) return;
            _isRefreshing = true;
            _form.SetLoadingState(true);

            var snapshot = new List<ProviderConfig>(Settings.Providers);
            bool isEn = Settings.IsEn();

            Task.Run(() =>
            {
                string active = FuelHelper.ReadActiveProviderId();
                var tPlus = Task.Run(() => FuelHelper.FetchPlusQuota(isEn));
                var pTasks = new Dictionary<string, Task<ProviderQuotaResult>>();
                foreach (var p in snapshot) { var cap = p; pTasks[p.Id] = Task.Run(() => FuelHelper.FetchProviderQuota(cap, isEn)); }

                var all = new List<Task> { tPlus };
                all.AddRange(pTasks.Values);
                Task.WaitAll(all.ToArray());

                ActiveProviderId = active;
                _plusData = tPlus.Result;
                var newRes = new Dictionary<string, ProviderQuotaResult>();
                foreach (var kv in pTasks) newRes[kv.Key] = kv.Value.Result;
                _providerResults = newRes;
                _lastUpdated = DateTime.Now;

                _form.BeginInvoke(new Action(() =>
                {
                    _isRefreshing = false;
                    UpdateTrayVisuals();
                    RebuildContextMenu();
                    _form.UpdateData(ActiveProviderId, _plusData, _providerResults, _lastUpdated);
                    _form.SetLoadingState(false);
                    CheckAlerts();
                    FuelHelper.TrimMemory();
                }));
            });
        }

        private void CheckAlerts()
        {
            foreach (var p in Settings.Providers)
            {
                ProviderQuotaResult r;
                if (!_providerResults.TryGetValue(p.Id, out r) || !r.Available || !r.HasFuelGauge) continue;

                bool lowUsd = (r.Currency == "$" && Settings.LowBalanceAlertUsd > 0 && r.RemainingAmount < Settings.LowBalanceAlertUsd);
                bool lowPct = (Settings.LowFuelPercentAlert > 0 && r.RemainingPercent < Settings.LowFuelPercentAlert);

                if (lowUsd || lowPct)
                {
                    if (!_alertedProviders.Contains(p.Id))
                    {
                        _alertedProviders.Add(p.Id);
                        _trayIcon.ShowBalloonTip(5000,
                            Settings.T("Fueldex 低油量预警", "Fueldex Low Fuel Alert"),
                            string.Format(Settings.T("{0} 剩余 {1}{2:F2}（{3:F0}%），请注意加注。", "{0} has {1}{2:F2} ({3:F0}%) remaining."), p.Name, r.Currency, r.RemainingAmount, r.RemainingPercent),
                            ToolTipIcon.Warning);
                    }
                }
                else _alertedProviders.Remove(p.Id);
            }
        }

        public void TriggerSwitch(string targetId)
        {
            if (_isSwitching) return;
            var targetProv = FindProvider(targetId);
            string label = targetId == "plus" ? "ChatGPT Plus" : (targetProv != null ? (string.IsNullOrEmpty(targetProv.Name) ? targetProv.Id : targetProv.Name) : targetId);
            var activeProv = FindProvider(ActiveProviderId);
            string fromLabel = ActiveProviderId == "plus" ? "ChatGPT Plus" : (activeProv != null ? (string.IsNullOrEmpty(activeProv.Name) ? activeProv.Id : activeProv.Name) : ActiveProviderId);
            Color targetAccent = targetId == "plus" ? Theme.AccentPlus : FuelHelper.ParseHexColor(targetProv != null ? targetProv.ColorHex : null, Color.FromArgb(59, 130, 246));
            bool sameChannel = string.Equals(ActiveProviderId, targetId, StringComparison.OrdinalIgnoreCase);

            if (Settings.ConfirmBeforeSwitch)
            {
                bool codexRunning = FuelHelper.IsCodexRunning();
                bool wasVisible = _form != null && _form.Visible;
                _form.SuppressAutoHide = true;
                try
                {
                    using (var dlg = new SwitchConfirmDialog(Settings, Theme, fromLabel, label, targetAccent, sameChannel, codexRunning))
                    {
                        if (dlg.ShowDialog() != DialogResult.OK)
                        {
                            if (wasVisible) _form.Activate();
                            return;
                        }
                        if (dlg.DontAskAgain)
                        {
                            Settings.ConfirmBeforeSwitch = false;
                            FuelHelper.SaveSettings(Settings);
                        }
                    }
                }
                finally
                {
                    _form.SuppressAutoHide = false;
                }
            }

            _isSwitching = true;
            _form.SetSwitchingState(true, Settings.T("正在切换至 " + label + " 供油并重启 Codex...", "Switching to " + label + " & restarting Codex..."));
            var snapshot = new List<ProviderConfig>(Settings.Providers);

            Task.Run(() =>
            {
                string err = null;
                try
                {
                    FuelHelper.SwitchChannelAndRestart(targetId, snapshot);
                    ActiveProviderId = FuelHelper.ReadActiveProviderId();
                }
                catch (Exception ex) { err = ex.Message; }

                _form.BeginInvoke(new Action(() =>
                {
                    _isSwitching = false;
                    _form.SetSwitchingState(false, null);
                    UpdateTrayVisuals();
                    RebuildContextMenu();
                    _form.UpdateData(ActiveProviderId, _plusData, _providerResults, _lastUpdated);

                    if (err == null)
                        _trayIcon.ShowBalloonTip(3000,
                            Settings.T("Fueldex 已切换供油", "Fueldex Switched"),
                            Settings.T(label + " 供油中，Codex 桌面端已重启。", label + " is now active. Codex restarted."),
                            ToolTipIcon.Info);
                    else
                        MessageBox.Show(Settings.T("切换失败：", "Switch failed: ") + err, "Fueldex", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    FuelHelper.TrimMemory();
                }));
            });
        }

        private double GetActiveFuelPercent()
        {
            if (ActiveProviderId == "plus")
                return _plusData.Available ? Math.Max(0, 100 - _plusData.PrimaryUsedPercent) : 100;
            ProviderQuotaResult r;
            if (_providerResults.TryGetValue(ActiveProviderId, out r) && r.Available && r.HasFuelGauge)
                return r.RemainingPercent;
            return 100;
        }

        private void UpdateTrayVisuals()
        {
            double pct = GetActiveFuelPercent();
            try
            {
                var old = _trayIcon.Icon;
                _trayIcon.Icon = CreateFuelRingIcon(ActiveProviderId, pct);
                if (old != null) old.Dispose();
            }
            catch { }

            string label = ActiveProviderId == "plus" ? "Plus" : (FindProvider(ActiveProviderId) != null ? FindProvider(ActiveProviderId).Name : ActiveProviderId);
            string tip = string.Format(Settings.T("Fueldex · {0} 供油中 ({1:F0}%)", "Fueldex · {0} ({1:F0}%)"), label, pct);
            if (tip.Length > 63) tip = tip.Substring(0, 63);
            _trayIcon.Text = tip;
        }

        private Icon CreateFuelRingIcon(string activeId, double pct)
        {
            Color accent = Color.FromArgb(16, 185, 129);
            if (activeId != "plus")
            {
                var p = FindProvider(activeId);
                accent = p != null ? FuelHelper.ParseHexColor(p.ColorHex, Color.FromArgb(59, 130, 246)) : Color.FromArgb(59, 130, 246);
            }

            using (var bmp = new Bitmap(32, 32))
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.Clear(Color.Transparent);

                using (var basePath = GfxUtil.RoundedRect(new RectangleF(1, 1, 30, 30), 8))
                using (var bg = new SolidBrush(Color.FromArgb(245, 22, 24, 30)))
                using (var bp = new Pen(Color.FromArgb(90, 255, 255, 255), 1f))
                {
                    g.FillPath(bg, basePath);
                    g.DrawPath(bp, basePath);
                }

                using (var tp = new Pen(Color.FromArgb(62, 68, 82), 3.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawArc(tp, 6, 6, 20, 20, 140, 260);

                float sweep = (float)(260.0 * Math.Max(0.05, Math.Min(1.0, pct / 100.0)));
                Color arcColor = pct <= 15 ? Color.FromArgb(248, 113, 113) : accent;
                using (var fp = new Pen(arcColor, 3.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawArc(fp, 6, 6, 20, 20, 140, sweep);

                using (var db = new SolidBrush(Color.White))
                    g.FillEllipse(db, 13.5f, 13.5f, 5f, 5f);

                IntPtr hIcon = bmp.GetHicon();
                Icon result = (Icon)Icon.FromHandle(hIcon).Clone();
                DestroyIcon(hIcon);
                return result;
            }
        }
    }

    // =========================================================================
    // Scalable, Theme-Aware, Bilingual CodexBar Dashboard Form
    // =========================================================================
    public class DashboardForm : Form
    {
        private TrayAppContext _ctx;
        public bool SuppressAutoHide { get; set; }
        private bool _dragging = false;
        private Point _dragCursorStart;
        private Point _dragFormStart;

        private Panel _dotActive;
        private Label _lblTitle;
        private Label _lblActivePill;
        private PillButton _btnInterval;
        private PillButton _btnRefresh;
        private PillButton _btnGear;
        private Panel _scrollHost;
        private Label _lblFooter;

        private RoundedCard _cardPlus;
        private Label _lblPlusCredits;
        private PillButton _btnSwitchPlus;
        private Label _lblPlus5hVal;
        private PillBar _barPlus5h;
        private Label _lblPlus7dVal;
        private PillBar _barPlus7d;

        private class ApiCardUi
        {
            public string Id;
            public RoundedCard Card;
            public Label Title;
            public Label FuelVal;
            public PillButton SwitchBtn;
            public PillBar Bar;
            public Label MetricLeft;
            public Label MetricRight;
            public Color Accent;
        }
        private List<ApiCardUi> _cards = new List<ApiCardUi>();

        public DashboardForm(TrayAppContext ctx)
        {
            _ctx = ctx;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            DoubleBuffered = true;

            RebuildAll();
            BindDrag(this);
            Deactivate += (s, e) => { if (!SuppressAutoHide && !_dragging && Visible) { Hide(); FuelHelper.TrimMemory(); } };
        }

        private void BindDrag(Control ctrl)
        {
            ctrl.MouseDown += (sender, e) =>
            {
                if (e.Button != MouseButtons.Left) return;
                _dragging = true;
                _dragCursorStart = Cursor.Position;
                _dragFormStart = Location;
            };
            ctrl.MouseMove += (sender, e) =>
            {
                if (!_dragging) return;
                Point cur = Cursor.Position;
                Location = new Point(_dragFormStart.X + (cur.X - _dragCursorStart.X), _dragFormStart.Y + (cur.Y - _dragCursorStart.Y));
            };
            ctrl.MouseUp += (sender, e) =>
            {
                if (!_dragging) return;
                _dragging = false;
                if (Location != _dragFormStart)
                {
                    _ctx.Settings.WindowX = Left;
                    _ctx.Settings.WindowY = Top;
                    FuelHelper.SaveSettings(_ctx.Settings);
                }
            };
        }

        private int S(int px) { return (int)Math.Round(px * _ctx.Settings.EffectiveScale()); }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var t = _ctx.Theme;
            using (var pen = new Pen(t.Border, 1)) e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            using (var pen = new Pen(t.Divider, 1)) e.Graphics.DrawLine(pen, S(14), S(46), Width - S(14), S(46));
        }

        public void RebuildAll()
        {
            var s = _ctx.Settings;
            var t = _ctx.Theme;
            Controls.Clear();
            _cards.Clear();

            BackColor = t.WindowBg;
            ForeColor = t.TextPrimary;
            Font = s.MakeFont(1.0f, FontStyle.Regular);

            int count = s.Providers.Count;
            int contentH = S(132) + (count == 0 ? S(50) : count * S(94));
            int maxBodyH = S(420);
            int bodyH = Math.Min(contentH + S(6), maxBodyH);

            Width = S(392);
            Height = S(52) + bodyH + S(28);

            // Header bar
            _dotActive = new Panel { Location = new Point(S(15), S(19)), Size = new Size(S(8), S(8)), BackColor = t.AccentPlus };
            _dotActive.Paint += (sender, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                e.Graphics.Clear(_ctx.Theme.WindowBg);
                using (var b = new SolidBrush(_dotActive.BackColor)) e.Graphics.FillEllipse(b, 0, 0, _dotActive.Width - 1, _dotActive.Height - 1);
            };
            Controls.Add(_dotActive);

            _lblTitle = new Label
            {
                Text = "Fueldex",
                Font = s.MakeFont(1.2f, FontStyle.Bold),
                ForeColor = t.TextPrimary,
                BackColor = t.WindowBg,
                Location = new Point(S(28), S(12)),
                AutoSize = true,
                Cursor = Cursors.SizeAll
            };
            BindDrag(_lblTitle);
            _lblTitle.DoubleClick += (sender, e) => _ctx.ResetDashboardPosition();
            Controls.Add(_lblTitle);

            _lblActivePill = new Label
            {
                Text = s.T("Plus 供油中", "Plus Active"),
                Font = s.MakeFont(0.84f, FontStyle.Regular),
                ForeColor = t.TextSecondary,
                BackColor = t.PillBg,
                Location = new Point(S(100), S(14)),
                AutoSize = true,
                Padding = new Padding(S(6), S(2), S(6), S(2)),
                Cursor = Cursors.SizeAll
            };
            BindDrag(_lblActivePill);
            Controls.Add(_lblActivePill);

            int btnH = S(24);
            int wInt = S(48), wRef = S(30), wGear = S(30), gap = S(5);
            int rightEdge = Width - S(14);

            _btnGear = new PillButton
            {
                Text = "⚙",
                Font = new Font("Segoe UI Symbol", (float)(9.5 * s.EffectiveScale())),
                Location = new Point(rightEdge - wGear, S(11)),
                Size = new Size(wGear, btnH),
                CornerRadius = S(6),
                PillBg = t.PillBg, PillHoverBg = t.PillHoverBg, PillFg = t.TextPrimary
            };
            _btnGear.Click += (sender, e) => ShowGearMenu();
            Controls.Add(_btnGear);

            _btnRefresh = new PillButton
            {
                Text = "↻",
                Font = new Font("Segoe UI Symbol", (float)(9.5 * s.EffectiveScale()), FontStyle.Bold),
                Location = new Point(rightEdge - wGear - gap - wRef, S(11)),
                Size = new Size(wRef, btnH),
                CornerRadius = S(6),
                PillBg = t.PillBg, PillHoverBg = t.PillHoverBg, PillFg = t.TextPrimary
            };
            _btnRefresh.Click += (sender, e) => _ctx.TriggerRefresh();
            Controls.Add(_btnRefresh);

            _btnInterval = new PillButton
            {
                Text = "5m ▾",
                Font = s.MakeFont(0.84f, FontStyle.Regular),
                Location = new Point(rightEdge - wGear - gap - wRef - gap - wInt, S(11)),
                Size = new Size(wInt, btnH),
                CornerRadius = S(6),
                PillBg = t.PillBg, PillHoverBg = t.PillHoverBg, PillFg = t.TextPrimary
            };
            _btnInterval.Click += (sender, e) => ShowIntervalMenu();
            Controls.Add(_btnInterval);
            UpdateIntervalLabel();

            _scrollHost = new Panel
            {
                Location = new Point(S(10), S(52)),
                Size = new Size(Width - S(20), bodyH),
                BackColor = t.WindowBg,
                AutoScroll = contentH > maxBodyH
            };
            Controls.Add(_scrollHost);

            _lblFooter = new Label
            {
                Text = s.T("上次测油量：--  ·  点右上角 ⚙ 打开设置", "Updated: --  ·  Click ⚙ for Settings"),
                Font = s.MakeFont(0.80f, FontStyle.Regular),
                ForeColor = t.TextDim,
                BackColor = t.WindowBg,
                Location = new Point(S(14), Height - S(22)),
                Size = new Size(Width - S(28), S(16)),
                Cursor = Cursors.SizeAll
            };
            BindDrag(_lblFooter);
            Controls.Add(_lblFooter);

            BuildCardsInsideScroll(contentH > maxBodyH);
            Invalidate();
        }

        private void BuildCardsInsideScroll(bool needScroll)
        {
            var s = _ctx.Settings;
            var t = _ctx.Theme;
            int cardW = _scrollHost.Width - S(8) - (needScroll ? 18 : 0);
            int y = S(2);

            // Card 0: ChatGPT Plus
            _cardPlus = new RoundedCard { Location = new Point(S(4), y), Size = new Size(cardW, S(124)), FillColor = t.CardBg, BorderColor = t.Border, BackColor = t.WindowBg, CornerRadius = S(10) };
            _scrollHost.Controls.Add(_cardPlus);

            _cardPlus.Controls.Add(CreateDot(t.AccentPlus, S(12), S(15), t.CardBg));
            _cardPlus.Controls.Add(new Label
            {
                Text = "ChatGPT Plus",
                Font = s.MakeFont(1.0f, FontStyle.Bold),
                ForeColor = t.TextPrimary, BackColor = t.CardBg,
                Location = new Point(S(24), S(10)), AutoSize = true
            });

            _lblPlusCredits = new Label
            {
                Text = "",
                Font = s.MakeFont(0.82f, FontStyle.Regular),
                ForeColor = t.TextDim, BackColor = t.CardBg,
                Location = new Point(S(126), S(12)), AutoSize = true
            };
            _cardPlus.Controls.Add(_lblPlusCredits);

            int swW = S(68), swH = S(22);
            _btnSwitchPlus = new PillButton { Text = s.T("切换", "Use"), Font = s.MakeFont(0.84f, FontStyle.Regular), Location = new Point(cardW - swW - S(10), S(8)), Size = new Size(swW, swH), CornerRadius = S(6) };
            _btnSwitchPlus.Click += (sender, e) => _ctx.TriggerSwitch("plus");
            _cardPlus.Controls.Add(_btnSwitchPlus);

            _cardPlus.Controls.Add(new Label { Text = s.T("5h 窗口", "5h Window"), Font = s.MakeFont(0.86f, FontStyle.Regular), ForeColor = t.TextSecondary, BackColor = t.CardBg, Location = new Point(S(12), S(38)), AutoSize = true });
            _lblPlus5hVal = new Label { Text = "--", Font = s.MakeFont(0.86f, FontStyle.Regular), ForeColor = t.TextPrimary, BackColor = t.CardBg, Location = new Point(S(88), S(38)), Size = new Size(cardW - S(100), S(18)), TextAlign = ContentAlignment.MiddleRight };
            _cardPlus.Controls.Add(_lblPlus5hVal);

            _barPlus5h = new PillBar { Location = new Point(S(12), S(59)), Width = cardW - S(24), Height = Math.Max(5, S(6)), FillColor = t.AccentPlus, TrackColor = t.TrackBg };
            _cardPlus.Controls.Add(_barPlus5h);

            _cardPlus.Controls.Add(new Label { Text = s.T("7d 周限", "7d Weekly"), Font = s.MakeFont(0.86f, FontStyle.Regular), ForeColor = t.TextSecondary, BackColor = t.CardBg, Location = new Point(S(12), S(76)), AutoSize = true });
            _lblPlus7dVal = new Label { Text = "--", Font = s.MakeFont(0.86f, FontStyle.Regular), ForeColor = t.TextPrimary, BackColor = t.CardBg, Location = new Point(S(88), S(76)), Size = new Size(cardW - S(100), S(18)), TextAlign = ContentAlignment.MiddleRight };
            _cardPlus.Controls.Add(_lblPlus7dVal);

            _barPlus7d = new PillBar { Location = new Point(S(12), S(97)), Width = cardW - S(24), Height = Math.Max(5, S(6)), FillColor = t.AccentPlus, TrackColor = t.TrackBg };
            _cardPlus.Controls.Add(_barPlus7d);

            y += S(132);

            foreach (var p in s.Providers)
            {
                var cap = p;
                Color accent = FuelHelper.ParseHexColor(p.ColorHex, Color.FromArgb(59, 130, 246));

                var card = new RoundedCard { Location = new Point(S(4), y), Size = new Size(cardW, S(86)), FillColor = t.CardBg, BorderColor = t.Border, BackColor = t.WindowBg, CornerRadius = S(10) };
                _scrollHost.Controls.Add(card);

                card.Controls.Add(CreateDot(accent, S(12), S(15), t.CardBg));

                var lblName = new Label
                {
                    Text = string.IsNullOrEmpty(p.Name) ? p.Id : p.Name,
                    Font = s.MakeFont(0.98f, FontStyle.Bold),
                    ForeColor = t.TextPrimary, BackColor = t.CardBg,
                    Location = new Point(S(24), S(10)), AutoSize = true
                };
                card.Controls.Add(lblName);

                var lblFuel = new Label
                {
                    Text = s.T("读取中...", "Loading..."),
                    Font = s.MakeFont(0.92f, FontStyle.Bold),
                    ForeColor = accent, BackColor = t.CardBg,
                    Location = new Point(S(94), S(11)),
                    Size = new Size(cardW - swW - S(110), S(18)),
                    TextAlign = ContentAlignment.MiddleRight
                };
                card.Controls.Add(lblFuel);

                var btnSw = new PillButton { Text = s.T("切换", "Use"), Font = s.MakeFont(0.84f, FontStyle.Regular), Location = new Point(cardW - swW - S(10), S(8)), Size = new Size(swW, swH), CornerRadius = S(6) };
                btnSw.Click += (sender, e) => _ctx.TriggerSwitch(cap.Id);
                card.Controls.Add(btnSw);

                var bar = new PillBar { Location = new Point(S(12), S(38)), Width = cardW - S(24), Height = Math.Max(5, S(6)), FillColor = accent, TrackColor = t.TrackBg };
                card.Controls.Add(bar);

                int halfW = (cardW - S(24)) / 2;
                var mLeft = new Label
                {
                    Text = "", Font = s.MakeFont(0.84f, FontStyle.Regular),
                    ForeColor = t.TextSecondary, BackColor = t.CardBg,
                    Location = new Point(S(12), S(54)), Size = new Size(halfW + S(24), S(18))
                };
                card.Controls.Add(mLeft);

                var mRight = new Label
                {
                    Text = "", Font = s.MakeFont(0.84f, FontStyle.Regular),
                    ForeColor = t.TextSecondary, BackColor = t.CardBg,
                    Location = new Point(S(12) + halfW + S(24), S(54)), Size = new Size(halfW - S(24), S(18)),
                    TextAlign = ContentAlignment.MiddleRight
                };
                card.Controls.Add(mRight);

                _cards.Add(new ApiCardUi
                {
                    Id = p.Id, Card = card, Title = lblName, FuelVal = lblFuel,
                    SwitchBtn = btnSw, Bar = bar, MetricLeft = mLeft, MetricRight = mRight, Accent = accent
                });
                y += S(94);
            }

            if (s.Providers.Count == 0)
            {
                _scrollHost.Controls.Add(new Label
                {
                    Text = s.T("尚未配置第三方 API，点右上角 ⚙ → 设置 添加。", "No custom APIs configured. Click ⚙ -> Settings to add."),
                    Font = s.MakeFont(0.88f, FontStyle.Regular),
                    ForeColor = t.TextDim, BackColor = t.WindowBg,
                    Location = new Point(S(10), y + S(6)), Size = new Size(cardW - S(20), S(38))
                });
            }
        }

        private Panel CreateDot(Color c, int x, int y, Color parentBg)
        {
            int sz = Math.Max(6, S(7));
            var p = new Panel { Location = new Point(x, y), Size = new Size(sz, sz), BackColor = parentBg };
            p.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var b = new SolidBrush(c)) e.Graphics.FillEllipse(b, 0, 0, sz - 1, sz - 1);
            };
            return p;
        }

        public void UpdateIntervalLabel()
        {
            int m = _ctx.Settings.RefreshMinutes;
            _btnInterval.Text = m == 0 ? _ctx.Settings.T("手动 ▾", "Off ▾") : (m + "m ▾");
            _btnInterval.Invalidate();
        }

        private void ShowIntervalMenu()
        {
            SuppressAutoHide = true;
            var s = _ctx.Settings;
            var menu = new ContextMenuStrip { Renderer = new ThemeMenuRenderer(_ctx.Theme) };
            int[] vals = { 0, 1, 5, 15 };
            string[] names = { s.T("手动刷新", "Manual"), s.T("每 1 分钟", "Every 1 min"), s.T("每 5 分钟", "Every 5 min"), s.T("每 15 分钟", "Every 15 min") };
            for (int i = 0; i < vals.Length; i++)
            {
                int v = vals[i];
                var mi = new ToolStripMenuItem(names[i]) { Checked = s.RefreshMinutes == v };
                mi.Click += (sender, e) => { s.RefreshMinutes = v; _ctx.ApplyRefreshInterval(); };
                menu.Items.Add(mi);
            }
            menu.Closed += (sender, e) => { SuppressAutoHide = false; };
            menu.Show(_btnInterval, new Point(0, _btnInterval.Height + 4));
        }

        private void ShowGearMenu()
        {
            SuppressAutoHide = true;
            var s = _ctx.Settings;
            var menu = new ContextMenuStrip { Renderer = new ThemeMenuRenderer(_ctx.Theme) };
            var m0 = new ToolStripMenuItem(s.T("外观 / 字体 / 语言设置...", "Appearance, Font & Language..."));
            m0.Click += (sender, e) => _ctx.OpenSettings(0);
            var m1 = new ToolStripMenuItem(s.T("自定义显示指标与预警...", "Metrics & Low-Fuel Alerts..."));
            m1.Click += (sender, e) => _ctx.OpenSettings(1);
            var m2 = new ToolStripMenuItem(s.T("管理油路接口（增删 API）...", "Manage API Providers..."));
            m2.Click += (sender, e) => _ctx.OpenSettings(2);
            var m3 = new ToolStripMenuItem(s.T("打开 .codex 目录", "Open .codex Folder"));
            m3.Click += (sender, e) => { try { Process.Start("explorer.exe", FuelHelper.CodexDir); } catch { } };
            var m4 = new ToolStripMenuItem(s.T("隐藏到托盘", "Hide to Tray"));
            m4.Click += (sender, e) => { Hide(); FuelHelper.TrimMemory(); };

            menu.Items.Add(m0);
            menu.Items.Add(m1);
            menu.Items.Add(m2);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(m3);
            menu.Items.Add(m4);
            menu.Closed += (sender, e) => { SuppressAutoHide = false; };
            menu.Show(_btnGear, new Point(_btnGear.Width - 200, _btnGear.Height + 4));
        }

        public void SetLoadingState(bool loading)
        {
            _btnRefresh.Enabled = !loading;
            _btnRefresh.Text = loading ? "·" : "↻";
            _btnRefresh.Invalidate();
        }

        public void SetSwitchingState(bool switching, string msg)
        {
            _btnSwitchPlus.Enabled = !switching;
            foreach (var c in _cards) c.SwitchBtn.Enabled = !switching;
            if (switching && !string.IsNullOrEmpty(msg))
            {
                _lblFooter.Text = msg;
                _lblFooter.ForeColor = Color.FromArgb(217, 119, 6);
            }
            else _lblFooter.ForeColor = _ctx.Theme.TextDim;
        }

        public void UpdateData(string activeId, PlusQuotaData plus, Dictionary<string, ProviderQuotaResult> results, DateTime updated)
        {
            var s = _ctx.Settings;
            var t = _ctx.Theme;
            var m = s.Metrics;
            bool isEn = s.IsEn();

            if (activeId == "plus")
            {
                _dotActive.BackColor = t.AccentPlus;
                _lblActivePill.Text = s.T("Plus 供油中", "Plus Active");
            }
            else
            {
                var ap = _ctx.FindProvider(activeId);
                _dotActive.BackColor = ap != null ? FuelHelper.ParseHexColor(ap.ColorHex, Color.FromArgb(59, 130, 246)) : Color.FromArgb(59, 130, 246);
                string n = ap != null ? ap.Name : activeId;
                _lblActivePill.Text = n + s.T(" 供油中", " Active");
            }
            _dotActive.Invalidate();

            StyleSwitch(_btnSwitchPlus, activeId == "plus", t.AccentPlus);
            _cardPlus.BorderColor = activeId == "plus" ? Color.FromArgb(140, t.AccentPlus.R, t.AccentPlus.G, t.AccentPlus.B) : t.Border;
            _cardPlus.Invalidate();

            if (plus.Available)
            {
                int rem5h = Math.Max(0, 100 - plus.PrimaryUsedPercent);
                int rem7d = Math.Max(0, 100 - plus.SecondaryUsedPercent);
                _lblPlusCredits.Text = (m.ShowPlusResetCredits && plus.ResetCreditsAvailable > 0)
                    ? string.Format(s.T("· 免费重置 {0}", "· {0} free resets"), plus.ResetCreditsAvailable) : "";

                _lblPlus5hVal.Text = string.Format("{0}%  ·  {1}", rem5h, FuelHelper.FormatResetShort(plus.PrimaryResetsAt, isEn));
                _barPlus5h.Percent = rem5h;
                _barPlus5h.FillColor = rem5h <= 15 ? Color.FromArgb(239, 68, 68) : t.AccentPlus;
                _barPlus5h.Invalidate();

                _lblPlus7dVal.Text = string.Format("{0}%  ·  {1}", rem7d, FuelHelper.FormatResetShort(plus.SecondaryResetsAt, isEn));
                _barPlus7d.Percent = rem7d;
                _barPlus7d.FillColor = rem7d <= 15 ? Color.FromArgb(245, 158, 11) : t.AccentPlus;
                _barPlus7d.Invalidate();
            }
            else
            {
                _lblPlus5hVal.Text = string.IsNullOrEmpty(plus.Error) ? s.T("测油中...", "Checking...") : plus.Error;
                _lblPlus7dVal.Text = "--";
            }

            foreach (var c in _cards)
            {
                bool isAct = string.Equals(activeId, c.Id, StringComparison.OrdinalIgnoreCase);
                StyleSwitch(c.SwitchBtn, isAct, c.Accent);
                c.Card.BorderColor = isAct ? Color.FromArgb(140, c.Accent.R, c.Accent.G, c.Accent.B) : t.Border;
                c.Card.Invalidate();

                ProviderQuotaResult r;
                if (results != null && results.TryGetValue(c.Id, out r))
                {
                    if (!r.Available)
                    {
                        c.FuelVal.Text = s.T("离线", "Offline");
                        c.FuelVal.ForeColor = Color.FromArgb(239, 68, 68);
                        c.Bar.Percent = 0; c.Bar.Invalidate();
                        c.MetricLeft.Text = r.Error ?? s.T("连接失败", "Failed");
                        c.MetricRight.Text = "";
                        continue;
                    }

                    c.FuelVal.ForeColor = c.Accent;
                    if (r.HasFuelGauge)
                    {
                        string prefix = r.IsEstimatedBudget ? s.T("估计剩余 ", "Est. ") : "";
                        c.FuelVal.Text = string.Format("{0}{1}{2:F2} / {1}{3:F0}", prefix, r.Currency, r.RemainingAmount, r.TotalAmount);
                        c.Bar.Percent = r.RemainingPercent;
                        c.Bar.FillColor = r.RemainingPercent <= s.LowFuelPercentAlert ? Color.FromArgb(239, 68, 68) : c.Accent;
                        c.Bar.Invalidate();
                    }
                    else
                    {
                        c.FuelVal.Text = r.StatusNote ?? s.T("在线", "Online");
                        c.Bar.Percent = 100; c.Bar.FillColor = t.TrackBg; c.Bar.Invalidate();
                    }

                    var leftParts = new List<string>();
                    var rightParts = new List<string>();

                    if (m.ShowTokens && (r.InputTokens > 0 || r.OutputTokens > 0))
                        leftParts.Add(string.Format(s.T("输入 {0} · 输出 {1}", "In {0} · Out {1}"), FuelHelper.FormatTokens(r.InputTokens), FuelHelper.FormatTokens(r.OutputTokens)));
                    if (m.ShowCacheHit && r.CacheHitRate >= 0)
                        leftParts.Add(string.Format(s.T("命中 {0:F0}%", "Hit {0:F0}%"), r.CacheHitRate));
                    if (m.ShowModelTag && !string.IsNullOrEmpty(r.DefaultModel))
                        leftParts.Add(r.DefaultModel);

                    if (m.ShowRequests && r.RequestCount > 0)
                        rightParts.Add(r.RequestCount + s.T(" 次", " reqs"));
                    if (m.ShowSpent && r.HasFuelGauge)
                        rightParts.Add(string.Format("{0}{1}{2:F2}", r.IsEstimatedBudget ? s.T("估计消耗 ", "~") : s.T("已用 ", "-"), r.Currency, r.SpentAmount));
                    if (m.ShowLiveSpeed && r.LiveTps >= 0)
                        rightParts.Add(string.Format("{0:F1}t/s", r.LiveTps));

                    c.MetricLeft.Text = string.Join(" · ", leftParts);
                    c.MetricRight.Text = string.Join(" · ", rightParts);
                }
            }

            if (updated > DateTime.MinValue)
                _lblFooter.Text = string.Format(s.T("Fueldex v1.1.0 · 上次测油：{0:HH:mm:ss} · ⚙ 设置", "Fueldex v1.1.0 · {0:HH:mm:ss} · ⚙ Settings"), updated);
        }

        private void StyleSwitch(PillButton b, bool active, Color accent)
        {
            var t = _ctx.Theme;
            var s = _ctx.Settings;
            if (active)
            {
                b.Text = s.T("✓ 供油中", "✓ Active");
                b.PillBg = Color.FromArgb(t.IsLight ? 28 : 42, accent.R, accent.G, accent.B);
                b.PillHoverBg = Color.FromArgb(t.IsLight ? 44 : 60, accent.R, accent.G, accent.B);
                b.PillFg = accent;
                b.PillBorder = Color.FromArgb(110, accent.R, accent.G, accent.B);
            }
            else
            {
                b.Text = s.T("切换", "Use");
                b.PillBg = t.PillBg;
                b.PillHoverBg = t.PillHoverBg;
                b.PillFg = t.TextPrimary;
                b.PillBorder = Color.Transparent;
            }
            b.Invalidate();
        }
    }

    // =========================================================================
    // Channel Switch Confirmation Dialog
    // =========================================================================
    public class SwitchConfirmDialog : Form
    {
        private CheckBox _chkDontAsk;
        public bool DontAskAgain { get { return _chkDontAsk != null && _chkDontAsk.Checked; } }

        public SwitchConfirmDialog(AppSettings s, ThemePalette t, string fromLabel, string targetLabel, Color targetAccent, bool sameChannel, bool codexRunning)
        {
            Text = s.T("Fueldex · 确认切换", "Fueldex · Confirm Switch");
            ClientSize = new Size(436, 268);
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            TopMost = true;
            KeyPreview = true;
            BackColor = t.WindowBg;
            ForeColor = t.TextPrimary;
            Font = new Font("Microsoft YaHei UI", 8.8f);

            KeyDown += (sender, e) =>
            {
                if (e.KeyCode == Keys.Escape)
                {
                    DialogResult = DialogResult.Cancel;
                    Close();
                }
            };

            Controls.Add(new Label
            {
                Text = sameChannel
                    ? s.T("确认重新应用当前通道配置？", "Reapply active channel configuration?")
                    : s.T("确认切换 Codex 通道？", "Switch Codex channel?"),
                Location = new Point(18, 16),
                Size = new Size(400, 24),
                ForeColor = t.TextPrimary,
                BackColor = t.WindowBg,
                Font = new Font("Microsoft YaHei UI", 10.5f, FontStyle.Bold)
            });

            Controls.Add(new Label
            {
                Text = sameChannel
                    ? (targetLabel + s.T("（当前生效通道）", " (Active Channel)"))
                    : (fromLabel + "  →  " + targetLabel),
                Location = new Point(18, 42),
                Size = new Size(400, 22),
                ForeColor = targetAccent,
                BackColor = t.WindowBg,
                Font = new Font("Microsoft YaHei UI", 9.0f, FontStyle.Bold)
            });

            Color cardFill = codexRunning
                ? (t.IsLight ? Color.FromArgb(255, 251, 235) : Color.FromArgb(42, 34, 22))
                : t.CardBg;
            Color cardBorder = codexRunning
                ? (t.IsLight ? Color.FromArgb(252, 211, 77) : Color.FromArgb(120, 82, 28))
                : t.Border;
            Color headColor = codexRunning
                ? (t.IsLight ? Color.FromArgb(180, 83, 9) : Color.FromArgb(251, 191, 36))
                : t.TextPrimary;

            var card = new RoundedCard
            {
                Location = new Point(18, 72),
                Size = new Size(400, 132),
                FillColor = cardFill,
                BorderColor = cardBorder,
                BackColor = t.WindowBg
            };
            Controls.Add(card);

            card.Controls.Add(new Label
            {
                Text = codexRunning
                    ? s.T("⚠ 检测到 Codex 桌面端正在运行", "⚠ Codex Desktop is currently running")
                    : s.T("当前未检测到运行中的 Codex 进程", "Codex Desktop is not running"),
                Location = new Point(14, 12),
                Size = new Size(372, 22),
                ForeColor = headColor,
                BackColor = cardFill,
                Font = new Font("Microsoft YaHei UI", 9.0f, FontStyle.Bold)
            });

            card.Controls.Add(new Label
            {
                Text = codexRunning
                    ? s.T("1. 切换将结束当前 Codex 进程并重启，请先确认没有正在执行的任务。\r\n2. 切换后请新建对话以使用新通道（旧对话仍沿用创建时的原通道，可用 @ 引用上下文）。",
                          "1. Switching will close and restart Codex Desktop. Please verify no tasks are in progress.\r\n2. Start a new thread to use the new channel (existing threads keep their original provider; use @ to reference context).")
                    : s.T("1. 确认后将更新 config.toml 并启动 Codex 桌面端，不修改 Plus 登录态。\r\n2. 启动后请新建对话以使用新通道（旧对话仍沿用创建时的原通道，可用 @ 引用上下文）。",
                          "1. Confirming will update config.toml and launch Codex Desktop without touching your Plus login.\r\n2. Start a new thread to use the new channel (existing threads keep their original provider; use @ to reference context)."),
                Location = new Point(14, 38),
                Size = new Size(372, 84),
                ForeColor = codexRunning ? t.TextPrimary : t.TextSecondary,
                BackColor = cardFill,
                Font = new Font("Microsoft YaHei UI", 8.5f)
            });

            _chkDontAsk = new CheckBox
            {
                Text = s.T("下次切换不再提示", "Don't ask again"),
                Location = new Point(18, 224),
                AutoSize = true,
                ForeColor = t.TextDim,
                BackColor = t.WindowBg,
                Font = new Font("Microsoft YaHei UI", 8.2f)
            };
            Controls.Add(_chkDontAsk);

            var btnCancel = new PillButton
            {
                Text = s.T("取消", "Cancel"),
                Location = new Point(236, 218),
                Size = new Size(84, 30),
                CornerRadius = 7,
                PillBg = t.PillBg,
                PillHoverBg = t.PillHoverBg,
                PillFg = t.TextPrimary,
                Font = new Font("Microsoft YaHei UI", 8.6f, FontStyle.Bold)
            };
            btnCancel.Click += (sender, e) => { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(btnCancel);

            var btnConfirm = new PillButton
            {
                Text = s.T("确认切换", "Switch Now"),
                Location = new Point(328, 218),
                Size = new Size(90, 30),
                CornerRadius = 7,
                PillBg = targetAccent,
                PillHoverBg = Color.FromArgb(Math.Max(0, targetAccent.R - 18), Math.Max(0, targetAccent.G - 18), Math.Max(0, targetAccent.B - 18)),
                PillFg = Color.White,
                Font = new Font("Microsoft YaHei UI", 8.6f, FontStyle.Bold)
            };
            btnConfirm.Click += (sender, e) => { DialogResult = DialogResult.OK; Close(); };
            Controls.Add(btnConfirm);
        }
    }

    // =========================================================================
    // Compact Unified Tabbed Settings Form (Zero wasted space!)
    // =========================================================================
    public class UnifiedSettingsForm : Form
    {
        private AppSettings _s;
        private ThemePalette _t;
        public bool ProvidersChanged { get; private set; }

        private PillButton[] _tabBtns = new PillButton[3];
        private Panel[] _tabPanels = new Panel[3];
        private int _activeTab = 0;

        // Tab 0: Appearance & Language
        private ComboBox _cbLang, _cbTheme, _cbFont, _cbFontSize, _cbScale, _cbHotkey;
        private CheckBox _chkLinkScale, _chkAutoStart, _chkConfirmSwitch;

        // Tab 1: Metrics & Alerts
        private CheckBox _cTok, _cReq, _cSpent, _cHit, _cSpeed, _cModel, _cPlusReset;
        private TextBox _tbAlertUsd, _tbAlertPct;

        // Tab 2: Providers
        private ListBox _listBox;
        private TextBox _tbId, _tbName, _tbUrl, _tbKey, _tbModel;
        private TextBox _tbInitBudget, _tbCurr, _tbPIn, _tbPHit, _tbPOut;
        private ComboBox _cbMode, _cbColor;
        private CheckBox _chkWs, _chkLocalBudget;
        private Control[] _budgetControls;
        private Label _lblTest;
        private PillButton _btnTest;
        private int _selectedIdx = -1;

        private static readonly string[] ThemeIds = { "silver", "dark", "navy", "paper" };
        private static readonly string[] ColorHexes = { "#3B82F6", "#8B5CF6", "#F59E0B", "#EC4899", "#06B6D4", "#14B8A6" };
        private static readonly string[] ModeValues = { "auto", "openai_billing", "usage_usd", "usage_budget", "none" };
        private static readonly float[] FontSizes = { 8f, 8.5f, 9f, 9.5f, 10f, 11f, 12f, 13f };
        private static readonly double[] ScaleVals = { 0.9, 1.0, 1.15, 1.3 };
        private static readonly string[] HotkeyVals = { "None", "Ctrl+Alt+F", "Ctrl+Shift+F", "Alt+F", "Alt+Q", "Ctrl+Alt+Q", "Ctrl+Alt+G" };

        public UnifiedSettingsForm(AppSettings s, ThemePalette t, int initialTab)
        {
            _s = s;
            _t = t;
            Text = s.T("Fueldex 设置 · v1.1.0", "Fueldex Settings · v1.1.0");
            ClientSize = new Size(588, 398);
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            BackColor = t.WindowBg;
            ForeColor = t.TextPrimary;
            Font = new Font("Microsoft YaHei UI", 8.8f);

            BuildShell();
            BuildTabAppearance();
            BuildTabMetrics();
            BuildTabProviders();

            SwitchTab(initialTab);
        }

        private void BuildShell()
        {
            // Top segmented tab bar (compact, zero waste)
            string[] labels =
            {
                _s.T("外观与语言", "Appearance"),
                _s.T("指标与预警", "Metrics & Alerts"),
                _s.T("油路接口", "API Providers")
            };

            int tx = 14;
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                var b = new PillButton
                {
                    Text = labels[i],
                    Location = new Point(tx, 12),
                    Size = new Size(116, 28),
                    CornerRadius = 7,
                    Font = new Font("Microsoft YaHei UI", 8.8f, FontStyle.Bold)
                };
                b.Click += (sender, e) => SwitchTab(idx);
                Controls.Add(b);
                _tabBtns[i] = b;
                tx += 122;

                var p = new Panel { Location = new Point(14, 48), Size = new Size(560, 302), BackColor = _t.WindowBg, Visible = false };
                Controls.Add(p);
                _tabPanels[i] = p;
            }

            // Top-right inline status toast (for Test / Save feedback without taking vertical space)
            _lblTest = new Label
            {
                Text = "",
                Location = new Point(382, 16),
                Size = new Size(192, 20),
                TextAlign = ContentAlignment.MiddleRight,
                ForeColor = Color.FromArgb(37, 99, 235),
                BackColor = _t.WindowBg,
                Font = new Font("Microsoft YaHei UI", 8.2f, FontStyle.Bold)
            };
            Controls.Add(_lblTest);

            // Global bottom bar: Copyright + GitHub on left, Cancel + Save on right
            Controls.Add(new Label
            {
                Text = "Fueldex v1.1.0 · © 2026 Charlie · MIT ·",
                Location = new Point(16, 365),
                AutoSize = true,
                ForeColor = _t.TextDim,
                BackColor = _t.WindowBg,
                Font = new Font("Segoe UI", 8.2f)
            });

            var lnkGh = new LinkLabel
            {
                Text = "GitHub ↗",
                Location = new Point(236, 365),
                AutoSize = true,
                BackColor = _t.WindowBg,
                LinkColor = Color.FromArgb(37, 99, 235),
                ActiveLinkColor = Color.FromArgb(59, 130, 246),
                VisitedLinkColor = Color.FromArgb(37, 99, 235),
                LinkBehavior = LinkBehavior.HoverUnderline,
                Font = new Font("Segoe UI", 8.2f)
            };
            lnkGh.LinkClicked += (sender, e) =>
            {
                try { Process.Start("https://github.com/Charlie-is-charlie/Fueldex"); } catch { }
            };
            Controls.Add(lnkGh);

            var btnCancel = MakeBtn(_s.T("取消", "Cancel"), 400, 359, 80, _t.PillBg, _t.TextPrimary);
            btnCancel.Click += (sender, e) => { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(btnCancel);

            var btnApply = MakeBtn(_s.T("应用并保存", "Save & Apply"), 486, 359, 88, _t.AccentPlus, Color.White);
            btnApply.Click += (sender, e) => ApplyAndClose();
            Controls.Add(btnApply);
        }

        private void SwitchTab(int idx)
        {
            _activeTab = idx;
            for (int i = 0; i < 3; i++)
            {
                bool act = (i == idx);
                _tabPanels[i].Visible = act;
                _tabBtns[i].PillBg = act ? _t.AccentPlus : _t.PillBg;
                _tabBtns[i].PillHoverBg = act ? _t.AccentPlus : _t.PillHoverBg;
                _tabBtns[i].PillFg = act ? Color.White : _t.TextSecondary;
                _tabBtns[i].Invalidate();
            }
        }

        private void BuildTabAppearance()
        {
            var host = _tabPanels[0];
            var card = new RoundedCard { Location = new Point(0, 4), Size = new Size(560, 294), FillColor = _t.CardBg, BorderColor = _t.Border, BackColor = _t.WindowBg };
            host.Controls.Add(card);

            int lx = 18, rx = 290, y = 14;

            // Row 1: Language + Theme
            AddLbl(card, _s.T("界面语言 (Language)", "Language"), lx, y);
            _cbLang = MakeCombo(card, lx, y + 20, 246, new[] { "简体中文", "English" });
            _cbLang.SelectedIndex = _s.IsEn() ? 1 : 0;

            AddLbl(card, _s.T("外观配色 (Theme)", "Color Theme"), rx, y);
            _cbTheme = MakeCombo(card, rx, y + 20, 246, new[]
            {
                _s.T("银白极简 (Silver)", "Silver Light"),
                _s.T("石墨暗黑 (Dark)", "Graphite Dark"),
                _s.T("午夜海蓝 (Navy)", "Midnight Navy"),
                _s.T("暖纸护眼 (Paper)", "Warm Paper")
            });
            int ti = Array.IndexOf(ThemeIds, (_s.Theme ?? "silver").ToLowerInvariant());
            _cbTheme.SelectedIndex = ti >= 0 ? ti : 0;

            y += 56;

            // Row 2: Font Family + Font Size
            AddLbl(card, _s.T("界面字体 (Font Family)", "Font Family"), lx, y);
            _cbFont = MakeCombo(card, lx, y + 20, 246, _s.IsEn() ? FuelHelper.FontLabelsEn : FuelHelper.FontLabelsZh);
            int fi = Array.IndexOf(FuelHelper.FontChoices, _s.FontFamily);
            _cbFont.SelectedIndex = fi >= 0 ? fi : 0;

            AddLbl(card, _s.T("基础字号 (Font Size)", "Font Size"), rx, y);
            var szItems = new List<string>();
            int selSz = 2;
            for (int i = 0; i < FontSizes.Length; i++)
            {
                szItems.Add(FontSizes[i].ToString("G") + " pt");
                if (Math.Abs(FontSizes[i] - _s.FontSize) < 0.25f) selSz = i;
            }
            _cbFontSize = MakeCombo(card, rx, y + 20, 246, szItems.ToArray());
            _cbFontSize.SelectedIndex = selSz;

            y += 56;

            // Row 3: Window Scale + Global Toggle Hotkey
            AddLbl(card, _s.T("总界面大小 (Window Scale)", "Window Scale"), lx, y);
            _cbScale = MakeCombo(card, lx, y + 20, 246, new[]
            {
                _s.T("紧凑 (90%)", "Compact (90%)"),
                _s.T("标准 (100%)", "Standard (100%)"),
                _s.T("舒适 (115%)", "Comfortable (115%)"),
                _s.T("大号 (130%)", "Large (130%)")
            });
            int si = 1;
            for (int i = 0; i < ScaleVals.Length; i++) if (Math.Abs(ScaleVals[i] - _s.UiScale) < 0.05) si = i;
            _cbScale.SelectedIndex = si;

            AddLbl(card, _s.T("快捷键呼出油表 (Hotkey)", "Toggle Hotkey"), rx, y);
            _cbHotkey = MakeCombo(card, rx, y + 20, 246, new[]
            {
                _s.T("关闭 (None)", "Disabled (None)"),
                _s.T("Ctrl + Alt + F（默认）", "Ctrl + Alt + F (Default)"),
                "Ctrl + Shift + F",
                "Alt + F",
                "Alt + Q",
                "Ctrl + Alt + Q",
                "Ctrl + Alt + G"
            });
            int hi = 1;
            for (int i = 0; i < HotkeyVals.Length; i++)
                if (string.Equals(HotkeyVals[i], _s.ToggleHotkey ?? "Ctrl+Alt+F", StringComparison.OrdinalIgnoreCase)) { hi = i; break; }
            _cbHotkey.SelectedIndex = hi;

            y += 58;

            // Row 4: Auto-scale + Switch Confirmation
            _chkLinkScale = new CheckBox
            {
                Text = _s.T("界面大小与字号自动联动（推荐）", "Auto-scale with font size"),
                Checked = _s.LinkScaleToFont,
                Location = new Point(lx, y),
                AutoSize = true,
                ForeColor = _t.TextPrimary, BackColor = _t.CardBg
            };
            _chkLinkScale.CheckedChanged += (sender, e) => { _cbScale.Enabled = !_chkLinkScale.Checked; };
            _cbScale.Enabled = !_chkLinkScale.Checked;
            card.Controls.Add(_chkLinkScale);

            _chkConfirmSwitch = new CheckBox
            {
                Text = _s.T("切换通道前弹窗确认", "Confirm before switching channel"),
                Checked = _s.ConfirmBeforeSwitch,
                Location = new Point(rx, y),
                AutoSize = true,
                ForeColor = _t.TextPrimary, BackColor = _t.CardBg
            };
            card.Controls.Add(_chkConfirmSwitch);

            y += 28;

            // Row 5: Startup
            _chkAutoStart = new CheckBox
            {
                Text = _s.T("开机自动启动（最小化到托盘）", "Launch at Windows startup"),
                Checked = FuelHelper.IsAutoStartEnabled(),
                Location = new Point(lx, y),
                AutoSize = true,
                ForeColor = _t.TextPrimary, BackColor = _t.CardBg
            };
            card.Controls.Add(_chkAutoStart);

            card.Controls.Add(new Label
            {
                Text = _s.T("提示：油表面板支持拖动顶部/底部调整位置（双击标题重置）；快捷键可随时全局呼出或隐藏面板。", "Tip: Drag the header/footer to move the dashboard (double-click title to reset); hotkey toggles it globally."),
                Location = new Point(lx, y + 32),
                Size = new Size(524, 34),
                ForeColor = _t.TextDim, BackColor = _t.CardBg,
                Font = new Font("Microsoft YaHei UI", 8.0f)
            });
        }

        private void BuildTabMetrics()
        {
            var host = _tabPanels[1];
            var card = new RoundedCard { Location = new Point(0, 4), Size = new Size(560, 294), FillColor = _t.CardBg, BorderColor = _t.Border, BackColor = _t.WindowBg };
            host.Controls.Add(card);

            AddLbl(card, _s.T("卡片底部统一显示指标（自由勾选，即时对齐排版）", "Unified Card Metrics (toggle what to display)"), 18, 16);

            // 2-column compact checkbox grid — ZERO wasted space!
            int c1 = 20, c2 = 290, y = 46;
            _cTok = AddChk(card, _s.T("Token 入 / 出（需 API 支持）", "Tokens In / Out (API supported)"), c1, y, _s.Metrics.ShowTokens);
            _cReq = AddChk(card, _s.T("请求次数（需 API 支持）", "Request Count (API supported)"), c2, y, _s.Metrics.ShowRequests);
            y += 32;
            _cSpent = AddChk(card, _s.T("已用费用 / 估算消耗", "Spent / Estimated Cost"), c1, y, _s.Metrics.ShowSpent);
            _cHit = AddChk(card, _s.T("缓存命中率（需 API 支持）", "Cache Hit Rate (API supported)"), c2, y, _s.Metrics.ShowCacheHit);
            y += 32;
            _cSpeed = AddChk(card, _s.T("实时速率 tok/s（需 API 支持）", "Live Speed tok/s (API supported)"), c1, y, _s.Metrics.ShowLiveSpeed);
            _cModel = AddChk(card, _s.T("默认模型标签", "Default Model Tag"), c2, y, _s.Metrics.ShowModelTag);
            y += 32;
            _cPlusReset = AddChk(card, _s.T("Plus 免费重置次数提示", "Plus Free Reset Credits"), c1, y, _s.Metrics.ShowPlusResetCredits);

            y += 46;
            // Alert section cleanly separated
            var div = new Panel { Location = new Point(18, y), Size = new Size(524, 1), BackColor = _t.Divider };
            card.Controls.Add(div);
            y += 16;

            AddLbl(card, _s.T("低油量系统托盘通知预警", "Low-Fuel Tray Notifications"), 18, y);
            y += 28;

            card.Controls.Add(new Label { Text = _s.T("美元余额低于 ($):", "USD Balance below ($):"), Location = new Point(18, y + 3), AutoSize = true, ForeColor = _t.TextSecondary, BackColor = _t.CardBg });
            _tbAlertUsd = MakeTb(card, _s.LowBalanceAlertUsd.ToString("F1"), 162, y, 70);

            card.Controls.Add(new Label { Text = _s.T("剩余油量低于 (%):", "Fuel % below (%):"), Location = new Point(290, y + 3), AutoSize = true, ForeColor = _t.TextSecondary, BackColor = _t.CardBg });
            _tbAlertPct = MakeTb(card, _s.LowFuelPercentAlert.ToString("F0"), 424, y, 70);

            card.Controls.Add(new Label
            {
                Text = _s.T("设为 0 可关闭对应预警；低于阈值时会在任务栏右下角弹出一次提醒。", "Set to 0 to disable. Shows a Windows tray notification once when fuel drops below threshold."),
                Location = new Point(18, y + 34), Size = new Size(524, 24),
                ForeColor = _t.TextDim, BackColor = _t.CardBg, Font = new Font("Microsoft YaHei UI", 8.0f)
            });
        }

        private void BuildTabProviders()
        {
            var host = _tabPanels[2];

            // Left list tightly aligned to height 294 (ListBox 260 + gap 8 + buttons 26 = 294!)
            _listBox = new ListBox
            {
                Location = new Point(0, 4),
                Size = new Size(156, 260),
                BackColor = _t.CardBg, ForeColor = _t.TextPrimary, BorderStyle = BorderStyle.FixedSingle
            };
            _listBox.SelectedIndexChanged += (sender, e) => LoadProvider();
            host.Controls.Add(_listBox);

            var btnAdd = MakeBtn(_s.T("+ 新增", "+ Add"), 0, 272, 75, _t.AccentPlus, Color.White);
            btnAdd.Click += (sender, e) =>
            {
                _s.Providers.Add(new ProviderConfig
                {
                    Id = "api" + (_s.Providers.Count + 1), Name = "Custom API",
                    BaseUrl = "https://", ApiKey = "", DefaultModel = "gpt-6.2-sol",
                    QuotaMode = "auto", ColorHex = ColorHexes[_s.Providers.Count % ColorHexes.Length]
                });
                ProvidersChanged = true;
                RefreshProviderList();
                _listBox.SelectedIndex = _s.Providers.Count - 1;
            };
            host.Controls.Add(btnAdd);

            var btnDel = MakeBtn(_s.T("- 删除", "- Del"), 81, 272, 75, Color.FromArgb(220, 38, 38), Color.White);
            btnDel.Click += (sender, e) =>
            {
                if (_selectedIdx >= 0 && _selectedIdx < _s.Providers.Count)
                {
                    _s.Providers.RemoveAt(_selectedIdx);
                    ProvidersChanged = true;
                    _selectedIdx = -1;
                    RefreshProviderList();
                    if (_s.Providers.Count > 0) _listBox.SelectedIndex = 0;
                }
            };
            host.Controls.Add(btnDel);

            // Right compact editor card (exact same bottom edge 298!)
            var card = new RoundedCard { Location = new Point(166, 4), Size = new Size(394, 294), FillColor = _t.CardBg, BorderColor = _t.Border, BackColor = _t.WindowBg };
            host.Controls.Add(card);

            int y = 10;
            AddLbl(card, "Provider ID", 12, y); _tbId = MakeTb(card, "", 12, y + 16, 178);
            AddLbl(card, _s.T("显示名称", "Display Name"), 202, y); _tbName = MakeTb(card, "", 202, y + 16, 180);
            y += 42;

            AddLbl(card, "API Base URL", 12, y); _tbUrl = MakeTb(card, "", 12, y + 16, 370);
            y += 42;

            AddLbl(card, "API Key (sk-...)", 12, y); _tbKey = MakeTb(card, "", 12, y + 16, 370);
            y += 42;

            AddLbl(card, _s.T("默认模型", "Default Model"), 12, y); _tbModel = MakeTb(card, "", 12, y + 16, 178);
            AddLbl(card, _s.T("标签颜色", "Accent Color"), 202, y);
            _cbColor = MakeCombo(card, 202, y + 16, 180, new[] { "Blue (#3B82F6)", "Violet (#8B5CF6)", "Amber (#F59E0B)", "Pink (#EC4899)", "Cyan (#06B6D4)", "Teal (#14B8A6)" });
            y += 42;

            AddLbl(card, _s.T("查额度协议", "Quota Protocol"), 12, y);
            _cbMode = MakeCombo(card, 12, y + 16, 224, new[]
            {
                _s.T("自动识别 (推荐)", "Auto-detect (Recommended)"),
                _s.T("One-API / New-API 余额", "One-API / New-API Balance"),
                _s.T("通用 /v1/usage 美元余额", "Generic /v1/usage USD"),
                _s.T("用量统计 + 本地预算", "Usage + Local Budget"),
                _s.T("仅切换（不查额度）", "Switch Only (No Quota)")
            });

            _chkWs = new CheckBox { Text = "WebSocket", Location = new Point(248, y + 18), AutoSize = true, ForeColor = _t.TextSecondary, BackColor = _t.CardBg };
            card.Controls.Add(_chkWs);
            y += 44;

            // Compact Local Budget block: 5 Label-above-Input columns on left, 2 stacked buttons flush-bottom on right
            int chkY = y;
            _chkLocalBudget = new CheckBox
            {
                Text = _s.T("本地预算记录（仅返回 Token 的 API）", "Local Budget Tracking (Token-only APIs)"),
                Location = new Point(12, chkY), AutoSize = true, ForeColor = Color.FromArgb(124, 58, 237), BackColor = _t.CardBg
            };
            _chkLocalBudget.CheckedChanged += (sender, e) => UpdateBudgetInputsEnabled();
            card.Controls.Add(_chkLocalBudget);
            y += 22;

            var l1 = AddLblRet(card, _s.T("额度", "Cap"), 12, y);
            _tbInitBudget = MakeTb(card, "10", 12, y + 16, 52);

            var l2 = AddLblRet(card, _s.T("货币", "Cur"), 70, y);
            _tbCurr = MakeTb(card, "¥", 70, y + 16, 32);

            var l3 = AddLblRet(card, _s.T("输入/M", "In/M"), 108, y);
            _tbPIn = MakeTb(card, "0.25", 108, y + 16, 56);

            var l4 = AddLblRet(card, _s.T("缓存/M", "Hit/M"), 170, y);
            _tbPHit = MakeTb(card, "0.03", 170, y + 16, 56);

            var l5 = AddLblRet(card, _s.T("输出/M", "Out/M"), 232, y);
            _tbPOut = MakeTb(card, "1.25", 232, y + 16, 56);

            _budgetControls = new Control[] { l1, l2, l3, l4, l5, _tbInitBudget, _tbCurr, _tbPIn, _tbPHit, _tbPOut };

            // TextBoxes bottom = y + 16 + 22 = y + 38. Align bottom button flush with y + 38!
            int tbBottom = y + 38;
            _btnTest = MakeBtn(_s.T("测试连通", "Test"), 300, tbBottom - 56, 82, Color.FromArgb(71, 85, 105), Color.White);
            _btnTest.Height = 25;
            _btnTest.Click += (sender, e) => TestProvider();
            card.Controls.Add(_btnTest);

            var btnSaveP = MakeBtn(_s.T("保存修改", "Save Item"), 300, tbBottom - 25, 82, Color.FromArgb(59, 130, 246), Color.White);
            btnSaveP.Height = 25;
            btnSaveP.Click += (sender, e) => SaveProvider();
            card.Controls.Add(btnSaveP);

            RefreshProviderList();
            if (_s.Providers.Count > 0) _listBox.SelectedIndex = 0;
            UpdateBudgetInputsEnabled();
        }

        private void AddLbl(Control p, string text, int x, int y)
        {
            AddLblRet(p, text, x, y);
        }

        private Label AddLblRet(Control p, string text, int x, int y)
        {
            var l = new Label { Text = text, Location = new Point(x, y), AutoSize = true, ForeColor = _t.TextSecondary, BackColor = p.BackColor, Font = new Font("Microsoft YaHei UI", 8.0f) };
            p.Controls.Add(l);
            return l;
        }

        private void UpdateBudgetInputsEnabled()
        {
            if (_budgetControls == null) return;
            bool on = _chkLocalBudget.Checked;
            foreach (var c in _budgetControls)
            {
                c.Enabled = on;
                if (c is TextBox)
                {
                    c.BackColor = on ? _t.InputBg : _t.PillBg;
                    c.ForeColor = on ? _t.TextPrimary : _t.TextDim;
                }
                else if (c is Label)
                {
                    c.ForeColor = on ? _t.TextSecondary : _t.TextDim;
                }
            }
        }

        private TextBox MakeTb(Control p, string def, int x, int y, int w)
        {
            var tb = new TextBox { Text = def, Location = new Point(x, y), Size = new Size(w, 22), BackColor = _t.InputBg, ForeColor = _t.TextPrimary, BorderStyle = BorderStyle.FixedSingle };
            p.Controls.Add(tb); return tb;
        }

        private ComboBox MakeCombo(Control p, int x, int y, int w, string[] items)
        {
            var cb = new ComboBox { Location = new Point(x, y), Size = new Size(w, 23), DropDownStyle = ComboBoxStyle.DropDownList, BackColor = _t.InputBg, ForeColor = _t.TextPrimary };
            cb.Items.AddRange(items); p.Controls.Add(cb); return cb;
        }

        private CheckBox AddChk(Control p, string text, int x, int y, bool val)
        {
            var c = new CheckBox { Text = text, Checked = val, Location = new Point(x, y), AutoSize = true, ForeColor = _t.TextPrimary, BackColor = p.BackColor };
            p.Controls.Add(c); return c;
        }

        private PillButton MakeBtn(string text, int x, int y, int w, Color bg, Color fg)
        {
            return new PillButton { Text = text, Location = new Point(x, y), Size = new Size(w, 26), PillBg = bg, PillHoverBg = ControlPaint.Light(bg, 0.08f), PillFg = fg, CornerRadius = 6, Font = new Font("Microsoft YaHei UI", 8.4f, FontStyle.Bold) };
        }

        private void RefreshProviderList()
        {
            _listBox.Items.Clear();
            foreach (var p in _s.Providers)
                _listBox.Items.Add(string.Format("{0} ({1})", string.IsNullOrEmpty(p.Name) ? p.Id : p.Name, p.Id));
        }

        private void LoadProvider()
        {
            _selectedIdx = _listBox.SelectedIndex;
            if (_selectedIdx < 0 || _selectedIdx >= _s.Providers.Count) return;
            var p = _s.Providers[_selectedIdx];
            _tbId.Text = p.Id; _tbName.Text = p.Name; _tbUrl.Text = p.BaseUrl;
            _tbKey.Text = p.ApiKey; _tbModel.Text = p.DefaultModel; _chkWs.Checked = p.SupportsWebSockets;
            _chkLocalBudget.Checked = p.EnableLocalBudget;
            _tbInitBudget.Text = p.InitialBudget.ToString("G");
            _tbCurr.Text = string.IsNullOrEmpty(p.BudgetCurrency) ? "¥" : p.BudgetCurrency;
            _tbPIn.Text = p.PriceInputPerM.ToString("G");
            _tbPHit.Text = p.PriceCacheHitPerM.ToString("G");
            _tbPOut.Text = p.PriceOutputPerM.ToString("G");

            string m = (p.QuotaMode ?? "auto").ToLowerInvariant();
            if (m == "wokey") m = "usage_usd";
            if (m == "starpass") m = "usage_budget";
            int mi = Array.IndexOf(ModeValues, m);
            _cbMode.SelectedIndex = mi >= 0 ? mi : 0;

            int ci = Array.IndexOf(ColorHexes, (p.ColorHex ?? "#3B82F6").ToUpperInvariant());
            _cbColor.SelectedIndex = ci >= 0 ? ci : 0;
            UpdateBudgetInputsEnabled();
            _lblTest.Text = "";
        }

        private ProviderConfig CollectProvider()
        {
            string id = Regex.Replace(_tbId.Text.Trim(), "[^A-Za-z0-9_\\-]", "");
            if (string.IsNullOrEmpty(id)) id = "custom";
            double ib = 10, pin = 0.25, phit = 0.03, pout = 1.25;
            double.TryParse(_tbInitBudget.Text, out ib);
            double.TryParse(_tbPIn.Text, out pin);
            double.TryParse(_tbPHit.Text, out phit);
            double.TryParse(_tbPOut.Text, out pout);
            return new ProviderConfig
            {
                Id = id, Name = string.IsNullOrWhiteSpace(_tbName.Text) ? id : _tbName.Text.Trim(),
                BaseUrl = _tbUrl.Text.Trim(), ApiKey = _tbKey.Text.Trim(),
                DefaultModel = string.IsNullOrWhiteSpace(_tbModel.Text) ? "gpt-6.2-sol" : _tbModel.Text.Trim(),
                QuotaMode = ModeValues[_cbMode.SelectedIndex >= 0 ? _cbMode.SelectedIndex : 0],
                ColorHex = ColorHexes[_cbColor.SelectedIndex >= 0 ? _cbColor.SelectedIndex : 0],
                SupportsWebSockets = _chkWs.Checked, EnableLocalBudget = _chkLocalBudget.Checked,
                BudgetCurrency = string.IsNullOrWhiteSpace(_tbCurr.Text) ? "¥" : _tbCurr.Text.Trim(),
                InitialBudget = ib, PriceInputPerM = pin, PriceCacheHitPerM = phit, PriceOutputPerM = pout
            };
        }

        private void SaveProvider()
        {
            if (_selectedIdx < 0 || _selectedIdx >= _s.Providers.Count) return;
            _s.Providers[_selectedIdx] = CollectProvider();
            ProvidersChanged = true;
            int idx = _selectedIdx;
            RefreshProviderList();
            _listBox.SelectedIndex = idx;
            _lblTest.Text = _s.T("✓ 已暂存", "✓ Saved");
        }

        private void TestProvider()
        {
            var cfg = CollectProvider();
            _btnTest.Enabled = false;
            _lblTest.Text = _s.T("测试中...", "Testing...");
            bool isEn = _s.IsEn();
            Task.Run(() =>
            {
                var r = FuelHelper.FetchProviderQuota(cfg, isEn);
                BeginInvoke(new Action(() =>
                {
                    _btnTest.Enabled = true;
                    if (!r.Available) _lblTest.Text = "× " + r.Error;
                    else if (r.HasFuelGauge) _lblTest.Text = string.Format("✓ {0}{1:F2}/{0}{2:F0}", r.Currency, r.RemainingAmount, r.TotalAmount);
                    else _lblTest.Text = "✓ " + (r.StatusNote ?? "OK");
                }));
            });
        }

        private void ApplyAndClose()
        {
            _s.Language = _cbLang.SelectedIndex == 1 ? "en" : "zh";
            _s.Theme = ThemeIds[_cbTheme.SelectedIndex >= 0 ? _cbTheme.SelectedIndex : 0];
            _s.FontFamily = FuelHelper.FontChoices[_cbFont.SelectedIndex >= 0 ? _cbFont.SelectedIndex : 0];
            _s.FontSize = FontSizes[_cbFontSize.SelectedIndex >= 0 ? _cbFontSize.SelectedIndex : 2];
            _s.LinkScaleToFont = _chkLinkScale.Checked;
            _s.UiScale = ScaleVals[_cbScale.SelectedIndex >= 0 ? _cbScale.SelectedIndex : 1];
            _s.ToggleHotkey = HotkeyVals[_cbHotkey.SelectedIndex >= 0 ? _cbHotkey.SelectedIndex : 1];
            FuelHelper.SetAutoStart(_chkAutoStart.Checked);
            _s.ConfirmBeforeSwitch = _chkConfirmSwitch.Checked;

            _s.Metrics.ShowTokens = _cTok.Checked;
            _s.Metrics.ShowRequests = _cReq.Checked;
            _s.Metrics.ShowSpent = _cSpent.Checked;
            _s.Metrics.ShowCacheHit = _cHit.Checked;
            _s.Metrics.ShowLiveSpeed = _cSpeed.Checked;
            _s.Metrics.ShowModelTag = _cModel.Checked;
            _s.Metrics.ShowPlusResetCredits = _cPlusReset.Checked;

            double v1, v2;
            if (double.TryParse(_tbAlertUsd.Text, out v1)) _s.LowBalanceAlertUsd = Math.Max(0, v1);
            if (double.TryParse(_tbAlertPct.Text, out v2)) _s.LowFuelPercentAlert = Math.Max(0, Math.Min(99, v2));

            if (_activeTab == 2 && _selectedIdx >= 0 && _selectedIdx < _s.Providers.Count)
            {
                _s.Providers[_selectedIdx] = CollectProvider();
                ProvidersChanged = true;
            }

            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
