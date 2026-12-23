using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Text;
using System.Threading;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;

namespace WpMotor
{
    /// <summary>
    /// Çalan videonun görüntüsünü oynatıldığı pencereden alır; "Şu an çalan" widget'ı için. Yalnızca başlığı çalan medyayla
    /// eşleşen pencere yakalanır, görüntü bellekte kalır, diske ya da ağa gitmez. Widget görünmüyorsa iş parçacığı uyur.
    /// </summary>
    public static class VideoGrab
    {
        static readonly object gate = new object();
        static readonly AutoResetEvent wake = new AutoResetEvent(false);
        static Thread thread;
        static volatile bool asleep;
        static long wantedAt, freshAt = -99999;
        static byte[] pixels;
        static int pw, ph, version;
        static readonly Stopwatch clock = Stopwatch.StartNew();

        /// <summary>Widget her çizildiğinde çağrılır; çağrı kesilince yakalama iki saniye içinde kapanır.</summary>
        public static void Want()
        {
            Interlocked.Exchange(ref wantedAt, clock.ElapsedMilliseconds);
            if (thread == null)
            {
                thread = new Thread(Loop) { IsBackground = true, Name = "video", Priority = ThreadPriority.BelowNormal };
                thread.Start();
            }
            else if (asleep) wake.Set();
        }

        /// <summary>Son iki buçuk saniyede yeni kare geldi mi?</summary>
        public static bool Live { get { return clock.ElapsedMilliseconds - Interlocked.Read(ref freshAt) < 2500; } }

        /// <summary>Yeni kare varsa verilen işleve BGRA olarak geçirir.</summary>
        public static bool Take(ref int seen, Action<byte[], int, int> use)
        {
            if (seen == version) return false;
            lock (gate)
            {
                seen = version;
                if (pixels == null) return false;
                use(pixels, pw, ph);
                return true;
            }
        }

        /// <summary>Ekran görüntüsü ve testler için hazır kare.</summary>
        internal static void Fake(byte[] px, int w, int h)
        {
            lock (gate)
            {
                pixels = px;
                pw = w;
                ph = h;
                version++;
            }
            Interlocked.Exchange(ref freshAt, clock.ElapsedMilliseconds + 3600000);
        }

        static void Loop()
        {
            ThreadName.Set("video");
            Session s = null;
            string key = null;
            long look = 0;
            int bad = 0;
            while (true)
            {
                Music.Info i = Music.Now;
                bool want = clock.ElapsedMilliseconds - Interlocked.Read(ref wantedAt) < 2000 && i != null && i.Playing;
                string k = want ? i.App + "|" + i.Title : null;
                if (s != null && (k != key || s.Dead))
                {
                    if (k == key) look = clock.ElapsedMilliseconds + (s.Gone ? 500 : 25000); // videosu olmayan sayfaya boşuna bakma
                    s.Dispose();
                    s = null;
                }
                if (k != key) look = 0;
                key = k;
                if (!want)
                {
                    asleep = true;
                    wake.WaitOne(clock.ElapsedMilliseconds - Interlocked.Read(ref wantedAt) < 2000 ? 500 : Timeout.Infinite);
                    asleep = false;
                    continue;
                }
                try
                {
                    if (s == null)
                    {
                        if (clock.ElapsedMilliseconds < look)
                        {
                            Thread.Sleep(200);
                            continue;
                        }
                        look = clock.ElapsedMilliseconds + 1500;
                        bool whole;
                        IntPtr h = Players.Find(i, out whole);
                        if (h != IntPtr.Zero) s = new Session(h, whole);
                    }
                    if (s != null) s.Step();
                    bad = 0;
                }
                catch (Exception e)
                {
                    // Pencere kapandı, ekran kartı sıfırlandı ya da eski Windows: bir süre sonra yeniden denenir.
                    bad++;
                    Log.Write("video yakalama", e);
                    if (s != null) s.Dispose();
                    s = null;
                    look = clock.ElapsedMilliseconds + 2000 + Music.Backoff(bad) * 1000;
                }
                Thread.Sleep(30);
            }
        }

