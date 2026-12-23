using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace WpMotor
{
    /// Masaüstüne yerleşen pencerelerin sahibi. Kendi iş parçacığında yalnızca mesaj pompalar;
    /// böylece shader derlenirken bile Explorer beklemez.
    class DesktopHost
    {
        const uint WM_RUN = 0x8001;
        const uint WS_CHILD = 0x40000000, WS_POPUP = 0x80000000, WS_DISABLED = 0x08000000;
        IntPtr msgWnd;
        Thread th;
        readonly ManualResetEvent up = new ManualResetEvent(false);
        readonly Queue<Action> jobs = new Queue<Action>();
        static Win.WndProc proc;
        public volatile bool DisplayOff;

        IntPtr surface;
        /// <summary>
        /// OpenGL bağlamının üstünde kurulduğu gizli pencere. Pencerenin piksel biçimi bir kez seçilir ve değişmez; sürücü
        /// yenilendiyse eskisi işe yaramaz. Bu yüzden her kuruluşta yenisi açılır.
        /// </summary>
        public IntPtr NewSurface()
        {
            Run(delegate
            {
                if (surface != IntPtr.Zero) Win.DestroyWindow(surface);
                surface = Win.CreateWindowEx(0x80, "WpMotorYuzey", "WP MOTOR", WS_POPUP, 0, 0, 8, 8, IntPtr.Zero, IntPtr.Zero,
                    Win.GetModuleHandle(null), IntPtr.Zero);
            });
            return surface;
        }

        public DesktopHost()
        {
            th = new Thread(Pump) { IsBackground = true, Name = "masaustu" };
            th.Start();
            up.WaitOne();
        }

        void Pump()
        {
            ThreadName.Set("masaustu");
            proc = Proc;
            var c = new Win.WNDCLASSEX();
            c.cbSize = Marshal.SizeOf(typeof(Win.WNDCLASSEX));
            c.style = 0x20; // CS_OWNDC
            c.lpfnWndProc = proc;
            c.hInstance = Win.GetModuleHandle(null);
            c.lpszClassName = "WpMotorYuzey";
            Win.RegisterClassEx(ref c);
            msgWnd = Win.CreateWindowEx(0x80, "WpMotorYuzey", "WP MOTOR", WS_POPUP, 0, 0, 8, 8, IntPtr.Zero, IntPtr.Zero, c.hInstance, IntPtr.Zero);
            Guid disp = new Guid("6fe69556-704a-47a0-8f24-c28d936fda47");
            Win.RegisterPowerSettingNotification(msgWnd, ref disp, 0);
            up.Set();
            Win.MSG m;
            while (Win.GetMessage(out m, IntPtr.Zero, 0, 0) > 0)
            {
                Win.TranslateMessage(ref m);
                Win.DispatchMessage(ref m);
            }
        }

        IntPtr Proc(IntPtr h, uint m, IntPtr w, IntPtr l)
        {
            switch (m)
            {
                case WM_RUN:
                    Action a = null;
                    lock (jobs)
                        if (jobs.Count > 0) a = jobs.Dequeue();
                    if (a != null) Safe(a);
                    return IntPtr.Zero;
                case 0x113: if (tick != null) Safe(tick); return IntPtr.Zero; // WM_TIMER
                case 0x312:
                    if (Hotkey != null) Safe(delegate { Hotkey(w.ToInt32()); });
                    return IntPtr.Zero; // WM_HOTKEY
                case 0x84: return new IntPtr(tops.Contains(h) ? 1 : -1); // WM_NCHITTEST -> HTCLIENT ya da HTTRANSPARENT
                case 0x20: // WM_SETCURSOR
                    if (!tops.Contains(h)) break;
                    SetCursor(IntPtr.Zero);
                    return new IntPtr(1);
                case 0x21: if (tops.Contains(h)) return new IntPtr(3); break; // WM_MOUSEACTIVATE -> MA_NOACTIVATE
                case 0x14: return new IntPtr(1); // WM_ERASEBKGND
                case 0x218: if (w.ToInt64() == 0x8013 && l != IntPtr.Zero) DisplayOff = Marshal.ReadInt32(l, 20) == 0; return new IntPtr(1);
            }
            return Win.DefWindowProc(h, m, w, l);
        }

        /// <summary>Pencere yordamından kaçan bir hata bütün programı kapatırdı.</summary>
        static void Safe(Action a)
        {
            try { a(); }
            catch (Exception e) { Log.Write("masaüstü", e); }
        }

        [DllImport("user32.dll")] static extern IntPtr SetTimer(IntPtr h, IntPtr id, uint ms, IntPtr proc);
        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint key);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
        volatile Action tick;
        public volatile Action<int> Hotkey;
        /// <summary>Masaüstü iş parçacığında düzenli iş. Fare kancası da burada çağrılır; bu yüzden iş kısa olmalı.</summary>
        public void Every(uint ms, Action a)
        {
            tick = a;
            Run(delegate { SetTimer(msgWnd, new IntPtr(1), ms, IntPtr.Zero); });
        }

        [DllImport("wtsapi32.dll")] static extern bool WTSQuerySessionInformation(IntPtr server, int session, int what, out IntPtr data, out int n);
        [DllImport("wtsapi32.dll")] static extern void WTSFreeMemory(IntPtr p);

        /// <summary>Oturum şu an kilitli mi? Sonraki değişiklikler SessionSwitch olayıyla gelir.</summary>
        public static bool SessionLocked()
        {
            IntPtr d;
            int n;
            if (!WTSQuerySessionInformation(IntPtr.Zero, -1, 25, out d, out n)) return false;
            try { return n >= 16 && Marshal.ReadInt32(d) == 1 && Marshal.ReadInt32(d, 16) == 0; } // WTSINFOEX, 0 = kilitli
            finally { WTSFreeMemory(d); }
        }

        /// <summary>Kısayolları Windows'a kaydeder; başka bir programın tuttuğu için alınamayan işleri döndürür.</summary>
        public string[] SetHotkeys(Dictionary<string, string> keys)
        {
            var bad = new List<string>();
            Run(delegate
            {
                for (int i = 0; i < Shortcut.Ids.Length; i++) UnregisterHotKey(msgWnd, i + 1);
                for (int i = 0; i < Shortcut.Ids.Length; i++)
                {
                    string s;
                    uint mods, key;
                    if (!keys.TryGetValue(Shortcut.Ids[i], out s) || !Shortcut.Parse(s, out mods, out key)) continue;
                    if (!RegisterHotKey(msgWnd, i + 1, 0x4000 | mods, key)) bad.Add(Shortcut.Ids[i]); // 0x4000: basılı tutunca yinelenmez
                }
            });
            return bad.ToArray();
        }

        readonly HashSet<IntPtr> tops = new HashSet<IntPtr>(); // yalnızca bu iş parçacığında kullanılır
        /// <summary>
        /// Boştayken her şeyin üstünü örten yüzey. Öne geçip odağı almaz ama fareyi kendi tutar; uyandıran tıklama alttaki programa gitmez.
        /// </summary>
        public IntPtr CreateTop(RECT r)
        {
            IntPtr res = IntPtr.Zero;
            Run(delegate
            {
                IntPtr w = Win.CreateWindowEx(0x80000 | 0x08000000 | 0x80 | 0x8, "WpMotorYuzey", "WP MOTOR", WS_POPUP, r.L, r.T, r.W, r.H,
                    IntPtr.Zero, IntPtr.Zero, Win.GetModuleHandle(null), IntPtr.Zero);
                if (w == IntPtr.Zero) return;
                tops.Add(w);
                Win.SetLayeredWindowAttributes(w, 0, 0, 2); // ilk kareye dek saydam
                Win.SetWindowPos(w, new IntPtr(-1), r.L, r.T, r.W, r.H, 0x10 | 0x40);
                res = w;
            });
            return res;
        }

        [DllImport("user32.dll")] static extern IntPtr SetCursor(IntPtr c);

        public void Run(Action a)
        {
            var done = new ManualResetEvent(false);
            lock (jobs)
                jobs.Enqueue(delegate
                {
                    try { a(); }
                    finally { done.Set(); }
                });
            Win.PostMessage(msgWnd, WM_RUN, IntPtr.Zero, IntPtr.Zero);
            if (done.WaitOne(8000)) done.Dispose(); // zaman aşımında iş hâlâ Set çağırabilir
        }

        /// <summary>Ekranın üstüne, masaüstü simgelerinin altına bir yüzey açar.</summary>
        public IntPtr Create(RECT r)
        {
            IntPtr res = IntPtr.Zero;
            Run(delegate
            {
                IntPtr prog = Win.FindWindow("Progman", null);
                if (prog == IntPtr.Zero) return;
                IntPtr o;
                Win.SendMessageTimeout(prog, 0x052C, new IntPtr(0xD), new IntPtr(1), 0, 1000, out o);
                IntPtr parent = IntPtr.Zero, below = IntPtr.Zero, defView = Win.FindWindowEx(prog, IntPtr.Zero, "SHELLDLL_DefView", null);
                bool modern = (Win.Ex(prog) & 0x200000) != 0 && defView != IntPtr.Zero;
                if (modern)
                {
                    parent = prog;
                    below = defView;
                } // Windows 11 24H2 ve sonrası: Progman'ın çocuğu
                else
                {
                    // Eski düzen: simge WorkerW'sinin arkasındaki WorkerW
                    Win.EnumWindows(delegate(IntPtr h, IntPtr l)
                    {
                        if (Win.FindWindowEx(h, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero)
                        {
                            IntPtr n = Win.FindWindowEx(IntPtr.Zero, h, "WorkerW", null);
                            if (n != IntPtr.Zero) parent = n;
                        }
                        return true;
                    }, IntPtr.Zero);
                    if (parent == IntPtr.Zero)
                    {
                        parent = prog;
                        below = defView;
                    }
                }
                uint ex = 0x80000 | 0x08000000 | 0x80 | 0x20; // LAYERED, NOACTIVATE, TOOLWINDOW, TRANSPARENT
                IntPtr w = Win.CreateWindowEx(ex, "WpMotorYuzey", "WP MOTOR", WS_POPUP | WS_DISABLED, r.L, r.T, r.W, r.H, IntPtr.Zero, IntPtr.Zero,
                    Win.GetModuleHandle(null), IntPtr.Zero);
                if (w == IntPtr.Zero) return;
                Win.SetWindowLongPtr(w, -16, new IntPtr((long)(WS_CHILD | WS_DISABLED)));
                if (Win.SetParent(w, parent) == IntPtr.Zero)
                {
                    Win.DestroyWindow(w);
                    return;
                }
                // İlk kare çizilene dek saydam durur. Gizli açıp sonradan ShowWindow demek yeni masaüstü düzeninde
                // pencereyi hiç birleştirmiyor; SWP_SHOWWINDOW ile baştan görünür olmalı.
                Win.SetLayeredWindowAttributes(w, 0, 0, 2);
                RECT q = r;
                Win.MapWindowPoints(IntPtr.Zero, parent, ref q, 2);
                Win.SetWindowPos(w, below, q.L, q.T, r.W, r.H, 0x10 | 0x40 | (below == IntPtr.Zero ? 4u : 0u));
                res = w;
            });
            return res;
        }

        public void Reveal(IntPtr w)
        {
            Run(delegate { Win.SetLayeredWindowAttributes(w, 0, 255, 2); });
        }

        public void Destroy(IntPtr w)
        {
            Run(delegate
            {
                tops.Remove(w);
                if (Win.IsWindow(w)) Win.DestroyWindow(w);
            });
        }
    }
}
