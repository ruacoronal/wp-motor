using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;

namespace WpMotor
{
    /// <summary>
    /// Gerçek motorla yapılan testler. Masaüstüne dokunmaz: sahneler hiç gösterilmeyen iki pencereye, asıl çizim yolundan çizilir.
    /// OpenGL 3.3 yoksa (ör. GitHub'daki derleme) atlanır. Program sınıfı tek motora göre yazıldığı için hepsi aynı motoru paylaşır;
    /// bu yüzden Main bunları en son çalıştırır.
    /// </summary>
    static partial class Testler
    {
        const BindingFlags All_ = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static;
        static object Get(object o, string n)
        {
            FieldInfo f = o.GetType().GetField(n, All_);
            if (f == null) throw new Exception("alan yok: " + n);
            return f.GetValue(o);
        }

        static void Set(object o, string n, object v) { o.GetType().GetField(n, All_).SetValue(o, v); }

        static Engine motor;
        static Settings mset;
        static bool noGl;
        static volatile Action onDraw;
        static volatile Exception boom;
        static readonly List<string> thumbs = new List<string>();
        static readonly Dictionary<string, int> reds = new Dictionary<string, int>(); // son küçük resmin ortasındaki kırmızı
        static readonly Type TargetType = typeof(Engine).GetNestedType("Target", All_);

        /// <summary>Konumunu renge yazan sahne, çok geçişli bir sahne ve ortam türleri. Ağır sahneler testi yavaşlatmasın.</summary>
        static bool Motor()
        {
            if (noGl) return false;
            if (motor != null) return true;
            string dir = Path.Combine(Settings.Root, "sahneler");
            Directory.CreateDirectory(dir);
            Directory.CreateDirectory(Path.Combine(Settings.Root, "veri"));
            foreach (string f in new[] { "foto", "video" })
                File.Copy(Path.Combine(root, "sahneler", f + ".glsl"), Path.Combine(dir, f + ".glsl"));
            File.WriteAllText(Path.Combine(dir, "yer.glsl"),
                "// @name Yer\nvoid mainImage(out vec4 o,in vec2 p){ o=vec4(p/iResolution.xy,fract(iTime*.1),1.); }");
            File.WriteAllText(Path.Combine(dir, "gecis.glsl"),
                "// @name Gecis\n#pass A\n" + "void mainImage(out vec4 o,in vec2 p){ o=vec4(iFrame<20?0.:1.); }\n"
                + "#pass image\nvoid mainImage(out vec4 o,in vec2 p){ o=texture(iChannel0,p/iResolution.xy); }");
            mset = Settings.Load();
            mset.SameOnAll = true;
            mset.Quality = 3;
            mset.Fps = 30;
            mset.Soft = 0;
            mset.Widgets.Clear();
            mset.SetScene("*", "yer");
            var e = new Engine(mset) { NoDesktop = true };
            e.Thumb += delegate(string id, PixelFrame f)
            {
                lock (thumbs)
                {
                    thumbs.Add(id);
                    reds[id] = f.Px[(f.H / 2 * f.W + f.W / 2) * 4 + 2];
                }
                f.Release();
                Action a = onDraw;
                onDraw = null;
                if (a != null) a();
                Exception b = boom;
                if (b != null) throw b;
            };
            e.ThumbsOn = true;
            e.Focus = "yer";
            e.Start();
            if (!Until(10, delegate { lock (thumbs) return thumbs.Count > 0; }))
            {
                noGl = true;
                Console.WriteLine("atlandı Motor testleri: " + (e.Fatal ?? "çizim başlamadı"));
                e.Stop();
                return false;
            }
            motor = e;
            Screens();
            return true;
        }

        static void StopMotor() { if (motor != null) motor.Stop(); }

        static bool Until(double seconds, Func<bool> ok)
        {
            DateTime end = DateTime.UtcNow.AddSeconds(seconds);
            while (DateTime.UtcNow < end)
            {
                if (ok()) return true;
                Thread.Sleep(20);
            }
            return ok();
        }

        /// <summary>İşi çizim iş parçacığında yapar.</summary>
        static void OnMotor(Action a)
        {
            Exception bad = null;
            var done = new ManualResetEvent(false);
            onDraw = delegate
            {
                try { a(); }
                catch (Exception e) { bad = e; }
                done.Set();
            };
            if (!done.WaitOne(15000)) throw new Exception("çizim iş parçacığı yanıt vermiyor: " + motor.Fatal);
            if (bad != null) throw new Exception(bad.Message, bad);
        }

