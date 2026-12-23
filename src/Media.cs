using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;
using WI = System.Windows.Media.Imaging;

namespace WpMotor
{
    static class Com
    {
        public static T Fn<T>(IntPtr o, int i) where T : class
        {
            return Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(o), i * IntPtr.Size), typeof(T)) as T;
        }

        public static void Rel(ref IntPtr p)
        {
            if (p != IntPtr.Zero)
            {
                Marshal.Release(p);
                p = IntPtr.Zero;
            }
        }

        /// <summary>
        /// Bir Windows nesnesini türsüz açar. Aynı nesne iki ayrı [ComImport] sınıfıyla açılırsa .NET ilkini geri verir ve
        /// ikincisinin tür dönüşümü çöker; ses dinleyicisi çalışırken ses ayarı bu yüzden bozuluyordu.
        /// </summary>
        public static object Create(string clsid) { return Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid(clsid))); }

        public const string AudioDevices = "BCDE0395-E52F-467C-8E3D-C4579291692E";

        public static void Check(int hr, string what) { if (hr < 0) throw new Exception(what + " (0x" + hr.ToString("X8") + ")"); }
    }

    /// <summary>
    /// GPU'ya yüklenen dış içerik: fotoğraf, hareketli GIF ya da video. Aynı dosyayı gösteren bütün ekranlar ve küçük resimler
    /// tek bir nesneyi paylaşır; dosya bir kez çözülür. Yalnızca çizim iş parçacığında kullanılır.
    /// </summary>
    abstract class Media
    {
        public uint T0, T1;
        public float Aspect, CropX = 1, CropY = 1, Hd = 1, Ready;
        public volatile string Error;
        /// <summary>Oynatma hızı (1 olağan).</summary>
        public float Speed = 1;
        double time, seen = -1;

        /// <summary>Her çizimde çağrılır; aynı anda birden çok ekran isterse yalnızca ilki iş yapar.</summary>
        public void Tick(double now, bool run)
        {
            if (now == seen) return;
            if (seen >= 0 && run) time += Math.Max(0, Math.Min(.25, now - seen)) * Speed;
            seen = now;
            Upload(time);
        }

        /// <summary>Oynatma süresi saniyedir ve bütün ekranlar için ortaktır.</summary>
        protected abstract void Upload(double time);
        protected virtual void Dispose()
        {
            GL.Del(ref T0);
            GL.Del(ref T1);
        }

        // ---- paylaşım ----
        static readonly Dictionary<string, Media> pool = new Dictionary<string, Media>();
        string key;
        int users;
        internal static int Opened { get { return pool.Count; } }
        protected static IEnumerable<Media> All { get { return pool.Values; } }

        public static Media Open(string kind, string file)
        {
            string k = kind + "|" + file.ToLowerInvariant();
            Media m;
            if (!pool.TryGetValue(k, out m))
            {
                m = kind == "video" ? new VideoMedia(file) : GifMedia.Is(file) ? (Media)new GifMedia(file) : new PhotoMedia(file);
                m.key = k;
                pool[k] = m;
            }
            m.users++;
            return m;
        }

        /// <summary>Son kullanan bırakınca çözücü ve dokular gider.</summary>
        public void Release()
        {
            if (--users > 0 || !pool.Remove(key)) return;
            Dispose();
        }

        /// <summary>Çizim hatasından sonra: elde ne varsa bırakılır.</summary>
        public static void ReleaseAll()
        {
            foreach (Media m in new List<Media>(pool.Values)) m.Dispose();
            pool.Clear();
        }
    }

    class PhotoMedia : Media
    {
        byte[] data;
        int w, h;
        volatile bool loaded;
        /// <summary>Fotoğrafı telefonun yazdığı yön bilgisine göre döndürerek açar.</summary>
        public static Bitmap LoadUpright(string file)
        {
            Bitmap b;
            try { b = new Bitmap(file); }
            catch (ArgumentException) { return Modern(file); }
            foreach (PropertyItem p in b.PropertyItems)
            {
                if (p.Id != 0x112) continue;
                int o = p.Value[0];
                b.RotateFlip(o == 3 ? RotateFlipType.Rotate180FlipNone : o == 6 ? RotateFlipType.Rotate90FlipNone : o == 8
                    ? RotateFlipType.Rotate270FlipNone : RotateFlipType.RotateNoneFlipNone);
                break;
            }
            return b;
        }

        /// <summary>GDI+'nın bilmediği biçimler (WebP, HEIC, AVIF): Windows'ta kurulu çözücüyle.</summary>
        static Bitmap Modern(string file)
        {
            WI.BitmapSource s;
            try
            {
                using (var f = System.IO.File.OpenRead(file))
                    s = WI.BitmapDecoder.Create(f, WI.BitmapCreateOptions.None, WI.BitmapCacheOption.OnLoad).Frames[0];
                s = new WI.FormatConvertedBitmap(s, System.Windows.Media.PixelFormats.Bgra32, null, 0);
            }
            catch (NotSupportedException) { throw new Exception(L.T("Dosya bozuk ya da Windows bu resim türünü açamıyor.")); }
            catch (System.IO.FileFormatException) { throw new Exception(L.T("Dosya bozuk ya da Windows bu resim türünü açamıyor.")); }
            var b = new Bitmap(s.PixelWidth, s.PixelHeight, PixelFormat.Format32bppArgb);
            BitmapData l = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.WriteOnly, b.PixelFormat);
            try { s.CopyPixels(System.Windows.Int32Rect.Empty, l.Scan0, l.Stride * l.Height, l.Stride); }
            finally { b.UnlockBits(l); }
            return b;
        }

        /// <summary>Resmi en çok <paramref name="max"/> boyunda, alttan üste satır sırasıyla (OpenGL) BGRA baytlara çevirir.</summary>
        internal static byte[] Pixels(Image src, int max, out int w, out int h)
        {
            Bitmap canvas = null;
            try { return Pixels(src, max, ref canvas, null, out w, out h); }
            finally { if (canvas != null) canvas.Dispose(); }
        }

        /// <summary>Aynısı, eldeki tuvali ve diziyi yeniden kullanarak. Boyları uymuyorsa yenileri açılır.</summary>
        internal static byte[] Pixels(Image src, int max, ref Bitmap canvas, byte[] into, out int w, out int h)
        {
            double k = Math.Min(1.0, max / (double)Math.Max(src.Width, src.Height));
            w = Math.Max(1, (int)(src.Width * k));
            h = Math.Max(1, (int)(src.Height * k));
            if (canvas == null || canvas.Width != w || canvas.Height != h)
            {
                if (canvas != null) canvas.Dispose();
                canvas = new Bitmap(w, h, PixelFormat.Format32bppRgb);
            }
            using (Graphics g = Graphics.FromImage(canvas))
            {
                g.Clear(Color.Black);
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.DrawImage(src, new Rectangle(0, 0, w, h));
            }
            if (into == null || into.Length != w * h * 4) into = new byte[w * h * 4];
            BitmapData l = canvas.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
            for (int y = 0; y < h; y++) Marshal.Copy(l.Scan0 + (h - 1 - y) * l.Stride, into, y * w * 4, w * 4);
            canvas.UnlockBits(l);
            return into;
        }

        public PhotoMedia(string file)
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    using (Bitmap src = LoadUpright(file)) data = Pixels(src, 4096, out w, out h);
                    loaded = true;
                }
                catch (Exception e) { Error = L.T("Fotoğraf açılamadı: ") + e.Message; }
            });
        }

        protected override void Upload(double time)
        {
            if (!loaded || data == null) return;
            var g = GCHandle.Alloc(data, GCHandleType.Pinned);
            T0 = GL.Tex(w, h, GL.RGBA8, GL.BGRA, GL.UBYTE, g.AddrOfPinnedObject(), true, false, true);
            g.Free();
            data = null;
            Aspect = (float)w / h;
            Ready = 1;
        }
    }

    /// <summary>
    /// GIF, hareketli ya da tek kare. Dosya arka planda açılır ve kareler sırayla çözülür; aynı en çok dört dizi dönüp durur.
    /// </summary>
    class GifMedia : Media
    {
        class Fr
        {
            public byte[] D;
            public double T; // gösterileceği an, oynatma süresiyle
        }

        readonly Queue<Fr> ready = new Queue<Fr>();
        readonly Stack<Fr> spare = new Stack<Fr>();
        readonly AutoResetEvent space = new AutoResetEvent(false);
        volatile bool stop;
        int w, h;
        double skip; // çözme yetişemeyince saat kaydırılır
        /// <summary>Şimdiye dek gösterilen kare sayısı.</summary>
        internal int Shown;
        /// <summary>Kareler için şimdiye dek açılan dizi sayısı; oynadıkça artmamalı.</summary>
        internal volatile int Buffers;

        /// <summary>Yalnızca ada bakar: çizim iş parçacığı dosyanın açılmasını beklemez.</summary>
        public static bool Is(string file) { return file.EndsWith(".gif", StringComparison.OrdinalIgnoreCase); }

        internal static int Count(Image i)
        {
            return Array.IndexOf(i.FrameDimensionsList, FrameDimension.Time.Guid) < 0 ? 1 : i.GetFrameCount(FrameDimension.Time);
        }

        /// <summary>Kare süreleri, saniye. Tarayıcılar gibi 20 ms'nin altı 100 ms sayılır.</summary>
        internal static double[] Delays(Image i)
        {
            var d = new double[Count(i)];
            byte[] v = new byte[0];
            foreach (PropertyItem p in i.PropertyItems)
                if (p.Id == 0x5100) v = p.Value;
            for (int k = 0; k < d.Length; k++)
            {
                int c = v.Length >= k * 4 + 4 ? BitConverter.ToInt32(v, k * 4) : 0;
                d[k] = c < 2 ? .1 : c / 100.0;
            }
            return d;
        }

        public GifMedia(string file)
        {
            new Thread(delegate()
            {
                ThreadName.Set("gif");
                try { using (Image src = PhotoMedia.LoadUpright(file)) Decode(src); }
                catch (Exception e) { Error = L.T("Fotoğraf açılamadı: ") + e.Message; }
            }) { IsBackground = true, Name = "gif", Priority = ThreadPriority.BelowNormal }.Start();
        }

        void Decode(Image src)
        {
            double[] wait = Delays(src);
            double t = 0;
            Bitmap canvas = null;
            try
            {
                for (int k = 0; !stop; k = (k + 1) % wait.Length)
                {
                    while (!stop)
                    {
                        lock (ready)
                            if (ready.Count < 3) break;
                        space.WaitOne(500);
                    }
                    if (wait.Length > 1) src.SelectActiveFrame(FrameDimension.Time, k);
                    Fr f = null;
                    lock (ready)
                        if (spare.Count > 0) f = spare.Pop();
                    if (f == null)
                    {
                        f = new Fr();
                        Buffers++;
                    }
                    f.D = PhotoMedia.Pixels(src, wait.Length > 1 ? 1920 : 4096, ref canvas, f.D, out w, out h);
                    f.T = t;
                    t += wait[k];
                    lock (ready) ready.Enqueue(f);
                    if (wait.Length == 1) return; // durağan resim: ikinci kez çözülmez
                }
            }
            finally { if (canvas != null) canvas.Dispose(); }
        }

        protected override void Upload(double time)
        {
            Fr use = null;
            lock (ready)
                while (ready.Count > 0 && ready.Peek().T <= time - skip)
                {
                    if (use != null) spare.Push(use);
                    use = ready.Dequeue();
                    if (time - skip - use.T > .5) skip = time - use.T;
                }
            if (use == null) return;
            space.Set();
            GCHandle g = GCHandle.Alloc(use.D, GCHandleType.Pinned);
            try
            {
                if (T0 == 0) T0 = GL.Tex(w, h, GL.RGBA8, GL.BGRA, GL.UBYTE, g.AddrOfPinnedObject(), true, false, true);
                else
                {
                    GL.glBindTexture(GL.TEX2D, T0);
                    GL.glTexSubImage2D(GL.TEX2D, 0, 0, 0, w, h, GL.BGRA, GL.UBYTE, g.AddrOfPinnedObject());
                    GL.glGenerateMipmap(GL.TEX2D);
                }
            }
            finally { g.Free(); }
            lock (ready) spare.Push(use);
            Shown++;
            Aspect = (float)w / h;
            Ready = 1;
        }

        protected override void Dispose()
        {
            stop = true;
            space.Set();
            base.Dispose();
        }
    }

    /// <summary>Media Foundation ile kod çözme (varsa donanım hızlandırmalı), NV12 olarak GPU'ya.</summary>
    class VideoMedia : Media
    {
        [DllImport("mfplat.dll")] static extern int MFStartup(int v, int f);
        [DllImport("mfplat.dll")] static extern int MFCreateAttributes(out IntPtr a, int n);
        [DllImport("mfplat.dll")] static extern int MFCreateMediaType(out IntPtr t);
        [DllImport("mfplat.dll")] static extern int MFCreateDXGIDeviceManager(out int token, out IntPtr m);
        [DllImport("mfreadwrite.dll", CharSet = CharSet.Unicode)] static extern int MFCreateSourceReaderFromURL(string url, IntPtr attr,
            out IntPtr r);
        [DllImport("d3d11.dll")] static extern int D3D11CreateDevice(IntPtr ad, int type, IntPtr sw, int flags, IntPtr fl, int n, int sdk,
            out IntPtr dev, IntPtr lvl, IntPtr ctx);

        delegate int DSetU32(IntPtr s, ref Guid k, int v);
        delegate int DSetGuid(IntPtr s, ref Guid k, ref Guid v);
        delegate int DSetUnk(IntPtr s, ref Guid k, IntPtr v);
        delegate int DGetU32(IntPtr s, ref Guid k, out int v);
        delegate int DGetU64(IntPtr s, ref Guid k, out long v);
        delegate int DGetBlob(IntPtr s, ref Guid k, byte[] b, int n, IntPtr len);
        delegate int DSel(IntPtr s, int i, bool b);
        delegate int DSetType(IntPtr s, int i, IntPtr r, IntPtr t);
        delegate int DGetType(IntPtr s, int i, out IntPtr t);
        delegate int DSeek(IntPtr s, ref Guid g, ref PV v);
        delegate int DRead(IntPtr s, int i, int f, out int act, out int flags, out long ts, out IntPtr sample);
        delegate int DOut(IntPtr s, out IntPtr b);
        delegate int DLock(IntPtr s, out IntPtr p, out int max, out int cur);
        delegate int DUnlock(IntPtr s);
        delegate int DReset(IntPtr s, IntPtr dev, int token);
        delegate int DProt(IntPtr s, bool b);
        [StructLayout(LayoutKind.Sequential)] struct PV
        {
            public short vt, a, b, c;
            public long v;
            public long pad;
        }

        class Fr
        {
            public byte[] D;
            public double T;
            public int Loop;
        }

        readonly Queue<Fr> ready = new Queue<Fr>();
        readonly Stack<Fr> pool = new Stack<Fr>();
        readonly AutoResetEvent space = new AutoResetEvent(false);
        volatile bool stop;
        int w, h, stride;
        double cropW, cropH;
        readonly string file;
        readonly SoundTrack sound;
        bool made;
        double baseTime = -1;
        int curLoop;
        Thread th;
        public bool Hardware;

        public VideoMedia(string f)
        {
            file = f;
            sound = new SoundTrack(f, Place);
            th = new Thread(Run) { IsBackground = true, Name = "video" };
            th.SetApartmentState(ApartmentState.MTA);
            th.Start();
        }

        static Guid G(string s) { return new Guid(s); }
        static Guid MajorType = G("48eba18e-f8c9-4687-bf11-0a74c9f96a8f"), SubType = G("f7e34c9a-42e8-4714-b74b-cb29d72c35e5"),
            Video = G("73646976-0000-0010-8000-00AA00389B71"), NV12 = G("3231564E-0000-0010-8000-00AA00389B71"),
            FrameSize = G("1652c33d-d6b2-4012-b834-72030849a37d"), Stride = G("644b4e48-1e02-4516-b0eb-c01ca9d49ac6"),
            Aperture = G("d7388766-18fe-48c6-a177-ee894867c8c4"), EnableHw = G("a634a91c-822b-41b9-a494-4de4643612b0"),
            EnableAdv = G("0f81da2c-b537-4672-a8b2-a681b17307a3"), D3dMan = G("ec822da2-e1e9-4b29-a0d8-563c719f5269");

        IntPtr OpenReader(bool hw, out IntPtr man, out IntPtr dev)
        {
            IntPtr attr, rd = IntPtr.Zero;
            man = dev = IntPtr.Zero;
            MFCreateAttributes(out attr, 4);
            try
            {
                var set = Com.Fn<DSetU32>(attr, 21);
                set(attr, ref EnableAdv, 1);
                if (hw)
                {
                    Com.Check(D3D11CreateDevice(IntPtr.Zero, 1, IntPtr.Zero, 0x800 | 0x20, IntPtr.Zero, 0, 7, out dev, IntPtr.Zero, IntPtr.Zero),
                        "D3D11");
                    Guid mt = G("9B7E4E00-342C-4106-A19F-4F2704F689F0");
                    IntPtr pm;
                    if (Marshal.QueryInterface(dev, ref mt, out pm) >= 0)
                    {
                        Com.Fn<DProt>(pm, 5)(pm, true);
                        Com.Rel(ref pm);
                    }
                    int tok;
                    Com.Check(MFCreateDXGIDeviceManager(out tok, out man), "DXGI");
                    Com.Check(Com.Fn<DReset>(man, 7)(man, dev, tok), "DXGI");
                    set(attr, ref EnableHw, 1);
                    Com.Fn<DSetUnk>(attr, 27)(attr, ref D3dMan, man);
                }
                Com.Check(MFCreateSourceReaderFromURL(file, attr, out rd), L.T("Video açılamadı"));
                Com.Fn<DSel>(rd, 4)(rd, -2, false);
                Com.Fn<DSel>(rd, 4)(rd, -4, true);
                IntPtr t;
                MFCreateMediaType(out t);
                var sg = Com.Fn<DSetGuid>(t, 24);
                sg(t, ref MajorType, ref Video);
                sg(t, ref SubType, ref NV12);
                int hr = Com.Fn<DSetType>(rd, 7)(rd, -4, IntPtr.Zero, t);
                Com.Rel(ref t);
                Com.Check(hr, L.T("Video biçimi desteklenmiyor"));
                ReadFormat(rd);
                return rd;
            }
            catch
            {
                Com.Rel(ref rd);
                Com.Rel(ref man);
                Com.Rel(ref dev);
                throw;
            }
            finally { Com.Rel(ref attr); }
        }

        void ReadFormat(IntPtr rd)
        {
            IntPtr t;
            Com.Check(Com.Fn<DGetType>(rd, 6)(rd, -4, out t), L.T("Video biçimi okunamadı"));
            long sz;
            Com.Fn<DGetU64>(t, 8)(t, ref FrameSize, out sz);
            w = (int)(sz >> 32);
            h = (int)(sz & 0xffffffff);
            int st;
            stride = Com.Fn<DGetU32>(t, 7)(t, ref Stride, out st) >= 0 && st > 0 ? st : w;
            var ap = new byte[16];
            cropW = w;
            cropH = h;
            if (Com.Fn<DGetBlob>(t, 15)(t, ref Aperture, ap, 16, IntPtr.Zero) >= 0)
            {
                int cw = BitConverter.ToInt32(ap, 8), ch = BitConverter.ToInt32(ap, 12);
                if (cw > 0 && ch > 0)
                {
                    cropW = cw;
                    cropH = ch;
                }
            }
            Com.Rel(ref t);
        }

        /// <summary>
        /// Çözücü bir hatayla düşerse (sürücü sıfırlandı, ağ sürücüsü koptu, dosya kilitli) bekleyip yeniden açar;
        /// o sırada son kare ekranda kalır. Ortası bozuk dosya baştan hep açılır: bu yüzden ilk kare değil, bozuk yerin
        /// geçilmesi düzelme sayılır ve o zamana dek beklemeler uzar.
        /// </summary>
        void Run()
        {
            ThreadName.Set("video");
            MFStartup(0x20070, 0);
            while (!stop)
            {
                bool any = false;
                try { Decode(ref any); }
                catch (Exception e)
                {
                    brokeAt = any ? reached : -1;
                    Error = e.Message;
                }
                loop++;
                for (int i = 0; i < RetryDelay(fails) * 10 && !stop; i++) Thread.Sleep(100);
                fails++;
            }
        }

        int fails;
        double reached, brokeAt = -1;
        /// <summary>Art arda kaç kez düştüyse ona göre saniye olarak bekleme.</summary>
        internal static int RetryDelay(int fails) { return Math.Min(60, 3 << Math.Min(fails, 5)); }
        /// <summary>Önceki hatanın yeri geçildi mi, ya da bir dakikadır sorunsuz mu oynuyor?</summary>
        internal static bool Healed(double at, double brokeAt, double seconds) { return at > brokeAt + .5 || seconds > 60; }

        int loop;

        void Decode(ref bool any)
        {
            IntPtr rd = IntPtr.Zero, man = IntPtr.Zero, dev = IntPtr.Zero;
            try
            {
                Hardware = false;
                try
                {
                    rd = OpenReader(true, out man, out dev);
                    Hardware = true;
                }
                catch (Exception) { rd = OpenReader(false, out man, out dev); }
                var read = Com.Fn<DRead>(rd, 9);
                bool softly = false;
                var open = System.Diagnostics.Stopwatch.StartNew();
                while (!stop)
                {
                    lock (ready)
                        if (ready.Count >= 4) goto wait;
                    int act, fl;
                    long ts;
                    IntPtr smp;
                    int hr = read(rd, -4, 0, out act, out fl, out ts, out smp);
                    if (hr < 0)
                    {
                        if (!any && Hardware && !softly)
                        {
                            softly = true;
                            Com.Rel(ref rd);
                            Com.Rel(ref man);
                            Com.Rel(ref dev);
                            Hardware = false;
                            rd = OpenReader(false, out man, out dev);
                            read = Com.Fn<DRead>(rd, 9);
                            continue;
                        }
                        Com.Check(hr, L.T("Video çözülemedi"));
                    }
                    if ((fl & 0x20) != 0) ReadFormat(rd);
                    if (smp != IntPtr.Zero)
                    {
                        IntPtr buf;
                        if (Com.Fn<DOut>(smp, 41)(smp, out buf) >= 0)
                        {
                            IntPtr p;
                            int max, cur;
                            if (Com.Fn<DLock>(buf, 3)(buf, out p, out max, out cur) >= 0)
                            {
                                Fr f;
                                lock (ready) f = pool.Count > 0 ? pool.Pop() : new Fr();
                                if (f.D == null || f.D.Length != cur) f.D = new byte[cur];
                                Marshal.Copy(p, f.D, 0, cur);
                                Com.Fn<DUnlock>(buf, 4)(buf);
                                f.T = ts / 1e7;
                                f.Loop = loop;
                                any = true;
                                reached = f.T;
                                if (fails > 0 && Healed(reached, brokeAt, open.Elapsed.TotalSeconds))
                                {
                                    fails = 0;
                                    Error = null;
                                }
                                lock (ready) ready.Enqueue(f);
                            }
                            Com.Rel(ref buf);
                        }
                        Com.Rel(ref smp);
                    }
                    if ((fl & 2) != 0)
                    {
                        if (!any) throw new Exception(L.T("Videoda görüntü yok"));
                        fails = 0;
                        Error = null;
                        loop++;
                        var pv = new PV { vt = 20 };
                        Guid z = Guid.Empty;
                        Com.Check(Com.Fn<DSeek>(rd, 8)(rd, ref z, ref pv), L.T("Video başa sarılamadı"));
                    }
                    continue;
                    wait: space.WaitOne(200);
                }
            }
            finally
            {
                Com.Rel(ref rd);
                Com.Rel(ref man);
                Com.Rel(ref dev);
            }
        }

        protected override void Upload(double time)
        {
            Fr use = null;
            lock (ready)
            {
                shown = Environment.TickCount;
                flowing = time > clockNow;
                clockNow = time;
                while (ready.Count > 0)
                {
                    Fr n = ready.Peek();
                    if (baseTime < 0 || n.Loop != curLoop || time - baseTime - n.T > 1.0)
                    {
                        baseTime = time - n.T;
                        curLoop = n.Loop;
                    }
                    if (n.T > time - baseTime + 0.004) break;
                    if (use != null) pool.Push(use);
                    use = ready.Dequeue();
                }
            }
            if (use == null) return;
            space.Set();
            int rows = use.D.Length * 2 / 3 / stride; // hizalanmış yükseklik (ör. 1088)
            if (rows >= 2)
            {
                var g = GCHandle.Alloc(use.D, GCHandleType.Pinned);
                IntPtr p = g.AddrOfPinnedObject();
                if (!made || vw != stride || vh != rows)
                {
                    GL.Del(ref T0);
                    GL.Del(ref T1);
                    vw = stride;
                    vh = rows;
                    made = true;
                    T0 = GL.Tex(stride, rows, GL.R8, GL.RED, GL.UBYTE, IntPtr.Zero, true, false, false);
                    T1 = GL.Tex(stride / 2, rows / 2, GL.RG8, GL.RG, GL.UBYTE, IntPtr.Zero, true, false, false);
                }
                GL.glBindTexture(GL.TEX2D, T0);
                GL.glTexSubImage2D(GL.TEX2D, 0, 0, 0, stride, rows, GL.RED, GL.UBYTE, p);
                GL.glBindTexture(GL.TEX2D, T1);
                GL.glTexSubImage2D(GL.TEX2D, 0, 0, 0, stride / 2, rows / 2, GL.RG, GL.UBYTE, p + stride * rows);
                g.Free();
                CropX = (float)(cropW / stride);
                CropY = (float)(cropH / rows);
                Aspect = (float)(cropW / cropH);
                Hd = h >= 720 ? 1 : 0;
                Ready = 1;
            }
            lock (ready) pool.Push(use);
        }
        int vw, vh;

        // Sesin izlediği saat: son çizilen kare hangi andaydı ve video hâlâ akıyor mu.
        int shown;
        double clockNow = -1;
        bool flowing;
        bool Place(out double pos)
        {
            lock (ready)
            {
                int age = unchecked(Environment.TickCount - shown);
                pos = Math.Max(0, clockNow - baseTime + Math.Min(age, 100) / 1000.0 * Speed);
                return flowing && baseTime >= 0 && Ready > 0 && age < 400;
            }
        }

        double heard = -1;
        /// <summary>Masaüstünde akarken her karede çağrılır. 0 sessiz; ses kanalı ilk açıldığında kurulur.</summary>
        public void Sound(float volume, double now)
        {
            heard = now;
            sound.Set(volume, Speed);
        }

        /// <summary>
        /// Masaüstünde artık akmayan (duraklatılmış, kilitli, başka sahneye geçilmiş) videoların sesini keser. Galerideki küçük resim aynı
        /// çözücüyü ilerlettiği için video durmuş sayılmaz; ses bu yüzden ayrıca izlenir.
        /// </summary>
        public static void Hush(double now)
        {
            foreach (Media m in All)
            {
                var v = m as VideoMedia;
                if (v == null || v.heard < 0 || now - v.heard < .5) continue;
                v.heard = -1;
                v.sound.Set(0, v.Speed);
            }
        }

        internal SoundTrack Track { get { return sound; } }

        protected override void Dispose()
        {
            stop = true;
            sound.Stop();
            space.Set();
            base.Dispose();
        }
    }
}
