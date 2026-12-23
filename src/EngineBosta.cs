using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

namespace WpMotor
{
    /// <summary>
    /// Bilgisayar boştayken sahneyi pencerelerin üstünde gösterme. Windows'un ekran koruyucu ve kilit ayarlarına dokunmaz, ekranın
    /// kapanmasını ve oturumun kilitlenmesini geciktirmez; kendisi de oturumu kilitlemez.
    /// </summary>
    public partial class Engine
    {
        public static readonly int[] IdleTimes = { 0, 2, 5, 10, 15, 30, 60 };

        [StructLayout(LayoutKind.Sequential)] struct LastInput { public uint Size, Tick; }
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LastInput i);
        [DllImport("powrprof.dll")] static extern uint CallNtPowerInformation(int level, IntPtr a, int an, out uint state, int n);
        [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int state);
        [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint what, uint a, out int on, uint b);

        /// <summary>Son girdinin zamanı (TickCount). Testlerde değiştirilir.</summary>
        internal Func<uint> InputTick = delegate
        {
            var i = new LastInput { Size = 8 };
            return GetLastInputInfo(ref i) ? i.Tick : (uint)Environment.TickCount;
        };

        /// <summary>Film, sunum, tam ekran oyun ya da Windows'un kendi ekran koruyucusu varken araya girilmez.</summary>
        internal Func<bool> Occupied = delegate
        {
            uint need;
            int state, running;
            if (CallNtPowerInformation(16, IntPtr.Zero, 0, out need, 4) == 0 && (need & 2) != 0) return true; // ES_DISPLAY_REQUIRED
            if (SHQueryUserNotificationState(out state) == 0 && state >= 2 && state <= 4) return true;
            return SystemParametersInfo(0x72, 0, out running, 0) && running != 0;
        };

        /// <summary>Testler gerçek ekranları örtmesin diye kendi alanlarını verir.</summary>
        internal Func<List<MonitorInfo>> IdleScreens;

        readonly List<Target> idle = new List<Target>();
        volatile bool idleOn, idleAsked, idleEnd;
        uint idleFrom;
        bool idleHand; // "Şimdi göster" ile açıldı
        double idleAt;
        public bool IdleOn { get { return idleOn; } }
        public void TryIdle() { idleAsked = true; }
        public void EndIdle() { idleEnd = true; }

        /// <summary>Boşta geçen süre yeterli mi? Sayaç 49 günde bir başa sarar.</summary>
        internal static bool IdleLong(uint tick, uint last, int minutes)
        {
            return minutes > 0 && unchecked(tick - last) >= (uint)minutes * 60000 && unchecked(tick - last) < int.MaxValue;
        }

        /// <summary>Her karede çağrılır; başlatma koşulları saniyede bir, bitiş hemen denetlenir.</summary>
        void SyncIdle(bool resting)
        {
            bool blocked = resting || GameOpen;
            if (idleOn)
            {
                // Düğmeyle açılınca elin fareden çekilmesi beklenir; kendiliğinden açılınca ilk girdi kapatır.
                if (idleHand && now - idleAt < 1) idleFrom = InputTick();
                if (idleEnd || blocked || InputTick() != idleFrom) StopIdle();
                return;
            }
            idleEnd = false;
            if (now < idleAt + 1) return;
            idleAt = now;
            uint last = InputTick();
            bool ask = idleAsked;
            idleAsked = false;
            if (blocked || !ask && (!IdleLong((uint)Environment.TickCount, last, set.IdleMin) || Occupied())) return;
            foreach (MonitorInfo m in IdleScreens == null ? MonitorInfo.All() : IdleScreens())
            {
                IntPtr h = host.CreateTop(m.R), dc = h == IntPtr.Zero ? h : Win.GetDC(h);
                if (h == IntPtr.Zero) continue;
                if (!GL.PrepareDc(dc))
                {
                    host.Destroy(h);
                    continue;
                }
                idle.Add(new Target { M = m, Hwnd = h, Dc = dc });
            }
            idleFrom = last;
            idleHand = ask;
            idleOn = idle.Count > 0;
        }

        void StopIdle()
        {
            idleOn = false;
            if (idle.Count > 0) GL.Use(baseDc, rc); // geçerli bağlam, birazdan yok olacak pencerede kalmasın
            foreach (Target t in idle)
            {
                host.Destroy(t.Hwnd); // önce pencere gider; masaüstü beklemez
                if (t.Inst != null) t.Inst.Dispose();
            }
            idle.Clear();
            idleAt = now;
        }