        /// <summary>Yan yana, boyları ve yükseklikleri farklı iki ekran. Pencereler hiç gösterilmez.</summary>
        static void Screens()
        {
            var r = new[]
            {
                // Pencereler 32767'nin ötesine geçemez: açık bir programın saklı penceresi bu ekranların üstünü örtemez.
                new RECT { L = 40000, T = 40000, R = 40640, B = 40360 },
                new RECT { L = 40640, T = 40100, R = 40960, B = 40280 }
            };
            OnMotor(delegate
            {
                var list = (IList)Get(motor, "targets");
                for (int i = 0; i < 2; i++)
                {
                    IntPtr h = Win.CreateWindowEx(0x80, "WpMotorYuzey", "deneme", 0x80000000, 0, 0, 8, 8, IntPtr.Zero, IntPtr.Zero,
                        Win.GetModuleHandle(null), IntPtr.Zero), dc = Win.GetDC(h);
                    True(GL.PrepareDc(dc), "gizli yüzey açılamadı");
                    object t = Activator.CreateInstance(TargetType);
                    Set(t, "M", new MonitorInfo { Id = "E" + i, Dev = "E" + i, Label = "E" + i, Hz = 60, R = r[i] });
                    Set(t, "Hwnd", h);
                    Set(t, "Dc", dc);
                    Set(t, "Shown", true);
                    var q = (uint[])Get(t, "Q");
                    for (int k = 0; k < 4; k++) GL.glGenQueries(1, out q[k]);
                    list.Add(t);
                }
            });
        }

        static List<object> Targets() { return ((IEnumerable)Get(motor, "targets")).Cast<object>().ToList(); }
        static SceneInst Inst(int i) { return (SceneInst)Get(Targets()[i], "Inst"); }
        static double[] Times()
        {
            double[] r = null;
            OnMotor(delegate { r = new[] { Inst(0).Time, Inst(1).Time }; });
            return r;
        }

        static byte[] PixelOf(uint tex, int x, int y)
        {
            uint f;
            GL.glGenFramebuffers(1, out f);
            GL.glBindFramebuffer(GL.FB, f);
            GL.glFramebufferTexture2D(GL.FB, 0x8CE0, GL.TEX2D, tex, 0);
            var b = new byte[4];
            GCHandle g = GCHandle.Alloc(b, GCHandleType.Pinned);
            GL.glReadPixels(x, y, 1, 1, GL.RGBA, GL.UBYTE, g.AddrOfPinnedObject());
            g.Free();
            GL.glBindFramebuffer(GL.FB, 0);
            GL.glDeleteFramebuffers(1, ref f);
            return b;
        }

        /// <summary>Sahneyi iki ekrana koyar ve geçişin bitmesini bekler.</summary>
        static void Stage(string id)
        {
            mset.SetScene("*", id);
            motor.Focus = id;
            motor.Nudge();
            True(Until(8, delegate
            {
                bool ok = false;
                OnMotor(delegate
                {
                    ok = Targets().All(delegate(object t)
                    {
                        var i = (SceneInst)Get(t, "Inst");
                        return i != null && i.P.Def.Id == id && i.Output != 0 && Get(t, "Old") == null;
                    });
                });
                return ok;
            }), "sahne ekrana gelmedi: " + id + State());
        }

        /// <summary>Kalan bir testin nedeni anlaşılsın diye yüzeylerin durumu.</summary>
        static string State()
        {
            string s = "";
            OnMotor(delegate
            {
                foreach (object t in Targets())
                {
                    var i = (SceneInst)Get(t, "Inst");
                    s += " [" + (i == null ? "yok" : i.P.Def.Id + " çıktı=" + i.Output + " an=" + i.Time) + " eski=" + (Get(t, "Old") != null)
                        + " geçiş=" + Get(t, "FadeT") + " örtülü=" + Get(t, "Covered") + "]";
                }
            });
            return s;
        }

        static string Own(string kind, string file)
        {
            string id = mset.AddOwn(kind, file);
            motor.Reload();
            return id;
        }

        static void Rule(RuleState r) { Set(motor, "rules", r); }

