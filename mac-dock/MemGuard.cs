// Keeps the dock inside a memory budget. Nearly everything MacDock holds beyond a few megabytes is picture memory it
// keeps only so that something opens faster: the pre-built Launchpad copy, the wallpaper previews the Settings window
// loads, the glass-rim and tile-shadow art, the full-window capture buffer, the theme's icon copies. Once the process
// grows past the budget the guard drops them; each one is rebuilt the next time it is actually needed.
// Setting (dock.txt): @memory-budget <MB>, default 384, never below 128.
using System;
using System.Diagnostics;
using System.Windows.Forms;

namespace MacDock
{
    static class MemGuard
    {
        static System.Threading.Timer timer;
        static int quiet; // 1 while over the budget, so the log gets one line per crossing
        static int releasedAt; // the last release, so a picture that will not go away is not rebuilt and dropped in a loop

        public static int Budget
        {
            get
            {
                int mb;
                if (!int.TryParse(SetCfg.Get("memory-budget"), out mb)) mb = 384;
                return Math.Max(128, mb);
            }
        }

        public static long Private { get { try { using (var p = Process.GetCurrentProcess()) return p.PrivateMemorySize64 >> 20; } catch { return 0; } } }
        public static bool Over { get { return Private > Budget; } }

        public static void Start()
        {
            try { timer = new System.Threading.Timer(_ => Tick(), null, 20000, 20000); } catch (Exception ex) { Program.Log(ex); }
        }

        static void Tick()
        {
            try
            {
                long mb = Private;
                if (mb <= Budget) { quiet = 0; releasedAt = 0; return; }
                if (releasedAt != 0 && unchecked(Environment.TickCount - releasedAt) < 120000) return;
                var dock = DockForm.Instance;
                if (dock == null || !dock.IsHandleCreated) return;
                dock.BeginInvoke(new Action(() => Release(mb)));
            }
            catch { }
        }

        // The screensaver (its own process) is covering every display: the dock is idle, so give the room back now.
        public static void DropOptional()
        {
            var dock = DockForm.Instance;
            if (dock != null && dock.IsHandleCreated && dock.InvokeRequired) { try { dock.BeginInvoke(new Action(() => Release(Private, false))); } catch { } return; }
            Release(Private, false);
        }

        // UI thread: every cache below belongs to it.
        static void Release(long was, bool log = true)
        {
            try
            {
                MissionControl.ReleaseSpare();
                SettingsForm.ReleasePictures();
                MinimizedDock.ReleaseScratch();
                GlassRim.Release();
                CcShadow.Release();
                MemTrim.Now(true);
                releasedAt = Environment.TickCount;
                if (log && quiet == 0)
                {
                    quiet = 1;
                    Program.Log("MEM over budget " + Budget + " MB: dropped the optional pictures, " + was + " MB -> " + Private + " MB");
                }
            }
            catch (Exception ex) { Program.Log(ex); }
        }
    }
}
