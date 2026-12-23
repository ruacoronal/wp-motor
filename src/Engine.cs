using System;
using System.Collections.Concurrent;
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
        volatile bool done;
        public bool TryTake() { return Interlocked.CompareExchange(ref taken, 1, 0) == 0; }
        public void Release()
        {
            Interlocked.Exchange(ref taken, 0);
            if (done) Drop();
        }

        /// <summary>Bir daha kare gelmeyecek: tampon boştaysa hemen, arayüz okuyorsa o bitince bırakılır.</summary>
        public void Drop()
        {
            done = true;
            if (!TryTake()) return;
            Px = new byte[0];
            Interlocked.Exchange(ref taken, 0);
        }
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
            public double FadeT = 9, FadeLen = 1.5;
            public int FadeKind;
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
            public double Last = -1, Age, Blank; // Blank: dosyası henüz açılmamışken geçen süre
            public SceneDef Def;
            public float Soft;
            public PixelFrame Frame = new PixelFrame();
        }

        readonly Settings set;
        readonly Thread th;
        volatile bool run = true;
        DesktopHost host;
        IntPtr rc, baseWnd, baseDc, timer;
        readonly List<Target> targets = new List<Target>();
        readonly Dictionary<string, SceneProgram> programs = new Dictionary<string, SceneProgram>();
        readonly Dictionary<string, Slot> slots = new Dictionary<string, Slot>();
        readonly AudioTap audio = new AudioTap();
        volatile List<SceneDef> scenes = new List<SceneDef>();
        volatile SceneDef draft;
        volatile bool draftNew;
        uint blit, audioTex, noiseTex;
        double now;
        Stopwatch clock;
        volatile ScreenStat[] stats = new ScreenStat[0];
        /// <summary>Çizim durduysa nedeni; motor bekleyip yeniden başlar ve ilk karede bunu boşaltır.</summary>
        public volatile string Fatal;
        volatile bool rescan = true;
        double fps = 60;

        public volatile bool ThumbsOn, Paused, Locked;
        public bool NoDesktop, Bench;
        public volatile string Focus;
        public event Action ScenesChanged;
        public event Action<string, PixelFrame> Thumb;
        public event Action<string, string> SceneError;
        public event Action<string> DraftResult;
        /// <summary>Çizim başladı ve birkaç saniyedir yürüyor (çizim iş parçacığından gelir).</summary>
        public event Action Settled;
        /// <summary>
        /// Çizim daha önce yürüyordu ama art arda birkaç kez yeniden kurulamadı. Güncellenen sürücü eski sürece artık yüklenemiyor olabilir;
        /// programın yeniden başlaması gerekir (çizim iş parçacığından gelir, her başarısızlıkta yinelenir).
        /// </summary>
        public event Action Stuck;
        internal const int StuckAfter = 5;
        /// <summary>Çizim geri geliyor ama her seferinde yeniden çöküyor; durduruldu (çizim iş parçacığından gelir). Halted kaldırılınca yeniden denenir.</summary>
        public event Action GaveUp;
        /// <summary>Hatadan sonra yeniden denenmesin.</summary>
        public volatile bool Halted;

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
        readonly object loading = new object();
        /// <summary>Sahneleri hemen yeniden okur; kitaplığa eklenen öğe beklemeden bulunur. ScenesChanged çağrılmaz.</summary>
        public void Reload() { LoadScenes(); }
        bool LoadScenes() { lock (loading) return LoadAll(); }

        bool LoadAll()
        {
            var files = new List<string>();
            foreach (string dir in new[] { BuiltinDir, UserDir })
                try { if (Directory.Exists(dir)) files.AddRange(Directory.GetFiles(dir, "*.glsl")); }
            catch (Exception e)
            {
                Log.Write("sahne klasörü", e);
                return false; // eldeki sahneler kalır, bir saniye sonra yeniden denenir
            }
            string st = string.Join("|", files.Select(delegate(string f) { return f + File.GetLastWriteTimeUtc(f).Ticks; }).ToArray());
            List<KeyValuePair<string, string>> own = set.Library();
            st += string.Join("|", own.Select(delegate(KeyValuePair<string, string> o)
            {
                return o.Key + "=" + o.Value + "=" + set.OwnName(o.Key);
            }).ToArray());
            if (st == stamp) return false;
            stamp = st;
            var l = new List<SceneDef>();
            foreach (string f in files)
            {
                SceneDef old = scenes.FirstOrDefault(delegate(SceneDef d) { return d.Path == f; }), n = old;
                try { if (old == null || old.Stamp != File.GetLastWriteTimeUtc(f)) n = SceneDef.Load(f); }
                catch (Exception e)
                {
                    // Dosya kilitliyse sonra yeniden okunur; o zamana dek önceki hali kalır, öteki sahneler etkilenmez.
                    if (!(e is IOException || e is UnauthorizedAccessException))
                        Log.Write("sahne " + Path.GetFileName(f), e);
                    stamp = "";
                }
                if (n == null) continue;
                n.User = f.StartsWith(UserDir);
                l.RemoveAll(delegate(SceneDef d) { return d.Id == n.Id; });
                l.Add(n);
            }
            foreach (KeyValuePair<string, string> o in own)
            {
                SceneDef from = l.FirstOrDefault(delegate(SceneDef d) { return d.Id == Settings.KindOf(o.Key) && !d.User; });
                if (from == null) continue;
                SceneDef old = scenes.FirstOrDefault(delegate(SceneDef d) { return d.Id == o.Key; });
                SceneDef mine = old != null && old.Owned == o.Value && old.Stamp == from.Stamp ? old : from.Own(o.Key, o.Value);
                mine.Name = set.OwnName(o.Key) ?? Path.GetFileNameWithoutExtension(o.Value); // ad değişince sahne yeniden derlenmez
                l.Add(mine);
            }
            l.Sort(delegate(SceneDef a, SceneDef b)
            {
                return a.Order != b.Order ? a.Order.CompareTo(b.Order) : string.Compare(a.Name, b.Name, StringComparison.CurrentCulture);
            });
            if (stamp == "" && l.SequenceEqual(scenes)) return false; // okunamayan dosya yüzünden galeri her saniye yenilenmesin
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
            var unused = programs.Where(delegate(KeyValuePair<string, SceneProgram> q)
            {
                SceneProgram p = q.Value;
                return q.Key != DraftKey && !targets.Concat(idle).Any(delegate(Target t)
                {
                    return t.Inst != null && t.Inst.P == p || t.Old != null && t.Old.P == p;
                }) && !slots.Values.Any(delegate(Slot s) { return s.Inst != null && s.Inst.P == p; })
                    && (pv == null || pv.Inst == null || pv.Inst.P != p) && (still == null || still.Full == null || still.Full.P != p);
            }).OrderByDescending(delegate(KeyValuePair<string, SceneProgram> q) { return q.Value.Used; }).Skip(keep).ToList();
            foreach (var q in unused)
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
            return d.FileKind == "photo" && d.Owned == null ? WindowsWallpaper() : null;
        }

        /// <summary>Sahnenin dosyasını açar ve bir kare ilerletir. desk: masaüstünde; yalnızca o zaman ses çıkar.</summary>
        void SyncMedia(SceneInst i, bool run, bool desk)
        {
            SceneDef d = i.P.Def;
            if (d.FileKind == null) return;
            if (now - i.FileAt > .5 || now < i.FileAt) // diske her karede bakılmaz
                {
                    i.FileAt = now;
                    string f = FileFor(set, d);
                    if (f != i.LastFile)
                    {
                        i.LastFile = f;
                        Media old = i.Media;
                        i.Media = f != null ? Media.Open(d.FileKind, f) : null;
                        if (old != null) old.Release();
                    }
                    Report(d.Id, i.Media != null ? i.Media.Error : d.Owned != null ? L.T("Dosya bulunamadı.") : null);
                }
            Media m = i.Media;
            if (m == null) return;
            var v = m as VideoMedia;
            if (v != null) v.Speed = Math.Max(.25f, Math.Min(2, Value(d, "uHiz", 1)));
            m.Tick(now, run);
            if (v != null && desk && run) v.Sound(Muted ? 0 : Math.Max(0, Math.Min(1, Value(d, "uSes", 0))), now);
        }

        /// <summary>Video sesi uygulama kuralıyla susturuldu.</summary>
        public volatile bool Muted;

        float Value(SceneDef d, string name, float def)
        {
            float[] v = set.Get(d.Id, name);
            return v != null && v.Length > 0 ? v[0] : def;
        }

        readonly Dictionary<string, string> mediaErrors = new Dictionary<string, string>();
        /// <summary>Sahnenin fotoğrafı ya da videosu açılamadı (ikinci değer null: artık açılıyor).</summary>
        public event Action<string, string> MediaError;
        void Report(string id, string error)
        {
            string old;
            mediaErrors.TryGetValue(id, out old);
            if (old == error) return;
            mediaErrors[id] = error;
            Action<string, string> e = MediaError;
            if (e != null) e(id, error);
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

        const double CoveredFps = 15; // üstü bütünüyle örtülü ekranda da sahne sürer, yalnızca seyrek çizilir
        const int TimeEvery = 8; // ekran kartı süresi kaç karede bir ölçülür; ölçümün kendisi de kare başına iş çıkarır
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
            List<MonitorInfo> every = MonitorInfo.All(), ms = every.Where(delegate(MonitorInfo m) { return set.RunsOn(m.Id); }).ToList();
            wanted = every.Count == 0 ? -1 : ms.Count;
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
            GL.Use(baseDc, rc);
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
        readonly Recovery heal = new Recovery();
        void Loop()
        {
            ThreadName.Set("cizim");
            while (run)
            {
                var up = Stopwatch.StartNew();
                try
                {
                    LoopInner();
                    return;
                }
                catch (Exception e)
                {
                    Fatal = e.Message;
                    Log.Write("çizim", e);
                }
                bool stood = settled;
                settled = false; // sonraki deneme daha bağlamı kuramadan düşerse yürümüş sayılmasın
                Discard();
                Recovery.Next next = heal.Fell(stood, up.Elapsed.TotalMinutes);
                int wait = RestartDelay(heal.Falls - 1);
                if (next == Recovery.Next.Stop) Halted = true;
                Action tell = next == Recovery.Next.Stop ? GaveUp : next == Recovery.Next.NewProcess ? Stuck : null;
                if (tell != null) tell();
                for (int i = 0; i < wait * 10 && run && !Halted; i++) Thread.Sleep(100);
                if (!Halted) continue;
                while (Halted && run) Thread.Sleep(100);
                heal.Forget();
            }
        }

        /// <summary>
        /// Çizim düştükten sonra ne yapılacağı. İki ayrı dert ayrılır: çizim hiç geri gelmiyorsa sürücü bu sürece yüklenemiyordur, yeni süreç
        /// gerekir. Geri gelip yeniden düşüyorsa sürücü sağlamdır ve büyük olasılıkla sahne ağırdır; yeni süreç aynı döngüyü baştan başlatır.
        /// </summary>
        internal class Recovery
        {
            internal const int Crashes = 3;
            public enum Next { Again, NewProcess, Stop }
            /// <summary>Bekleme süresini belirleyen art arda düşüş sayısı.</summary>
            public int Falls;
            int dead, crashes; // dead: son yürüyüşü bitiren hatadan bu yana
            bool worked;

            /// <summary>stood: çizim bu kez oturmuştu, minutes: ne kadar sürdü.</summary>
            public Next Fell(bool stood, double minutes)
            {
                if (minutes > 5) Falls = crashes = 0;
                Falls++;
                worked |= stood;
                dead = stood ? 1 : dead + 1;
                if (stood) crashes++;
                return crashes >= Crashes ? Next.Stop : worked && dead >= StuckAfter ? Next.NewProcess : Next.Again;
            }

            /// <summary>Kullanıcı yeniden denemek istedi.</summary>
            public void Forget() { Falls = dead = crashes = 0; }
        }

        /// <summary>Çizim hatasından sonra kaç saniye beklenir; sürücü güncellenirken boşuna yüklenilmez.</summary>
        internal static Func<int, int> RestartDelay = delegate(int fails) { return new[] { 1, 3, 10, 30, 60, 300 }[Math.Min(fails, 5)]; };

        /// <summary>
        /// Hatadan sonra her şeyi bırakır ki LoopInner baştan kurabilsin. Bağlam zaten ölmüş olabilir; bu yüzden her adım
        /// ayrı ayrı denenir. DesktopHost kalır: pencere sınıfı ilk yordamı tutar, ikinci bir sahip açılamaz.
        /// </summary>
        void Discard()
        {
            RefusePictures();
            Action<Action> quiet = delegate(Action a)
            {
                try { a(); }
                catch (Exception e) { Log.Write("toparlanma", e); }
            };
            quiet(delegate { audio.Enable(false); });
            if (rc != IntPtr.Zero) quiet(delegate { GL.wglMakeCurrent(baseDc, rc); });
            foreach (Target t in targets.ToList())
            {
                Target u = t;
                quiet(delegate { Drop(u); });
            }
            quiet(StopIdle);
            idle.Clear();
            tintFbo = tintTex = 0;
            foreach (Slot s in slots.Values.ToList())
            {
                Slot u = s;
                quiet(delegate { FreeSlot(u); });
            }
            quiet(FreePreview);
            quiet(Media.ReleaseAll);
            quiet(CloseGl); // programlar ve kalan dokular da gider
            targets.Clear();
            slots.Clear();
            pv = null;
            programs.Clear();
            mediaErrors.Clear();
            draftNew = draft != null; // düzenleyicinin önizlemesi de yeniden derlenir
            broken.Clear();
            overlays.Clear();
            frosts.Clear();
            plates.Clear();
            wl.Clear();
            bl.Clear();
            gameLocs.Clear();
            hits.Clear();
            gameButtons.Clear();
            glassProg = widProg = gameProg = blit = audioTex = noiseTex = artTex = artOld = vidTex = 0;
            ForgetSong();
            stats = new ScreenStat[0];
        }

        /// <summary>Sürücü sıfırlandıysa ya da bağlam başka bir nedenle öldüyse hata fırlatır; Loop yeniden kurar.</summary>
        void CheckContext()
        {
            bool lost = !GL.wglMakeCurrent(baseDc, rc);
            if (!lost && GL.glGetGraphicsResetStatusARB != null) lost = GL.glGetGraphicsResetStatusARB() != 0;
            if (lost) throw new Exception(L.T("Ekran kartı sürücüsü yeniden başladı."));
        }

        void CloseGl()
        {
            GL.wglMakeCurrent(IntPtr.Zero, IntPtr.Zero);
            if (rc != IntPtr.Zero) GL.wglDeleteContext(rc);
            if (baseDc != IntPtr.Zero) Win.ReleaseDC(baseWnd, baseDc);
            if (timer != IntPtr.Zero) Win.CloseHandle(timer);
            rc = baseDc = timer = IntPtr.Zero;
        }

        void InitGl()
        {
            if (host == null) host = new DesktopHost();
            GL.Forget();
            baseWnd = host.NewSurface();
            baseDc = Win.GetDC(baseWnd);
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
        volatile RuleState rules = RuleState.None;
        bool emptied;

        /// <summary>"Durdur ve belleği boşalt" kuralı: ekranda son kare kalır, ekran kartındaki ve bellekteki her şey bırakılır.</summary>
        void Empty()
        {
            GL.Use(baseDc, rc);
            foreach (Target t in targets)
            {
                if (t.Inst != null) t.Inst.Dispose();
                if (t.Old != null) t.Old.Dispose();
                t.Inst = t.Old = null;
                DropFrost(t.M.Id);
            }
            FreePrograms(0);
            GC.Collect();
        }

        // ---- ekranlara yayma ----
        /// <summary>Sahne ekranlara yayılabilir mi? Kendi tamponları olan sahneler her ekranda ayrı çizilir.</summary>
        public static bool CanSpan(SceneDef d)
        {
            return d.Passes.Count == 1 && d.Passes[0].Scale == 1 && d.Passes[0].FixedH == 0; // küçük tamponda ekran payı hesabı tutmaz
        }

        bool Spans(SceneDef d) { return set.SameOnAll && set.Span && targets.Count > 1 && CanSpan(d); }

        /// <summary>Bütün ekranları kapsayan dikdörtgen.</summary>
        internal static RECT Around(IEnumerable<RECT> all)
        {
            RECT u = all.First();
            foreach (RECT r in all)
            {
                u.L = Math.Min(u.L, r.L);
                u.T = Math.Min(u.T, r.T);
                u.R = Math.Max(u.R, r.R);
                u.B = Math.Max(u.B, r.B);
            }
            return u;
        }

        RECT AllScreens()
        {
            return Around(targets.Select(delegate(Target t) { return t.M.R; }));
        }
        double spanTime; // bütün ekranlar aynı anı gösterir

        /// <summary>w×h çizilecek ekranın bütündeki yeri; OpenGL gibi alttan ölçülür.</summary>
        internal static void SpanOf(RECT all, RECT mon, int w, int h, ref FrameInput f)
        {
            double kx = w / (double)mon.W, ky = h / (double)mon.H;
            f.SpanW = (int)Math.Round(all.W * kx);
            f.SpanH = (int)Math.Round(all.H * ky);
            f.SpanX = (int)Math.Round((mon.L - all.L) * kx);
            f.SpanY = (int)Math.Round((all.B - mon.B) * ky);
        }

        // ---- sahne dururken ----
        /// <summary>Dururken de çizilmesi gereken bir şey var mı: yeni seçilen sahne, süren geçiş, daha açılmamış dosya, değişen ayar.</summary>
        bool Unsettled(Target t, SceneDef d)
        {
            SceneProgram p;
            if (programs.TryGetValue(d.Id, out p) && p.Error != null) return false; // bozuk sahne çizilmez, beklenmez de
            if (now - touched < .5 || t.FadeT < t.FadeLen + .1 || t.Old != null || t.Inst == null || t.Inst.P.Def.Id != d.Id)
                return true;
            Media m = t.Inst.Media;
            return m != null && m.Ready == 0 && m.Error == null;
        }

        bool resting; // masaüstü duruyor; galeri yine de oynayabilir
        volatile bool settled;
        int wanted; // yüzey açılması gereken ekran sayısı

        void LoopInner()
        {
            InitGl();
            drawing = true;
            if (!Bench && !NoDesktop && input == null)
            {
                input = new DesktopInput(this, set);
                host.Hotkey = delegate(int id)
                {
                    Action<int> e = Hotkey;
                    if (e != null) e(id);
                };
                host.Every(50, input.Tick);
            }
            Stopwatch sw = clock = clock ?? Stopwatch.StartNew(); // yeniden başlarken süre geri sarmaz
            now = sw.Elapsed.TotalSeconds;
            timer = Win.CreateWaitableTimerEx(IntPtr.Zero, null, 2, 0x1F0003);
            if (timer == IntPtr.Zero) timer = Win.CreateWaitableTimerEx(IntPtr.Zero, null, 0, 0x1F0003);
            double born = now, last = now, tRule = -1, tEnv = -1, tMon = -1, tFiles = 0, tStat = now, tShuffle = 0, next = now;
            while (run)
            {
                now = sw.Elapsed.TotalSeconds;
                double dt = Math.Min(.1, now - last);
                last = now;
                if (now > tMon && !NoDesktop)
                {
                    tMon = now + 1;
                    CheckContext();
                    SyncTargets();
                    if (!Bench)
                    {
                        SyncHotkeys();
                        SyncScenes();
                    }
                }
                if (now > tEnv)
                {
                    tEnv = now + .25;
                    Environment_();
                }
                if (now > tRule && !Bench && !NoDesktop)
                {
                    tRule = now + 1.5;
                    RuleWatch.Look(set, delegate(RuleState r) { rules = r; });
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
                if (skip) SkipLists();
                if (nudged)
                {
                    nudged = false;
                    lively = now;
                    pvHot = now;
                    touched = now;
                }
                bool eco = onBattery && set.Battery == 1;
                RuleState rule = Bench ? RuleState.None : rules;
                Muted = rule.Mute;
                // Ekranlar kural sürerken yeniden kurulursa (çözünürlük değişti, ekran takıldı) ilk kareden sonra yine boşaltılır.
                if (!rule.Stop) emptied = false;
                else if (targets.All(delegate(Target t) { return t.Shown; }) && (!emptied || targets.Any(delegate(Target t)
                {
                    return t.Inst != null;
                })))
                {
                    emptied = true;
                    Empty();
                }
                bool halted = Paused || rule.Pause;
                bool all = !Bench && (rule.Stop || halted || Locked || host.DisplayOff || saver && set.Battery > 0 || onBattery && set.Battery == 2);
                resting = all;
                if (!Bench && (!NoDesktop || IdleScreens != null)) SyncIdle(all);
                if (set.Shuffle > 0 && now - tShuffle > set.Shuffle * 60)
                {
                    if (tShuffle > 0 && !all && play == null) Next();
                    tShuffle = now;
                }
                else if (set.Shuffle == 0) tShuffle = 0;

                int hz = 60;
                foreach (Target t in targets) hz = Math.Max(hz, t.M.Hz);
                fps = Pace(set.Fps, Math.Min(hz, 165), eco);
                double calm = Calm(set.Fps, Math.Min(hz, 165), eco);
                if (audio.On) UploadAudio();
                if (!halted && !all) spanTime = spanTime > 5400 ? 0 : spanTime + dt;
                double need = 0; // çizilen ekranların gerçekte istediği kare hızı
                bool any = false, needAudio = false, sun = set.DayPlan || set.UseRules && set.SceneRules.Any(delegate(SceneRule r)
                {
                    return r.Kind == "gunes";
                });
                foreach (Target t in targets)
                {
                    string id = set.SceneFor(set.SameOnAll ? "*" : t.M.Id);
                    SceneDef d = Find(id) ?? scenes.FirstOrDefault();
                    if (d == null) continue;
                    sun |= d.Uses.Contains("sun");
                    bool gaming = PlayOn(t.M.Id) != null && !Locked && !host.DisplayOff;
                    if (!gaming && halted && !rule.Stop && !Locked && !host.DisplayOff && !t.Covered && t.Shown)
                    {
                        // Sahne dururken saat widget'ı ilerler ve yeni seçilen sahne görünür; sahnenin ve videonun kendi saati durur (dt 0).
                        bool fresh = Unsettled(t, d);
                        any |= fresh;
                        if (now - t.Last >= (fresh || now - lively < .5 ? 1 / 60.0 : 1) && (fresh || Shown(t.M.Id).Count > 0))
                        {
                            t.Fps = 0;
                            t.Lag = 0;
                            Draw(t, d, 0, eco);
                            continue;
                        }
                    }
                    if ((!gaming || rule.Stop) && (all || idleOn || t.Covered && set.CoverPause) && t.Shown)
                    {
                        // ilk kare her durumda çizilir
                        t.Fps = 0;
                        if (t.Inst != null && t.Inst.Output != 0 && now - Math.Max(t.OpenAt, t.Last) > 10)
                        {
                            GL.Use(baseDc, rc);
                            t.Inst.Trim();
                            DropFrost(t.M.Id);
                        }
                        continue;
                    }
                    bool song = SongNeedsAudio(t.M.Id);
                    if ((d.NeedsAudio || song) && (!t.Covered || now - t.OpenAt < 5)) needAudio = true; // örtülü ekranın sesi dinlenmez
                    any = true;
                    t.Lag += dt;
                    bool busy = gaming || d.FileKind == "video" || now - lively < 1.5 || Unsettled(t, d);
                    double rate = RateOf(fps, calm, song ? 0 : d.Rate, t.Covered, busy);
                    need = Math.Max(need, rate);
                    if (rate < fps && t.Shown && t.Lag < .9 / rate) continue;
                    Draw(t, d, all && !gaming ? 0 : t.Lag, eco);
                    t.Lag = 0;
                }
                foreach (Target t in idle)
                {
                    any = true;
                    need = fps;
                    DrawIdle(t, dt);
                    needAudio |= t.Inst != null && t.Inst.P.Def.NeedsAudio;
                }
                SyncTint();
                VideoMedia.Hush(now);
                Weather.SunWanted = sun;
                TakePictures();
                any |= still != null; // kaydedilen sahne ısınıyor; masaüstü dursa da kareler sürer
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
                else if (pv != null || slots.Values.Any(delegate(Slot s) { return !s.Frozen; }))
                {
                    // Donmuş olanların resmi arayüzde duruyor; galeriye dönülünce yeniden çözülmezler.
                    GL.Use(baseDc, rc);
                    FreePreview();
                    foreach (string k in slots.Keys.Where(delegate(string q) { return !slots[q].Frozen; }).ToList())
                        DropSlot(k);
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
                    if (!settled && now - born > 3 && Drawing(NoDesktop, wanted, targets.Count(delegate(Target t) { return t.Shown; })))
                    {
                        settled = true;
                        Fatal = null;
                        if (!Bench) Memory.RestSoon(12); // açılışta bir kez kullanılanlar
                        Action ok = Settled;
                        if (ok != null) ok();
                    }
                }

                if (!any)
                {
                    Thread.Sleep(60);
                    next = sw.Elapsed.TotalSeconds;
                    continue;
                }
                next += 1.0 / (need > 0 && !ThumbsOn && still == null ? need : fps); // seyrek çizilen sahnede döngü de seyrek döner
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
            if (input != null) host.Run(input.Stop);
            audio.Enable(false);
            GL.Use(baseDc, rc);
            StopIdle();
            foreach (Target t in targets) Drop(t);
            targets.Clear();
            CloseGl();
        }

        /// <summary>
        /// Çizim yürüyor mu? wanted: çizilmesi gereken ekran, shown: ilk karesi görünen. Hiç yüzey açılamadıysa yürümüyordur;
        /// bütün ekranları kapatmak ise kullanıcının seçimidir (wanted 0). Ekran listesi okunamadıysa wanted -1 gelir.
        /// </summary>
        internal static bool Drawing(bool noDesktop, int wanted, int shown) { return noDesktop || wanted == 0 || shown > 0; }

        /// <summary>Gösterecek bir şeyi var mı: boş video sahnesi ve dosyası kaybolmuş kitaplık öğesi atlanır.</summary>
        public bool Showable(SceneDef d) { return d.FileKind == null || FileFor(set, d) != null; }

        public void Next()
        {
            if (NextInLists()) return;
            List<string> favs = set.Favs;
            var pool = scenes.Where(delegate(SceneDef d)
            {
                return Showable(d) && (set.ShuffleOwn ? d.Owned != null : !set.ShuffleFavs || favs.Contains(d.Id));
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
        public volatile string[] HotkeysTaken = new string[0];
        Dictionary<string, string> hotkeys; // son kaydedilen; ayar her değişiklikte yeni sözlük olur
        void SyncHotkeys()
        {
            Dictionary<string, string> want = set.Shortcuts;
            if (hotkeys == want || hotkeys == null && want.Count == 0) return;
            hotkeys = want;
            HotkeysTaken = host.SetHotkeys(want);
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
            bool fresh = false, span = Spans(d);
            if (t.Inst == null || t.Inst.P != p || span && spanTime < t.Inst.Time - 1 || t.Inst.Time > 5400 && d.FileKind != "video"
                && PlayOn(t.M.Id) == null)
            {
                // Sahne değişimi (ve kayan nokta hassasiyeti için 90 dakikada bir yenileme) yumuşak geçişle.
                if (t.Old != null) t.Old.Dispose();
                t.Old = t.Inst != null && t.Inst.Output != 0 ? t.Inst : null;
                t.Inst = new SceneInst(p);
                fresh = true;
                t.FadeT = t.Old != null ? 0 : 9;
                t.FadeLen = set.FadeTime;
                t.FadeKind = FadeKind(t.M.Id);
                t.MsN = 0;
                t.MsSum = 0;
            }
            SyncMedia(t.Inst, dt > 0, true);
            FrameInput f = BaseInput();
            Cursor(t, ref f, dt);
            Play game = PlayOn(t.M.Id);
            if (game != null && !d.Games.Contains(game.G.Id))
            {
                CloseGame(); // sahne değişti
                game = null;
            }
            if (span && game != null)
            {
                CloseGame();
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
                else if (game.G is Flight || game.G is Flap || game.G is Runner) values = Even(d.Id);
            }
            GL.Use(t.Dc, rc);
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
            bool q = !t.QOn[t.Qi] && t.Frames % TimeEvery == 0;
            if (q) GL.glBeginQuery(0x88BF, t.Q[t.Qi]);
            int W = t.M.R.W, H = t.M.R.H;
            float sc = d.FileKind == "video" ? 1 : t.Scale;
            int w = Math.Max(64, (int)(W * sc)) , h = Math.Max(36, (int)(H * sc));
            if (span)
            {
                SpanOf(AllScreens(), t.M.R, w, h, ref f);
                t.Inst.Time = spanTime - flow;
            }
            else if (fresh && dt == 0 && d.FileKind == null)
            {
                // Dururken seçilen sahne sıfır anında donmasın: açılmış bir hali gösterilir.
                t.Inst.Time = 20;
                if (d.Passes.Count > 1)
                    for (int i = 0; i < 30; i++) t.Inst.Render(w, h, 1 / 30.0, ref f, values);
            }
            t.Inst.Render(w, h, flow, ref f, values);
            if (t.FadeT < t.FadeLen + .1)
            {
                t.FadeT += dt > 0 ? dt : Math.Min(.1, now - t.Last); // geçiş sahne dururken de biter
                lively = now;
            }
            else if (t.Old != null)
            {
                t.Old.Dispose();
                t.Old = null;
            }
            float fade = (float)Math.Min(1, t.FadeT / t.FadeLen);
            Composite(0, t.Inst, t.Old, fade, W, H, false, t.FadeKind);
            DrawWidgets(0, t.M.Id, t.Inst, t.Old, fade, W, H, false, false);
            if (!span) DrawGame(0, t.M.Id, d, game, sway, W, H, t.M.Bottom, false);
            else
            {
                List<GameButton> gone;
                gameButtons.TryRemove(t.M.Id, out gone);
            }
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

        /// <summary>Ekran hızının verilen hıza en yakın tam böleni; kareler ekranla aynı aralıkta düşer.</summary>
        static double Near(int hz, double goal) { return hz / Math.Max(1, Math.Round(hz / goal)); }

        /// <summary>En yüksek hız. Akıllı modda (-1) imleç masaüstünde gezerken, geçişte, oyunda ve videoda 60 dolayı.</summary>
        internal static double Pace(int choice, int hz, bool eco)
        {
            double f = choice > 0 ? choice : choice == 0 ? hz : Near(hz, 60);
            return eco ? Math.Min(f, 24) : f;
        }

        /// <summary>Masaüstüne dokunulmazken hız. Yükün çoğu kareyi ekrana vermekte olduğundan akıllı mod burada 30 dolayına iner.</summary>
        internal static double Calm(int choice, int hz, bool eco)
        {
            return choice >= 0 ? Pace(choice, hz, eco) : eco ? Math.Min(Near(hz, 30), 24) : Near(hz, 30);
        }

        /// <summary>Bir ekranın hızı. own: sahnenin kendi istediği üst sınır, 0 yoksa.</summary>
        internal static double RateOf(double top, double calm, double own, bool covered, bool busy)
        {
            return covered ? Math.Min(top, CoveredFps) : busy ? top : own > 0 ? Math.Min(calm, own) : calm;
        }

        void Cursor(Target t, ref FrameInput f, double dt)
        {
            POINT p;
            Win.GetCursorPos(out p);
            RECT r = set.SameOnAll && set.Span && targets.Count > 1 && CanSpan(t.Inst.P.Def) ? AllScreens() : t.M.R;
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
            if (t.MsN < 3) return;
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
                RuleState r = rules;
                string st = Paused ? L.T("Duraklatıldı") : r.Stop
                    || r.Pause ? (r.App != null ? L.F("{0} açık: duraklatıldı", r.App) : L.T("Tam ekran oyun: duraklatıldı")) : all
                    ? (onBattery ? L.T("Pil: duraklatıldı") : L.T("Duraklatıldı")) : t.Covered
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

        void DropSlot(string key)
        {
            FreeSlot(slots[key]);
            slots.Remove(key);
        }

        /// <summary>Küçük resmi istenen sahneler (galeride görünenler ve seçili olan); null: hepsi. Yerine yenisi konur, içi değiştirilmez.</summary>
        public volatile HashSet<string> Wanted;
        readonly ConcurrentQueue<string> redo = new ConcurrentQueue<string>();
        /// <summary>Arayüzde resmi kalmadı; donmuş olsa da yeniden çizilir.</summary>
        public void Redraw(string id) { redo.Enqueue(id); }

        bool DrawSlots()
        {
            GL.Use(baseDc, rc);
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
                    if (slots.TryGetValue(DraftKey, out s)) { DropSlot(DraftKey); }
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
            string again;
            while (redo.TryDequeue(out again))
                if (slots.ContainsKey(again)) DropSlot(again);
            HashSet<string> want = Wanted;
            foreach (string gone in slots.Keys.Where(delegate(string k)
            {
                return k != DraftKey && (!slots[k].Frozen && want != null && !want.Contains(k) || Find(k) == null);
            }).ToList()) DropSlot(gone);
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
                if (want != null && !want.Contains(d.Id)) continue;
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
                s = slots[d.Id];
                // Hata vermeden açılmayan dosya (yanıt vermeyen ağ sürücüsü gibi) iki saniyeden sonra ötekilerin sırasını tutmaz.
                if (s.Blank < 2 || s.Blank < s.Age) budget--;
                if (Warm(d, s.Age - s.Blank, s.Blank) && s.Sent) Freeze(s, d);
            }
            FreePrograms(4);
            return aud;
        }

        /// <summary>
        /// Küçük resim donabilir mi? drawn: dosyası açıldıktan sonra oynadığı süre, blank: açılmasını beklediği süre.
        /// Açılmayan dosya yarım dakika beklenir. Çok geçişli sahnelerin görüntüsü zamanla birikir, videonun ilk karesi siyah olabilir.
        /// </summary>
        internal static bool Warm(SceneDef d, double drawn, double blank)
        {
            return blank > 30 || drawn > (d.FileKind == "video" ? 1.2 : d.Passes.Count > 1 ? 5 : .1);
        }

        void Freeze(Slot s, SceneDef d)
        {
            s.Frozen = true;
            s.Def = d;
            s.Soft = set.Soft;
            FreeSlot(s);
            s.Inst = null;
            s.Fbo = s.Pbo = 0;
            s.Frame.Drop();
            s.Frame = new PixelFrame();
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
                s.Age = s.Blank = 0;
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
            // Aynı dosya durmuş masaüstünde de duruyorsa kart onu oynatmaz: çözücü ortaktır, masaüstündeki de ilerlerdi.
            Media m = s.Inst.Media; // ilk çağrıda henüz bilinmez; o kare de oynatılmaz
            SyncMedia(s.Inst, !resting || m != null && !targets.Any(delegate(Target t) { return t.Inst != null && t.Inst.Media == m; }), false);
            m = s.Inst.Media;
            if (m != null && m.Ready == 0 && m.Error == null)
            {
                s.Blank = s.Age;
                if (!Warm(p.Def, 0, s.Blank)) s.Sent = false; // giden kareler boştu
            }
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
uniform sampler2D uSrc,uPrev; uniform int uKind; uniform float uFade,uFlip,uSeed,uSoft; uniform vec2 uSrcSize,uDst; out vec4 o;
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
  vec2 uv=gl_FragCoord.xy/uDst, pv; if(uFlip>.5) uv.y=1.-uv.y; pv=uv; float t=smoothstep(0.,1.,uFade); bool slide=uKind==4&&uFade<1.;
  if(slide){ pv.x+=t; uv.x-=1.-t; } // yeni sahne sağdan girer, eskisi soldan çıkar
  vec3 c = uSoft>.01 ? soften(uv) : uSrcSize.x<uDst.x-1. ? cubic(uSrc,uv,uSrcSize) : texture(uSrc,uv).rgb;
  if(uFade<1.&&uKind>0){ vec2 g=gl_FragCoord.xy; float A=uDst.x/uDst.y, e; vec3 p=texture(uPrev,pv).rgb;
    if(uKind==1){ c=t<.5?p*(1.-2.*t):c*(2.*t-1.); }
    else if(uKind==2){ e=smoothstep(-.12,.12,uFade*1.3-.15-(uv.x*.85+uv.y*.15)); c=mix(p,c,e); }
    else if(uKind==3){ float r=length((uv-.5)*vec2(A,1.))/length(vec2(A,1.)*.5); e=smoothstep(-.07,.07,t*1.16-.08-r); c=mix(p,c,e); }
    else if(uKind==4){ if(uv.x<0.) c=p; }
    else { float k=max(3.,uDst.y/270.); e=smoothstep(-.10,.10,t*1.2-.10-(h(floor(g/k))*.75+.25*h(floor(g/(k*7.))))); c=mix(p,c,e); } }
  else if(uFade<1.){ float n=.5+.25*sin(uv.x*3.1+uv.y*2.3)+.25*sin(uv.y*4.7-uv.x*2.9); float e=smoothstep(0.,1.,clamp(uFade*1.6-n*.6,0.,1.)); c=mix(texture(uPrev,uv).rgb,c,e); }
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

        void Composite(uint fbo, SceneInst a, SceneInst old, float fade, int W, int H, bool flip, int kind = 0)
        {
            GL.glBindFramebuffer(GL.FB, fbo);
            GL.glViewport(0, 0, W, H);
            GL.glUseProgram(blit);
            GL.Bind(0, a.Output);
            GL.glUniform1i(B("uSrc"), 0);
            GL.Bind(1, old != null ? old.Output : a.Output);
            GL.glUniform1i(B("uPrev"), 1);
            GL.glUniform1f(B("uFade"), old != null ? fade : 1);
            GL.glUniform1i(B("uKind"), kind);
            GL.glUniform1f(B("uFlip"), flip ? 1 : 0);
            GL.glUniform2f(B("uSrcSize"), a.W, a.H);
            GL.glUniform2f(B("uDst"), W, H);
            GL.glUniform1f(B("uSeed"), (float)(now * 60 % 97));
            GL.glUniform1f(B("uSoft"), set.Soft);
            GL.glDrawArrays(4, 0, 3);
        }

        /// <summary>
        /// Sıradaki boy ya da son boydan sonra kullanıcının en büyük ekranı sürücüyü sıfırlatacak kadar uzun sürer mi? Windows iki saniye bekler;
        /// ekrandaki kare slow'un iki katını (0,8 saniye) geçmemeli.
        /// </summary>
        internal static bool TooHeavy(double ms, int w, long screen, double slow)
        {
            double grow = w < 960 ? 6 : Math.Max(6, screen / (960.0 * 540));
            return ms * grow > slow * 2;
        }

        /// <summary>
        /// Karelerin ortanca süresi: bilgisayar meşgulken tek bir kare takılınca sağlam sahne ağır sayılmasın. İlk kare sayılmaz, sürücü daha
        /// programı hazırlıyor olabilir. Sonraki karelerden biri slow'u geçerse sürücüyü korumak için hemen durur ve o kareyi döndürür.
        /// </summary>
        internal static double FrameTime(int count, double slow, Func<double> draw)
        {
            Stopwatch all = Stopwatch.StartNew();
            double first = draw();
            var l = new List<double>();
            while (l.Count < count - 1 && all.ElapsedMilliseconds < 5000)
            {
                double ms = draw();
                if (ms > slow) return ms;
                l.Add(ms);
            }
            if (l.Count == 0) return first;
            l.Sort();
            return l[l.Count / 2];
        }

        /// <summary>
        /// Deneme sürecinde sahneyi küçükten büyüğe çizer; ağır sahne ekran kartını kilitlemeden, daha küçük boyda yakalanır.
        /// "tamam ms", "agir", "derlenmedi neden" ya da "sifirlandi" döner; ms 1080p'deki kare süresidir.
        /// </summary>
        internal string TryOut(SceneDef d, Dictionary<string, float[]> values, string png, double slow, long screen)
        {
            InitGl();
            SceneProgram p = SceneProgram.Compile(d);
            if (p.Error != null) return "derlenmedi " + p.Error;
            Func<string, float[]> v = delegate(string n)
            {
                float[] o;
                return values != null && values.TryGetValue(n, out o) ? o : null;
            };
            FrameInput f = BaseInput();
            f.Cx = f.Cy = .5f;
            SceneInst i = null;
            double ms = 0;
            int[] sizes = { 96, 240, 480, 960 };
            foreach (int w in sizes)
            {
                int h = w * 9 / 16;
                i = new SceneInst(p) { Time = 20 };
                var one = new Stopwatch();
                ms = FrameTime(w == 960 ? 90 : 4, slow, delegate
                {
                    one.Restart();
                    i.Render(w, h, 1 / 60.0, ref f, v);
                    GL.glFinish();
                    return one.Elapsed.TotalMilliseconds;
                });
                if (ms > slow || TooHeavy(ms, w, screen, slow)) return "agir";
            }
            if (GL.glGetGraphicsResetStatusARB != null && GL.glGetGraphicsResetStatusARB() != 0) return "sifirlandi";
            uint fbo, tex = GL.Tex(960, 540, GL.RGBA8, GL.RGBA, GL.UBYTE, IntPtr.Zero, true, false, false);
            GL.glGenFramebuffers(1, out fbo);
            GL.glBindFramebuffer(GL.FB, fbo);
            GL.glFramebufferTexture2D(GL.FB, 0x8CE0, GL.TEX2D, tex, 0);
            Composite(fbo, i, null, 1, 960, 540, true);
            using (var b = new Bitmap(960, 540, PixelFormat.Format32bppRgb))
            {
                var l = b.LockBits(new Rectangle(0, 0, 960, 540), ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb);
                GL.glReadPixels(0, 0, 960, 540, GL.BGRA, GL.UBYTE, l.Scan0);
                b.UnlockBits(l);
                b.Save(png, ImageFormat.Png);
            }
            return "tamam " + (ms * 4).ToString("0.0", CultureInfo.InvariantCulture);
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
                SyncMedia(i, true, false);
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
                else if (demo != null && (demo.G is Flight || demo.G is Flap || demo.G is Runner)) v = Even(d.Id);
                i.Render(w, h, 1 / 60.0, ref f, v);
                if (i.Media != null)
                {
                    Thread.Sleep(12);
                    now += 1 / 60.0;
                    i.Media.Tick(now, true);
                }
            }
            GL.glEndQuery(0x88BF);
            GL.glGetQueryObjectui64v(q, 0x8866, out ns);
            if (i.Media != null && i.Media.Error != null) return i.Media.Error;
            uint fbo, tex = GL.Tex(w, h, GL.RGBA8, GL.RGBA, GL.UBYTE, IntPtr.Zero, true, false, false);
            GL.glGenFramebuffers(1, out fbo);
            GL.glBindFramebuffer(GL.FB, fbo);
            GL.glFramebufferTexture2D(GL.FB, 0x8CE0, GL.TEX2D, tex, 0);
            Composite(fbo, i, null, 1, w, h, true);
            DrawWidgets(fbo, null, i, null, 1, w, h, true, true);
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
