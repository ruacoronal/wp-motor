using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace WpMotor
{
    /// <summary>Arayüz sınıfının pencere göstermeden denenebilen işleri: güvenli mod, sürüm denetimi, bildirimler, küçük resim deposu.</summary>
    static partial class Testler
    {
        static object Call(object o, string m, params object[] a)
        {
            try { return o.GetType().GetMethod(m, All_).Invoke(o, a); }
            catch (TargetInvocationException e) { throw new Exception(m + ": " + e.InnerException, e.InnerException); }
        }

        /// <summary>Penceresi, tepsi simgesi ve çalışan motoru olmayan arayüz.</summary>
        static Ui Bare(Settings s)
        {
            var u = new Ui();
            Set(u, "set", s);
            Set(u, "quitting", true); // arka plandan gelen işler pencereye uğramasın
            foreach (string t in new[] { "save", "compile", "tick" })
                Set(u, t, new DispatcherTimer { Interval = TimeSpan.FromHours(1) });
            return u;
        }

        static void GuvenliModBaglantisiTest()
        {
            Fresh(delegate
            {
                foreach (bool failed in new[] { false, true })
                {
                    Ui u = Bare(new Settings().Normalize());
                    int starts = 0;
                    Set(u, "start", new Action(delegate { starts++; }));
                    Call(u, "Begin", !failed, failed);
                    Same(0, starts, "güvenli modda çizim başladı");
                    Same(true, Get(u, "safe"));
                    var notes = (IList)Get(u, "notes");
                    Same(1, notes.Count, "kullanıcıya söylenmedi");
                    ((Action)Get(notes[0], "Act"))();
                    Same(1, starts, "Normal başlat çizimi başlatmadı");
                    Same(false, Get(u, "safe"));
                    Same(0, notes.Count);
                    True(File.Exists(Path.Combine(Settings.Root, "veri", "acilis.txt")), "yeni deneme işaretlenmedi");
                    StartGuard.Passed();
                }
                Ui v = Bare(new Settings().Normalize());
                int n = 0;
                Set(v, "start", new Action(delegate { n++; }));
                Call(v, "Begin", false, false);
                Same("1 0", n + " " + ((IList)Get(v, "notes")).Count, "olağan açılış");
            });
        }

        static void KendiniYenidenBaslatmaSiniriTest()
        {
            Fresh(delegate
            {
                Directory.CreateDirectory(Path.Combine(Settings.Root, "veri"));
                string mark = Path.Combine(Settings.Root, "veri", "yeniden.txt");
                Settings s = new Settings().Normalize();
                Func<bool, Ui> fallen = delegate(bool paused) // çizimi geri gelmeyen program
                {
                    Ui u = Bare(s);
                    Set(u, "quitting", false);
                    Set(u, "eng", new Engine(s) { Paused = paused });
                    return u;
                };
                try
                {
                    Ui.Again = null;
                    int left = 0;
                    Action leave = delegate { left++; };
                    Ui a = fallen(true);
                    Set(a, "leave", leave);
                    Call(a, "StartOver");
                    Same("1 --gizli --durakli", left + " " + Ui.Again, "duraklatma yeni sürece geçmedi");

                    Ui.Again = null;
                    Ui b = fallen(false); // yeni süreç de aynı duruma düştü
                    Set(b, "leave", leave);
                    Call(b, "StartOver");
                    Same("1 ", left + " " + Ui.Again, "bir saat içinde ikinci kez yeniden başlatıldı");
                    var eng = (Engine)Get(b, "eng");
                    var notes = (IList)Get(b, "notes");
                    Same("True True 1", eng.Halted + " " + Get(b, "safe") + " " + notes.Count, "durulmadı ya da söylenmedi");
                    Call(b, "StartOver");
                    Same(1, notes.Count);
                    True(StartGuard.Enter(), "sonraki açılış güvenli modda olmalı");
                    ((Action)Get(notes[0], "Act"))();
                    Same("False False 0", eng.Halted + " " + Get(b, "safe") + " " + notes.Count, "yeniden denenmiyor");

                    File.WriteAllText(mark, DateTime.UtcNow.AddHours(-2).Ticks.ToString());
                    Ui c = fallen(false);
                    Set(c, "leave", leave);
                    Call(c, "StartOver");
                    Same("2 --gizli", left + " " + Ui.Again, "eski kayıt engelledi");

                    // Zaman yazılamıyorsa sınır konamaz: başlatılmaz.
                    File.Delete(mark);
                    Directory.CreateDirectory(mark);
                    Ui.Again = null;
                    Ui d = fallen(false);
                    Set(d, "leave", leave);
                    Call(d, "StartOver");
                    Same("2  True", left + " " + Ui.Again + " " + ((Engine)Get(d, "eng")).Halted);
                }
                finally { Ui.Again = null; }
            });
        }

        static void SurumDenetimiAgTest()
        {
            var now = new DateTime(2026, 5, 4, 10, 0, 0, DateTimeKind.Utc);
            Same("True False True True", string.Join(" ", Updates.Due(0, now), Updates.Due(now.AddHours(-23).Ticks, now),
                Updates.Due(now.AddHours(-24).Ticks, now), Updates.Due(now.AddDays(3).Ticks, now)));
            Func<string> real = Updates.Fetch;
            int asked = 0;
            Updates.Fetch = delegate
            {
                Interlocked.Increment(ref asked);
                return "{\"tag_name\":\"v0.0.1\"}";
            };
            try
            {
                Fresh(delegate
                {
                    var s = new Settings().Normalize();
                    Ui u = Bare(s);
                    Call(u, "AskDaily");
                    Thread.Sleep(200);
                    Same(0, asked, "denetim kapalıyken istek atıldı");
                    s.UpdateCheck = true;
                    Set(u, "safe", true);
                    Call(u, "AskDaily");
                    Thread.Sleep(200);
                    Same(0, asked, "güvenli modda istek atıldı");
                    Set(u, "safe", false);
                    Call(u, "AskDaily");
                    True(Until(3, delegate { return asked == 1; }), "denetim açıkken sorulmadı");
                    s.Save();
                    u = Bare(Settings.Load()); // program aynı gün yeniden açıldı
                    Call(u, "AskDaily");
                    Thread.Sleep(200);
                    Same(1, asked, "aynı gün ikinci kez soruldu");
                });
            }
            finally { Updates.Fetch = real; }
        }

        static void BozukVideoBirKezBildirilirTest()
        {
            var s = new Settings().Normalize();
            string id = s.AddOwn("video", "C:\\a.mp4");
            Ui u = Bare(s);
            Same("True False False", string.Join(" ", Call(u, "FirstTime", id), Call(u, "FirstTime", id), Call(u, "FirstTime", id)));
            s.SetFile(id, "C:\\b.mp4");
            Same(true, Call(u, "FirstTime", id), "başka dosya ayrıca bildirilir");
            // Baştaki kareler çözülünce değil, bozuk yer geçilince düzelmiş sayılır.
            True(!VideoMedia.Healed(0, 7, 1) && !VideoMedia.Healed(7.2, 7, 9), "ilk karede düzeldi sayıldı");
            True(VideoMedia.Healed(7.6, 7, 9) && VideoMedia.Healed(3, 1800, 61) && VideoMedia.Healed(0, -1, 0), "düzelmedi");
            Same("3 6 12 24 48 60 60", string.Join(" ", Enumerable.Range(0, 7).Select(new Func<int, int>(VideoMedia.RetryDelay))));
        }

        static void GorunenSatirlarTest()
        {
            Func<int, int, double, double, double, string> r = delegate(int cards, int cols, double h, double top, double view)
            {
                int from, count;
                Ui.Rows(cards, cols, h, top, view, out from, out count);
                return from + "+" + count;
            };
            Same("0+12", r(523, 3, 175 * 200, -7, 550), "baştaki üç satır ve payı");
            Same("27+18", r(523, 3, 175 * 200, 2000, 700), "ortası");
            Same("513+10", r(523, 3, 175 * 200, 175 * 200 - 500, 500), "sonu");
            Same("0+2", r(2, 3, 200, -7, 550));
            Same("0+0", r(0, 3, 10, 0, 550));
        }

        static void KucukResimDeposuTest()
        {
            var s = new Shelf(100);
            s.Put("a", new byte[40]);
            s.Put("b", new byte[40]);
            s.Put("a", new byte[30]);
            Same("70 2", s.Size + " " + s.Count);
            s.Put("c", new byte[50]); // en eskisi b
            Same("80 2 True", s.Size + " " + s.Count + " " + (s.Take("b") == null));
            Same(30, s.Take("a").Length);
            Same("50 1", s.Size + " " + s.Count);
            s.Put("dev", new byte[500]);
            Same("0 0", s.Size + " " + s.Count, "sığmayan resim tutulmaz");

            Sta(delegate
            {
                var from = new WriteableBitmap(Engine.ThumbW, Engine.ThumbH, 96, 96, PixelFormats.Bgr32, null);
                var px = new byte[Engine.ThumbW * Engine.ThumbH * 4];
                for (int i = 0; i < px.Length; i += 4) px[i + 2] = (byte)(i / 4 % Engine.ThumbW < 240 ? 200 : 40);
                from.WritePixels(new Int32Rect(0, 0, Engine.ThumbW, Engine.ThumbH), px, Engine.ThumbW * 4, 0);
                byte[] packed = Ui.Pack(from);
                True(packed.Length < px.Length / 10, "sıkışmadı: " + packed.Length);
                var to = new WriteableBitmap(Engine.ThumbW, Engine.ThumbH, 96, 96, PixelFormats.Bgr32, null);
                Ui.Unpack(packed, to);
                var back = new byte[px.Length];
                to.CopyPixels(back, Engine.ThumbW * 4, 0);
                int l = back[(100 * Engine.ThumbW + 100) * 4 + 2], r = back[(100 * Engine.ThumbW + 400) * 4 + 2];
                True(Math.Abs(l - 200) < 6 && Math.Abs(r - 40) < 6, "resim bozuldu: " + l + " " + r);
            });
        }

        static void Sta(Action a)
        {
            Exception bad = null;
            var t = new Thread(delegate()
            {
                try { a(); }
                catch (Exception e) { bad = e; }
            });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();
            if (bad != null) throw new Exception(bad.Message, bad);
        }

        /// <summary>Ayar penceresi kurulur ama hiç gösterilmez; kapanınca hiçbir parçası bellekte kalmamalı.</summary>
        static void KapananPencereBellektenGiderTest()
        {
            Fresh(delegate
            {
                string dir = Path.Combine(Settings.Root, "sahneler");
                Directory.CreateDirectory(dir);
                File.Copy(Path.Combine(root, "sahneler", "ipek.glsl"), Path.Combine(dir, "ipek.glsl"));
                Sta(delegate
                {
                    Settings s = Settings.Load();
                    s.Rotation = Rotations.Rules; // sahne sayfası en kalabalık halinde
                    s.SceneRules = new List<SceneRule> { new SceneRule { Kind = "gunes", Value = "3", Pick = "ipek" } };
                    Ui u = Bare(s);
                    var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                    Set(u, "quitting", false);
                    Set(u, "app", app);
                    Set(u, "eng", new Engine(s));
                    Set(u, "icon", System.Drawing.SystemIcons.Application);
                    Set(u, "sceneId", "ipek");
                    Set(u, "monitor", MonitorInfo.Main(MonitorInfo.All()).Id);
                    var places = new List<string> { "SekGaleri", "SekWidget", "SekYz", "SekKod" };
                    for (int i = 0; i < places.Count; i++)
                    {
                        string place = places[i];
                        WeakReference old = Opened(u, place, i == 0 ? places : null);
                        Pump(.05);
                        foreach (FieldInfo f in typeof(Ui).GetFields(BindingFlags.NonPublic | BindingFlags.Instance))
                        {
                            object v = f.GetValue(u);
                            True(!(v is Visual), "pencereden kalan: " + f.Name + ", " + place);
                            var d = v as IDictionary;
                            var all = d != null ? d.Values : v as ICollection;
                            if (all != null)
                                True(!all.Cast<object>().Any(delegate(object x) { return x is DependencyObject; }),
                                    "pencereden kalan: " + f.Name + ", " + place);
                        }
                        // Kısa ömürlü zamanlayıcılar (kısayol denetimi 1,3 saniye) pencereyi biraz daha tutabilir.
                        DateTime end = DateTime.UtcNow.AddSeconds(5);
                        while (Alive(old) && DateTime.UtcNow < end) Pump(.1);
                        True(!old.IsAlive, "kapanan pencere bellekte kaldı: " + place);
                    }
                    True(places.Count >= 10, "ayar bölümleri denenmedi: " + places.Count);
                });
            });
        }

        static bool Alive(WeakReference r)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            return r.IsAlive;
        }

        /// <summary>Arayüzün bekleyen işlerini ve zamanlayıcılarını çalıştırır.</summary>
        static void Pump(double seconds)
        {
            var f = new DispatcherFrame();
            var t = new DispatcherTimer(DispatcherPriority.SystemIdle) { Interval = TimeSpan.FromSeconds(seconds) };
            t.Tick += delegate
            {
                t.Stop();
                f.Continue = false;
            };
            t.Start();
            Dispatcher.PushFrame(f);
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static WeakReference Opened(Ui u, string place, List<string> sections)
        {
            Call(u, "Build");
            object w = Get(u, "w");
            True(((ICollection)Get(u, "cardButtons")).Count > 0, "galeri boş");
            var navs = (IDictionary)Get(u, "navs");
            if (sections != null) sections.AddRange(navs.Keys.Cast<string>());
            var tab = ((Window)w).FindName(navs.Contains(place) ? "SekAyar" : place) as System.Windows.Controls.RadioButton;
            tab.IsChecked = true;
            if (navs.Contains(place)) Call(u, "AyarSec", place);
            if (place == "SekYz") AnswerPage(u, (Window)w);
            ((Window)w).Close(); // Release'i kapanma olayı çağırır
            return new WeakReference(w);
        }

        /// <summary>Yapay zekâ sayfası: çalışmayan cevap eklenemez, hatası kopyalanabilir; çalışan cevap galeriye girer.</summary>
        static void AnswerPage(Ui u, Window w)
        {
            Func<string> shown = delegate
            {
                return string.Join(" ", new[] { "YzEkle", "YzHata", "YzKod" }.Where(delegate(string n)
                {
                    return ((UIElement)w.FindName(n)).Visibility == Visibility.Visible;
                }));
            };
            Same("", shown());
            Call(u, "PasteAnswer", "Merhaba, nasıl yardımcı olabilirim?");
            Same(" ", shown() + " ", "kodsuz cevap");
            True(((System.Windows.Controls.TextBlock)w.FindName("YzDurum")).Text.StartsWith("Panoda sahne kodu yok"), "kodsuz cevap açıklanmadı");
            var p = new ScenePack { Source = PackCode, Def = SceneDef.Parse("x", PackCode) };
            Call(u, "Tried", p, new Trial.Result { Bad = "hata", Compile = true });
            Same("YzHata YzKod", shown(), "derlenmeyen cevap");
            Call(u, "ClearAnswer");
            Call(u, "Tried", p, new Trial.Result { Bad = "ağır" });
            Same("YzHata", shown(), "ağır cevap düzenleyicide açılabiliyor");
            Call(u, "ClearAnswer");
            byte[] png;
            using (var b = new System.Drawing.Bitmap(8, 8))
                using (var m = new MemoryStream())
                {
                    b.Save(m, System.Drawing.Imaging.ImageFormat.Png);
                    png = m.ToArray();
                }
            Call(u, "Tried", p, new Trial.Result { Picture = png });
            Same("YzEkle YzKod", shown(), "çalışan cevap");
            Func<int> files = delegate { return Directory.Exists(Engine.UserDir) ? Directory.GetFiles(Engine.UserDir, "*.glsl").Length : 0; };
            int had = files();
            Call(u, "AddAnswer");
            Call(u, "AddAnswer"); // ikinci tıklama yeniden eklemez
            Same(had + 1, files(), "sahne galeriye girmedi");
            True(((System.Windows.Controls.RadioButton)w.FindName("SekGaleri")).IsChecked == true, "galeriye geçilmedi");
        }

        /// <summary>Tek sahne bütün ekranlardaysa suçlanan da odur; ekranların tek tek saklanan eski seçimleri değil.</summary>
        static void CokmeBildirimiDogruSahneTest()
        {
            Fresh(delegate
            {
                string dir = Path.Combine(Settings.Root, "veri", "sahnelerim");
                Directory.CreateDirectory(dir);
                foreach (string n in new[] { "eski", "suclu" })
                    File.WriteAllText(Path.Combine(dir, n + ".glsl"), "// @name " + n + "\nvoid mainImage(out vec4 o,in vec2 p){ o=vec4(1.); }");
                Sta(delegate
                {
                    var s = new Settings().Normalize();
                    foreach (MonitorInfo m in MonitorInfo.All()) s.SetScene(m.Id, "eski");
                    s.SetScene("*", "suclu");
                    Ui u = Bare(s);
                    var e = new Engine(s);
                    Set(u, "eng", e);
                    True(e.Find("suclu") != null && e.Find("suclu").User, "deneme sahnesi okunmadı");
                    Same(e.Find("eski").Title, Call(u, "Culprit"));
                    s.SameOnAll = true;
                    Same(e.Find("suclu").Title, Call(u, "Culprit"));
                });
            });
        }

        // ---- ekran kimliği yeniden sorulur ----
        static void EkranKimligiYenidenSorulurTest()
        {
            Same("False False True False", string.Join(" ", MonitorInfo.AskAgain(false, 0, 9000), MonitorInfo.AskAgain(true, 0, 500),
                MonitorInfo.AskAgain(true, 3, 2500), MonitorInfo.AskAgain(true, 10, 9000)));
            if (MonitorInfo.All().Count == 0) return;
            var real = MonitorInfo.ReadIds;
            int told = 0;
            Action tell = delegate { told++; };
            MonitorInfo.Identified += tell;
            try
            {
                MonitorInfo.ReadIds = delegate { return new Dictionary<string, KeyValuePair<string, string>>(); };
                MonitorInfo.Forget();
                MonitorInfo m = MonitorInfo.All()[0];
                Same(m.Dev, m.Id, "okunamayan kimlik yerine aygıt adı");
                MonitorInfo.ReadIds = delegate
                {
                    return new Dictionary<string, KeyValuePair<string, string>> { { m.Dev, new KeyValuePair<string, string>("KALICI", "Model") } };
                };
                True(Until(5, delegate { return MonitorInfo.All()[0].Id == "KALICI"; }), "başarısız sorgu oturum boyunca kaldı");
                Same(1, told, "arayüze haber verilmedi");
            }
            finally
            {
                MonitorInfo.Identified -= tell;
                MonitorInfo.ReadIds = real;
                MonitorInfo.Forget();
            }
        }
    }
}