        static void Publish(IntPtr src, int stride, int w, int h)
        {
            lock (gate)
            {
                if (pixels == null || pixels.Length != w * h * 4) pixels = new byte[w * h * 4];
                for (int y = 0; y < h; y++)
                    Marshal.Copy(new IntPtr(src.ToInt64() + (long)y * stride), pixels, y * w * 4, w * 4);
                pw = w;
                ph = h;
                version++;
            }
            Interlocked.Exchange(ref freshAt, clock.ElapsedMilliseconds);
        }

        [ComImport, Guid("3628E81B-3CAC-4C60-B7F4-23CE0E0C3356"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IItemInterop
        {
            IntPtr CreateForWindow(IntPtr h, ref Guid iid);
            IntPtr CreateForMonitor(IntPtr h, ref Guid iid);
        }

        [ComImport, Guid("A9B3D012-3DF2-4EE3-B8D1-8695F457D3C1"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IDxgiAccess { IntPtr GetInterface(ref Guid iid); }

        [StructLayout(LayoutKind.Sequential)]
        struct TexDesc { public uint Width, Height, Mips, Array, Format, Samples, Quality, Usage, Bind, Cpu, Misc; }

        [StructLayout(LayoutKind.Sequential)]
        struct Box3 { public uint L, T, Front, R, B, Back; }

        [StructLayout(LayoutKind.Sequential)]
        struct Mapped
        {
            public IntPtr Data;
            public int Row, Depth;
        }

        delegate int CreateTexFn(IntPtr dev, ref TexDesc d, IntPtr init, out IntPtr tex);
        delegate int CreateViewFn(IntPtr dev, IntPtr res, IntPtr desc, out IntPtr view);
        delegate int MapFn(IntPtr ctx, IntPtr res, uint sub, int type, uint flags, out Mapped m);
        delegate void UnmapFn(IntPtr ctx, IntPtr res, uint sub);
        delegate void CopyFn(IntPtr ctx, IntPtr dst, uint dsub, uint x, uint y, uint z, IntPtr src, uint ssub, ref Box3 box);
        delegate void MipsFn(IntPtr ctx, IntPtr view);

        [DllImport("d3d11.dll")]
        static extern int D3D11CreateDevice(IntPtr adapter, int type, IntPtr sw, uint flags, IntPtr levels, uint n, uint sdk, out IntPtr dev,
            IntPtr level, out IntPtr ctx);
        [DllImport("d3d11.dll")] static extern int CreateDirect3D11DeviceFromDXGIDevice(IntPtr dxgi, out IntPtr device);

        /// <summary>Tek bir pencerenin yakalanması. Küçültme ekran kartında yapılır, işlemciye yalnızca küçük kopya iner.</summary>
        class Session : IDisposable
        {
            const int Target = 440; // en büyük widget karesi 1440p ekranda 432 piksel
            readonly IntPtr hwnd;
            readonly bool whole;
            readonly VideoFinder finder = new VideoFinder();
            readonly long born = clock.ElapsedMilliseconds;
            IntPtr dev, ctx, mips, view, small, cut;
            IDirect3DDevice rt;
            GraphicsCaptureItem item;
            Direct3D11CaptureFramePool pool;
            GraphicsCaptureSession ses;
            CreateTexFn createTex;
            CreateViewFn createView;
            MapFn map;
            UnmapFn unmap;
            CopyFn copy;
            MipsFn makeMips;
            int w, h, sl, cw, ch;
            long fedAt;
            byte[] tiny;

            public bool Gone { get { return !Win.IsWindow(hwnd) || Win.IsIconic(hwnd); } }
            /// <summary>Pencere gitti ya da sekiz saniyedir içinde video bulunamadı.</summary>
            public bool Dead { get { return Gone || !whole && finder.Found.IsEmpty && clock.ElapsedMilliseconds - born > 8000; } }

            public Session(IntPtr h, bool all)
            {
                hwnd = h;
                whole = all;
                try { Open(); }
                catch (Exception)
                {
                    Dispose();
                    throw;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            void Open()
            {
                Com.Check(D3D11CreateDevice(IntPtr.Zero, 1, IntPtr.Zero, 0x20, IntPtr.Zero, 0, 7, out dev, IntPtr.Zero, out ctx), "D3D11");
                createTex = Com.Fn<CreateTexFn>(dev, 5);
                createView = Com.Fn<CreateViewFn>(dev, 7);
                map = Com.Fn<MapFn>(ctx, 14);
                unmap = Com.Fn<UnmapFn>(ctx, 15);
                copy = Com.Fn<CopyFn>(ctx, 46);
                makeMips = Com.Fn<MipsFn>(ctx, 54);
                var iid = new Guid("54EC77FA-1377-44E6-8C32-88FD5F44C84C");
                IntPtr dxgi, raw;
                Com.Check(Marshal.QueryInterface(dev, ref iid, out dxgi), "DXGI");
                int hr = CreateDirect3D11DeviceFromDXGIDevice(dxgi, out raw);
                Com.Rel(ref dxgi);
                Com.Check(hr, "WinRT D3D11");
                rt = (IDirect3DDevice)Marshal.GetObjectForIUnknown(raw);
                Com.Rel(ref raw);

                var make = (IItemInterop)WindowsRuntimeMarshal.GetActivationFactory(typeof(GraphicsCaptureItem));
                iid = new Guid("79C3F95B-31F7-4EC2-A464-632EF5D30760");
                raw = make.CreateForWindow(hwnd, ref iid);
                item = (GraphicsCaptureItem)Marshal.GetObjectForIUnknown(raw);
                Com.Rel(ref raw);
                pool = Direct3D11CaptureFramePool.CreateFreeThreaded(rt, DirectXPixelFormat.B8G8R8A8UIntNormalized, 2, item.Size);
                ses = pool.CreateCaptureSession(item);
                Try("IsCursorCaptureEnabled", false);
                Try("IsBorderRequired", false);
                Try("MinUpdateInterval", TimeSpan.FromMilliseconds(30));
                ses.StartCapture();
            }

            /// <summary>Yeni Windows sürümlerinde gelen özellikler; yoksa atlanır.</summary>
            void Try(string name, object value)
            {
                try
                {
                    PropertyInfo p = typeof(GraphicsCaptureSession).GetProperty(name);
                    if (p != null) p.SetValue(ses, value, null);
                }
                catch (Exception) { }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public void Step()
            {
                Direct3D11CaptureFrame f = pool.TryGetNextFrame(), newer;
                if (f == null) return;
                while ((newer = pool.TryGetNextFrame()) != null)
                {
                    f.Dispose();
                    f = newer;
                }
                using (f)
                {
                    int nw = f.ContentSize.Width, nh = f.ContentSize.Height;
                    if (nw < 64 || nh < 64) return;
                    if (nw != w || nh != h)
                    {
                        bool first = w == 0 && nw == item.Size.Width && nh == item.Size.Height;
                        Resize(nw, nh);
                        if (!first)
                        {
                            pool.Recreate(rt, DirectXPixelFormat.B8G8R8A8UIntNormalized, 2, f.ContentSize);
                            return; // eldeki doku eski boyda
                        }
                    }
                    var iid = new Guid("6F15AAF2-D208-4E89-9AB4-489535D34F9C");
                    IntPtr tex = ((IDxgiAccess)(object)f.Surface).GetInterface(ref iid);
                    var all = new Box3 { R = (uint)w, B = (uint)h, Back = 1 };
                    copy(ctx, mips, 0, 0, 0, 0, tex, 0, ref all);
                    Com.Rel(ref tex);
                }
                makeMips(ctx, view);
                if (!whole && clock.ElapsedMilliseconds - fedAt >= 95)
                {
                    fedAt = clock.ElapsedMilliseconds;
                    Analyse();
                }
                Rectangle r = Area();
                if (!r.IsEmpty) Cut(r);
            }

            void Resize(int nw, int nh)
            {
                w = nw;
                h = nh;
                Com.Rel(ref view);
                Com.Rel(ref mips);
                Com.Rel(ref small);
                finder.Reset();
                var d = new TexDesc { Width = (uint)w, Height = (uint)h, Array = 1, Format = 87, Samples = 1, Bind = 0x28, Misc = 1 };
                Com.Check(createTex(dev, ref d, IntPtr.Zero, out mips), "doku");
                Com.Check(createView(dev, mips, IntPtr.Zero, out view), "doku");
                sl = w > 1100 ? 3 : 2;
                small = Staging(w >> sl, h >> sl);
                tiny = new byte[(w >> sl) * (h >> sl) * 4];
            }

            IntPtr Staging(int sw, int sh)
            {
                IntPtr t;
                var d = new TexDesc { Width = (uint)sw, Height = (uint)sh, Mips = 1, Array = 1, Format = 87, Samples = 1, Usage = 3, Cpu = 0x20000 };
                Com.Check(createTex(dev, ref d, IntPtr.Zero, out t), "doku");
                return t;
            }

            void Analyse()
            {
                int sw = w >> sl, sh = h >> sl;
                var b = new Box3 { R = (uint)sw, B = (uint)sh, Back = 1 };
                copy(ctx, small, 0, 0, 0, 0, mips, (uint)sl, ref b);
                Mapped m;
                Com.Check(map(ctx, small, 0, 1, 0, out m), "okuma");
                for (int y = 0; y < sh; y++)
                    Marshal.Copy(new IntPtr(m.Data.ToInt64() + (long)y * m.Row), tiny, y * sw * 4, sw * 4);
                unmap(ctx, small, 0);
                finder.Feed(tiny, sw, sh);
            }

            /// <summary>Videonun penceredeki yeri, piksel olarak. Kenarda sayfadan iz kalmasın diye bir hücre içeriden alınır.</summary>
            Rectangle Area()
            {
                if (whole) return new Rectangle(4, 4, w - 8, h - 8);
                Rectangle r = finder.Found;
                if (r.IsEmpty) return r;
                r = Rectangle.Inflate(r, -1, -1);
                return new Rectangle(r.X << sl, r.Y << sl, r.Width << sl, r.Height << sl);
            }

            void Cut(Rectangle r)
            {
                int l = 0;
                while (r.Width >> (l + 1) >= Target) l++;
                int x = r.X >> l, y = r.Y >> l, nw = Math.Min(r.Width >> l, (w >> l) - x), nh = Math.Min(r.Height >> l, (h >> l) - y);
                if (nw < 16 || nh < 16) return;
                if (nw != cw || nh != ch)
                {
                    Com.Rel(ref cut);
                    cut = Staging(cw = nw, ch = nh);
                }
                var b = new Box3 { L = (uint)x, T = (uint)y, R = (uint)(x + nw), B = (uint)(y + nh), Back = 1 };
                copy(ctx, cut, 0, 0, 0, 0, mips, (uint)l, ref b);
                Mapped m;
                Com.Check(map(ctx, cut, 0, 1, 0, out m), "okuma");
                Publish(m.Data, m.Row, nw, nh);
                unmap(ctx, cut, 0);
            }

            public void Dispose()
            {
                try
                {
                    if (ses != null) ses.Dispose();
                    if (pool != null) pool.Dispose();
                }
                catch (Exception) { } // pencere kapanınca oturum da gitmiş olabilir
                ses = null;
                pool = null;
                item = null;
                rt = null;
                Com.Rel(ref view);
                Com.Rel(ref mips);
                Com.Rel(ref small);
                Com.Rel(ref cut);
                Com.Rel(ref ctx);
                Com.Rel(ref dev);
            }
        }
    }

    /// <summary>Çalan medyanın hangi pencerede oynadığını bulur.</summary>
    public static class Players
    {
        static readonly string[] Browsers = { "chrome", "msedge", "firefox", "brave", "opera", "vivaldi", "arc", "browser", "zen" };
        static readonly string[] Floating = { "picture in picture", "picture-in-picture", "resim içinde resim", "pencere içinde pencere" };

        static string Clean(string s)
        {
            return string.Join(" ", (s ?? "").ToLowerInvariant().Split(new[] { ' ', '\t', '\u00a0', '\u200b', '\u200e' },
                StringSplitOptions.RemoveEmptyEntries));
        }

        /// <summary>Pencere başlığı bu medyayı anıyor mu? Uzun adları tarayıcılar kısaltabildiği için baştaki kırk harf yeter.</summary>
        public static bool Mentions(string window, string media)
        {
            string a = Clean(window), b = Clean(media);
            if (b.Length < 2) return false;
            if (b.Length > 40) b = b.Substring(0, 40).TrimEnd();
            return b.Length < 5 ? a == b || a.StartsWith(b + " ") : a.Contains(b);
        }

        public static bool IsBrowser(string exe) { return Browsers.Contains((exe ?? "").ToLowerInvariant()); }

        /// <summary>
        /// Tarayıcının çalan sekmesi önde değilse başlık eşleşmez ve pencere yakalanmaz; başka bir sayfa yanlışlıkla görünmez.
        /// Oynatıcı programlarda ise programın kendisi yeterli sayılır.
        /// </summary>
        internal static IntPtr Find(Music.Info i, out bool whole)
        {
            IntPtr best = IntPtr.Zero;
            int top = 0, own = Process.GetCurrentProcess().Id;
            bool all = false;
            var sb = new StringBuilder(512);
            Win.EnumWindows(delegate(IntPtr h, IntPtr l)
            {
                int cloaked, pid;
                RECT r;
                if (!Win.IsWindowVisible(h) || Win.IsIconic(h)) return true;
                if (Win.DwmGetWindowAttribute(h, 14, out cloaked, 4) == 0 && cloaked != 0) return true;
                if (Win.DwmGetWindowAttribute(h, 9, out r, 16) != 0 || r.W < 200 || r.H < 112) return true;
                sb.Length = 0;
                if (GetWindowText(h, sb, sb.Capacity) == 0) return true;
                GetWindowThreadProcessId(h, out pid);
                if (pid == own) return true;
                string title = sb.ToString(), exe = Exe(pid);
                bool web = IsBrowser(exe), pip = web && Floating.Contains(Clean(title));
                int score = pip ? 4 : Mentions(title, i.Title) ? 3 : !web && Same(h, exe, i.App) ? 2 : 0;
                if (score <= top) return true;
                top = score;
                best = h;
                all = pip;
                return true;
            }, IntPtr.Zero);
            whole = all;
            return best;
        }

        static string Exe(int pid)
        {
            try { using (Process p = Process.GetProcessById(pid)) return p.ProcessName; }
            catch (Exception) { return ""; } // işlem bu arada kapanmış olabilir
        }

        static bool Same(IntPtr h, string exe, string app)
        {
            if (string.IsNullOrEmpty(app)) return false;
            if (app.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                return string.Equals(Path.GetFileNameWithoutExtension(app), exe, StringComparison.OrdinalIgnoreCase);
            return app == AppId(h);
        }

        [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IStore
        {
            [PreserveSig] int GetCount(out uint n);
            [PreserveSig] int GetAt(uint i, out PropKey k);
            [PreserveSig] int GetValue(ref PropKey k, out PropVar v);
        }

        [StructLayout(LayoutKind.Sequential)]
        struct PropKey
        {
            public Guid F;
            public uint Id;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct PropVar
        {
            public ushort Vt;
            public ushort A, B, C;
            public IntPtr P, Q;
        }

        [DllImport("shell32.dll")] static extern int SHGetPropertyStoreForWindow(IntPtr h, ref Guid iid, out IStore s);
        [DllImport("ole32.dll")] static extern int PropVariantClear(ref PropVar v);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out int pid);

        /// <summary>Mağaza uygulamalarında pencerenin uygulama kimliği.</summary>
        static string AppId(IntPtr h)
        {
            var iid = typeof(IStore).GUID;
            IStore s;
            if (SHGetPropertyStoreForWindow(h, ref iid, out s) != 0 || s == null) return null;
            var k = new PropKey { F = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), Id = 5 };
            PropVar v;
            if (s.GetValue(ref k, out v) != 0) return null;
            string id = v.Vt == 31 ? Marshal.PtrToStringUni(v.P) : null;
            PropVariantClear(ref v);
            return id;
        }
    }
}