        /// <summary>Widget'lar çizilmez: notlar ve işler, başında kimse yokken ekranda durmasın.</summary>
        void DrawIdle(Target t, double dt)
        {
            SceneDef d = Find(set.SceneFor(set.SameOnAll ? "*" : t.M.Id)) ?? scenes.FirstOrDefault();
            SceneProgram p = d == null ? null : Program(d);
            if (p == null || p.Error != null) return;
            if (t.Inst == null || t.Inst.P != p || t.Inst.Time > 5400 && d.FileKind != "video")
            {
                if (t.Inst != null) t.Inst.Dispose();
                t.Inst = new SceneInst(p);
            }
            SyncMedia(t.Inst, true, true);
            FrameInput f = BaseInput();
            GL.Use(t.Dc, rc);
            Target desk = targets.Find(delegate(Target q) { return q.M.Id == t.M.Id; });
            float scale = d.FileKind == "video" ? 1 : desk != null ? desk.Scale : set.Quality == 3 ? 1 : .8f;
            t.Inst.Render(Math.Max(64, (int)(t.M.R.W * scale)), Math.Max(36, (int)(t.M.R.H * scale)), dt, ref f, Values(d.Id));
            Composite(0, t.Inst, null, 1, t.M.R.W, t.M.R.H, false);
            GL.SwapBuffers(t.Dc);
            if (t.Shown) return;
            t.Shown = true;
            host.Reveal(t.Hwnd);
        }

        // ---- vurgu rengini sahneden alma ----
        const int TintW = 32, TintH = 18;
        static volatile string sceneAccent;
        /// <summary>Ana ekrandaki sahneden çıkan renk (#RRGGBB); daha hesaplanmadıysa null.</summary>
        public static string SceneAccent { get { return sceneAccent; } }
        uint tintFbo, tintTex;
        double tintAt = -9;
        string tintScene;

        void SyncTint()
        {
            Target t = set.AccentScene ? targets.Find(delegate(Target q) { return q.M.Primary; }) ?? targets.FirstOrDefault() : null;
            if (t == null || t.Inst == null || t.Inst.Output == 0 || t.Old != null) return;
            string id = t.Inst.P.Def.Id;
            if (now - tintAt < (id == tintScene ? 20 : 1)) return;
            bool changed = id != tintScene;
            tintAt = now;
            tintScene = id;
            GL.Use(baseDc, rc);
            if (tintTex == 0)
            {
                tintTex = GL.Tex(TintW, TintH, GL.RGBA8, GL.RGBA, GL.UBYTE, IntPtr.Zero, true, false, false);
                GL.glGenFramebuffers(1, out tintFbo);
                GL.glBindFramebuffer(GL.FB, tintFbo);
                GL.glFramebufferTexture2D(GL.FB, 0x8CE0, GL.TEX2D, tintTex, 0);
            }
            Composite(tintFbo, t.Inst, null, 1, TintW, TintH, true);
            var px = new byte[TintW * TintH * 4];
            GCHandle g = GCHandle.Alloc(px, GCHandleType.Pinned);
            try { GL.glReadPixels(0, 0, TintW, TintH, GL.BGRA, GL.UBYTE, g.AddrOfPinnedObject()); }
            finally { g.Free(); }
            string hex = Vivid(px), old = sceneAccent;
            if (hex == null || !changed && old != null && Near(hex, old)) return; // küçük oynamada widget'lar boşuna çizilmesin
            sceneAccent = hex;
            Widgets.Touch();
        }

        static bool Near(string a, string b)
        {
            int x = Convert.ToInt32(a.Substring(1), 16), y = Convert.ToInt32(b.Substring(1), 16), d = 0;
            for (int s = 0; s <= 16; s += 8) d = Math.Max(d, Math.Abs((x >> s & 255) - (y >> s & 255)));
            return d < 40;
        }

        /// <summary>BGRA piksellerin en belirgin canlı rengi, okunur bir parlaklığa getirilmiş olarak. Resim renksizse null.</summary>
        internal static string Vivid(byte[] px)
        {
            var sum = new double[24];
            var sat = new double[24];
            var x = new double[24];
            var y = new double[24];
            for (int i = 0; i + 3 < px.Length; i += 4)
            {
                double b = px[i] / 255.0, g = px[i + 1] / 255.0, r = px[i + 2] / 255.0;
                double hi = Math.Max(r, Math.Max(g, b)), c = hi - Math.Min(r, Math.Min(g, b));
                if (c < .08) continue;
                double hue = hi == r ? (g - b) / c : hi == g ? 2 + (b - r) / c : 4 + (r - g) / c, a = hue * Math.PI / 3, w = c * c;
                int k = (int)Math.Floor((hue + 6) % 6 * 4) % 24;
                sum[k] += w;
                sat[k] += w * c / hi;
                x[k] += w * Math.Cos(a);
                y[k] += w * Math.Sin(a);
            }
            int best = -1;
            double top = 0;
            for (int k = 0; k < 24; k++)
            {
                double s = sum[k] + .5 * (sum[(k + 1) % 24] + sum[(k + 23) % 24]);
                if (sum[k] > 0 && s > top)
                {
                    top = s;
                    best = k;
                }
            }
            if (best < 0 || top < px.Length / 4 * .0015) return null;
            double h = Math.Atan2(y[best], x[best]) * 3 / Math.PI, S = Math.Max(.5, Math.Min(.85, sat[best] / sum[best]));
            Func<double, int> ch = delegate(double n)
            {
                double k = ((n + h) % 6 + 6) % 6;
                return (int)Math.Round(255 * (1 - S * Math.Max(0, Math.Min(1, Math.Min(k, 4 - k)))));
            };
            return "#" + ch(5).ToString("X2") + ch(3).ToString("X2") + ch(1).ToString("X2");
        }
    }
}