        // ---- yayma ----
        static void YaymaPayiTest()
        {
            var f = new FrameInput();
            var all = new RECT { L = -2560, T = -200, R = 1920, B = 1240 };
            Engine.SpanOf(all, new RECT { L = 0, T = 0, R = 1920, B = 1080 }, 960, 540, ref f);
            Same("2240 720 1280 80", f.SpanW + " " + f.SpanH + " " + f.SpanX + " " + f.SpanY);
            Engine.SpanOf(all, new RECT { L = -2560, T = -200, R = 0, B = 1240 }, 2560, 1440, ref f);
            Same("4480 1440 0 0", f.SpanW + " " + f.SpanH + " " + f.SpanX + " " + f.SpanY);
        }

        static void MotorYaymaTest()
        {
            if (!Motor()) return;
            Stage("yer");
            Func<string> middle = delegate
            {
                string s = null;
                OnMotor(delegate
                {
                    s = string.Join(" ", Enumerable.Range(0, 2).Select(delegate(int i)
                    {
                        SceneInst q = Inst(i);
                        byte[] p = PixelOf(q.Output, q.W / 2, q.H / 2);
                        return Math.Round(p[0] / 25.5) + "," + Math.Round(p[1] / 25.5);
                    }));
                });
                return s;
            };
            Same("5,5 5,5", middle(), "yayılmadan her ekran sahnenin tamamını gösterir");
            mset.Span = true;
            try
            {
                Thread.Sleep(400);
                // Bütün 960x360. Birincinin ortası (320,180); ikincinin ortası soldan 800, alttan 170.
                Same("3,5 8,5", middle(), "yayılınca ekranlar bütünün kendi yerini göstermeli");
                double[] t = Times();
                True(Math.Abs(t[0] - t[1]) < .001, "yayılan ekranlar farklı anı gösteriyor");
            }
            finally { mset.Span = false; }
        }

        // ---- GIF ve ortak çözücü ----
        static void MotorGifTest()
        {
            if (!Motor()) return;
            string many = Path.Combine(Settings.Root, "hareketli.gif"), one = Path.Combine(Settings.Root, "tek.gif"),
                bad = Path.Combine(Settings.Root, "bozuk.gif");
            File.WriteAllBytes(many, Gif(10, 10));
            File.WriteAllBytes(one, Gif(10));
            File.WriteAllText(bad, "gif değil");
            Stage("yer");
            True(Until(5, delegate { return Media.Opened == 0; }), "önceki dosya açık kaldı");
            string a = Own("foto", many), b = Own("foto", one), c = Own("foto", bad);
            Stage(a);
            GifMedia m = null;
            OnMotor(delegate
            {
                m = Inst(0).Media as GifMedia;
                True(m != null && ReferenceEquals(m, Inst(1).Media), "iki ekran aynı dosyayı ayrı ayrı çözüyor");
            });
            // İki ekran ve galerideki kart: üç kullanıcı, tek çözücü.
            Same(1, Media.Opened, "açık çözücü");
            var seen = new HashSet<int>();
            True(Until(4, delegate
            {
                OnMotor(delegate { if (m.Ready > 0) seen.Add(PixelOf(m.T0, 0, 0)[0]); });
                return seen.Contains(0) && seen.Contains(255);
            }), "GIF'in kareleri ekran kartına gitmiyor: " + string.Join(",", seen));
            int was = m.Shown, held = m.Buffers;
            True(Until(4, delegate { return m.Shown > was + 10; }), "GIF ilerlemiyor");
            True(held <= 4 && m.Buffers == held, "her karede yeni dizi açılıyor: " + held + " -> " + m.Buffers);

            motor.Paused = true;
            try
            {
                Thread.Sleep(300);
                was = m.Shown;
                for (int i = 0; i < 10; i++)
                {
                    motor.Nudge(); // araca tıklandı, nota yazıldı
                    Thread.Sleep(60);
                }
                Same(was, m.Shown, "duraklatılmış GIF ilerledi");
            }
            finally { motor.Paused = false; }

            Stage(b);
            OnMotor(delegate { m = (GifMedia)Inst(0).Media; });
            True(Until(3, delegate { return m.Ready > 0; }), "tek kareli GIF açılmadı");
            Thread.Sleep(400);
            Same(1, m.Shown, "durağan GIF yeniden çözülüyor");
            Stage(c);
            string why = null;
            Until(3, delegate
            {
                OnMotor(delegate { why = Inst(0).Media.Error; });
                return why != null;
            });
            Same("Fotoğraf açılamadı: Dosya bozuk ya da Windows bu resim türünü açamıyor.", why);
            Stage("yer");
            True(Until(5, delegate { return Media.Opened == 0; }), "bırakılan dosya açık kaldı: " + Media.Opened);
        }

