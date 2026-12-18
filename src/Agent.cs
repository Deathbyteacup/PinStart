// PinStartAgent.exe - runs silently in the background (no window, no tray icon).
// It does nothing until Windows reports that a file was added to, removed from or renamed in the
// Recent folder. Then it clears the folder (jump lists included) and recreates the pinned
// shortcuts in order, with the first pin newest.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;

namespace PinStart
{
    static class AgentProgram
    {
        [STAThread]
        static int Main(string[] args)
        {
            bool createdNew;
            using (var mutex = new Mutex(true, Names.AgentMutex, out createdNew))
            {
                if (!createdNew) return 0; // already running in this session
                try
                {
                    new Agent().Run();
                }
                catch (Exception ex)
                {
                    Util.Log("agent", "Fatal: " + ex);
                    return 1;
                }
                finally
                {
                    try { mutex.ReleaseMutex(); } catch { }
                }
            }
            return 0;
        }
    }

    sealed class Agent
    {
        const string Src = "agent";
        const int DebounceMs = 300;          // let a burst of changes settle
        const int MaxDebounceMs = 2000;      // ...but never wait longer than this
        const int MaxResetsPerMinute = 20;   // guard against fighting another program
        const int BackoffSeconds = 60;
        const int MissingPollSeconds = 60;   // only used while a pinned file is unavailable

        readonly EventWaitHandle quit = new EventWaitHandle(false, EventResetMode.AutoReset, Names.QuitEvent);
        readonly EventWaitHandle resetNow = new EventWaitHandle(false, EventResetMode.AutoReset, Names.ResetEvent);
        readonly EventWaitHandle reload = new EventWaitHandle(false, EventResetMode.AutoReset, Names.ReloadEvent);
        readonly AutoResetEvent changed = new AutoResetEvent(false);
        readonly AutoResetEvent watcherBroken = new AutoResetEvent(false);

        FileSystemWatcher recentWatcher;
        FileSystemWatcher configWatcher;
        Config config;
        readonly Queue<DateTime> recentResets = new Queue<DateTime>();
        DateTime backoffUntil = DateTime.MinValue;
        int resetCount;
        string lastMissing = "";
        List<string> missingNow = new List<string>();

        public void Run()
        {
            quit.Reset();
            Util.Log(Src, "Started. Watching " + Paths.RecentDir);

            try { config = Config.Load(); }
            catch (Exception ex)
            {
                Util.Log(Src, "Could not read settings, nothing is pinned until they're fixed: " + ex.Message);
                config = new Config();
            }

            StartRecentWatcher();
            StartConfigWatcher();

            // One check at startup: if anything was added while the agent wasn't running, reset.
            Reconcile(false);

            var handles = new WaitHandle[] { quit, resetNow, reload, changed, watcherBroken };
            while (true)
            {
                // No timer at all, unless a pinned file is currently unavailable (e.g. a network drive that
                // isn't connected yet). Then we look for it once a minute, and only reset if it has come back.
                int timeout = Timeout.Infinite;
                if (DateTime.UtcNow < backoffUntil)
                    timeout = (int)Math.Max(1000, (backoffUntil - DateTime.UtcNow).TotalMilliseconds);
                else if (missingNow.Count > 0)
                    timeout = MissingPollSeconds * 1000;

                int r = WaitHandle.WaitAny(handles, timeout);
                if (r == 0) break;

                if (r == WaitHandle.WaitTimeout)
                {
                    if (DateTime.UtcNow >= backoffUntil && backoffUntil != DateTime.MinValue)
                    {
                        backoffUntil = DateTime.MinValue;
                        Reconcile(false);
                    }
                    else if (missingNow.Any(Exists))
                    {
                        Util.Log(Src, "A pinned file is available again.");
                        Reconcile(true);
                    }
                    continue;
                }

                bool force = false, doReload = false, brokeWatcher = false;
                Accumulate(r, ref force, ref doReload, ref brokeWatcher);

                // Debounce: opening a file makes Windows write several entries in a row.
                var started = DateTime.UtcNow;
                bool quitting = false;
                while ((DateTime.UtcNow - started).TotalMilliseconds < MaxDebounceMs)
                {
                    int r2 = WaitHandle.WaitAny(handles, DebounceMs);
                    if (r2 == WaitHandle.WaitTimeout) break;
                    if (r2 == 0) { quitting = true; break; }
                    Accumulate(r2, ref force, ref doReload, ref brokeWatcher);
                }
                if (quitting) break;

                if (brokeWatcher) StartRecentWatcher();
                if (doReload) ReloadConfig();
                if (DateTime.UtcNow < backoffUntil && !force) continue;
                Reconcile(force);
            }

            StopWatchers();
            Util.Log(Src, "Stopped.");
        }

