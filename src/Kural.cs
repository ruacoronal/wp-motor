using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace WpMotor
{
    /// <summary>Bir uygulama açıkken duvar kağıdının ne yapacağı.</summary>
    public class AppRule
    {
        /// <summary>Uzantısız dosya adı, küçük harfle: "photoshop".</summary>
        public string App = "";
        /// <summary>0 duraklat, 1 durdur ve belleği boşalt, 2 video sesini kıs.</summary>
        public int Do;
        /// <summary>0 açık olduğu sürece, 1 yalnızca öndeyken.</summary>
        public int When;

        public static string Plain(string file)
        {
            string f = (file ?? "").Trim().Trim('"');
            int cut = f.LastIndexOfAny(new[] { '\\', '/' });
            f = f.Substring(cut + 1).ToLowerInvariant();
            return f.EndsWith(".exe") ? f.Substring(0, f.Length - 4) : f;
        }
    }

    /// <summary>Kuralların o anki sonucu.</summary>
    class RuleState
    {
        public static readonly RuleState None = new RuleState();
        public bool Pause, Stop, Mute;
        /// <summary>Duraklatan ya da durduran uygulama; tam ekran oyunda boş.</summary>
        public string App;
        /// <summary>Açık uygulamalar; taranmadıysa null.</summary>
        public ICollection<string> Apps;

        /// <summary>Birden çok kural tutuyorsa en güçlüsü geçerlidir; sesi kısma ayrıca eklenir.</summary>
        public static RuleState Of(IEnumerable<AppRule> rules, ICollection<string> running, string front, bool fullGame)
        {
            var s = new RuleState();
            foreach (AppRule r in rules)
            {
                if (r.When == 1 ? r.App != front : !running.Contains(r.App)) continue;
                if (r.Do == 2)
                {
                    s.Mute = true;
                    continue;
                }
                if (r.Do == 1) s.Stop = true;
                else s.Pause = true;
                if (s.App == null || r.Do == 1) s.App = r.App;
            }
            if (fullGame) s.Pause = true;
            return s;
        }
    }

    /// <summary>Çalışan ve öndeki uygulamaları izler. Kural yokken hiçbir şey taramaz.</summary>
    static class RuleWatch
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct Entry
        {
            public int Size, Usage, Id;
            public IntPtr Heap;
            public int Module, Threads, Parent, Priority, Flags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Exe;
        }

        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr CreateToolhelp32Snapshot(int flags, int pid);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool Process32FirstW(IntPtr s, ref Entry e);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool Process32NextW(IntPtr s, ref Entry e);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr h, out int pid);
        [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int state);

        /// <summary>Açık uygulamalar: süreç numarası ve uzantısız küçük harfli ad.</summary>
        internal static Dictionary<int, string> Running()
        {
            var r = new Dictionary<int, string>();
            IntPtr s = CreateToolhelp32Snapshot(2, 0);
            if (s == new IntPtr(-1)) return r;
            try
            {
                var e = new Entry { Size = Marshal.SizeOf(typeof(Entry)) };
                for (bool ok = Process32FirstW(s, ref e); ok; ok = Process32NextW(s, ref e))
                    r[e.Id] = AppRule.Plain(e.Exe);
            }
            finally { CloseHandle(s); }
            return r;
        }

        static int busy;

        /// <summary>Taramayı çizimi bekletmeden arka planda yapar; bitince <paramref name="done"/> çağrılır.</summary>
        public static void Look(Settings set, Action<RuleState> done)
        {
            List<AppRule> rules = set.Rules;
            bool apps = set.UseRules && set.SceneRules.Any(delegate(SceneRule r) { return r.Kind == "uygulama"; }), scan = apps || rules.Count > 0;
            if (!scan && !set.GamePause)
            {
                done(RuleState.None);
                return;
            }
            if (Interlocked.CompareExchange(ref busy, 1, 0) != 0) return;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    Dictionary<int, string> all = scan ? Running() : new Dictionary<int, string>();
                    int pid, state;
                    GetWindowThreadProcessId(GetForegroundWindow(), out pid);
                    string front;
                    all.TryGetValue(pid, out front);
                    bool game = set.GamePause && SHQueryUserNotificationState(out state) == 0 && state == 3; // QUNS_RUNNING_D3D_FULL_SCREEN
                    var open = new HashSet<string>(all.Values);
                    RuleState s = RuleState.Of(rules, open, front, game);
                    if (apps) s.Apps = open;
                    done(s);
                }
                catch (Exception e) { Log.Write("uygulama kuralı", e); }
                finally { busy = 0; }
            });
        }
    }

    /// <summary>Kural eklerken önerilecek uygulamalar: penceresi olanlar.</summary>
    static class OpenApps
    {
        public static List<string> List()
        {
            var names = new SortedSet<string>();
            foreach (System.Diagnostics.Process p in System.Diagnostics.Process.GetProcesses())
                using (p)
                    try { if (p.MainWindowHandle != IntPtr.Zero) names.Add(p.ProcessName.ToLowerInvariant()); }
            catch (InvalidOperationException) { } // o anda kapandı
            foreach (string own in new[] { "wp motor", "applicationframehost", "textinputhost", "explorer", "systemsettings" })
                names.Remove(own);
            return names.ToList();
        }
    }
}
