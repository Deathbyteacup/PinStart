// PinStart - shared code used by both PinStart.exe (settings) and PinStartAgent.exe (background).
// Written for the C# 5 compiler that ships with Windows (.NET Framework 4.x).

using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Threading;
using Microsoft.Win32;

namespace PinStart
{
    static class Names
    {
        // "Local\" keeps these per Windows session, so every user gets their own agent.
        public const string AgentMutex = @"Local\PinStart.Agent.v1";
        public const string GuiMutex = @"Local\PinStart.Gui.v1";
        public const string QuitEvent = @"Local\PinStart.Quit.v1";
        public const string ResetEvent = @"Local\PinStart.Reset.v1";
        public const string ReloadEvent = @"Local\PinStart.Reload.v1";
        public const string RunValue = "PinStart";
        public const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        public const string AgentExe = "PinStartAgent.exe";
    }

    static class Paths
    {
        public static string ConfigDir
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PinStart"); }
        }
        public static string ConfigFile { get { return Path.Combine(ConfigDir, "config.json"); } }

        public static string DataDir
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PinStart"); }
        }
        public static string LogFile { get { return Path.Combine(DataDir, "PinStart.log"); } }
        public static string StatusFile { get { return Path.Combine(DataDir, "status.txt"); } }

        public static string RecentDir
        {
            get
            {
                string p = Environment.GetFolderPath(Environment.SpecialFolder.Recent);
                if (string.IsNullOrEmpty(p))
                    p = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Microsoft", "Windows", "Recent");
                return p;
            }
        }

        public static string AppDir { get { return AppDomain.CurrentDomain.BaseDirectory; } }
        public static string AgentPath { get { return Path.Combine(AppDir, Names.AgentExe); } }
    }

    [DataContract]
    sealed class Config
    {
        // Files to keep pinned, top first. Empty on first run.
        [DataMember(Name = "pins", Order = 1)]
        public List<string> Pins;

        public Config() { SetDefaults(); }

        [OnDeserializing]
        void OnDeserializing(StreamingContext c) { SetDefaults(); }

        void SetDefaults()
        {
            Pins = new List<string>();
        }

        void Normalise()
        {
            if (Pins == null) Pins = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var clean = new List<string>();
            foreach (var p in Pins)
            {
                if (string.IsNullOrWhiteSpace(p)) continue;
                string t = p.Trim().Trim('"');
                if (seen.Add(t)) clean.Add(t);
            }
            Pins = clean;
        }

        /// <summary>Loads the config. Creates it with defaults on first run. Throws if the file exists but can't be parsed.</summary>
        public static Config Load(out bool created)
        {
            created = false;
            string path = Paths.ConfigFile;
            if (!File.Exists(path))
            {
                var d = new Config();
                d.Save();
                created = true;
                return d;
            }
            byte[] bytes = Util.ReadAllBytesShared(path);
            Config c;
            using (var ms = new MemoryStream(bytes))
                c = (Config)new DataContractJsonSerializer(typeof(Config)).ReadObject(ms);
            if (c == null) c = new Config();
            c.Normalise();
            return c;
        }

        public static Config Load()
        {
            bool created;
            return Load(out created);
        }

        public void Save()
        {
            Normalise();
            Directory.CreateDirectory(Paths.ConfigDir);
            string path = Paths.ConfigFile;
            string tmp = path + ".tmp";
            using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var w = JsonReaderWriterFactory.CreateJsonWriter(fs, new UTF8Encoding(false), false, true, "  "))
            {
                new DataContractJsonSerializer(typeof(Config)).WriteObject(w, this);
                w.Flush();
            }
            // Swap in the new file in one step so the agent never reads a half-written config.
            for (int attempt = 0; ; attempt++)
            {
                try
                {
                    if (File.Exists(path)) File.Replace(tmp, path, null, true);
                    else File.Move(tmp, path);
                    return;
                }
                catch (IOException)
                {
                    if (attempt >= 10) throw;
                    Thread.Sleep(50);
                }
                catch (UnauthorizedAccessException)
                {
                    if (attempt >= 10) throw;
                    Thread.Sleep(50);
                }
            }
        }
    }

    static class Pinner
    {
        public static string ShortcutName(int index, string target)
        {
            // "[1] File name.ext.lnk" - the number keeps them in order wherever they are sorted by name.
            return "[" + index + "] " + Path.GetFileName(target.TrimEnd('\\')) + ".lnk";
        }

        public static void CreateShortcut(string lnkPath, string target)
        {
            object obj = null;
            try
            {
                obj = Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("00021401-0000-0000-C000-000000000046")));
                var link = (IShellLinkW)obj;
                link.SetPath(target);
                string dir = Path.GetDirectoryName(target);
                if (!string.IsNullOrEmpty(dir)) link.SetWorkingDirectory(dir);
                link.SetDescription("Pinned by PinStart");
                ((IPersistFile)obj).Save(lnkPath, true);
            }
            finally
            {
                if (obj != null) Marshal.FinalReleaseComObject(obj);
            }
        }
    }

    [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214F9-0000-0000-C000-000000000046")]
    interface IShellLinkW
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszFile, int cch, IntPtr pfd, uint fFlags);
        void GetIDList(out IntPtr ppidl);
        void SetIDList(IntPtr pidl);
        void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszName, int cch);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string pszName);
        void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszDir, int cch);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string pszDir);
        void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszArgs, int cch);
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string pszArgs);
        void GetHotkey(out short pwHotkey);
        void SetHotkey(short wHotkey);
        void GetShowCmd(out int piShowCmd);
        void SetShowCmd(int iShowCmd);
        void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszIconPath, int cch, out int piIcon);
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string pszIconPath, int iIcon);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string pszPathRel, int dwReserved);
        void Resolve(IntPtr hwnd, int fFlags);
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string pszFile);
    }

    static class Startup
    {
        public static bool IsEnabled()
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(Names.RunKey, false))
                    return k != null && k.GetValue(Names.RunValue) != null;
            }
            catch { return false; }
        }

        /// <summary>True when the Run entry exists but points somewhere other than this copy of the agent.</summary>
        public static bool PointsElsewhere()
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(Names.RunKey, false))
                {
                    if (k == null) return false;
                    var v = k.GetValue(Names.RunValue) as string;
                    if (v == null) return false;
                    return v.Trim().Trim('"').IndexOf(Paths.AgentPath, StringComparison.OrdinalIgnoreCase) < 0;
                }
            }
            catch { return false; }
        }

        public static void Set(bool enable)
        {
            using (var k = Registry.CurrentUser.CreateSubKey(Names.RunKey))
            {
                if (enable) k.SetValue(Names.RunValue, "\"" + Paths.AgentPath + "\"");
                else k.DeleteValue(Names.RunValue, false);
            }
        }
    }

    static class Signals
    {
        public static bool AgentRunning()
        {
            Mutex m;
            if (Mutex.TryOpenExisting(Names.AgentMutex, out m)) { m.Dispose(); return true; }
            return false;
        }

        public static bool Fire(string name)
        {
            EventWaitHandle h;
            if (!EventWaitHandle.TryOpenExisting(name, out h)) return false;
            using (h) h.Set();
            return true;
        }
    }

    static class Util
    {
        static readonly object logLock = new object();

        public static void Log(string source, string msg)
        {
            lock (logLock)
            {
                try
                {
                    Directory.CreateDirectory(Paths.DataDir);
                    var fi = new FileInfo(Paths.LogFile);
                    if (fi.Exists && fi.Length > 512 * 1024)
                    {
                        string old = Paths.LogFile + ".old";
                        if (File.Exists(old)) File.Delete(old);
                        File.Move(Paths.LogFile, old);
                    }
                    using (var fs = new FileStream(Paths.LogFile, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete))
                    using (var w = new StreamWriter(fs, new UTF8Encoding(false)))
                        w.WriteLine(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  [" + source + "]  " + msg);
                }
                catch { }
            }
        }

        public static byte[] ReadAllBytesShared(string path)
        {
            for (int attempt = 0; ; attempt++)
            {
                try
                {
                    using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    using (var ms = new MemoryStream())
                    {
                        fs.CopyTo(ms);
                        return ms.ToArray();
                    }
                }
                catch (IOException)
                {
                    if (attempt >= 10) throw;
                    Thread.Sleep(50);
                }
            }
        }

        public static Dictionary<string, string> ReadStatus()
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                if (!File.Exists(Paths.StatusFile)) return d;
                string text = Encoding.UTF8.GetString(ReadAllBytesShared(Paths.StatusFile));
                foreach (var line in text.Split('\n'))
                {
                    int i = line.IndexOf('=');
                    if (i > 0) d[line.Substring(0, i).Trim()] = line.Substring(i + 1).Trim();
                }
            }
            catch { }
            return d;
        }

        public static void WriteStatus(Dictionary<string, string> d)
        {
            try
            {
                Directory.CreateDirectory(Paths.DataDir);
                var sb = new StringBuilder();
                foreach (var kv in d) sb.Append(kv.Key).Append('=').Append(kv.Value).Append('\n');
                File.WriteAllText(Paths.StatusFile, sb.ToString(), new UTF8Encoding(false));
            }
            catch { }
        }
    }
}
