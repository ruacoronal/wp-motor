using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace WpMotor
{
    /// <summary>Hoparlöre giden sesi (WASAPI loopback) dinler, 64 logaritmik banda ayırır. Mikrofon kullanılmaz.</summary>
    class AudioTap
    {
        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IEnumerator
        {
            [PreserveSig] int EnumAudioEndpoints(int f, int m, out IntPtr c);
            [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IDevice d);
        }

        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IDevice
        {
            [PreserveSig] int Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o);
            [PreserveSig] int OpenPropertyStore(int a, out IntPtr s);
            [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
        }

        [ComImport, Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IClient
        {
            [PreserveSig] int Initialize(int mode, int flags, long dur, long per, IntPtr fmt, IntPtr sess);
            [PreserveSig] int GetBufferSize(out int n);
            [PreserveSig] int GetStreamLatency(out long l);
            [PreserveSig] int GetCurrentPadding(out int n);
            [PreserveSig] int IsFormatSupported(int m, IntPtr f, out IntPtr c);
            [PreserveSig] int GetMixFormat(out IntPtr f);
            [PreserveSig] int GetDevicePeriod(out long a, out long b);
            [PreserveSig] int Start();
            [PreserveSig] int Stop();
            [PreserveSig] int Reset();
            [PreserveSig] int SetEventHandle(IntPtr h);
            [PreserveSig] int GetService(ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o);
        }

        [ComImport, Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ICapture
        {
            [PreserveSig] int GetBuffer(out IntPtr d, out int n, out int flags, IntPtr a, IntPtr b);
            [PreserveSig] int ReleaseBuffer(int n);
            [PreserveSig] int GetNextPacketSize(out int n);
        }

        public const int Bands = 64;
        const int N = 2048;
        readonly float[] ring = new float[N];
        int pos, still; // still: son duyulan örnekten bu yana gelen sessiz örnek
        readonly float[] smooth = new float[Bands];
        float peak = 0.05f;
        volatile bool want;
        Thread th;
        volatile float[] pub = new float[Bands];
        public float Bass, Mid, Treble, Level;
        public string Error;

        public float[] Spectrum { get { return pub; } }
        public bool On { get { return want; } }
        public void Enable(bool on)
        {
            if (on == want) return;
            want = on;
            if (on && (th == null || !th.IsAlive))
            {
                th = new Thread(Run) { IsBackground = true, Name = "ses" };
                th.SetApartmentState(ApartmentState.MTA);
                th.Start();
            }
        }

        void Run()
        {
            ThreadName.Set("ses");
            while (want)
            {
                try
                {
                    Capture();
                    Error = null;
                }
                catch (Exception e) { Error = e.Message; }
                still = N; // dinlenemiyor: çubuklar söner
                for (int i = 0; i < 20 && want; i++)
                {
                    Thread.Sleep(50);
                    Analyze(0.05f);
                }
            }
        }

        void Capture()
        {
            var en = (IEnumerator)Com.Create(Com.AudioDevices);
            IDevice dev;
            Com.Check(en.GetDefaultAudioEndpoint(0, 0, out dev), L.T("Ses aygıtı yok"));
            string id;
            dev.GetId(out id);
            Guid ic = typeof(IClient).GUID, cc = typeof(ICapture).GUID;
            object o;
            Com.Check(dev.Activate(ref ic, 23, IntPtr.Zero, out o), L.T("Ses açılamadı"));
            var cl = (IClient)o;
            IntPtr fmt;
            cl.GetMixFormat(out fmt);
            int ch = Marshal.ReadInt16(fmt, 2), rate = Marshal.ReadInt32(fmt, 4), bits = Marshal.ReadInt16(fmt, 14);
            int hr = cl.Initialize(0, 0x20000, 1000000, 0, fmt, IntPtr.Zero);
            Marshal.FreeCoTaskMem(fmt);
            Com.Check(hr, L.T("Ses dinlenemedi"));
            Com.Check(cl.GetService(ref cc, out o), L.T("Ses dinlenemedi"));
            var cap = (ICapture)o;
            cl.Start();
            this.rate = rate;
            float[] tmp = new float[0];
            var sw = System.Diagnostics.Stopwatch.StartNew();
            double last = 0, look = 1.5;
            try
            {
                while (want)
                {
                    int n;
                    Com.Check(cap.GetNextPacketSize(out n), L.T("Ses aygıtı değişti"));
                    bool got = n > 0;
                    while (n > 0)
                    {
                        IntPtr d;
                        int fr, fl;
                        Com.Check(cap.GetBuffer(out d, out fr, out fl, IntPtr.Zero, IntPtr.Zero), L.T("Ses okunamadı"));
                        if (bits == 32)
                        {
                            if (tmp.Length < fr * ch) tmp = new float[fr * ch];
                            bool silent = (fl & 2) != 0;
                            if (!silent) Marshal.Copy(d, tmp, 0, fr * ch);
                            for (int i = 0; i < fr; i++)
                            {
                                float s = 0;
                                if (!silent)
                                    for (int c = 0; c < ch; c++) s += tmp[i * ch + c];
                                Push(s / Math.Min(ch, 2));
                            }
                        }
                        cap.ReleaseBuffer(fr);
                        cap.GetNextPacketSize(out n);
                    }
                    double at = sw.Elapsed.TotalSeconds, dt = Math.Min(.1, at - last);
                    last = at;
                    if (!got)
                        for (int i = (int)(rate * dt); i > 0; i--) Push(0); // ses yokken paket gelmez
                    Analyze((float)dt);
                    Thread.Sleep(Silent ? 50 : 20); // aygıtın tamponu 100 ms tutar
                    if (at > look)
                    {
                        look = at + 1.5;
                        IDevice cur;
                        string id2;
                        if (en.GetDefaultAudioEndpoint(0, 0, out cur) >= 0)
                        {
                            cur.GetId(out id2);
                            if (id2 != id) return;
                        }
                    }
                }
            }
            finally
            {
                cl.Stop();
                Marshal.FinalReleaseComObject(cap);
                Marshal.FinalReleaseComObject(cl);
            }
        }

        int rate = 48000;
        readonly double[] re = new double[N], im = new double[N];
        static readonly double[] window = Table(N, delegate(int i) { return 0.5 - 0.5 * Math.Cos(2 * Math.PI * i / N); });
        static readonly double[] edges = Table(Bands + 1, delegate(int b) { return 35 * Math.Pow(14000.0 / 35, b / (double)Bands); }); // Hz
        static double[] Table(int n, Func<int, double> f)
        {
            var t = new double[n];
            for (int i = 0; i < n; i++) t[i] = f(i);
            return t;
        }

        void Push(float s)
        {
            ring[pos] = s;
            pos = (pos + 1) & (N - 1);
            still = s != 0 ? 0 : Math.Min(N, still + 1);
        }

        /// <summary>Halkada hiç ses kalmadı.</summary>
        bool Silent { get { return still >= N; } }

        void Analyze(float dt)
        {
            if (Silent && Level < 1e-4f)
            {
                peak = Math.Max(0.02f, peak * (float)Math.Exp(-dt / 6));
                if (Level != 0)
                {
                    Array.Clear(smooth, 0, Bands);
                    pub = new float[Bands];
                    Bass = Mid = Treble = Level = 0;
                }
                return;
            }
            float mx = 0;
            var raw = new float[Bands];
            if (!Silent)
            {
                for (int i = 0; i < N; i++)
                {
                    re[i] = ring[(pos + i) & (N - 1)] * window[i];
                    im[i] = 0;
                }
                Fft(re, im);
            }
            for (int b = 0; b < Bands && !Silent; b++)
            {
                double f0 = edges[b], f1 = edges[b + 1];
                double k0 = f0 * N / rate, k1 = Math.Max(f1 * N / rate, k0 + 1);
                double m = 0;
                for (int k = Math.Max(1, (int)k0); k <= (int)k1 && k < N / 2; k++)
                    m = Math.Max(m, Math.Sqrt(re[k] * re[k] + im[k] * im[k]) / N * 4);
                raw[b] = (float)(m * (0.6 + 2.2 * b / Bands));
                mx = Math.Max(mx, raw[b]);
            }
            peak = Math.Max(0.02f, Math.Max(mx, peak * (float)Math.Exp(-dt / 6))); // otomatik kazanç
            var o = new float[Bands];
            float bs = 0, md = 0, tr = 0;
            for (int b = 0; b < Bands; b++)
            {
                float v = (float)Math.Pow(raw[b] / peak, 0.65);
                if (raw[b] < 0.0004f) v = 0;
                float k = v > smooth[b] ? 1 - (float)Math.Exp(-dt / 0.022) : 1 - (float)Math.Exp(-dt / 0.19);
                smooth[b] += (v - smooth[b]) * k;
                o[b] = smooth[b];
                if (b < 16) bs += o[b] / 16;
                else if (b < 42) md += o[b] / 26;
                else tr += o[b] / 22;
            }
            pub = o;
            Bass = bs;
            Mid = md;
            Treble = tr;
            Level = (bs * 1.4f + md + tr * .6f) / 3;
        }

        static void Fft(double[] r, double[] m)
        {
            int n = r.Length;
            for (int i = 1, j = 0; i < n; i++)
            {
                int bit = n >> 1;
                for (; (j & bit) != 0; bit >>= 1) j ^= bit;
                j ^= bit;
                if (i < j)
                {
                    double t = r[i];
                    r[i] = r[j];
                    r[j] = t;
                    t = m[i];
                    m[i] = m[j];
                    m[j] = t;
                }
            }
            for (int len = 2; len <= n; len <<= 1)
            {
                double a = -2 * Math.PI / len, wr = Math.Cos(a), wi = Math.Sin(a);
                for (int i = 0; i < n; i += len)
                {
                    double cr = 1, ci = 0;
                    for (int k = 0; k < len / 2; k++)
                    {
                        int p = i + k, q = p + len / 2;
                        double tr = r[q] * cr - m[q] * ci, ti = r[q] * ci + m[q] * cr;
                        r[q] = r[p] - tr;
                        m[q] = m[p] - ti;
                        r[p] += tr;
                        m[p] += ti;
                        double nc = cr * wr - ci * wi;
                        ci = cr * wi + ci * wr;
                        cr = nc;
                    }
                }
            }
        }
    }
}
