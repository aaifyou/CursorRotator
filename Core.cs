using System;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;

namespace CursorRotatorWin
{
    public class RoleInfo
    {
        public string Name;
        public string Zh;
        public string En;
        public RoleInfo(string name, string zh, string en) { Name = name; Zh = zh; En = en; }
    }

    public static class Roles
    {
        public static readonly RoleInfo[] All = new RoleInfo[]
        {
            new RoleInfo("Arrow", "正常选择", "Normal"),
            new RoleInfo("Help", "帮助选择", "Help"),
            new RoleInfo("AppStarting", "后台运行", "Working"),
            new RoleInfo("Wait", "忙", "Busy"),
            new RoleInfo("Crosshair", "精确选择", "Precision"),
            new RoleInfo("IBeam", "文本选择", "Text"),
            new RoleInfo("NWPen", "手写", "Handwrite"),
            new RoleInfo("No", "不可用", "Unavailable"),
            new RoleInfo("SizeNS", "垂直调整", "Vertical"),
            new RoleInfo("SizeWE", "水平调整", "Horizontal"),
            new RoleInfo("SizeNWSE", "对角调整1", "Diag 1"),
            new RoleInfo("SizeNESW", "对角调整2", "Diag 2"),
            new RoleInfo("SizeAll", "移动", "Move"),
            new RoleInfo("UpArrow", "候选", "Alternate"),
            new RoleInfo("Hand", "链接选择", "Link"),
            new RoleInfo("Pin", "位置选择", "Location"),
            new RoleInfo("Person", "个人选择", "Person"),
        };

        public static string Label(string role, bool en)
        {
            for (int i = 0; i < All.Length; i++)
            {
                if (All[i].Name == role) return en ? All[i].En : All[i].Zh;
            }
            return role;
        }
    }

    public static class JsonUtil
    {
        private static readonly JavaScriptSerializer Ser = CreateSer();

        private static JavaScriptSerializer CreateSer()
        {
            JavaScriptSerializer s = new JavaScriptSerializer();
            s.MaxJsonLength = int.MaxValue;
            s.RecursionLimit = 200;
            return s;
        }

        public static Dictionary<string, object> ParseObject(string text)
        {
            if (string.IsNullOrEmpty(text)) return new Dictionary<string, object>();
            try
            {
                object o = Ser.DeserializeObject(text);
                Dictionary<string, object> d = o as Dictionary<string, object>;
                return d ?? new Dictionary<string, object>();
            }
            catch
            {
                return new Dictionary<string, object>();
            }
        }

        public static string Serialize(object o)
        {
            return Ser.Serialize(o);
        }

        public static string GetStr(Dictionary<string, object> d, string key, string def)
        {
            if (d == null) return def;
            object v;
            if (d.TryGetValue(key, out v) && v != null) return Convert.ToString(v);
            return def;
        }

        public static bool GetBool(Dictionary<string, object> d, string key, bool def)
        {
            if (d == null) return def;
            object v;
            if (d.TryGetValue(key, out v) && v != null)
            {
                try { return Convert.ToBoolean(v); } catch { return def; }
            }
            return def;
        }

        public static Dictionary<string, object> GetDict(Dictionary<string, object> d, string key)
        {
            if (d == null) return new Dictionary<string, object>();
            object v;
            if (d.TryGetValue(key, out v)) return v as Dictionary<string, object> ?? new Dictionary<string, object>();
            return new Dictionary<string, object>();
        }

        public static object[] GetArray(Dictionary<string, object> d, string key)
        {
            if (d == null) return new object[0];
            object v;
            if (d.TryGetValue(key, out v))
            {
                object[] arr = v as object[];
                return arr ?? new object[0];
            }
            return new object[0];
        }
    }

    public class SchemeItem
    {
        public string Type;
        public string Name;
        public string Key;
        public string PackFolder;
        public Dictionary<string, string> RawCursors = new Dictionary<string, string>();
        public Dictionary<string, string> Cursors = new Dictionary<string, string>();
        public int MissingCount = 0;

        public string TypeLabel(bool en)
        {
            if (Type == "system") return en ? "System" : "系统";
            if (Type == "local") return en ? "Local" : "本地";
            return en ? "Import" : "导入";
        }
    }

