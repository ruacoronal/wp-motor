using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace WpMotor
{
    public class ScreenStat
    {
        public string Id, Label, SceneId, State;
        public double Fps, GpuMs;
        public float Scale;
        public int W, H;
    }

    /// <summary>Arayüze giden kare. Tampon yeniden kullanılır: arayüz işi bitince Release çağırır.</summary>
    public class PixelFrame
    {
        public byte[] Px = new byte[0];
        public int W, H;
        int taken;
        public bool TryTake() { return Interlocked.CompareExchange(ref taken, 1, 0) == 0; }
        public void Release() { Interlocked.Exchange(ref taken, 0); }
    }

    public partial class Engine
    {
        public const int ThumbW = 480, ThumbH = 270;
        const string DraftKey = "\u0001taslak";

        class Target
        {
            public MonitorInfo M;
            public IntPtr Hwnd, Dc;
            public SceneInst Inst, Old;
            public double FadeT = 9;
            public string Want;
            public bool Covered, Shown;
            public double Lag; // örtülüyken atlanan karelerin süresi
            public float Scale = 1;
            public uint[] Q = new uint[4];
            public bool[] QOn = new bool[4];
            public int Qi;
            public double MsSum;
            public int MsN;
            public double Ms;
            public int Frames;
            public double Fps;
            public double Last;
            public float Cx = .5f, Cy = .5f, Vx, Vy, Presence, ClickX, ClickY;
            public double ClickT = -1000, OpenAt;
            public bool WasDown;
        }

        class Slot
        {
            public SceneInst Inst;
            public uint Fbo, Tex, Pbo;
            public bool Pending, Frozen, Sent;
            public double Last = -1, Age;
            public string Error;
            public SceneDef Def;
            public float Soft;
            public readonly PixelFrame Frame = new PixelFrame();
        }

        readonly Settings set;
        readonly Thread th;
        volatile bool run = true;
        DesktopHost host;
        IntPtr rc, baseDc;
        readonly List<Target> targets = new List<Target>();
        readonly Dictionary<string, SceneProgram> programs = new Dictionary<string, SceneProgram>();
        readonly Dictionary<string, Slot> slots = new Dictionary<string, Slot>();
        readonly AudioTap audio = new AudioTap();
        volatile List<SceneDef> scenes = new List<SceneDef>();
        volatile SceneDef draft;
        volatile bool draftNew;
        uint blit, audioTex, noiseTex;
        double now;
        volatile ScreenStat[] stats = new ScreenStat[0];
        public string Fatal;
        volatile bool rescan = true;
        double fps = 60;

        public volatile bool ThumbsOn, Paused, Locked;
        public bool NoDesktop, Bench;
        public volatile string Focus;
        public event Action ScenesChanged;
        public event Action<string, PixelFrame> Thumb;
        public event Action<string, string> SceneError;
        public event Action<string> DraftResult;

        public Engine(Settings s)
        {
            set = s;
            LoadScenes();
            th = new Thread(Loop) { IsBackground = true, Name = "cizim", Priority = ThreadPriority.AboveNormal };
        }

        public void Start() { th.Start(); }
        public void Stop()
        {
            run = false;
            if (th.IsAlive) th.Join(4000);
        }

        public List<SceneDef> Scenes { get { return scenes; } }
        public ScreenStat[] Stats { get { return stats; } }
        public SceneDef Find(string id)
        {
            return scenes.FirstOrDefault(delegate(SceneDef d) { return d.Id == id; });
        }

        public void SetDraft(string id, string src)
        {
            SceneDef d = src == null ? null : SceneDef.Parse(id, src);
            draft = d;
            draftNew = true;
        }

        public bool DraftActive { get { return draft != null; } }
        public void Refresh() { rescan = true; }

        // ---- sahne dosyaları ----
        public static string BuiltinDir { get { return Path.Combine(Settings.Root, "sahneler"); } }
        public static string UserDir { get { return Path.Combine(Settings.Root, "veri", "sahnelerim"); } }
        string stamp = "";
        bool LoadScenes()
        {
            var files = new List<string>();
            foreach (string dir in new[] { BuiltinDir, UserDir })
                if (Directory.Exists(dir)) files.AddRange(Directory.GetFiles(dir, "*.glsl"));
            string st = string.Join("|", files.Select(delegate(string f) { return f + File.GetLastWriteTimeUtc(f).Ticks; }).ToArray());
            if (st == stamp) return false;
            stamp = st;
            var l = new List<SceneDef>();
            foreach (string f in files)
                try
                {
                    SceneDef old = scenes.FirstOrDefault(delegate(SceneDef d)
                    {
                        return d.Path == f && d.Stamp == File.GetLastWriteTimeUtc(f);
                    });
                    SceneDef n = old ?? SceneDef.Load(f);
                    n.User = f.StartsWith(UserDir);
                    l.RemoveAll(delegate(SceneDef d) { return d.Id == n.Id; });
                    l.Add(n);
                }
            catch (IOException) { stamp = ""; }
            l.Sort(delegate(SceneDef a, SceneDef b)
            {
                return a.Order != b.Order ? a.Order.CompareTo(b.Order) : string.Compare(a.Name, b.Name, StringComparison.CurrentCulture);
            });
            scenes = l;
            return true;
        }

        readonly HashSet<SceneDef> broken = new HashSet<SceneDef>();
        SceneProgram Program(SceneDef d)
        {
            SceneProgram p;
            if (programs.TryGetValue(d.Id, out p) && (p.Def == d || broken.Contains(d))) return p;
            var n = SceneProgram.Compile(d);
            if (n.Error != null)
            {
                broken.Add(d);
                Action<string, string> e = SceneError;
                if (e != null) e(d.Id, n.Error);
                if (p != null && p.Error == null) return p; // bozuk kayıtta çalışan son sürüm ekranda kalır
            }
            if (p != null) Retire(p);
            programs[d.Id] = n;
            return n;
        }

        void Retire(SceneProgram p)
        {
            // Bu programı kullanan yüzeyler önce bırakılır.
            foreach (Target t in targets)
            {
                if (t.Inst != null && t.Inst.P == p)
                {
                    t.Inst.Dispose();
                    t.Inst = null;
                }
                if (t.Old != null && t.Old.P == p)
                {
                    t.Old.Dispose();
                    t.Old = null;
                }
            }
            foreach (Slot s in slots.Values)
                if (s.Inst != null && s.Inst.P == p)
                {
                    s.Inst.Dispose();
                    s.Inst = null;
                }
            if (pv != null && pv.Inst != null && pv.Inst.P == p)
            {
                pv.Inst.Dispose();
                pv.Inst = null;
            }
            p.Dispose();
        }

        /// <summary>Ekranda, önizlemede ya da oynayan küçük resimde kullanılmayan programları bırakır; en son kullanılan <paramref name="keep"/> tanesi kalır.</summary>
        void FreePrograms(int keep)
        {
            var idle = programs.Where(delegate(KeyValuePair<string, SceneProgram> q)
            {
                SceneProgram p = q.Value;
                return q.Key != DraftKey && !targets.Any(delegate(Target t)
                {
                    return t.Inst != null && t.Inst.P == p || t.Old != null && t.Old.P == p;
                }) && !slots.Values.Any(delegate(Slot s) { return s.Inst != null && s.Inst.P == p; })
                    && (pv == null || pv.Inst == null || pv.Inst.P != p);
            }).OrderByDescending(delegate(KeyValuePair<string, SceneProgram> q) { return q.Value.Used; }).Skip(keep).ToList();
            foreach (var q in idle)
            {
                q.Value.Dispose();
                programs.Remove(q.Key);
            }
        }

        static string WindowsWallpaper()
        {
            try
            {
                string s = Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Control Panel\Desktop", "WallPaper", null) as string;
                if (!string.IsNullOrEmpty(s) && File.Exists(s)) return s;
            }
            catch (Exception) { }
            string d = Environment.ExpandEnvironmentVariables(@"%SystemRoot%\web\wallpaper\Windows\img0.jpg");
            return File.Exists(d) ? d : null;
        }

        public static string FileFor(Settings s, SceneDef d)
        {
            if (d.FileKind == null) return null;
            string f = s.GetFile(d.Id);
            if (!string.IsNullOrEmpty(f) && File.Exists(f)) return f;
            return d.FileKind == "photo" ? WindowsWallpaper() : null;
        }

        void SyncMedia(SceneInst i)
        {
            if (i.P.Def.FileKind == null) return;
            string f = FileFor(set, i.P.Def);
            if (f == i.LastFile) return;
            i.LastFile = f;
            if (i.Media != null)
            {
                i.Media.Dispose();
                i.Media = null;
            }
            if (f != null) i.Media = Media.Open(i.P.Def.FileKind, f);
        }

        // ---- ortam ----
        /// <summary>Güneşin bulunulan yerdeki yüksekliği ve yönü, ay evresi ve günün kesri.</summary>
        public static float[] Sun(DateTime local)
        {
            DateTime u = local.ToUniversalTime();
            double lat = Weather.Lat * Math.PI / 180, lon = Weather.Lon;
            double n = (u - new DateTime(2000, 1, 1, 12, 0, 0, DateTimeKind.Utc)).TotalDays, rad = Math.PI / 180;
            double g = (357.529 + 0.98560028 * n) * rad, q = 280.459 + 0.98564736 * n, L = (q + 1.915 * Math.Sin(g) + 0.020 * Math.Sin(2 * g)) * rad,
                e = 23.439 * rad;
            double dec = Math.Asin(Math.Sin(e) * Math.Sin(L)), ra = Math.Atan2(Math.Cos(e) * Math.Sin(L), Math.Cos(L));
            double gmst = (280.46061837 + 360.98564736629 * n) * rad, ha = gmst + lon * rad - ra;
            double alt = Math.Asin(Math.Sin(lat) * Math.Sin(dec) + Math.Cos(lat) * Math.Cos(dec) * Math.Cos(ha));
            double hh = Math.IEEERemainder(ha, 2 * Math.PI) / Math.PI;
            double ph = ((n - 5.597661) / 29.530588853) % 1;
            if (ph < 0) ph += 1; // 6 Ocak 2000 yeni ayı
            return new[] { (float)(alt / rad), (float)hh, (float)ph, (float)local.TimeOfDay.TotalDays };
        }

        const double CoveredFps = 30; // üstü bütünüyle örtülü ekranda da sahne sürer, yalnızca seyrek çizilir
        bool onBattery, saver;
        void Environment_()
        {
            Win.POWERSTATUS p;
            if (Win.GetSystemPowerStatus(out p))
            {
                onBattery = p.AC == 0;
                saver = p.Saver == 1;
            }
            var rects = new List<RECT>();
            if (targets.Count > 0)
                Win.EnumWindows(delegate(IntPtr h, IntPtr l)
                {
                    if (!Win.IsWindowVisible(h) || Win.IsIconic(h)) return true;
                    long ex = Win.Ex(h);
                    if ((ex & 0x80020) != 0 && Win.ClassOf(h) != "Shell_TrayWnd" && Win.ClassOf(h) != "Shell_SecondaryTrayWnd")
                        return true;
                    int cl;
                    if (Win.DwmGetWindowAttribute(h, 14, out cl, 4) == 0 && cl != 0) return true;
                    string c = Win.ClassOf(h);
                    if (c == "Progman" || c == "WorkerW" || c == "WpMotorYuzey") return true;
                    RECT r;
                    if (Win.DwmGetWindowAttribute(h, 9, out r, 16) == 0 && r.W > 20 && r.H > 20) rects.Add(r);
                    return true;
                }, IntPtr.Zero);
            foreach (Target t in targets)
            {
                RECT m = t.M.R;
                bool open = false;
                for (int y = 0; y < 27 && !open; y++)
                    for (int x = 0; x < 48 && !open; x++)
                    {
                        int px = m.L + (int)((x + .5) / 48 * m.W), py = m.T + (int)((y + .5) / 27 * m.H);
                        bool hit = false;
                        foreach (RECT r in rects)
                            if (px >= r.L && px < r.R && py >= r.T && py < r.B)
                            {
                                hit = true;
                                break;
                            }
                        open = !hit;
                    }
                t.Covered = !open && !Bench;
                if (!t.Covered) t.OpenAt = now;
            }
        }

        void SyncTargets()
        {
            List<MonitorInfo> ms = MonitorInfo.All().Where(delegate(MonitorInfo m) { return set.RunsOn(m.Id); }).ToList();
            bool same = ms.Count == targets.Count;
            if (same)
                for (int i = 0; i < ms.Count; i++)
                {
                    RECT a = ms[i].R, b = targets[i].M.R;
                    if (ms[i].Id != targets[i].M.Id || a.L != b.L || a.T != b.T || a.R != b.R || a.B != b.B || !Win.IsWindow(targets[i].Hwnd))
                        same = false;
                }
            if (same)
            {
                for (int i = 0; i < ms.Count; i++) targets[i].M = ms[i];
                return;
            }
            GL.wglMakeCurrent(baseDc, rc);
            foreach (Target t in targets) Drop(t);
            targets.Clear();
            foreach (MonitorInfo m in ms)
            {
                IntPtr h = host.Create(m.R);
                if (h == IntPtr.Zero) continue;
                IntPtr dc = Win.GetDC(h);
                if (!GL.PrepareDc(dc))
                {
                    host.Destroy(h);
                    continue;
                }
                var t = new Target { M = m, Hwnd = h, Dc = dc, Scale = set.Quality == 3 ? 1 : .8f };
                for (int i = 0; i < 4; i++) GL.glGenQueries(1, out t.Q[i]);
                targets.Add(t);
            }
        }

        void Drop(Target t)
        {
            if (t.Inst != null) t.Inst.Dispose();
            if (t.Old != null) t.Old.Dispose();
            for (int i = 0; i < 4; i++) GL.glDeleteQueries(1, ref t.Q[i]);
            host.Destroy(t.Hwnd);
            DropFrost(t.M.Id);
            List<GameButton> gone;
            gameButtons.TryRemove(t.M.Id, out gone);
            if (PlayOn(t.M.Id) != null) CloseGame();
        }

        // ---- ana döngü ----
        void Loop()
        {
            ThreadName.Set("cizim");
            try { LoopInner(); }
            catch (Exception e)
            {
                Fatal = e.Message;
                try { File.AppendAllText(Path.Combine(Settings.Root, "hata.txt"), DateTime.Now + " " + e + "\r\n"); }
                catch (Exception) { }
            }
        }

        void InitGl()
        {
            host = new DesktopHost();
            baseDc = Win.GetDC(host.BaseWindow);
            rc = GL.CreateContext(baseDc);
            Gpu = Marshal.PtrToStringAnsi(GL.glGetString(0x1F01)) + ", OpenGL " + Marshal.PtrToStringAnsi(GL.glGetString(0x1F02)); // GL_RENDERER, GL_VERSION
            if (GL.wglSwapIntervalEXT != null) GL.wglSwapIntervalEXT(0);
            string err;
            blit = GL.Program("#version 330 core\nvoid main(){ vec2 p=vec2((gl_VertexID<<1)&2, gl_VertexID&2); gl_Position=vec4(p*2.-1.,0,1); }",
                BlitFs, out err);
            if (blit == 0) throw new Exception(L.T("Son işlem derlenemedi: ") + err);
            var rnd = new Random(7);
            var px = new byte[256 * 256 * 4];
            rnd.NextBytes(px);
            var g = GCHandle.Alloc(px, GCHandleType.Pinned);
            noiseTex = GL.Tex(256, 256, GL.RGBA8, GL.RGBA, GL.UBYTE, g.AddrOfPinnedObject(), true, true, true);
            g.Free();
            audioTex = GL.Tex(AudioTap.Bands, 1, GL.R32F, GL.RED, GL.FLOAT, IntPtr.Zero, true, false, false);
        }

        /// <summary>Ekran kartının adı ve OpenGL sürümü; Hakkında bölümü için.</summary>
        public volatile string Gpu = "";
        void LoopInner()
        {
            InitGl();
            if (!Bench && !NoDesktop)
            {
                input = new DesktopInput(this, set);
                host.Hotkey = delegate(int id)
                {
                    Action<int> e = Hotkey;
                    if (e != null) e(id);
                };
                host.Every(50, input.Tick);
            }
            var sw = Stopwatch.StartNew();
            IntPtr timer = Win.CreateWaitableTimerEx(IntPtr.Zero, null, 2, 0x1F0003);
            if (timer == IntPtr.Zero) timer = Win.CreateWaitableTimerEx(IntPtr.Zero, null, 0, 0x1F0003);
            double last = 0, tEnv = -1, tMon = -1, tFiles = 0, tStat = 0, tShuffle = 0, next = 0;
            while (run)
            {
                now = sw.Elapsed.TotalSeconds;
                double dt = Math.Min(.1, now - last);
                last = now;
                if (now > tMon && !NoDesktop)
                {
                    tMon = now + 1;
                    SyncTargets();
                    if (!Bench)
                    {
                        SyncHotkeys();
                        if (set.DayPlan) DayScene();
                        else dayPart = -1;
                    }
                }
                if (now > tEnv)
                {
                    tEnv = now + .25;
                    Environment_();
                }
                if (now > tFiles || rescan)
                {
                    rescan = false;
                    tFiles = now + 1;
                    if (LoadScenes())
                    {
                        Action a = ScenesChanged;
                        if (a != null) a();
                    }
                }
                if (nudged)
                {
                    nudged = false;
                    lively = now;
                    pvHot = now;
                    touched = now;
                }
                bool eco = onBattery && set.Battery == 1;
                bool all = !Bench && (Paused && now - touched > .5 || Locked || host.DisplayOff || saver && set.Battery > 0 || onBattery
                    && set.Battery == 2);
                if (set.Shuffle > 0 && now - tShuffle > set.Shuffle * 60)
                {
                    if (tShuffle > 0 && !all && play == null) Next();
                    tShuffle = now;
                }
                else if (set.Shuffle == 0) tShuffle = 0;

                int hz = 60;
                foreach (Target t in targets) hz = Math.Max(hz, t.M.Hz);
                fps = Pace(Math.Min(hz, 165), eco);
                if (audio.On) UploadAudio();
                bool any = false, needAudio = false;
                foreach (Target t in targets)
                {
                    string id = set.SceneFor(set.SameOnAll ? "*" : t.M.Id);
                    SceneDef d = Find(id) ?? scenes.FirstOrDefault();
                    if (d == null) continue;
                    bool gaming = PlayOn(t.M.Id) != null && !Locked && !host.DisplayOff;
                    if (!gaming && Paused && !Locked && !host.DisplayOff && !t.Covered && t.Shown
                        && now - t.Last >= (now - lively < .5 ? 1 / 60.0 : 1) && Shown(t.M.Id).Count > 0)
                    {
                        t.Fps = 0;
                        Draw(t, d, 0, eco);
                        continue;
                    } // sahne dururken saat ilerler
                    if (!gaming && (all || t.Covered && set.CoverPause) && t.Shown)
                    {
                        // ilk kare her durumda çizilir
                        t.Fps = 0;
                        if (t.Inst != null && t.Inst.Output != 0 && now - Math.Max(t.OpenAt, t.Last) > 10)
                        {
                            GL.wglMakeCurrent(baseDc, rc);
                            t.Inst.Trim();
                            DropFrost(t.M.Id);
                        }
                        continue;
                    }
                    if (d.NeedsAudio || SongNeedsAudio(t.M.Id)) needAudio = true;
                    any = true;
                    t.Lag += dt;
                    if (t.Covered && t.Shown && t.Lag < .9 / CoveredFps) continue;
                    Draw(t, d, t.Lag, eco);
                    t.Lag = 0;
                }
                if (ThumbsOn && Preview != null)
                {
                    any = true;
                    DrawPreview();
                }
                else if (ThumbsOn)
                {
                    any = true;
                    FreePreview();
                    needAudio |= DrawSlots();
                }
                else if (slots.Count > 0 || pv != null)
                {
                    GL.wglMakeCurrent(baseDc, rc);
                    FreePreview();
                    foreach (Slot s in slots.Values) FreeSlot(s);
                    slots.Clear();
                    FreePrograms(0);
                }
                audio.Enable(needAudio);

                if (now - tStat > .5)
                {
                    foreach (Target t in targets)
                    {
                        t.Fps = t.Frames / (now - tStat);
                        t.Frames = 0;
                        Adapt(t, eco);
                    }
                    tStat = now;
                    Publish(all);
                }

                if (!any)
                {
                    Thread.Sleep(60);
                    next = sw.Elapsed.TotalSeconds;
                    continue;
                }
                next += 1.0 / fps;
                double left = next - sw.Elapsed.TotalSeconds;
                if (left < -.1) next = sw.Elapsed.TotalSeconds;
                else if (left > .0003)
                {
                    long due = -(long)(left * 1e7);
                    if (Win.SetWaitableTimer(timer, ref due, 0, IntPtr.Zero, IntPtr.Zero, false))
                        Win.WaitForSingleObject(timer, 200);
                    else Thread.Sleep((int)(left * 1000));
                }
            }
            if (input != null) host.Run(input.Unhook);
            audio.Enable(false);
            GL.wglMakeCurrent(baseDc, rc);
            foreach (Target t in targets) Drop(t);
            targets.Clear();
            GL.wglMakeCurrent(IntPtr.Zero, IntPtr.Zero);
            GL.wglDeleteContext(rc);
        }

        public void Next()
        {
            List<string> favs = set.Favs;
            var pool = scenes.Where(delegate(SceneDef d)
            {
                return (d.FileKind != "video" || FileFor(set, d) != null) && (!set.ShuffleFavs || favs.Contains(d.Id));
            }).ToList();
            if (pool.Count < 2) return;
            var keys = set.SameOnAll ? new List<string> { "*" } : MonitorInfo.All().Select(delegate(MonitorInfo m) { return m.Id; }).ToList();
            foreach (string k in keys)
            {
                int i = pool.FindIndex(delegate(SceneDef d) { return d.Id == set.SceneFor(k); });
                set.SetScene(k, pool[(i + 1) % pool.Count].Id);
            }
            try { set.Save(); }
            catch (IOException) { }
        }

        // ---- güne göre sahne ----
        int dayPart = -1;
        /// <summary>Güneşin durumuna göre günün bölümü: 0 sabah, 1 gündüz, 2 akşam, 3 gece.</summary>
        public static int DayPart(float altitude, float hourAngle)
        {
            if (altitude < -6) return 3;
            if (altitude > 12) return 1;
            return hourAngle < 0 ? 0 : 2;
        }

        /// <summary>Bölüm değişince o bölümün sahnesine geçer; arada elle seçilen sahneye dokunmaz.</summary>
        void DayScene()
        {
            float[] s = Sun(DateTime.Now);
            int part = DayPart(s[0], s[1]);
            if (part == dayPart) return;
            dayPart = part;
            string id = set.DayScenes[part];
            if (Find(id) == null) return;
            foreach (string k in set.SameOnAll ? new List<string> { "*" } : MonitorInfo.All().Select(delegate(MonitorInfo m)
            {
                return m.Id;
            }).ToList()) set.SetScene(k, id);
        }
        double touched = -9; // duraklatılmışken tıklanan widget'ın yeni hali yine de çizilsin
        public void RestartDayPlan() { dayPart = -1; }

        // ---- genel kısayollar ----
        public event Action<int> Hotkey;
        /// <summary>Başka bir uygulamanın tuttuğu için alınamayan kısayollar.</summary>
        public volatile string HotkeyError;
        bool hotkeys;
        void SyncHotkeys()
        {
            if (hotkeys == set.Hotkeys) return;
            hotkeys = set.Hotkeys;
            HotkeyError = host.SetHotkeys(hotkeys);
        }

        void UploadAudio()
        {
            var g = GCHandle.Alloc(audio.Spectrum, GCHandleType.Pinned);
            GL.glBindTexture(GL.TEX2D, audioTex);
            GL.glTexSubImage2D(GL.TEX2D, 0, 0, 0, AudioTap.Bands, 1, GL.RED, GL.FLOAT, g.AddrOfPinnedObject());
            g.Free();
        }
        float[] sunNow;
        double sunAt;
        FrameInput BaseInput()
        {
            DateTime d = DateTime.Now;
            if (sunNow == null || now - sunAt > 1)
            {
                sunNow = Sun(d);
                sunAt = now;
            }
            return new FrameInput
            {
                Cx = .5f, Cy = .5f, ClickX = .5f, ClickY = .5f, ClickAge = 1000, Sun = sunNow,
                Date = new[] { d.Year, d.Month - 1, d.Day, (float)d.TimeOfDay.TotalSeconds },
                Bass = audio.Bass, Mid = audio.Mid, Treble = audio.Treble, Level = audio.Level, AudioTex = audioTex, NoiseTex = noiseTex
            };
        }

        Func<string, float[]> Values(string scene)
        {
            return delegate(string p) { return set.Get(scene, p); };
        }

        void Draw(Target t, SceneDef d, double dt, bool eco)
        {
            SceneProgram p = Program(d);
            if (p.Error != null) return;
            if (t.Inst == null || t.Inst.P != p || t.Inst.Time > 5400 && PlayOn(t.M.Id) == null)
            {
                // Sahne değişimi (ve kayan nokta hassasiyeti için 90 dakikada bir yenileme) yumuşak geçişle.
                if (t.Old != null) t.Old.Dispose();
                t.Old = t.Inst != null && t.Inst.Output != 0 ? t.Inst : null;
                t.Inst = new SceneInst(p);
                t.FadeT = t.Old != null ? 0 : 9;
                t.MsN = 0;
                t.MsSum = 0;
            }
            SyncMedia(t.Inst);
            FrameInput f = BaseInput();
            Cursor(t, ref f, dt);
            Play game = PlayOn(t.M.Id);
            if (game != null && d.Game != game.G.Id)
            {
                CloseGame(); // sahne değişti
                game = null;
            }
            Func<string, float[]> values = Values(d.Id);
            double flow = dt;
            float sway = (f.Cx - .5f) * .05f * f.Presence;
            if (game != null)
            {
                StepGame(game, t.Covered || Locked || host.DisplayOff, dt);
                flow = game.Paused ? 0 : dt * game.G.Flow;
                if (game.G is Drive) values = Steer(game.G, d.Id, ref f);
            }
            GL.wglMakeCurrent(t.Dc, rc);
            int prev = t.Qi;
            t.Qi = (t.Qi + 1) & 3;
            if (t.QOn[t.Qi])
            {
                int ok;
                GL.glGetQueryObjectiv(t.Q[t.Qi], 0x8867, out ok);
                if (ok != 0)
                {
                    ulong ns;
                    GL.glGetQueryObjectui64v(t.Q[t.Qi], 0x8866, out ns);
                    t.MsSum += ns / 1e6;
                    t.MsN++;
                    t.QOn[t.Qi] = false;
                }
            }
            bool q = !t.QOn[t.Qi];
            if (q) GL.glBeginQuery(0x88BF, t.Q[t.Qi]);
            int W = t.M.R.W, H = t.M.R.H;
            float sc = d.FileKind == "video" ? 1 : t.Scale;
            int w = Math.Max(64, (int)(W * sc)) , h = Math.Max(36, (int)(H * sc));
            t.Inst.Render(w, h, flow, ref f, values);
            if (t.FadeT < 1.6)
            {
                t.FadeT += dt;
                lively = now;
            }
            else if (t.Old != null)
            {
                t.Old.Dispose();
                t.Old = null;
            }
            Composite(0, t.Inst, t.Old, (float)Math.Min(1, t.FadeT / 1.5), W, H, false);
            if (game == null)
                DrawWidgets(0, t.M.Id, t.Inst, t.Old, (float)Math.Min(1, t.FadeT / 1.5), W, H, false, false);
            DrawGame(0, t.M.Id, d, game, sway, W, H, t.M.Bottom, false);
            if (q)
            {
                GL.glEndQuery(0x88BF);
                t.QOn[t.Qi] = true;
            }
            GL.SwapBuffers(t.Dc);
            t.Frames++;
            t.Last = now;
            if (!t.Shown)
            {
                t.Shown = true;
                if (!Bench) host.Reveal(t.Hwnd);
            }
        }

        POINT lastPt;
        double moved = -9, lively = -9;

        /// <summary>Akıllı mod: imleç masaüstünde gezerken ya da sahne geçişinde ekranın hızı, yoksa onun 60'a en yakın tam böleni.</summary>
        double Pace(int hz, bool eco)
        {
            double f = set.Fps > 0 ? set.Fps : set.Fps == 0 || now - lively < 1.5 ? hz : hz / Math.Max(1, Math.Round(hz / 60.0));
            return eco ? Math.Min(f, 24) : f;
        }

        void Cursor(Target t, ref FrameInput f, double dt)
        {
            POINT p;
            Win.GetCursorPos(out p);
            RECT r = t.M.R;
            float x = (p.X - r.L) / (float)r.W, y = 1 - (p.Y - r.T) / (float)r.H;
            if (p.X != lastPt.X || p.Y != lastPt.Y)
            {
                lastPt = p;
                moved = now;
            }
            bool inside = x >= 0 && x <= 1 && y >= 0 && y <= 1, desk = false;
            if (inside)
            {
                string c = Win.ClassOf(Win.GetAncestor(Win.WindowFromPoint(p), 2));
                desk = c == "Progman" || c == "WorkerW";
            }
            if (desk && now - moved < 1.5) lively = now;
            float k = 1 - (float)Math.Exp(-dt * 14), ox = t.Cx, oy = t.Cy;
            if (inside)
            {
                t.Cx += (x - t.Cx) * k;
                t.Cy += (y - t.Cy) * k;
            }
            t.Presence += ((desk ? 1 : 0) - t.Presence) * (1 - (float)Math.Exp(-dt * 5));
            float inv = 1f / (float)Math.Max(dt, .002);
            t.Vx = (t.Cx - ox) * inv;
            t.Vy = (t.Cy - oy) * inv;
            bool down = desk && (Win.GetAsyncKeyState(1) & 0x8000) != 0;
            if (down && !t.WasDown)
            {
                t.ClickX = x;
                t.ClickY = y;
                t.ClickT = now;
            }
            t.WasDown = down;
            f.Cx = t.Cx;
            f.Cy = t.Cy;
            f.Vx = t.Vx;
            f.Vy = t.Vy;
            f.Presence = t.Presence;
            f.Down = down ? 1 : 0;
            f.ClickX = t.ClickX;
            f.ClickY = t.ClickY;
            f.ClickAge = (float)Math.Min(1000, now - t.ClickT);
        }

        void Adapt(Target t, bool eco)
        {
            if (t.MsN < 5) return;
            t.Ms = t.MsSum / t.MsN;
            t.MsN = 0;
            t.MsSum = 0;
            int ql = eco ? 0 : set.Quality;
            if (ql == 3)
            {
                t.Scale = 1;
                return;
            }
            double budget = new[] { .08, .25, .5 }[ql] * 1000 / fps / Math.Max(1, targets.Count(delegate(Target x) { return !x.Covered; }));
            float max = ql == 0 ? .7f : 1f;
            if (t.Ms > budget * 1.1) t.Scale *= (float)Math.Max(.8, Math.Sqrt(budget / t.Ms));
            else if (t.Ms < budget * .6) t.Scale += .05f;
            t.Scale = Math.Max(.4f, Math.Min(max, (float)Math.Round(t.Scale * 20) / 20));
        }

        void Publish(bool all)
        {
            stats = targets.Select(delegate(Target t)
            {
                string st = Paused ? L.T("Duraklatıldı") : all ? (onBattery ? L.T("Pil: duraklatıldı") : L.T("Duraklatıldı")) : t.Covered
                    && set.CoverPause ? L.T("Üstü kapalı: çizim yok") : null;
                return new ScreenStat
                {
                    Id = t.M.Id, Label = t.M.Label, SceneId = set.SceneFor(set.SameOnAll ? "*" : t.M.Id), State = st, Fps = t.Fps, GpuMs = t.Ms,
                    Scale = t.Scale, W = t.M.R.W, H = t.M.R.H
                };
            }).ToArray();
        }

        // ---- arayüzdeki canlı küçük resimler ----
        void FreeSlot(Slot s)
        {
            s.Pending = false;
            if (s.Inst != null) s.Inst.Dispose();
            GL.Del(ref s.Tex);
            if (s.Fbo != 0) GL.glDeleteFramebuffers(1, ref s.Fbo);
            if (s.Pbo != 0) GL.glDeleteBuffers(1, ref s.Pbo);
        }
        bool DrawSlots()
        {
            GL.wglMakeCurrent(baseDc, rc);
            bool aud = false;
            if (draftNew)
            {
                draftNew = false;
                SceneDef d = draft;
                SceneProgram np = null;
                string err = null;
                if (d != null)
                {
                    np = SceneProgram.Compile(d);
                    err = np.Error;
                }
                if (d == null || err == null)
                {
                    SceneProgram old;
                    Slot s;
                    if (slots.TryGetValue(DraftKey, out s))
                    {
                        FreeSlot(s);
                        slots.Remove(DraftKey);
                    }
                    if (programs.TryGetValue(DraftKey, out old))
                    {
                        old.Dispose();
                        programs.Remove(DraftKey);
                    }
                    if (np != null) programs[DraftKey] = np;
                }
                Action<string> r = DraftResult;
                if (r != null && d != null) r(err);
            }
            foreach (string gone in slots.Keys.Where(delegate(string k) { return k != DraftKey && Find(k) == null; }).ToList())
            {
                FreeSlot(slots[gone]);
                slots.Remove(gone);
            }
            SceneProgram dp;
            programs.TryGetValue(DraftKey, out dp);
            if (dp != null)
            {
                DrawSlot(DraftKey, dp, 1.0 / 30);
                return dp.Def.NeedsAudio;
            }

            // Yalnızca üzerine gelinen (yoksa seçili) sahne oynar. Ötekiler birkaç kare ısınıp donar; tamponları ve programları bırakılır.
            int budget = 2;
            bool compiled = false;
            foreach (SceneDef d in scenes)
            {
                Slot s;
                slots.TryGetValue(d.Id, out s);
                if (s != null && s.Frozen && (s.Def != d || s.Soft != set.Soft))
                {
                    s.Frozen = false;
                    s.Age = 0;
                }
                bool live = d.Id == Focus || set.LiveThumbs;
                if (!live && (s != null && s.Frozen || budget == 0)) continue;
                if (s != null) s.Frozen = false;
                SceneProgram p;
                bool cached = programs.TryGetValue(d.Id, out p) && p.Def == d;
                if (!cached)
                {
                    if (compiled) continue;
                    compiled = true;
                    p = Program(d);
                }
                p.Used = now;
                if (d.NeedsAudio && d.Id == Focus) aud = true;
                if (p.Error != null || !DrawSlot(d.Id, p, d.Id == Focus ? 1.0 / 30 : live ? 1.0 / 15 : 1.0 / 60) || live)
                    continue;
                budget--;
                s = slots[d.Id];
                double warm = d.FileKind != null ? 1.2 : d.Passes.Count > 1 ? 5 : .1; // çok geçişli sahnelerin görüntüsü zamanla birikir
                if (s.Age > warm && s.Sent) Freeze(s, d);
            }
            FreePrograms(4);
            return aud;
        }

        void Freeze(Slot s, SceneDef d)
        {
            s.Frozen = true;
            s.Def = d;
            s.Soft = set.Soft;
            FreeSlot(s);
            s.Inst = null;
            s.Fbo = s.Pbo = 0;
        }
        bool DrawSlot(string key, SceneProgram p, double every)
        {
            Slot s;
            if (!slots.TryGetValue(key, out s))
            {
                s = new Slot();
                slots[key] = s;
            }
            if (s.Fbo == 0)
            {
                s.Tex = GL.Tex(ThumbW, ThumbH, GL.RGBA8, GL.RGBA, GL.UBYTE, IntPtr.Zero, true, false, false);
                GL.glGenFramebuffers(1, out s.Fbo);
                GL.glBindFramebuffer(GL.FB, s.Fbo);
                GL.glFramebufferTexture2D(GL.FB, 0x8CE0, GL.TEX2D, s.Tex, 0);
                GL.glGenBuffers(1, out s.Pbo);
                GL.glBindBuffer(0x88EB, s.Pbo);
                GL.glBufferData(0x88EB, new IntPtr(ThumbW * ThumbH * 4), IntPtr.Zero, 0x88E1);
                GL.glBindBuffer(0x88EB, 0);
                s.Sent = false;
                s.Age = 0;
            }
            if (s.Last >= 0 && now - s.Last < every - .002) return false;
            double dt = s.Last < 0 || now - s.Last > .15 ? .033 : now - s.Last;
            s.Last = now;
            s.Age += dt;
            if (s.Pending && s.Frame.TryTake())
            {
                Action<string, PixelFrame> e = Thumb;
                if (e != null && ReadBack(s.Pbo, ThumbW, ThumbH, s.Frame))
                {
                    s.Sent = true;
                    e(key == DraftKey ? "" : key, s.Frame);
                }
                else s.Frame.Release();
            }
            if (s.Inst != null && s.Inst.P != p)
            {
                s.Inst.Dispose();
                s.Inst = null;
            }
            if (s.Inst == null) s.Inst = new SceneInst(p) { Time = 20 };
            SyncMedia(s.Inst);
            FrameInput f = BaseInput();
            f.Cx = .5f + .3f * (float)Math.Sin(now * .5);
            f.Cy = .5f + .22f * (float)Math.Sin(now * .83);
            f.Vx = .15f * (float)Math.Cos(now * .5);
            f.Vy = .18f * (float)Math.Cos(now * .83);
            f.Presence = .7f;
            s.Inst.Render(ThumbW, ThumbH, dt, ref f, Values(p.Def.Id));
            Composite(s.Fbo, s.Inst, null, 1, ThumbW, ThumbH, true);
            GL.glBindBuffer(0x88EB, s.Pbo);
            GL.glReadPixels(0, 0, ThumbW, ThumbH, GL.BGRA, GL.UBYTE, IntPtr.Zero);
            GL.glBindBuffer(0x88EB, 0);
            s.Pending = true;
            return true;
        }

        static bool ReadBack(uint pbo, int w, int h, PixelFrame f)
        {
            int n = w * h * 4;
            if (f.Px.Length != n) f.Px = new byte[n];
            f.W = w;
            f.H = h;
            GL.glBindBuffer(0x88EB, pbo);
            IntPtr m = GL.glMapBuffer(0x88EB, 0x88B8);
            if (m != IntPtr.Zero)
            {
                Marshal.Copy(m, f.Px, 0, n);
                GL.glUnmapBuffer(0x88EB);
            }
            GL.glBindBuffer(0x88EB, 0);
            return m != IntPtr.Zero;
        }

        // ---- son işlem ----
        const string BlitFs = @"#version 330 core
uniform sampler2D uSrc,uPrev; uniform float uFade,uFlip,uSeed,uSoft; uniform vec2 uSrcSize,uDst; out vec4 o;
float h(vec2 p){ vec3 q=fract(vec3(p.xyx)*.1031); q+=dot(q,q.yzx+33.33); return fract((q.x+q.y)*q.z); }
vec3 cubic(sampler2D s, vec2 uv, vec2 sz){ // 5 örnekli Catmull-Rom
  vec2 p=uv*sz, c=floor(p-.5)+.5, f=p-c;
  vec2 w0=f*(-.5+f*(1.-.5*f)), w1=1.+f*f*(-2.5+1.5*f), w2=f*(.5+f*(2.-1.5*f)), w3=f*f*(-.5+.5*f), w12=w1+w2;
  vec2 a=(c-1.)/sz, b=(c+w2/w12)/sz, d=(c+2.)/sz;
  vec4 r=vec4(texture(s,vec2(b.x,a.y)).rgb,1.)*(w12.x*w0.y)+vec4(texture(s,vec2(a.x,b.y)).rgb,1.)*(w0.x*w12.y)+vec4(texture(s,b).rgb,1.)*(w12.x*w12.y)+vec4(texture(s,vec2(d.x,b.y)).rgb,1.)*(w3.x*w12.y)+vec4(texture(s,vec2(b.x,d.y)).rgb,1.)*(w12.x*w3.y);
  return max(r.rgb/r.a,0.); }
vec3 soften(vec2 uv){ // yakın bulanıklık kenarları, geniş olan parlaklığı yumuşatır
  float R=uSoft*uDst.y/1080.*3.4, a0=h(gl_FragCoord.xy)*6.283; vec3 a=texture(uSrc,uv).rgb, b=vec3(0.); float w=1.;
  for(int i=0;i<14;i++){ float f=(float(i)+.5)/14., t=float(i)*2.39996+a0; vec2 d=vec2(cos(t),sin(t))*sqrt(f)/uDst; float k=1.-.65*f; a+=min(texture(uSrc,uv+d*R).rgb,4.)*k; w+=k; b+=min(texture(uSrc,uv+d*R*6.).rgb,4.); }
  vec3 c=mix(a/w,b/14.,.34*uSoft); return mix(c,c*.90+.035,uSoft*.55); }
void main(){
  vec2 uv=gl_FragCoord.xy/uDst; if(uFlip>.5) uv.y=1.-uv.y;
  vec3 c = uSoft>.01 ? soften(uv) : uSrcSize.x<uDst.x-1. ? cubic(uSrc,uv,uSrcSize) : texture(uSrc,uv).rgb;
  if(uFade<1.){ float n=.5+.25*sin(uv.x*3.1+uv.y*2.3)+.25*sin(uv.y*4.7-uv.x*2.9); float e=smoothstep(0.,1.,clamp(uFade*1.6-n*.6,0.,1.)); c=mix(texture(uPrev,uv).rgb,c,e); }
  float s=uSeed; c+=(h(gl_FragCoord.xy+s)+h(gl_FragCoord.xy+s+71.7)-1.)/255.; // renk basamaklarını gizleyen titreşim
  o=vec4(c,1.);
}";
        readonly Dictionary<string, int> bl = new Dictionary<string, int>();
        int B(string n)
        {
            int l;
            if (!bl.TryGetValue(n, out l))
            {
                l = GL.glGetUniformLocation(blit, n);
                bl[n] = l;
            }
            return l;
        }

        void Composite(uint fbo, SceneInst a, SceneInst old, float fade, int W, int H, bool flip)
        {
            GL.glBindFramebuffer(GL.FB, fbo);
            GL.glViewport(0, 0, W, H);
            GL.glUseProgram(blit);
            GL.Bind(0, a.Output);
            GL.glUniform1i(B("uSrc"), 0);
            GL.Bind(1, old != null ? old.Output : a.Output);
            GL.glUniform1i(B("uPrev"), 1);
            GL.glUniform1f(B("uFade"), old != null ? fade : 1);
            GL.glUniform1f(B("uFlip"), flip ? 1 : 0);
            GL.glUniform2f(B("uSrcSize"), a.W, a.H);
            GL.glUniform2f(B("uDst"), W, H);
            GL.glUniform1f(B("uSeed"), (float)(now * 60 % 97));
            GL.glUniform1f(B("uSoft"), set.Soft);
            GL.glDrawArrays(4, 0, 3);
        }

        // ---- ekrana çıkmadan sahneyi PNG'ye çizer (test) ----
        public string Shot(string id, string png, int w, int h, double t, int frames, Dictionary<string, float> over, float cx, string file)
        {
            InitGl();
            SceneDef d = Find(id);
            if (d == null) return "sahne yok: " + id;
            SceneProgram p = SceneProgram.Compile(d);
            if (p.Error != null) return p.Error;
            var i = new SceneInst(p);
            i.Time = t;
            FrameInput f = BaseInput();
            if (file != null)
            {
                i.Media = Media.Open(d.FileKind, file);
                Thread.Sleep(1500);
            }
            else
            {
                SyncMedia(i);
                if (i.Media != null) Thread.Sleep(1200);
            }
            if (d.NeedsAudio || set.Widgets.Any(Lively))
            {
                var sp = new float[64];
                for (int k = 0; k < 64; k++) sp[k] = (float)Math.Max(0, .55 + .45 * Math.Sin(k * .5) - k * .006);
                var g = GCHandle.Alloc(sp, GCHandleType.Pinned);
                GL.glBindTexture(GL.TEX2D, audioTex);
                GL.glTexSubImage2D(GL.TEX2D, 0, 0, 0, 64, 1, GL.RED, GL.FLOAT, g.AddrOfPinnedObject());
                g.Free();
                f.Bass = .6f;
                f.Mid = .5f;
                f.Treble = .3f;
                f.Level = .5f;
            }
            uint q;
            GL.glGenQueries(1, out q);
            ulong ns = 0;
            Func<string, float[]> v = delegate(string n)
            {
                float o;
                return over.TryGetValue(n, out o) ? new[] { o } : null;
            };
            Play demo = Demo(d, over, w / (float)h);
            for (int k = 0; k < frames; k++)
            {
                f.Cx = .5f + cx * (float)Math.Sin(k * .05);
                f.Cy = .5f + cx * .6f * (float)Math.Sin(k * .083);
                f.Vx = cx * 3 * (float)Math.Cos(k * .05);
                f.Vy = cx * 3 * (float)Math.Cos(k * .083);
                f.Presence = cx > 0 ? 1 : 0;
                if (k == frames - 1)
                {
                    GL.glFinish();
                    GL.glBeginQuery(0x88BF, q);
                }
                if (demo != null && demo.G is Drive) v = Steer(demo.G, d.Id, ref f);
                i.Render(w, h, 1 / 60.0, ref f, v);
                if (i.Media != null) Thread.Sleep(12);
            }
            GL.glEndQuery(0x88BF);
            GL.glGetQueryObjectui64v(q, 0x8866, out ns);
            if (i.Media != null && i.Media.Error != null) return i.Media.Error;
            uint fbo, tex = GL.Tex(w, h, GL.RGBA8, GL.RGBA, GL.UBYTE, IntPtr.Zero, true, false, false);
            GL.glGenFramebuffers(1, out fbo);
            GL.glBindFramebuffer(GL.FB, fbo);
            GL.glFramebufferTexture2D(GL.FB, 0x8CE0, GL.TEX2D, tex, 0);
            Composite(fbo, i, null, 1, w, h, true);
            if (demo == null) DrawWidgets(fbo, null, i, null, 1, w, h, true, true);
            if (over.ContainsKey("oyun")) DrawGame(fbo, "", d, demo, 0, w, h, (int)(h * .955f), true);
            GL.glBindFramebuffer(GL.FB, fbo);
            using (var b = new Bitmap(w, h, PixelFormat.Format32bppRgb))
            {
                var l = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb);
                GL.glReadPixels(0, 0, w, h, GL.BGRA, GL.UBYTE, l.Scan0);
                b.UnlockBits(l);
                b.Save(png, ImageFormat.Png);
            }
            uint er = GL.glGetError();
            string hw = i.Media is VideoMedia ? " donanim=" + ((VideoMedia)i.Media).Hardware : "";
            return "tamam " + id + " gpu=" + (ns / 1e6).ToString("0.00", CultureInfo.InvariantCulture) + "ms"
                + (er != 0 ? " GLHATA " + er.ToString("X") : "") + hw;
        }
    }
}