        // ---- duraklatma ve kurallar ----
        static void MotorDuraklatmaTest()
        {
            if (!Motor()) return;
            Stage("yer");
            foreach (bool byRule in new[] { false, true })
            {
                if (byRule) Rule(new RuleState { Pause = true, App = "blender" });
                else motor.Paused = true;
                try
                {
                    Thread.Sleep(200);
                    double[] was = Times();
                    for (int i = 0; i < 12; i++)
                    {
                        motor.Nudge();
                        Thread.Sleep(60);
                    }
                    Same(string.Join(" ", was), string.Join(" ", Times()), "dokunuş duraklatılmış sahneyi ilerletti, kural=" + byRule);
                    True(Until(2, delegate { return motor.Stats.Length > 0 && motor.Stats[0].State != null; }), "durum yazılmadı");
                    if (byRule) Same("blender açık: duraklatıldı", motor.Stats[0].State);

                    // Dururken seçilen sahne geçişiyle birlikte görünür, ama yürümez.
                    Stage("gecis");
                    OnMotor(delegate { Same(255, (int)PixelOf(Inst(0).Output, 5, 5)[0], "geçmişe dayanan sahne boş dondu"); });
                    was = Times();
                    Thread.Sleep(300);
                    Same(was[0], Times()[0], "sahne duraklatılmışken yürüdü");
                    Stage("yer");
                }
                finally
                {
                    motor.Paused = false;
                    Rule(RuleState.None);
                }
                double t = Times()[0];
                True(Until(2, delegate { return Times()[0] > t; }), "sahne sürmedi");
            }
        }

        static void MotorDurdurmaKuraliTest()
        {
            if (!Motor()) return;
            Stage("yer");
            Rule(new RuleState { Stop = true, Mute = true, App = "photoshop" });
            try
            {
                Func<bool> empty = delegate
                {
                    bool all = false;
                    OnMotor(delegate
                    {
                        all = Targets().All(delegate(object t) { return Get(t, "Inst") == null; });
                    });
                    return all;
                };
                True(Until(3, empty), "kural belleği boşaltmadı");
                True(motor.Muted, "kural sesi kısmadı");
                motor.Nudge();
                Thread.Sleep(300);
                True(empty(), "dokunuş, durdurulmuş sahneyi geri getirdi");
            }
            finally { Rule(RuleState.None); }
            Stage("yer");
            True(!motor.Muted, "kural bitince ses açılmadı");
        }

        // ---- video sesi ----
        static void MotorVideoSesiTest()
        {
            if (!Motor()) return;
            string file = Environment.ExpandEnvironmentVariables( @"%SystemRoot%\SystemApps\Microsoft.Windows.CloudExperienceHost_cw5n1h2txyewy\media\oobe-intro.mp4");
            if (!File.Exists(file))
            {
                Console.WriteLine("atlandı MotorVideoSesiTest: Windows'un örnek videosu yok");
                return;
            }
            string id = Own("video", file);
            mset.Set(id, "uSes", new[] { .0004f }); // duyulmaz
            Stage(id);
            VideoMedia v = null;
            OnMotor(delegate { v = (VideoMedia)Inst(0).Media; });
            Func<bool> on = delegate { return v.Track.Volume > 0; };
            Func<double> place = delegate { return (double)Get(v, "clockNow"); };
            True(Until(8, delegate { return v.Ready > 0 || v.Error != null; }) && v.Error == null, "video açılmadı: " + v.Error);
            True(Until(3, on), "masaüstündeki videonun sesi açılmadı");
            Same(1, Media.Opened, "iki ekran ve kart tek çözücüyü paylaşmalı");
            // Galerideki kart bu sırada oynuyor; duran masaüstünün videosunu o da ilerletmemeli.
            Action<string, Action, Action> silent = delegate(string what, Action begin, Action end)
            {
                begin();
                try
                {
                    True(Until(2, delegate { return !on(); }), what + ": ses sürüyor");
                    Thread.Sleep(200);
                    double at = place();
                    bool heard = false;
                    for (int i = 0; i < 15; i++)
                    {
                        motor.Nudge();
                        Thread.Sleep(50);
                        heard |= on();
                    }
                    True(!heard, what + ": dokunuş sesi açtı");
                    if (what != "sessiz kuralı") Same(at, place(), what + ": dokunuş videoyu ilerletti");
                }
                finally { end(); }
                True(Until(3, on), what + " bitti, ses gelmedi");
            };
            silent("duraklatma", delegate { motor.Paused = true; }, delegate { motor.Paused = false; });
            silent("kilit", delegate { motor.Locked = true; }, delegate { motor.Locked = false; });
            silent("sessiz kuralı", delegate { Rule(new RuleState { Mute = true, App = "x" }); }, delegate { Rule(RuleState.None); });
            silent("duraklatma kuralı", delegate { Rule(new RuleState { Pause = true, App = "x" }); }, delegate { Rule(RuleState.None); });
            Stage("yer");
            True(Until(3, delegate { return !on(); }), "başka sahneye geçildi, ses sürüyor");
        }

