using System;
using System.Collections.Concurrent;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;

namespace WpMotor
{
    /// <summary>Sahnenin o anki görüntüsünü resim dosyasına yazar. Widget'lar ve oyun düğmesi girmez.</summary>
    public partial class Engine
    {
        class Still
        {
            public string Id, File;
            public Action<string> Done;
            public SceneInst Full; // ekranda olmayan, geçmişe dayanan sahne: kareler arasında ısınır
            public int W, H, Steps;
        }

        readonly ConcurrentQueue<Still> pictures = new ConcurrentQueue<Still>();

        Still still; // yazılmakta olan
        volatile bool drawing;

        /// <summary>
        /// Resmi ekranın tam çözünürlüğünde kaydeder; geçmişe dayanan sahne ekrandaysa çizildiği boyda, büyütülmeden. Done çizim iş parçacığında çağrılır; değeri hata metni ya da null.
        /// </summary>
        public void SavePicture(string id, string file, Action<string> done)
        {
            if (!drawing) // güvenli mod ya da hatadan sonra bekleme: sırayı kimse okumaz
                {
                    done(L.T("Bu sahne şu an çizilmiyor."));
                    return;
                }
            pictures.Enqueue(new Still { Id = id, File = file, Done = done });
            Nudge();
        }

        void RefusePictures()
        {
            drawing = false;
            Still p = still;
            still = null; // tamponları bağlamla, dosyası Media.ReleaseAll ile gider
            if (p != null) p.Done(L.T("Bu sahne şu an çizilmiyor."));
            while (pictures.TryDequeue(out p)) p.Done(L.T("Bu sahne şu an çizilmiyor."));
        }

        /// <summary>Her karede çağrılır ve en çok bir tam boy kare çizer; masaüstü kayıt sürerken takılmaz.</summary>
        void TakePictures()
        {
            if (still == null && !pictures.TryDequeue(out still)) return;
            Still p = still;
            string bad;
            try
            {
                GL.Use(baseDc, rc);
                if (p.Full != null && !WarmUp(p)) return;
                bad = Take(p);
                if (p.Full != null && p.Steps == 0) return; // ısınmaya başladı
            }
            catch (Exception e)
            {
                Log.Write("resim", e);
                bad = e.Message;
            }
            still = null;
            if (p.Full != null) p.Full.Dispose();
            p.Done(bad);
        }

        /// <summary>Sahneyi bir kare yürütür; beş saniyelik geçmişi oluştuysa true döner.</summary>
        bool WarmUp(Still p)
        {
            SceneProgram current;
            if (!programs.TryGetValue(p.Id, out current) || current != p.Full.P)
                throw new Exception(L.T("Bu sahne şu an çizilmiyor.")); // kodu değişti
            SyncMedia(p.Full, false, false);
            FrameInput f = BaseInput();
            p.Full.Render(p.W, p.H, 1 / 30.0, ref f, Values(p.Id));
            return ++p.Steps >= 150;
        }

        string Take(Still p)
        {
            if (p.Full != null)
            {
                Shoot(p.Full, p.W, p.H, p.File);
                return null;
            }
            Target t = targets.FirstOrDefault(delegate(Target x)
            {
                return x.Inst != null && x.Inst.Output != 0 && x.Inst.P.Def.Id == p.Id;
            });
            Slot s;
            SceneInst live = t != null ? t.Inst : slots.TryGetValue(p.Id, out s) ? s.Inst : null;
            if (live == null || live.Output == 0) return L.T("Bu sahne şu an çizilmiyor.");
            Size z = StillSize(live.P.Def, t != null, (t != null ? t.M : MonitorInfo.Main(MonitorInfo.All())).R, live.W, live.H);
            int w = z.Width, h = z.Height;
            // Tek geçişli sahne aynı anı tam çözünürlükte yeniden çizer. Geçmişe dayanan sahnenin (mürekkep, sürü) o anı yeniden
            // çizilemez: ekrandaysa eldeki kare olduğu gibi yazılır, değilse sahne tam boyda beş saniye yürütülür (WarmUp).
            if (!Single(live.P.Def))
            {
                if (t != null) Shoot(live, w, h, p.File);
                else
                {
                    p.Full = new SceneInst(live.P) { Time = live.Time };
                    p.W = w;
                    p.H = h;
                }
                return null;
            }
            var full = new SceneInst(live.P) { Time = live.Time, Media = live.Media };
            try
            {
                FrameInput f = BaseInput();
                if (t != null && Spans(live.P.Def)) SpanOf(AllScreens(), t.M.R, w, h, ref f);
                full.Render(w, h, 0, ref f, Values(p.Id));
                Shoot(full, w, h, p.File);
                return null;
            }
            finally
            {
                full.Media = null; // çözücü canlı sahnenin
                full.Dispose();
            }
        }

        /// <summary>Sahnenin son karesini w×h boyunda dosyaya yazar.</summary>
        void Shoot(SceneInst from, int w, int h, string file)
        {
            uint fbo = 0, tex = 0;
            try
            {
                tex = GL.Tex(w, h, GL.RGBA8, GL.RGBA, GL.UBYTE, IntPtr.Zero, true, false, false);
                GL.glGenFramebuffers(1, out fbo);
                GL.glBindFramebuffer(GL.FB, fbo);
                GL.glFramebufferTexture2D(GL.FB, 0x8CE0, GL.TEX2D, tex, 0);
                Composite(fbo, from, null, 1, w, h, true);
                GL.glBindFramebuffer(GL.FB, fbo);
                using (var b = new Bitmap(w, h, PixelFormat.Format32bppRgb))
                {
                    BitmapData l = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb);
                    GL.glReadPixels(0, 0, w, h, GL.BGRA, GL.UBYTE, l.Scan0);
                    b.UnlockBits(l);
                    Write(b, file);
                }
            }
            finally
            {
                GL.glBindFramebuffer(GL.FB, 0);
                if (fbo != 0) GL.glDeleteFramebuffers(1, ref fbo);
                GL.Del(ref tex);
            }
        }

        static bool Single(SceneDef d) { return d.Passes.Count == 1 && d.Passes[0].Name == "image"; }

        internal static Size StillSize(SceneDef d, bool shown, RECT screen, int drawnW, int drawnH)
        {
            return shown && !Single(d) ? new Size(drawnW, drawnH) : new Size(screen.W, screen.H);
        }

        static void Write(Bitmap b, string file)
        {
            string x = Path.GetExtension(file).ToLowerInvariant();
            // Önce belleğe: GDI+ yazma hatalarını anlaşılmaz bir iletiyle bildirir, File ise nedenini söyler.
            using (var m = new MemoryStream())
            {
                if (x == ".jpg" || x == ".jpeg")
                    using (var q = new EncoderParameters(1))
                    {
                        q.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 95L);
                        b.Save(m, ImageCodecInfo.GetImageEncoders().First(delegate(ImageCodecInfo c)
                        {
                            return c.FormatID == ImageFormat.Jpeg.Guid;
                        }), q);
                    }
                else b.Save(m, ImageFormat.Png);
                File.WriteAllBytes(file, m.ToArray());
            }
        }
    }
}