        static void Accumulate(int which, ref bool force, ref bool doReload, ref bool brokeWatcher)
        {
            switch (which)
            {
                case 1: force = true; break;                      // "Reset now" in the settings window
                case 2: doReload = true; force = true; break;     // pins changed
                case 4: brokeWatcher = true; force = true; break; // notifications were lost, state unknown
            }
        }

        void ReloadConfig()
        {
            try
            {
                config = Config.Load();
                Util.Log(Src, "Settings reloaded: " + config.Pins.Count + " pin(s).");
            }
            catch (Exception ex)
            {
                Util.Log(Src, "Settings could not be read, keeping the previous pins: " + ex.Message);
            }
        }

        // ---------------------------------------------------------------- watching

        void StartRecentWatcher()
        {
            if (recentWatcher != null) { try { recentWatcher.Dispose(); } catch { } recentWatcher = null; }
            try
            {
                Directory.CreateDirectory(Paths.RecentDir);
                // Top level only, and only files appearing, disappearing or being renamed.
                // Jump-list files being updated, or Windows touching an existing shortcut, don't trigger anything.
                var w = new FileSystemWatcher(Paths.RecentDir);
                w.IncludeSubdirectories = false;
                w.InternalBufferSize = 32 * 1024;
                w.NotifyFilter = NotifyFilters.FileName;
                FileSystemEventHandler h = delegate { changed.Set(); };
                w.Created += h;
                w.Deleted += h;
                w.Renamed += delegate { changed.Set(); };
                w.Error += delegate(object s, ErrorEventArgs e)
                {
                    Util.Log(Src, "Folder watcher error, restarting it: " + e.GetException().Message);
                    watcherBroken.Set();
                };
                w.EnableRaisingEvents = true;
                recentWatcher = w;
            }
            catch (Exception ex)
            {
                Util.Log(Src, "Could not watch the Recent folder: " + ex.Message);
            }
        }

        void StartConfigWatcher()
        {
            try
            {
                Directory.CreateDirectory(Paths.ConfigDir);
                var w = new FileSystemWatcher(Paths.ConfigDir);
                w.NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite;
                FileSystemEventHandler h = delegate(object s, FileSystemEventArgs e)
                {
                    if (string.Equals(e.Name, "config.json", StringComparison.OrdinalIgnoreCase)) reload.Set();
                };
                w.Created += h;
                w.Changed += h;
                w.Renamed += delegate(object s, RenamedEventArgs e)
                {
                    if (string.Equals(e.Name, "config.json", StringComparison.OrdinalIgnoreCase)) reload.Set();
                };
                w.EnableRaisingEvents = true;
                configWatcher = w;
            }
            catch (Exception ex)
            {
                Util.Log(Src, "Could not watch the settings folder: " + ex.Message);
            }
        }

        void StopWatchers()
        {
            if (recentWatcher != null) try { recentWatcher.Dispose(); } catch { }
            if (configWatcher != null) try { configWatcher.Dispose(); } catch { }
        }

        // ---------------------------------------------------------------- reconcile

        sealed class Expected
        {
            public string Name;
            public string Target;
        }

        static bool Exists(string path)
        {
            try { return File.Exists(path) || Directory.Exists(path); }
            catch { return false; }
        }

        List<Expected> BuildExpected(List<string> missing)
        {
            var list = new List<Expected>();
            int index = 1;
            foreach (var target in config.Pins)
            {
                if (!Exists(target)) { missing.Add(target); continue; }
                list.Add(new Expected { Name = Pinner.ShortcutName(index, target), Target = target });
                index++;
            }
            return list;
        }