        /// <summary>Widget önizlemesi masaüstüyle aynı çözücüyü kullanır; masaüstü hangi nedenle durmuşsa o da ilerletmemeli.</summary>
        static void MotorOnizlemeDurmaTest()
        {
            if (!Motor()) return;
            string gif = Path.Combine(Settings.Root, "onizleme.gif");
            File.WriteAllBytes(gif, Gif(10, 10));
            Stage(Own("foto", gif));
            GifMedia m = null;
            OnMotor(delegate { m = (GifMedia)Inst(0).Media; });
            int frames = 0;
            Action<PixelFrame> got = delegate(PixelFrame f)
            {
                frames++;
                f.Release();
            };
            motor.PreviewFrame += got;
            motor.Preview = MonitorInfo.Main(MonitorInfo.All()).Id;
            try
            {
                int was = m.Shown;
                True(Until(4, delegate { return frames > 2 && m.Shown > was + 3; }), "önizleme çizilmiyor");
                foreach (string why in new[] { "kural", "kilit", "duraklatma" })
                {
                    if (why == "kural") Rule(new RuleState { Pause = true, App = "blender" });
                    else if (why == "kilit") motor.Locked = true;
                    else motor.Paused = true;
                    Thread.Sleep(300);
                    was = m.Shown;
                    int drawn = frames;
                    Thread.Sleep(600);
                    True(frames > drawn, "önizleme dondu: " + why);
                    Same(was, m.Shown, "önizleme duran dosyayı ilerletti: " + why);
                    Rule(RuleState.None);
                    motor.Locked = motor.Paused = false;
                }
            }
            finally
            {
                motor.Preview = null;
                motor.PreviewFrame -= got;
                Rule(RuleState.None);
                motor.Locked = motor.Paused = false;
            }
            Stage("yer");
        }

        // ---- küçük resimler ----
        /// <summary>Hata vermeden hiç açılmayan dosya (ör. yanıt vermeyen ağ sürücüsü).</summary>
        class StalledMedia : Media
        {
            protected override void Upload(double time) { }
        }

        static void MotorTakilanDosyaTest()
        {
            if (!Motor()) return;
            Stage("yer");
            var ids = new List<string>();
            var pool = (IDictionary)typeof(Media).GetField("pool", All_).GetValue(null);
            for (int i = 0; i < 5; i++)
            {
                string f = Path.Combine(Settings.Root, "takilan" + i + ".png");
                using (var b = new Bitmap(64, 36)) b.Save(f);
                if (i < 2)
                    OnMotor(delegate
                    {
                        string k = "photo|" + f.ToLowerInvariant();
                        var m = new StalledMedia();
                        typeof(Media).GetField("key", All_).SetValue(m, k);
                        pool[k] = m;
                    });
                ids.Add(Own("foto", f));
            }
            motor.Wanted = new HashSet<string>(ids) { "yer" };
            try
            {
                True(Until(8, delegate
                {
                    lock (thumbs) return ids.Skip(2).All(delegate(string q) { return thumbs.Contains(q); });
                }), "açılmayan iki dosya ötekilerin küçük resmini bekletiyor");
            }
            finally { motor.Wanted = null; }
        }

        static void KucukResimDonmasiTest()
        {
            SceneDef photo = SceneDef.Load(Path.Combine(root, "sahneler", "foto.glsl")),
                video = SceneDef.Load(Path.Combine(root, "sahneler", "video.glsl")),
                deep = SceneDef.Load(Path.Combine(root, "sahneler", "murekkep.glsl"));
            True(!Engine.Warm(photo, 0, 5), "fotoğraf açılmadan dondu");
            True(Engine.Warm(photo, .2, 5) && Engine.Warm(photo, 0, 31), "fotoğraf hiç donmuyor");
            True(!Engine.Warm(video, 1, 0) && Engine.Warm(video, 1.3, 0) && !Engine.Warm(deep, 4, 0), "ısınma süresi");
        }