    public class AppPaths
    {
        public static readonly string BaseDir = NormalizeDir(AppDomain.CurrentDomain.BaseDirectory);
        public static readonly string AppDataDir = Path.Combine(Environment.GetEnvironmentVariable("APPDATA") ?? BaseDir, "CursorRotator");
        public static readonly string SettingsFile = Path.Combine(AppDataDir, "settings.json");
        public static readonly string AssetsDir = Path.Combine(BaseDir, "assets");
        public static readonly string ExePath = System.Reflection.Assembly.GetExecutingAssembly().Location;
        public static string DataDir = "";
        public static string DataDirWarning = "";
        public const string AppTitle = "鼠标指针方案轮换器";
        public const string AppVersion = "V1.0.0";
        public const string AuthorMain = "中流砥柱的砥柱";
        public const string AuthorTagline = "（发挥失常！？、发挥超常！？）";
        public const string RunValueName = "CursorRotatorStable";

        public static string NormalizeDir(string p)
        {
            if (string.IsNullOrEmpty(p)) return "";
            return p.TrimEnd('\\', '/');
        }

        public static bool IsDirWritable(string dir, bool create)
        {
            try
            {
                if (!Directory.Exists(dir))
                {
                    if (!create) return false;
                    Directory.CreateDirectory(dir);
                }
                string test = Path.Combine(dir, ".cr_write_test_" + Guid.NewGuid().ToString("N") + ".tmp");
                File.WriteAllText(test, "ok");
                File.Delete(test);
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static string LoadSettingsRaw()
        {
            try { if (File.Exists(SettingsFile)) return File.ReadAllText(SettingsFile); } catch { }
            return "";
        }

        public static void SaveSettingsRaw(string text)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(SettingsFile));
                string tmp = SettingsFile + ".tmp";
                File.WriteAllText(tmp, text);
                if (File.Exists(SettingsFile)) File.Delete(SettingsFile);
                File.Move(tmp, SettingsFile);
            }
            catch { }
        }

        public static string ResolveDataDir(SettingsStore st)
        {
            string env = (Environment.GetEnvironmentVariable("CURSOR_ROTATOR_DATA_DIR") ?? "").Trim();
            if (env.Length > 0)
            {
                try
                {
                    env = Path.GetFullPath(Environment.ExpandEnvironmentVariables(env));
                    Directory.CreateDirectory(env);
                    return env;
                }
                catch { }
            }
            string chosen = (st.DataDir ?? "").Trim();
            if (chosen.Length > 0)
            {
                try
                {
                    string abs = Path.GetFullPath(Environment.ExpandEnvironmentVariables(chosen));
                    if (Directory.Exists(abs) && IsDirWritable(abs, false)) return abs;
                }
                catch { }
            }
            string portable = Path.Combine(BaseDir, "CursorRotatorData");
            if (IsDirWritable(portable, true)) return portable;
            string fallback = Path.Combine(AppDataDir, "cursor_library");
            try { Directory.CreateDirectory(fallback); } catch { }
            return fallback;
        }
    }

    public class SettingsStore
    {
        public string Language = "zh";
        public string CloseAction = "tray";
        public bool CloseTipShown = false;
        public string DataDir = "";

        public static SettingsStore Load()
        {
            SettingsStore s = new SettingsStore();
            Dictionary<string, object> d = JsonUtil.ParseObject(AppPaths.LoadSettingsRaw());
            string lang = JsonUtil.GetStr(d, "language", "zh");
            s.Language = lang == "en" ? "en" : "zh";
            string ca = JsonUtil.GetStr(d, "close_action", "tray");
            s.CloseAction = ca == "exit" ? "exit" : "tray";
            s.CloseTipShown = JsonUtil.GetBool(d, "close_tip_shown", false);
            s.DataDir = JsonUtil.GetStr(d, "data_dir", "");
            return s;
        }

        public void Save()
        {
            Dictionary<string, object> d = new Dictionary<string, object>();
            d["language"] = Language;
            d["close_action"] = CloseAction;
            d["close_tip_shown"] = CloseTipShown;
            d["data_dir"] = DataDir;
            AppPaths.SaveSettingsRaw(JsonUtil.Serialize(d));
        }
    }
}