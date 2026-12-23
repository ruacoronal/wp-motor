using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace WpMotor
{
    /// <summary>Masaüstünde bir widget'ın arayüz gerektiren tıklaması: yazı yazma, listeden ya da dosyadan seçme.</summary>
    public class DesktopAction
    {
        public WidgetCfg Cfg;
        public string Verb, Key;
        public int Index = -1;
        /// <summary>Düzenleme kutusunun ekran pikseliyle yeri.</summary>
        public Rectangle Area;
        /// <summary>Bir widget biriminin piksel karşılığı.</summary>
        public float Unit;
    }

    /// <summary>
    /// Masaüstündeki widget'ları gerçek düğmelere çevirir. Yüzey simgelerin altında durduğu için tıklama almaz;
    /// imleç bir widget'ın üstüne gelince alçak seviye fare kancası takılır, ayrılınca sökülür.
    /// Simgenin üstündeyken hiçbir olaya karışılmaz.
    /// </summary>
    class DesktopInput
    {
        delegate IntPtr HookProc(int code, IntPtr msg, IntPtr data);
        [StructLayout(LayoutKind.Sequential)] struct HookData
        {
            public POINT Pt;
            public uint Mouse, Flags, Time;
            public IntPtr Extra;
        }

        [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetWindowsHookEx(int id, HookProc proc, IntPtr module, uint thread);
        [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr hook);
        [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr msg, IntPtr data);
        [DllImport("oleacc.dll")] static extern int AccessibleObjectFromPoint(POINT p, [MarshalAs(UnmanagedType.IDispatch)] out object acc,
            [MarshalAs(UnmanagedType.Struct)] out object child);

        const int MouseLl = 14, Move = 0x200, LeftDown = 0x201, LeftUp = 0x202, RightDown = 0x204, RightUp = 0x205;
        const float DragStart = 6;

        /// <summary>Noktanın altında masaüstü mü var? Testlerde değiştirilir.</summary>
        internal Func<POINT, bool> IsDesktop = OnDesktop;
        readonly Engine eng;
        readonly Settings set;
        readonly HookProc proc; // çöp toplayıcı almasın
        IntPtr hook;
        POINT last;
        volatile bool onIcon;
        int checking;

        WidgetCfg over, pressed;
        Hit overHit, pressedHit;
        MonitorInfo mon;
        POINT downAt;
        RectangleF from;
        bool dragging, rightDown, boardRight;
        string game, gameDown; // imlecin altındaki ve basılan oyun düğmesi
        int downTick;

        /// <summary>Vurgulanacak bölge: widget kimliği, ekran ve widget birimiyle dikdörtgen.</summary>
        public class Hot
        {
            public string Id, Mon;
            public RectangleF R;
        }

        public volatile Hot Hover;

        public DesktopInput(Engine e, Settings s)
        {
            eng = e;
            set = s;
            proc = OnMouse;
        }

        /// <summary>Masaüstü iş parçacığında saniyede 20 kez çağrılır.</summary>
        public void Tick()
        {
            WatchKeys();
            if (pressed != null)
            {
                if (unchecked(Environment.TickCount - downTick) > 30000) Cancel(); // bırakma olayı kaybolduysa
                return;
            }
            POINT p;
            Win.GetCursorPos(out p);
            WidgetCfg c = null;
            Hit h = new Hit();
            MonitorInfo m = null;
            string g = null;
            bool clicks = set.WClicks && !set.WHide && set.Widgets != null && set.Widgets.Count > 0;
            if ((clicks || eng.HasGames) && IsDesktop(p))
            {
                m = MonitorInfo.All().FirstOrDefault(delegate(MonitorInfo q)
                {
                    return p.X >= q.R.L && p.X < q.R.R && p.Y >= q.R.T && p.Y < q.R.B;
                });
                if (m != null && set.RunsOn(m.Id)) g = eng.GameHit(m, p.X - m.R.L, p.Y - m.R.T);
                if (g == null && clicks && m != null && set.RunsOn(m.Id) && set.WidgetsOn(m.Id))
                    eng.HitAt(m, p.X - m.R.L, p.Y - m.R.T, out c, out h);
            }
            bool moved = p.X != last.X || p.Y != last.Y;
            last = p;
            bool any = c != null || g != null;
            if (any && (moved || over == null && game == null)) CheckIcon(p);
            if (!any) onIcon = false;
            game = g;
            string hot = g != null && !onIcon ? m.Id + "|" + g : null;
            if (hot != eng.GameHot)
            {
                eng.GameHot = hot;
                eng.Nudge();
            }
            over = c;
            overHit = h;
            mon = m;
            Hover = c != null && !onIcon && h.Act != null ? new Hot { Id = c.Id, Mon = m.Id, R = h.R } : null;
            if (any && hook == IntPtr.Zero) hook = SetWindowsHookEx(MouseLl, proc, Win.GetModuleHandle(null), 0);
            else if (!any && gameDown == null && !boardRight) Unhook();
        }

        // ---- oyun tuşları ----
        const int KeyboardLl = 13, StartGrace = 1500;
        IntPtr keyHook;
        HookProc keyProc;
        int started;
        readonly HashSet<int> held = new HashSet<int>();

        /// <summary>Öndeki pencere masaüstü mü? Testlerde değiştirilir.</summary>
        internal Func<bool> DesktopInFront = delegate
        {
            string s = Win.ClassOf(Win.GetForegroundWindow());
            return s == "Progman" || s == "WorkerW";
        };

        /// <summary>Tuşlar yalnızca oyun açıkken ve masaüstü öndeyken dinlenir; öne başka pencere geçince oyun duraklar.</summary>
        internal void WatchKeys()
        {
            bool open = eng.GameOpen, front = open && DesktopInFront() || eng.IdleOn;
            if (open && !front && unchecked(Environment.TickCount - started) > StartGrace) eng.PauseGame();
            if (front && keyHook == IntPtr.Zero)
            {
                if (keyProc == null) keyProc = OnKey;
                keyHook = SetWindowsHookEx(KeyboardLl, keyProc, Win.GetModuleHandle(null), 0);
            }
            else if (!front && held.Count == 0) UnhookKeys();
            if (!front && held.Count > 0 && !held.Any(delegate(int k) { return (Win.GetAsyncKeyState(k) & 0x8000) != 0; }))
                held.Clear();
        }

        void UnhookKeys()
        {
            if (keyHook == IntPtr.Zero) return;
            UnhookWindowsHookEx(keyHook);
            keyHook = IntPtr.Zero;
        }

        IntPtr OnKey(int code, IntPtr msg, IntPtr data)
        {
            if (code >= 0 && Key(Marshal.ReadInt32(data), (int)msg == 0x100 || (int)msg == 0x104)) return new IntPtr(1);
            return CallNextHookEx(keyHook, code, msg, data);
        }

        static bool Pressed(int key) { return (Win.GetAsyncKeyState(key) & 0x8000) != 0; }

        /// <summary>Tuş oyuna aitse true döner; masaüstü onu simge seçmek için kullanmaz.</summary>
        internal bool Key(int key, bool down)
        {
            if (!down)
            {
                if (!held.Remove(key)) return false;
                eng.GameKey(key, false);
                return true;
            }
            if (held.Contains(key)) return true; // basılı tutulan tuşun tekrarı
            if (eng.IdleOn)
            {
                eng.EndIdle(); // uyandıran tuş alttaki programa yazılmasın; Ctrl, Alt, Shift ve Windows tuşları her zaman geçer
                if (key >= 0x10 && key <= 0x12 || key >= 0xA0 && key <= 0xA5 || key == 0x5B || key == 0x5C || Pressed(0x11) || Pressed(0x12)
                    || Pressed(0x5B) || Pressed(0x5C))
                    return false;
                held.Add(key);
                return true;
            }
            if (!eng.GameOpen || !Engine.IsGameKey(key) || !DesktopInFront()) return false;
            if (Pressed(0x11) || Pressed(0x12) || Pressed(0x5B) || Pressed(0x5C)) return false; // Ctrl, Alt, Windows kısayolları
            held.Add(key);
            eng.GameKey(key, true);
            return true;
        }

        public void Unhook()
        {
            if (hook == IntPtr.Zero) return;
            UnhookWindowsHookEx(hook);
            hook = IntPtr.Zero;
        }

        public void Stop()
        {
            Unhook();
            UnhookKeys();
        }

        void Cancel()
        {
            pressed = null;
            dragging = false;
            rightDown = false;
        }

        static bool OnDesktop(POINT p)
        {
            string s = Win.ClassOf(Win.GetAncestor(Win.WindowFromPoint(p), 2));
            return s == "Progman" || s == "WorkerW";
        }

        /// <summary>İmlecin altında masaüstü simgesi var mı? Explorer'a sorulduğu için arka planda bakılır.</summary>
        void CheckIcon(POINT p)
        {
            if (Interlocked.CompareExchange(ref checking, 1, 0) != 0) return;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    object acc, child;
                    // Simge listesinde öğe üstündeyken çocuk numarası sıfırdan büyüktür.
                    onIcon = AccessibleObjectFromPoint(p, out acc, out child) == 0 && child is int && (int)child > 0;
                    if (acc != null && Marshal.IsComObject(acc)) Marshal.ReleaseComObject(acc);
                }
                catch (Exception) { onIcon = false; }
                finally { Interlocked.Exchange(ref checking, 0); }
            });
        }

        IntPtr OnMouse(int code, IntPtr msg, IntPtr data)
        {
            if (code < 0) return CallNextHookEx(hook, code, msg, data);
            int m = (int)msg;
            if (m == Move && pressed == null) return CallNextHookEx(hook, code, msg, data);
            var d = (HookData)Marshal.PtrToStructure(data, typeof(HookData));
            if (Handle(m, d.Pt)) return new IntPtr(1);
            return CallNextHookEx(hook, code, msg, data);
        }

        static bool IsSlider(Hit h) { return h.Act != null && h.Act.StartsWith("kaydir:"); }
        /// <summary>Sürgüye basılıysa değeri imlece göre ayarlar.</summary>
        bool Slide(POINT p)
        {
            if (!IsSlider(pressedHit)) return false;
            float u = Widgets.Unit(mon.R.W, mon.R.H) * pressed.Scale;
            downTick = Environment.TickCount;
            Controls.Slide(pressedHit.Act.Substring(7), ((p.X - mon.R.L - from.X) / u - pressedHit.R.X) / pressedHit.R.Width);
            eng.Nudge();
            return true;
        }

        /// <summary>Olay widget'a aitse true döner; masaüstüne ulaşmaz.</summary>
        bool Handle(int m, POINT p)
        {
            switch (m)
            {
                case LeftDown:
                    WidgetCfg c;
                    Hit h;
                    if (game != null && !onIcon && mon != null && IsDesktop(p))
                    {
                        gameDown = eng.GameHit(mon, p.X - mon.R.L, p.Y - mon.R.T);
                        if (gameDown == Engine.Board) eng.GameTouch(mon, p.X - mon.R.L, p.Y - mon.R.T, false);
                        // Yutulmaz: masaüstü de tıklanmış olur ve Windows onu kendiliğinden öne alır, tuşlar oyuna gelir.
                        if (gameDown != null) return false;
                    }
                    if (over == null || onIcon || mon == null || !IsDesktop(p)) return false;
                    if (!eng.HitAt(mon, p.X - mon.R.L, p.Y - mon.R.T, out c, out h)) return false;
                    pressed = c;
                    pressedHit = h;
                    downAt = p;
                    dragging = false;
                    downTick = Environment.TickCount;
                    from = Widgets.Place(c, mon.R.W, mon.R.H);
                    eng.Touched();
                    Slide(p);
                    return true;
                case Move:
                    if (pressed == null) return false;
                    if (Slide(p)) return false;
                    float dx = p.X - downAt.X, dy = p.Y - downAt.Y;
                    if (!dragging && (set.WLock || Math.Abs(dx) + Math.Abs(dy) < DragStart)) return false;
                    dragging = true;
                    downTick = Environment.TickCount;
                    float x = from.X + dx, y = from.Y + dy;
                    float? gx, gy;
                    Align.Snap(Align.Others(Widgets.For(set, mon.Id), pressed, mon.R.W, mon.R.H), from.Size, mon.R.W, mon.R.H, 8, ref x, ref y,
                        out gx, out gy);
                    Widgets.MoveTo(pressed, x, y, mon.R.W, mon.R.H);
                    eng.Nudge();
                    return false;
                case LeftUp:
                    if (gameDown != null)
                    {
                        string act = gameDown;
                        MonitorInfo on = mon;
                        gameDown = null;
                        if (act == Engine.Board) return false;
                        if (on != null && eng.GameHit(on, p.X - on.R.L, p.Y - on.R.T) == act)
                        {
                            started = Environment.TickCount;
                            ThreadPool.QueueUserWorkItem(delegate { eng.GameClick(act, on); });
                        }
                        return false;
                    }
                    if (pressed == null) return false;
                    WidgetCfg up = pressed;
                    if (dragging)
                    {
                        if (set.WAlign) Align.Settle(Widgets.For(set, mon.Id), up, mon.R.W, mon.R.H);
                        eng.Nudge();
                        eng.RaiseChanged();
                    }
                    else if (pressedHit.Act != null && !IsSlider(pressedHit)) eng.Do(up, pressedHit, mon, downAt);
                    Cancel();
                    return true;
                case RightDown:
                    if (game == Engine.Board && !onIcon && mon != null && IsDesktop(p) &&
                        eng.GameHit(mon, p.X - mon.R.L, p.Y - mon.R.T) == Engine.Board)
                    {
                        // Yutulur: masaüstünün sağ tık menüsü oyunun üstüne açılmasın.
                        eng.GameTouch(mon, p.X - mon.R.L, p.Y - mon.R.T, true);
                        boardRight = true;
                        return true;
                    }
                    if (over == null || onIcon || !IsDesktop(p)) return false;
                    rightDown = true;
                    return true;
                case RightUp:
                    if (boardRight)
                    {
                        boardRight = false;
                        return true;
                    }
                    if (!rightDown) return false;
                    rightDown = false;
                    if (over != null) eng.RaiseMenu(over, new Point(p.X, p.Y));
                    return true;
            }
            return false;
        }
    }

    public partial class Engine
    {
        DesktopInput input;
        readonly ConcurrentDictionary<string, List<Hit>> hits = new ConcurrentDictionary<string, List<Hit>>();

        public event Action WidgetChanged;
        public event Action<DesktopAction> EditRequested;
        public event Action<WidgetCfg, Point> MenuRequested;
        /// <summary>Masaüstünde bir widget'a basıldı; açık düzenleme kutusu kapanmalı.</summary>
        public event Action DesktopTouched;

        internal void RaiseChanged()
        {
            Action e = WidgetChanged;
            if (e != null) e();
        }

        internal void RaiseMenu(WidgetCfg c, Point p)
        {
            Action<WidgetCfg, Point> e = MenuRequested;
            if (e != null) e(c, p);
        }

        internal void Touched()
        {
            Action e = DesktopTouched;
            if (e != null) e();
        }

        /// <summary>Ekrandaki noktanın altındaki en üst widget ve düğmesi.</summary>
        internal bool HitAt(MonitorInfo m, float px, float py, out WidgetCfg cfg, out Hit hit)
        {
            cfg = null;
            hit = new Hit();
            int W = m.R.W, H = m.R.H;
            List<WidgetCfg> l = Widgets.For(set, m.Id);
            for (int i = l.Count - 1; i >= 0; i--)
            {
                RectangleF r = Widgets.Place(l[i], W, H);
                if (!r.Contains(px, py)) continue;
                cfg = l[i];
                float u = Widgets.Unit(W, H) * cfg.Scale;
                List<Hit> hs;
                if (hits.TryGetValue(cfg.Id, out hs))
                    hit = hs.FirstOrDefault(delegate(Hit h) { return h.R.Contains((px - r.X) / u, (py - r.Y) / u); });
                return true;
            }
            return false;
        }

        /// <summary>Tıklanan düğmeyi uygular. Kanca iş parçacığı beklemesin diye iş arka plana verilir.</summary>
        internal void Do(WidgetCfg c, Hit h, MonitorInfo m, POINT at)
        {
            RectangleF r = Widgets.Place(c, m.R.W, m.R.H);
            float u = Widgets.Unit(m.R.W, m.R.H) * c.Scale;
            RectangleF e = h.Edit.Width > 0 ? h.Edit : h.R;
            var area = new Rectangle((int)Math.Round(m.R.L + r.X + e.X * u), (int)Math.Round(m.R.T + r.Y + e.Y * u), (int)Math.Round(e.Width * u),
                (int)Math.Round(e.Height * u));
            float part = Math.Max(0, Math.Min(1, ((at.X - m.R.L - r.X) / u - h.R.X) / h.R.Width));
            ThreadPool.QueueUserWorkItem(delegate { Act(c, h.Act, area, u, part); });
        }

        /// <summary>Düğme adları "eylem:anahtar[:sıra]" biçimindedir; çizimler bunları Sheet.Click ile bırakır.</summary>
        internal void Act(WidgetCfg c, string act, Rectangle area, float unit, float part)
        {
            string[] p = act.Split(':');
            int n;
            if (!int.TryParse(p[p.Length - 1], out n)) n = -1;
            switch (p[0])
            {
                case "muzik":
                    if (p[1] == "goster") Tabs.Reveal(Music.Now);
                    else
                        Music.Command(p[1] == "konum" ? "konum:" + part.ToString(System.Globalization.CultureInfo.InvariantCulture) : p[1]);
                    break;
                case "ay":
                    n = int.Parse(p[1]);
                    lock (Widgets.MonthOffset)
                    {
                        int o;
                        Widgets.MonthOffset.TryGetValue(c.Id, out o);
                        Widgets.MonthOffset[c.Id] = n == 0 ? 0 : o + n;
                    }
                    Widgets.Touch();
                    break;
                case "is":
                    Todo(c, n, delegate(string s) { return s.StartsWith("[x]") ? s.Substring(3).Trim() : "[x] " + s.Trim(); });
                    break;
                case "sil":
                    Todo(c, n, delegate { return ""; });
                    break;
                case "cevir":
                    c.Set(p[1], c.Get(p[1]) == "1" ? "0" : "1");
                    RaiseChanged();
                    break;
                case "odak":
                    if (p[1] == "sifirla") FocusTimer.Reset(c);
                    else if (p[1] == "atla") FocusTimer.Skip(c);
                    else FocusTimer.Toggle(c);
                    Widgets.Touch();
                    break;
                case "kontrol": Controls.Command(p[1]); break;
                case "huy": HabitDay(c, int.Parse(p[1]), n); break;
                case "slayt": Slides.Next(c); break;
                case "kur": Feeds.Refresh(); break;
                case "haber":
                    Feeds.Channel ch = Feeds.Of(Feeds.Address(c.Get("adres")));
                    if (n < 0) Feeds.Refresh();
                    else if (ch != null && n < ch.Items.Count && ch.Items[n].Link != null)
                        Links.Start(ch.Items[n].Link);
                    break;
                case "baslat":
                    List<string> apps = Sheet.Lines(c.Get("yollar"));
                    if (n >= 0 && n < apps.Count) Links.Start(apps[n]);
                    break;
                case "yenile": Weather.Refresh(); break;
                case "bakim":
                    if (p[1] == "ayar") goto default;
                    Care.Command(p[1], set);
                    break;
                case "ac": Links.Start(act.Substring(3)); break;
                case "git": Links.Open(p[1], set); break;
                default: // yaz, sec, dosya, klasor, uygulama: arayüz ister
                    Action<DesktopAction> e = EditRequested;
                    if (e != null)
                        e(new DesktopAction { Cfg = c, Verb = p[0], Key = p[1], Index = p.Length > 2 ? int.Parse(p[2]) : -1, Area = area,
                            Unit = unit });
                    break;
            }
            Nudge();
        }

        /// <summary>Alışkanlığın bir gününü işaretler ya da işareti kaldırır; ago: kaç gün önce.</summary>
        internal void HabitDay(WidgetCfg c, int i, int ago)
        {
            List<Habit> l = Habit.Read(c.Get("kayit"));
            if (i < 0 || i >= l.Count) return;
            l[i].Toggle(DateTime.Today.AddDays(-ago));
            KeepHabits(c, l);
        }

        /// <summary>Adını değiştirir; boş ad siler, sıra listenin sonuysa yeni alışkanlık eklenir.</summary>
        internal void HabitName(WidgetCfg c, int i, string name)
        {
            List<Habit> l = Habit.Read(c.Get("kayit"));
            if (i >= l.Count) l.Add(new Habit());
            l[Math.Min(i, l.Count - 1)].Name = name;
            KeepHabits(c, l);
        }

        void KeepHabits(WidgetCfg c, List<Habit> l)
        {
            c.Set("kayit", Habit.Write(l, DateTime.Today));
            RaiseChanged();
            Nudge();
        }

        /// <summary>Listenin bir satırını değiştirir; boş dönen satır silinir. Sıra listenin sonuysa yeni satır eklenir.</summary>
        internal void Todo(WidgetCfg c, int n, Func<string, string> change)
        {
            List<string> l = Sheet.Lines(c.Get("satirlar"));
            if (n < 0 || n >= l.Count) l.Add(change(""));
            else l[n] = change(l[n]);
            c.Set("satirlar", string.Join("\n", l.Where(delegate(string s) { return s.Trim() != "" && s.Trim() != "[x]"; }).ToArray()));
            RaiseChanged();
        }
    }
}