        static void MotorKucukResimTest()
        {
            if (!Motor()) return;
            Stage("yer");
            var ids = new List<string>();
            for (int i = 0; i < 6; i++)
            {
                string f = Path.Combine(Settings.Root, "k" + i + ".png");
                int k = i == 0 ? 90 : 1; // ilki büyük: açılması, donma süresinden uzun sürer
                using (var b = new Bitmap(64 * k, 36 * k))
                {
                    using (Graphics g = Graphics.FromImage(b)) g.Clear(Color.Red);
                    b.Save(f);
                }
                ids.Add(Own("foto", f));
            }
            Func<string, int> count = delegate(string id)
            {
                lock (thumbs) return thumbs.Count(delegate(string t) { return t == id; });
            };
            Func<string, object> slot = delegate(string id)
            {
                var d = (IDictionary)Get(motor, "slots");
                return d.Contains(id) ? d[id] : null;
            };
            motor.Wanted = new HashSet<string> { "yer", ids[0], ids[1] };
            try
            {
                Func<bool> frozen = delegate
                {
                    bool ok = false;
                    OnMotor(delegate
                    {
                        ok = ids.Take(2).All(delegate(string q) { return slot(q) != null && (bool)Get(slot(q), "Frozen"); });
                    });
                    return ok;
                };
                True(Until(15, frozen), "küçük resimler hazır olmadı");
                lock (thumbs)
                    True(reds[ids[0]] > 150 && reds[ids[1]] > 150, "küçük resim boş dondu: " + reds[ids[0]] + " " + reds[ids[1]]);
                OnMotor(delegate
                {
                    Same(0, ((PixelFrame)Get(slot(ids[0]), "Frame")).Px.Length, "donan resmin tamponu bırakılmadı");
                    True(ids.Skip(2).All(delegate(string q) { return slot(q) == null; }), "görünmeyen kart çiziliyor");
                });
                Same(0, ids.Skip(2).Sum(count), "görünmeyen kartın resmi üretildi");

                int was = count(ids[0]);
                motor.ThumbsOn = false; // Ayarlar açıldı
                Thread.Sleep(300);
                motor.ThumbsOn = true;
                Thread.Sleep(500);
                Same(was, count(ids[0]), "Ayarlar'dan dönünce yeniden çözüldü");
                motor.Redraw(ids[0]);
                True(Until(5, delegate { return count(ids[0]) > was; }), "istenen resim yeniden çizilmedi");
            }
            finally { motor.Wanted = null; }
        }

        // ---- resim olarak kaydetme ----
        static void MotorResimBoyuTest()
        {
            var screen = new RECT { R = 2560, B = 1440 };
            SceneDef one = SceneDef.Parse("a", "void mainImage(out vec4 o,in vec2 p){ o=vec4(1.); }"),
                deep = SceneDef.Load(Path.Combine(root, "sahneler", "murekkep.glsl"));
            Same(new Size(2560, 1440), Engine.StillSize(one, false, screen, 480, 270), "ekranda olmayan sahne");
            Same(new Size(2560, 1440), Engine.StillSize(deep, false, screen, 480, 270), "ekranda olmayan çok geçişli sahne");
            Same(new Size(2048, 1152), Engine.StillSize(deep, true, screen, 2048, 1152), "ekrandaki çok geçişli sahne büyütülmemeli");
            if (!Motor()) return;
            Stage("yer");
            Func<string, Size> save = delegate(string id)
            {
                string f = Path.Combine(Settings.Root, id + "-kayit.png"), bad = "yanıt yok";
                var done = new ManualResetEvent(false);
                motor.SavePicture(id, f, delegate(string e)
                {
                    bad = e;
                    done.Set();
                });
                done.WaitOne(20000);
                Same(null, bad, id);
                using (var b = new Bitmap(f))
                {
                    if (id == "gecis")
                        True(b.GetPixel(b.Width / 2, b.Height / 2).R > 240, "geçmişe dayanan sahne boş kaydedildi"); // son işlem gürültü ekler
                    return b.Size;
                }
            };
            Same(new Size(640, 360), save("yer"));
            motor.Focus = "gecis"; // yalnızca galeride oynuyor
            OnMotor(delegate { });
            Thread.Sleep(500);
            RECT main = MonitorInfo.Main(MonitorInfo.All()).R;
            Same(new Size(main.W, main.H), save("gecis"), "ekran boyunda değil");
            Stage("gecis");
            Same(new Size(640, 360), save("gecis"));
        }