        static bool IsDesktopIni(string path)
        {
            return string.Equals(Path.GetFileName(path), "desktop.ini", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>True when the top of the folder holds exactly the pinned shortcuts and nothing else.</summary>
        static bool NamesMatch(List<Expected> expected)
        {
            var actual = new HashSet<string>(
                Directory.GetFiles(Paths.RecentDir).Where(f => !IsDesktopIni(f)).Select(f => Path.GetFileName(f)),
                StringComparer.OrdinalIgnoreCase);
            return actual.Count == expected.Count && expected.All(e => actual.Contains(e.Name));
        }

        void Reconcile(bool force)
        {
            try
            {
                var missing = new List<string>();
                var expected = BuildExpected(missing);
                missingNow = missing;

                // Our own reset also raises change notifications; this check turns those into no-ops.
                if (!force && NamesMatch(expected)) return;

                var now = DateTime.UtcNow;
                while (recentResets.Count > 0 && (now - recentResets.Peek()).TotalSeconds > 60) recentResets.Dequeue();
                if (!force && recentResets.Count >= MaxResetsPerMinute)
                {
                    backoffUntil = now.AddSeconds(BackoffSeconds);
                    Util.Log(Src, "More than " + MaxResetsPerMinute + " resets in a minute; pausing for " + BackoffSeconds +
                                  " s. Another program may also be changing the Recent folder.");
                    return;
                }
                recentResets.Enqueue(now);

                ResetFolder(expected);
                resetCount++;

                var status = new Dictionary<string, string>();
                status["lastReset"] = DateTime.Now.ToString("o", CultureInfo.InvariantCulture);
                status["pinned"] = expected.Count.ToString(CultureInfo.InvariantCulture);
                status["missing"] = string.Join("|", missing);
                status["resetsThisSession"] = resetCount.ToString(CultureInfo.InvariantCulture);
                Util.WriteStatus(status);

                string missingKey = string.Join("|", missing);
                if (missingKey != lastMissing)
                {
                    foreach (var m in missing) Util.Log(Src, "File not found, skipped: " + m);
                    lastMissing = missingKey;
                }
            }
            catch (Exception ex)
            {
                Util.Log(Src, "Reset failed: " + ex.Message);
            }
        }

        static void ResetFolder(List<Expected> expected)
        {
            string dir = Paths.RecentDir;

            // 1. Delete every recent item at the top level (desktop.ini is kept; it only names the folder).
            foreach (var f in Directory.GetFiles(dir))
                if (!IsDesktopIni(f)) TryDelete(f);

            // 2. Empty the jump-list folders (AutomaticDestinations, CustomDestinations). These also feed
            //    Start's Recommended list and File Explorer's recent files, so leaving them would keep old items.
            foreach (var sub in Directory.GetDirectories(dir))
            {
                try
                {
                    foreach (var f in Directory.GetFiles(sub, "*", SearchOption.AllDirectories))
                        TryDelete(f);
                }
                catch (Exception ex)
                {
                    Util.Log(Src, "Could not empty " + Path.GetFileName(sub) + ": " + ex.Message);
                }
            }

            // 3. Recreate the pins, last one first, and set times so the first pin is the newest.
            var baseTime = DateTime.Now;
            for (int i = expected.Count - 1; i >= 0; i--)
            {
                var e = expected[i];
                string lnk = Path.Combine(dir, e.Name);
                try
                {
                    Pinner.CreateShortcut(lnk, e.Target);
                    var t = baseTime.AddSeconds(-2 * i);
                    File.SetCreationTime(lnk, t);
                    File.SetLastWriteTime(lnk, t);
                    File.SetLastAccessTime(lnk, t);
                }
                catch (Exception ex)
                {
                    Util.Log(Src, "Could not create shortcut for " + e.Target + ": " + ex.Message);
                }
            }
        }

        static void TryDelete(string path)
        {
            // Explorer sometimes has a jump-list file open for a moment; retry briefly.
            for (int attempt = 0; attempt < 5; attempt++)
            {
                try
                {
                    var a = File.GetAttributes(path);
                    if ((a & (FileAttributes.ReadOnly | FileAttributes.Hidden | FileAttributes.System)) != 0)
                        File.SetAttributes(path, FileAttributes.Normal);
                    File.Delete(path);
                    return;
                }
                catch (FileNotFoundException) { return; }
                catch (DirectoryNotFoundException) { return; }
                catch (Exception ex)
                {
                    if (attempt == 4)
                    {
                        Util.Log(Src, "Could not delete " + Path.GetFileName(path) + ": " + ex.Message);
                        return;
                    }
                    Thread.Sleep(100);
                }
            }
        }
    }
}
