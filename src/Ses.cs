using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace WpMotor
{
    /// <summary>
    /// Videonun ses kanalı. Sesi ayrı bir okuyucuyla çözer ve varsayılan aygıta yollar; görüntünün saatine uyar, sapınca ya da
    /// video başa sarınca doğru yere atlar. Ses kapalıyken ne aygıt ne okuyucu açılır.
    /// </summary>
    class SoundTrack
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
            [PreserveSig] int Initialize(int mode, uint flags, long dur, long per, IntPtr fmt, IntPtr sess);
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

        [ComImport, Guid("F294ACFC-3146-4483-A7BF-ADDCA7C260E2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IRender
        {
            [PreserveSig] int GetBuffer(int frames, out IntPtr d);
            [PreserveSig] int ReleaseBuffer(int frames, int flags);
        }

        /// <summary>Görüntünün o anki yeri. False: video akmıyor.</summary>
        public delegate bool Clock(out double pos);

        const int Out = 2;
        readonly string file;
        readonly Clock clock;
        volatile bool stop, none;
        volatile float volume, speed = 1;
        Thread th;

        /// <summary>Denemeler ve testler için: aygıt açık ve örnek yazılıyor mu, çözülen sesin tepe değeri, görüntüden sapma (saniye).</summary>
        public volatile bool Playing;
        public volatile float Peak, Drift;
        public volatile string Error;
        public float Volume { get { return volume; } }
        /// <summary>Dosyada çalınabilecek ses yok.</summary>
        public bool None { get { return none; } }

        public SoundTrack(string f, Clock c)
        {
            file = f;
            clock = c;
        }

        public void Set(float vol, float rate)
        {
            volume = vol;
            speed = rate;
            if (vol <= 0 || th != null || none) return;
            th = new Thread(Run) { IsBackground = true, Name = "video sesi" };
            th.SetApartmentState(ApartmentState.MTA);
            th.Start();
        }

        public void Stop() { stop = true; }

        void Run()
        {
            ThreadName.Set("video sesi");
            int bad = 0;
            while (!stop && !none)
            {
                double pos;
                if (volume <= 0 || !clock(out pos))
                {
                    Thread.Sleep(100);
                    continue;
                }
                try
                {
                    Play();
                    bad = 0;
                    Error = null;
                }
                catch (Exception e)
                {
                    // Aygıt çıkarılmış olabilir; görüntü bundan etkilenmez.
                    Error = e.Message;
                    Log.Write("video sesi", e);
                    bad++;
                    for (int i = 0; i < Music.Backoff(bad) * 10 && !stop; i++) Thread.Sleep(100);
                }
                Playing = false;
            }
        }

        /// <summary>Ses susturulana, hız değişene ya da aygıt gidene dek çalar.</summary>
        void Play()
        {
            using (var src = new SoundReader(file))
            {
                none = !src.Found;
                if (none) return;
                var en = (IEnumerator)Com.Create(Com.AudioDevices);
                IDevice dev;
                Com.Check(en.GetDefaultAudioEndpoint(0, 1, out dev), L.T("Ses aygıtı yok"));
                string id;
                dev.GetId(out id);
                Guid ic = typeof(IClient).GUID, rc = typeof(IRender).GUID;
                object o;
                Com.Check(dev.Activate(ref ic, 23, IntPtr.Zero, out o), L.T("Ses açılamadı"));
                var cl = (IClient)o;
                IRender render = null;
                float rate = speed;
                try
                {
                    int hz = (int)Math.Round(src.Rate * rate), size;
                    Open(cl, hz);
                    Com.Check(cl.GetBufferSize(out size), L.T("Ses açılamadı"));
                    Com.Check(cl.GetService(ref rc, out o), L.T("Ses açılamadı"));
                    render = (IRender)o;
                    Feed(src, cl, render, size, rate, hz, en, id);
                }
                finally
                {
                    cl.Stop();
                    if (render != null) Marshal.FinalReleaseComObject(render);
                    Marshal.FinalReleaseComObject(cl);
                }
            }
        }

        /// <summary>WAVEFORMATEX: 32 bit kayan nokta, iki kanal. Örnekleme hızını Windows çevirir; video hızı da buradan uygulanır.</summary>
        static void Open(IClient cl, int hz)
        {
            IntPtr fmt = Marshal.AllocHGlobal(18);
            try
            {
                Marshal.WriteInt16(fmt, 0, 3);
                Marshal.WriteInt16(fmt, 2, Out);
                Marshal.WriteInt32(fmt, 4, hz);
                Marshal.WriteInt32(fmt, 8, hz * Out * 4);
                Marshal.WriteInt16(fmt, 12, Out * 4);
                Marshal.WriteInt16(fmt, 14, 32);
                Marshal.WriteInt16(fmt, 16, 0);
                Com.Check(cl.Initialize(0, 0x88000000, 2500000, 0, fmt, IntPtr.Zero), L.T("Ses açılamadı"));
            }
            finally { Marshal.FreeHGlobal(fmt); }
        }

        void Feed(SoundReader src, IClient cl, IRender render, int size, float rate, int hz, IEnumerator en, string id)
        {
            float gain = 0;
            double end = double.MaxValue; // sesin bittiği yer; görüntüden kısa olabilir
            float[] px = new float[0];
            bool on = false, seek = true;
            int quiet = 0, tick = 0;
            while (!stop && speed == rate)
            {
                double pos;
                bool run = clock(out pos);
                float want = run ? volume : 0;
                if (want <= 0 && gain <= .001f || !run && !on)
                {
                    if (on)
                    {
                        cl.Stop();
                        cl.Reset();
                        on = false;
                    }
                    seek = true;
                    Playing = false;
                    if (++quiet > 100) return; // on saniye sessizlik: aygıtı ve okuyucuyu bırak
                    Thread.Sleep(100);
                    continue;
                }
                quiet = 0;
                int pad;
                Com.Check(cl.GetCurrentPadding(out pad), L.T("Ses aygıtı değişti"));
                double heard = src.At - pad / (double)hz * rate;
                Drift = (float)(heard - pos);
                if (src.Ended) end = Math.Min(end, src.At);
                bool over = pos >= end - .05; // video başa dönene dek sus; boşuna sarılmaz
                if (over && seek)
                {
                    Thread.Sleep(50);
                    continue;
                }
                if (run && !over && (seek || Math.Abs(heard - pos) > .12))
                {
                    if (on) cl.Stop();
                    cl.Reset();
                    on = false;
                    src.Seek(pos + .02);
                    seek = false;
                    pad = 0;
                }
                int n = size - pad > hz / 50 ? src.Read(ref px, size - pad) : 0;
                if (n > 0)
                {
                    IntPtr d;
                    Com.Check(render.GetBuffer(n, out d), L.T("Ses aygıtı değişti"));
                    float top = 0;
                    for (int i = 0; i < n; i++)
                    {
                        gain += Math.Max(-.0006f, Math.Min(.0006f, want - gain)); // açılıp kapanırken çıtlamasın
                        for (int c = 0; c < Out; c++)
                        {
                            top = Math.Max(top, Math.Abs(px[i * Out + c]));
                            px[i * Out + c] *= gain;
                        }
                    }
                    Peak = top;
                    Marshal.Copy(px, 0, d, n * Out);
                    render.ReleaseBuffer(n, 0);
                    if (!on) Com.Check(cl.Start(), L.T("Ses açılamadı"));
                    on = Playing = true;
                }
                else if (src.Ended && pad == 0) gain = 0; // ses görüntüden kısa: video başa dönene dek sus
                if (++tick % 50 == 0)
                {
                    IDevice cur;
                    string now;
                    if (en.GetDefaultAudioEndpoint(0, 1, out cur) >= 0 && cur.GetId(out now) >= 0 && now != id) return; // kulaklık takıldı
                }
                Thread.Sleep(20);
            }
        }
    }

    /// <summary>Dosyanın ilk ses kanalını iki kanallı kayan nokta örneklere çözer.</summary>
    class SoundReader : IDisposable
    {
        [DllImport("mfplat.dll")] static extern int MFStartup(int v, int f);
        [DllImport("mfplat.dll")] static extern int MFCreateMediaType(out IntPtr t);
        [DllImport("mfreadwrite.dll", CharSet = CharSet.Unicode)] static extern int MFCreateSourceReaderFromURL(string url, IntPtr attr,
            out IntPtr r);
        delegate int DSetGuid(IntPtr s, ref Guid k, ref Guid v);
        delegate int DGetU32(IntPtr s, ref Guid k, out int v);
        delegate int DSel(IntPtr s, int i, bool b);
        delegate int DSetType(IntPtr s, int i, IntPtr r, IntPtr t);
        delegate int DGetType(IntPtr s, int i, out IntPtr t);
        delegate int DSeek(IntPtr s, ref Guid g, ref PV v);
        delegate int DRead(IntPtr s, int i, int f, out int act, out int flags, out long ts, out IntPtr sample);
        delegate int DOut(IntPtr s, out IntPtr b);
        delegate int DLock(IntPtr s, out IntPtr p, out int max, out int cur);
        delegate int DUnlock(IntPtr s);
        [StructLayout(LayoutKind.Sequential)]
        struct PV
        {
            public short vt, a, b, c;
            public long v;
            public long pad;
        }

        static Guid Major = new Guid("48eba18e-f8c9-4687-bf11-0a74c9f96a8f"), Sub = new Guid("f7e34c9a-42e8-4714-b74b-cb29d72c35e5"),
            Audio = new Guid("73647561-0000-0010-8000-00AA00389B71"), Float = new Guid("00000003-0000-0010-8000-00AA00389B71"),
            Channels = new Guid("37e48bf5-645e-4c5b-89de-ada9e29b696a"), PerSec = new Guid("5faeeae7-0290-4c31-9e8a-c534f68d9dba");
        const int First = -3; // MF_SOURCE_READER_FIRST_AUDIO_STREAM

        IntPtr rd;
        int ch;
        float[] raw = new float[0], mixed = new float[0];
        int have, used;
        double from;
        public int Rate;
        public bool Found, Ended;
        /// <summary>Sıradaki örneğin dosyadaki yeri (saniye).</summary>
        public double At;

        public SoundReader(string file)
        {
            MFStartup(0x20070, 0);
            Com.Check(MFCreateSourceReaderFromURL(file, IntPtr.Zero, out rd), L.T("Ses okunamadı"));
            Com.Fn<DSel>(rd, 4)(rd, -2, false);
            try { Found = Choose(); }
            catch (Exception)
            {
                Dispose(); // kurucu hata fırlatırsa using bu nesneyi hiç görmez
                throw;
            }
        }

        /// <summary>Dosyadaki ilk sesi seçer; ses ya da çözücüsü yoksa false.</summary>
        bool Choose()
        {
            if (Com.Fn<DSel>(rd, 4)(rd, First, true) < 0) return false;
            IntPtr t;
            MFCreateMediaType(out t);
            var sg = Com.Fn<DSetGuid>(t, 24);
            sg(t, ref Major, ref Audio);
            sg(t, ref Sub, ref Float);
            int hr = Com.Fn<DSetType>(rd, 7)(rd, First, IntPtr.Zero, t);
            Com.Rel(ref t);
            if (hr < 0) return false;
            Format();
            return true;
        }

        void Format()
        {
            IntPtr t;
            Com.Check(Com.Fn<DGetType>(rd, 6)(rd, First, out t), L.T("Ses okunamadı"));
            Com.Fn<DGetU32>(t, 7)(t, ref Channels, out ch);
            Com.Fn<DGetU32>(t, 7)(t, ref PerSec, out Rate);
            Com.Rel(ref t);
            if (ch < 1 || Rate < 8000) throw new Exception(L.T("Ses okunamadı"));
        }

        public void Seek(double pos)
        {
            var v = new PV { vt = 20, v = Math.Max(0, (long)(pos * 1e7)) };
            Guid z = Guid.Empty;
            have = used = 0;
            Ended = Com.Fn<DSeek>(rd, 8)(rd, ref z, ref v) < 0; // sesin sonundan ötesi istendi: sessizlik
            from = At = pos;
        }

        /// <summary>En çok istenen kadar kare verir; dosya bittiyse 0.</summary>
        public int Read(ref float[] to, int frames)
        {
            if (to.Length < frames * 2) to = new float[frames * 2];
            int n = 0;
            while (n < frames && (used < have || Next()))
            {
                int k = Math.Min(frames - n, have - used);
                Array.Copy(mixed, used * 2, to, n * 2, k * 2);
                used += k;
                n += k;
            }
            At += n / (double)Rate;
            return n;
        }

        bool Next()
        {
            while (!Ended)
            {
                int act, fl;
                long ts;
                IntPtr smp, buf;
                Com.Check(Com.Fn<DRead>(rd, 9)(rd, First, 0, out act, out fl, out ts, out smp), L.T("Ses okunamadı"));
                if ((fl & 0x20) != 0) Format();
                if ((fl & 2) != 0) Ended = true;
                if (smp == IntPtr.Zero) continue;
                have = used = 0;
                if (Com.Fn<DOut>(smp, 41)(smp, out buf) >= 0)
                {
                    IntPtr p;
                    int max, cur;
                    if (Com.Fn<DLock>(buf, 3)(buf, out p, out max, out cur) >= 0)
                    {
                        int len = cur / 4;
                        if (raw.Length < len) raw = new float[len];
                        Marshal.Copy(p, raw, 0, len);
                        Com.Fn<DUnlock>(buf, 4)(buf);
                        have = len / ch;
                        if (mixed.Length < have * 2) mixed = new float[have * 2];
                        Mix(raw, ch, have, mixed);
                    }
                    Com.Rel(ref buf);
                }
                Com.Rel(ref smp);
                // Sarma, istenen yerden biraz önceye düşebilir; o parça atlanır.
                double t = ts / 1e7;
                if (t < from) used = Math.Min(have, (int)((from - t) * Rate));
                if (used < have) return true;
            }
            return false;
        }

        /// <summary>Tek kanal ikiye çoğaltılır; çok kanallı seste orta ve arka kanallar iki yana karıştırılır.</summary>
        internal static void Mix(float[] s, int ch, int frames, float[] d)
        {
            for (int i = 0; i < frames; i++)
            {
                float l = s[i * ch], r = ch > 1 ? s[i * ch + 1] : l;
                if (ch > 2)
                {
                    float mid = s[i * ch + 2] * .7f;
                    l += mid;
                    r += mid;
                    for (int c = 4; c < ch; c++) // 3: bas kanalı, atlanır
                        if ((c & 1) == 0) l += s[i * ch + c] * .5f;
                    else r += s[i * ch + c] * .5f;
                    l = Math.Max(-1, Math.Min(1, l * .7f));
                    r = Math.Max(-1, Math.Min(1, r * .7f));
                }
                d[i * 2] = l;
                d[i * 2 + 1] = r;
            }
        }

        public void Dispose() { Com.Rel(ref rd); }
    }
}