        /// <summary>Beş saniyelik ısınma kareler arasına bölünür; bir karede en çok bir tam boy kare çizilir.</summary>
        static void MotorKayitTakilmazTest()
        {
            if (!Motor()) return;
            Stage("yer");
            motor.Focus = "gecis";
            OnMotor(delegate { });
            Thread.Sleep(500);
            string f = Path.Combine(Settings.Root, "bolunmus.png"), bad = "yanıt yok";
            var done = new ManualResetEvent(false);
            int from = 0, to = 0;
            Func<int> frame = delegate { return Inst(0).Frame; };
            OnMotor(delegate
            {
                from = frame();
                motor.SavePicture("gecis", f, delegate(string e)
                {
                    bad = e;
                    to = frame(); // çizim iş parçacığında çağrılır
                    done.Set();
                });
            });
            True(done.WaitOne(30000), "resim kaydedilmedi");
            Same(null, bad);
            using (var b = new Bitmap(f))
                True(b.GetPixel(b.Width / 2, b.Height / 2).R > 240, "sahne ısınmadan kaydedildi");
            True(to - from >= 100, "kaydederken masaüstü yalnızca " + (to - from) + " kare çizdi");
            motor.Focus = "yer";
        }

        // ---- toparlanma ----
        static void MotorYenidenBaslarTest()
        {
            if (!Motor()) return;
            Stage("yer");
            Func<int, int> delay = Engine.RestartDelay;
            int stuck = 0, tries = 0;
            Action count = delegate { stuck++; };
            motor.Stuck += count;
            string gif = Path.Combine(Settings.Root, "toparlanma.gif");
            File.WriteAllBytes(gif, Gif(10, 10));
            Stage(Own("foto", gif));
            try
            {
                Engine.RestartDelay = delegate
                {
                    tries++;
                    return 0;
                };
                IntPtr window = (IntPtr)Get(motor, "baseWnd"), rc = (IntPtr)Get(motor, "rc");
                True(Until(6, delegate { return (bool)Get(motor, "settled"); }), "çizim yürüyor sayılmadı");
                boom = new Exception("sürücü gitti");
                True(Until(20, delegate { return tries >= Engine.StuckAfter - 1; }), "motor yeniden denemiyor");
                Same("sürücü gitti", motor.Fatal);
                Same(0, stuck, "erken pes etti");
                True(Until(20, delegate { return tries > Engine.StuckAfter + 1; }), "motor yeniden denemiyor");
                True(stuck > 0, "çizim gelmeyince program yeniden başlatılmıyor");
                // Tek ölçüm iş parçacığı havuzu yüzünden oynar; sızıntı ise art arda iki yirmilikte de görünür.
                int more = int.MaxValue;
                for (int i = 0; i < 2; i++)
                {
                    int handles = Handles(), at = tries;
                    True(Until(40, delegate { return tries >= at + 20; }), "motor yeniden denemiyor");
                    more = Math.Min(more, Handles() - handles);
                }
                boom = null;
                lock (thumbs) thumbs.Clear();
                True(Until(10, delegate { lock (thumbs) return thumbs.Count > 0; }), "çizim geri gelmedi");
                True(more < 15, "her deneme tutamaç sızdırıyor: 20 denemede " + more);
                True((IntPtr)Get(motor, "baseWnd") != window && !Win.IsWindow(window), "eski pencerede yeniden kuruluyor");
                True(Until(8, delegate { return motor.Fatal == null; }), "hata yazısı kaldı: " + motor.Fatal);
                Screens();
                Stage("yer"); // program, doku ve yüzeyler baştan
                True(Until(5, delegate { return Media.Opened == 0; }), "eski dosya açık kaldı");
            }
            finally
            {
                boom = null;
                Engine.RestartDelay = delay;
                motor.Stuck -= count;
            }
        }

        /// <summary>Ağır bir sahne sürücüyü on saniyede bir çökertiyor; çizim her seferinde geri geliyor.</summary>
        static void MotorCokmeDongusuTest()
        {
            if (!Motor()) return;
            Stage("yer");
            Func<int, int> delay = Engine.RestartDelay;
            OnMotor(delegate { ((Engine.Recovery)Get(motor, "heal")).Forget(); }); // önceki testin düşüşleri sayılmasın
            int stuck = 0, crashes = 0, gave = 0;
            Action count = delegate { stuck++; }, stop = delegate { gave++; };
            motor.Stuck += count;
            motor.GaveUp += stop;
            try
            {
                Engine.RestartDelay = delegate
                {
                    crashes++;
                    return 0;
                };
                for (int i = 1; i <= Engine.StuckAfter; i++)
                {
                    if (!Until(8, delegate { return (bool)Get(motor, "settled"); })) break;
                    int at = crashes;
                    onDraw = delegate { throw new Exception("sahne sürücüyü çökertti"); };
                    True(Until(5, delegate { return crashes > at; }), "çökme algılanmadı");
                    Until(2, delegate { return !(bool)Get(motor, "settled"); });
                }
                Same(0, stuck, "çizim her seferinde geri geldiği halde program yeniden başlatılıyor");
                Same(3, crashes, "sahne sürücüyü çökertmeyi sürdürüyor");
                Same("True 1", motor.Halted + " " + gave, "durduğunu söylemedi");
                string bad = null;
                motor.SavePicture("yer", Path.Combine(Settings.Root, "durmus.png"), delegate(string e) { bad = e; });
                Same("Bu sahne şu an çizilmiyor.", bad);
                motor.Halted = false; // kullanıcı yeniden denedi
                True(Until(8, delegate { return (bool)Get(motor, "settled"); }), "yeniden denenince çizim başlamadı");

                // Sürücü gitti: bağlam bir daha kurulamıyor. Yürüyen son deneme bir kez sayılmalı, her düşüşte yeniden değil.
                object host = Get(motor, "host");
                int from = crashes;
                Engine.RestartDelay = delegate
                {
                    crashes++;
                    bool gone = crashes - from < Engine.StuckAfter + 1;
                    Set(motor, "host", gone ? System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(DesktopHost)) : host);
                    return 0;
                };
                onDraw = delegate { throw new Exception("sürücü gitti"); };
                True(Until(10, delegate { return crashes - from > Engine.StuckAfter; }), "motor yeniden denemiyor");
                Same("2 1 False", stuck + " " + gave + " " + motor.Halted, "geri gelmeyen çizim için yeni süreç istenmeli");
                True(Until(10, delegate { return (bool)Get(motor, "settled"); }), "çizim geri gelmedi");
            }
            finally
            {
                Engine.RestartDelay = delay;
                motor.Stuck -= count;
                motor.GaveUp -= stop;
                motor.Halted = false;
                True(Until(10, delegate { return (bool)Get(motor, "settled"); }), "çizim başlamadı");
                Screens();
            }
            Stage("yer");
        }

        static void ToparlanmaKurallariTest()
        {
            // d: çizim oturduktan sonra düştü, h: hiç oturmadan düştü, u: altı dakika yürüyüp düştü.
            Func<string, string> run = delegate(string falls)
            {
                var r = new Engine.Recovery();
                return string.Join("", falls.Select(delegate(char c)
                {
                    Engine.Recovery.Next n = r.Fell(c != 'h', c == 'u' ? 6 : .2);
                    return n == Engine.Recovery.Next.Again ? "." : n == Engine.Recovery.Next.Stop ? "D" : "Y";
                }));
            };
            Same("..D", run("ddd"), "geri gelip çöken çizim");
            Same("....YY", run("dhhhhh"), "geri gelmeyen çizim");
            Same("........", run("hhhhhhhh"), "hiç yürümemiş çizim için yeni süreç işe yaramaz");
            Same("........", run("uuuuuuuu"), "arada uzun süre yürüyen çizim");
            Same("...D", run("dudd"));
            Same("....D", run("dhhdd"), "oturunca sayaç baştan başlar, çökme sayısı kalır");
        }

        /// <summary>Toplanmayı bekleyen nesnelerin tutamaçları sızıntı değildir.</summary>
        static int Handles()
        {
            for (int i = 0; i < 2; i++)
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
            }
            using (var p = System.Diagnostics.Process.GetCurrentProcess()) return p.HandleCount;
        }

        static void BosYuzeyCizimSayilmazTest()
        {
            True(!Engine.Drawing(false, 1, 0), "hiç yüzey açılamadı ama çizim yürüyor sayıldı");
            True(!Engine.Drawing(false, -1, 0), "ekran listesi boşken çizim yürüyor sayıldı");
            True(Engine.Drawing(false, 0, 0), "bütün ekranları kapatmak hata değildir");
            True(Engine.Drawing(false, 2, 1) && Engine.Drawing(true, 0, 0), "çizim yürüyor sayılmadı");
        }
    }
}
