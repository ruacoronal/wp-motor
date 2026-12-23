using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Text.RegularExpressions;

namespace WpMotor
{
    /// <summary>Ek paket istemeyen birim testleri. Adı "Test" ile biten her statik yöntem çalıştırılır.</summary>
    static partial class Testler
    {
        static string root;

        static int Main(string[] a)
        {
            if (a.Length == 3 && a[0] == "--dene") return Trial.Child(a[1], a[2]); // sahne denemesi kendi sürecini açar
            if (a.Length == 3 && a[0] == "--sessiz") return FakeSetup(a[2]); // OtaBaslatmaTest bu dosyayı kurulum programı yerine çalıştırır
            Console.OutputEncoding = System.Text.Encoding.UTF8;
            // Beklenen metinlerde ondalık ayracı virgül; İngilizce Windows'ta (GitHub) da aynı sonuç çıksın.
            System.Globalization.CultureInfo.DefaultThreadCurrentCulture = System.Threading.Thread.CurrentThread.CurrentCulture =
                System.Globalization.CultureInfo.GetCultureInfo("tr-TR");
            root = a.Length > 0 ? a[0] : Directory.GetCurrentDirectory();
            Settings.Root = Path.Combine(Path.GetTempPath(), "wpmotor-test-" + Guid.NewGuid().ToString("N"));
            int bad = 0, all = 0;
            // Motor testleri sonda: motorun iş parçacığı ortak ayar klasörünü okur, kendi klasörünü açan testlerle yan yana çalışamaz.
            foreach (MethodInfo m in typeof(Testler).GetMethods(BindingFlags.Static | BindingFlags.NonPublic) .OrderBy(delegate(MethodInfo x)
            {
                return x.Name.StartsWith("Motor");
            }))
            {
                if (!m.Name.EndsWith("Test") || a.Length > 1 && !a.Skip(1).Contains(m.Name)) continue; // adı verilenler
                all++;
                L.Init("tr");
                try
                {
                    m.Invoke(null, null);
                    Console.WriteLine("geçti   " + m.Name);
                }
                catch (TargetInvocationException e)
                {
                    bad++;
                    Console.WriteLine("KALDI   " + m.Name + ": " + e.InnerException.Message);
                }
            }
            StopMotor();
            if (Directory.Exists(Settings.Root)) Directory.Delete(Settings.Root, true);
            Console.WriteLine(bad == 0 ? all + " testin hepsi geçti." : bad + "/" + all + " test kaldı.");
            return bad;
        }

        static void Same(object want, object got, string what = "")
        {
            if (!Equals(want, got)) throw new Exception(what + " beklenen <" + want + ">, gelen <" + got + ">");
        }

        static void True(bool ok, string what) { if (!ok) throw new Exception(what); }

        // ---- kurulum ----
        static Stream Zip(params string[] files)
        {
            var m = new MemoryStream();
            using (var z = new System.IO.Compression.ZipArchive(m, System.IO.Compression.ZipArchiveMode.Create, true))
                foreach (string f in files)
                    using (var w = new StreamWriter(z.CreateEntry(f).Open())) w.Write("paket " + f);
            m.Position = 0;
            return m;
        }

        /// <summary>Kur, güncelle, kaldır. Kayıtlar ve kısayollar gerçek yerlerine değil, geçici yerlere yazılır.</summary>
        static void KurulumTest()
        {
            string dir = Path.Combine(Settings.Root, "kur"), old = Path.Combine(dir, "eski"), to = Path.Combine(dir, "yeni");
            string menu = Path.Combine(dir, "menu"), desk = Path.Combine(dir, "masa"), self = Path.Combine(dir, "kur.exe");
            Directory.CreateDirectory(Path.Combine(old, "veri"));
            Directory.CreateDirectory(Path.Combine(old, "sahneler"));
            File.WriteAllText(Path.Combine(old, "veri", "ayarlar.json"), "ayar");
            File.WriteAllText(Path.Combine(old, "sahneler", "benim.glsl"), "benim");
            File.WriteAllText(Path.Combine(old, "sahneler", "a.glsl"), "eski a");
            File.WriteAllText(self, "kurucu");
            string link = Path.Combine(menu, "WP MOTOR.lnk"), icon = Path.Combine(desk, "WP MOTOR.lnk"), exe = Path.Combine(to, Installer.Exe);
            Directory.CreateDirectory(desk);
            Registration.Root = "Software\\WpMotorTest-" + Guid.NewGuid().ToString("N");
            string p1 = Installer.Programs, p2 = Installer.Desktop;
            Func<string> r = Installer.RunningFolder;
            Action c = Installer.CloseRunning;
            Action<string> launch = Installer.Launch;
            var launched = new List<string>();
            try
            {
                Installer.Programs = menu;
                Installer.Desktop = desk;
                Installer.RunningFolder = delegate { return old; };
                Installer.CloseRunning = delegate { };
                Installer.Launch = delegate(string f) { launched.Add(f); };
                Same(null, Installer.Installed);
                var o = new Installer.Options { Folder = to, OnDesktop = true };
                Installer.Install(o, Zip(Installer.Exe, "sahneler/a.glsl", "sahneler/b.glsl"), self, "1.0.0", delegate { });
                Same(to, Installer.Installed);
                Same("ayar", File.ReadAllText(Path.Combine(to, "veri", "ayarlar.json")), "ayarlar taşınmadı");
                Same("benim", File.ReadAllText(Path.Combine(to, "sahneler", "benim.glsl")));
                Same("paket sahneler/a.glsl", File.ReadAllText(Path.Combine(to, "sahneler", "a.glsl")));
                True(File.Exists(link) && File.Exists(icon), "kısayol yok");
                True(Registration.HasFiles(exe) && Registration.StartsWithWindows(exe), "kayıt yok");
                Same("WpMotor.Video", Registration.Read("WpMotor\\Capabilities\\FileAssociations", ".mp4"));

                // Güncelleme: ayarlar kalır, yeni sürümde olmayan sahne gider, kapatılan seçenekler kalkar.
                Installer.RunningFolder = delegate { return to; };
                File.WriteAllText(Path.Combine(to, "veri", "ayarlar.json"), "yeni ayar");
                o.OnDesktop = o.WithWindows = o.Files = false;
                launched.Clear();
                Installer.Install(o, Zip(Installer.Exe, "sahneler/a.glsl"), self, "1.1.0", delegate { });
                Same(exe, string.Join("|", launched), "açık olan program yeniden açılmadı");
                Same("yeni ayar", File.ReadAllText(Path.Combine(to, "veri", "ayarlar.json")));
                True(!File.Exists(Path.Combine(to, "sahneler", "b.glsl")) && File.Exists(Path.Combine(to, "sahneler", "benim.glsl")),
                    "sahneler karıştı");
                True(!File.Exists(icon) && !Registration.HasFiles(exe) && !Registration.StartsWithWindows(exe), "kapatılan seçenek kaldı");
                Same(to, Installer.Own(to));
                Same(Path.Combine(old, "WP MOTOR"), Installer.Own(old));

                Installer.Uninstall(to, false);
                True(!File.Exists(exe) && !File.Exists(link) && Installer.Installed == null, "kaldırılmadı");
                True(File.Exists(Path.Combine(to, "veri", "ayarlar.json")) && File.Exists(Path.Combine(to, "sahneler", "benim.glsl")),
                    "ayarlar silindi");
                Installer.Install(o, Zip(Installer.Exe), self, "1.1.0", delegate { });
                Installer.Uninstall(to, true);
                True(!Directory.Exists(to), "klasör kaldı");
                True(File.Exists(Path.Combine(old, "veri", "ayarlar.json")), "eski kopyaya dokunuldu");
            }
            finally
            {
                Installer.Programs = p1;
                Installer.Desktop = p2;
                Installer.RunningFolder = r;
                Installer.CloseRunning = c;
                Installer.Launch = launch;
                Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(Registration.Root, false);
                Registration.Root = "Software";
            }
        }

        static void KurulumKlasorDisinaYazmazTest()
        {
            Same(null, Installer.Inside("C:\\a\\b", "..\\x.dll"));
            Same(null, Installer.Inside("C:\\a\\b", "C:\\Windows\\x.dll"));
            Same(null, Installer.Inside("C:\\a\\b", "..\\bc\\x"));
            Same("C:\\a\\b\\c\\x", Installer.Inside("C:\\a\\b", "c\\x"));
        }

        static void DosyaDevriTest()
        {
            string box = Handoff.Box;
            Handoff.Box = Path.Combine(Path.GetTempPath(), "wpmotor-ac-test.txt");
            try
            {
                Handoff.Leave("C:\\çiçek\\ığ.mp4");
                Same("C:\\çiçek\\ığ.mp4", Handoff.Take());
                Same(null, Handoff.Take());
            }
            finally { Handoff.Box = box; }
        }

        // ---- widget'tan açılan yerler ----
        static void HavaSayfasiTest()
        {
            var list = new List<Place>
            {
                new Place { Name = "Kadıköy", Region = "Yalova", District = "Yalova", Country = "TR", Lat = 40.63, Lon = 29.24 },
                new Place { Name = "Kadıköy", Region = "İstanbul", District = "Kadıköy İlçesi", Country = "TR", Lat = 40.99, Lon = 29.03 },
                new Place { Name = "Ankara", Region = "Ankara", Country = "TR", Lat = 39.92, Lon = 32.85 },
                new Place { Name = "Paris", Region = "Île-de-France", Country = "FR", Lat = 48.85, Lon = 2.35 }
            };
            Func<string, List<Place>> search = delegate(string q)
            {
                return list.Where(delegate(Place x) { return x.Name == q; }).ToList();
            };
            const string mgm = "https://www.mgm.gov.tr/tahmin/il-ve-ilceler.aspx?il=";
            Same(mgm + "Istanbul&ilce=Kadikoy", Links.Forecast(new Place { Name = "Kadıköy", Lat = 41, Lon = 29.03 }, search));
            Same(mgm + "Ankara", Links.Forecast(new Place { Name = "Ankara", Lat = 39.9, Lon = 32.8 }, search));
            Same("https://www.yr.no/en/forecast/daily-table/48.85,2.35", Links.Forecast(list[3], search));
            Same("https://www.yr.no/en/forecast/daily-table/39.90,32.80", Links.Forecast(new Place { Lat = 39.9, Lon = 32.8 }, search));
            Same("Sanliurfa Cigli Igdir", Links.Plain("Şanlıurfa Çiğli Iğdır"));
        }

        static void SaatVeTarihAyriYereGiderTest()
        {
            foreach (string where in new[] { "0", "1" })
            {
                WidgetCfg c = WKind.Of("saat").New();
                c.Set("tarih", where);
                Sheet s = Sheet.Draw(c, new Settings().Normalize(), DateTime.Now, 1);
                float w = c.Units.Width / 2, h = c.Units.Height;
                Same("git:takvim", s.Hits.First(delegate(Hit q) { return q.R.Contains(w, where == "0" ? 20 : h - 12); }).Act);
                Same("git:alarm", s.Hits.First(delegate(Hit q) { return q.R.Contains(w, where == "0" ? h - 40 : 40); }).Act);
            }
            WidgetCfg t = WKind.Of("takvim").New();
            Sheet k = Sheet.Draw(t, new Settings().Normalize(), new DateTime(2026, 12, 22), 1);
            Same("git:takvim", k.Hits.First(delegate(Hit q) { return q.R.Contains(40, 70); }).Act);
            True(k.Hits.Count(delegate(Hit q) { return q.Act.StartsWith("yaz:gun"); }) == 31, "gün notları kayboldu");
        }

        // ---- şu an çalan: video arama ----
        /// <summary>Beyaz sayfa, sabit yazılar, bir video ve yanıp sönen küçük bir simge.</summary>
        static byte[] Sayfa(Rectangle video, int frame, int w, int h, bool dark)
        {
            var px = new byte[w * h * 4];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int v = dark ? 18 : 250;
                    if (y > h - 25 && x % 7 < 4 && y % 4 < 2) v = 90; // yazı
                    if (x > w - 45 && x < w - 6 && y % 20 < 12) v = 130; // yandaki küçük resimler
                    if (x < 6 && y < 6) v = frame % 2 * 200;
                    if (video.Contains(x, y))
                        v = (int)(120 + 90 * Math.Sin(x * .21 + frame * .9) * Math.Cos(y * .17 - frame * .7));
                    int k = (y * w + x) * 4;
                    px[k] = px[k + 1] = px[k + 2] = (byte)v;
                }
            return px;
        }

        static Rectangle Ara(VideoFinder f, Rectangle video, int from, int n, bool dark)
        {
            for (int i = from; i < from + n; i++) f.Feed(Sayfa(video, i, 240, 135, dark), 240, 135);
            return f.Found;
        }

        static void Yakin(Rectangle want, Rectangle got)
        {
            True(Math.Abs(want.Left - got.Left) <= 1 && Math.Abs(want.Top - got.Top) <= 1 && Math.Abs(want.Right - got.Right) <= 1
                && Math.Abs(want.Bottom - got.Bottom) <= 1, "beklenen " + want + ", bulunan " + got);
        }

        static void VideoYeriBulunurTest()
        {
            var a = new Rectangle(14, 20, 142, 80);
            Yakin(a, Ara(new VideoFinder(), a, 0, 30, false));
            Yakin(a, Ara(new VideoFinder(), a, 0, 30, true));
            var f = new VideoFinder();
            Ara(f, a, 0, 30, false);
            var b = new Rectangle(40, 30, 96, 54);
            Yakin(b, Ara(f, b, 30, 90, false)); // video küçülüp yer değiştirdi
        }

        static void DurgunSayfadaVideoYokTest()
        {
            True(Ara(new VideoFinder(), Rectangle.Empty, 0, 40, false).IsEmpty, "durgun sayfa video sanıldı");
            True(Ara(new VideoFinder(), new Rectangle(20, 60, 200, 8), 0, 40, false).IsEmpty, "ilerleme çubuğu video sanıldı");
            True(Ara(new VideoFinder(), new Rectangle(90, 10, 40, 90), 0, 40, false).IsEmpty, "dikey reklam video sanıldı");
        }

        static void VideoPenceresiEslesirTest()
        {
            True(Players.Mentions("Kedi  Belgeseli - YouTube - Google Chrome", "Kedi Belgeseli"), "başlık eşleşmedi");
            True(!Players.Mentions("Gelen Kutusu - Posta - Google Chrome", "Kedi Belgeseli"), "başka sekme eşleşti");
            True(!Players.Mentions("Herhangi bir sayfa", ""), "adsız medya eşleşti");
            True(!Players.Mentions("Mutfak tarifleri - Edge", "Mu"), "iki harflik ad kelime içinde eşleşti");
            True(Players.IsBrowser("MSEDGE") && !Players.IsBrowser("vlc"), "tarayıcı ayrımı");
        }

        // ---- ayarlar ----
        static void AyarGidisDonusTest()
        {
            var s = new Settings { Fps = 60, Lang = "en", City = "Örnek \"Şehir\"" }.Normalize();
            s.RunOn("A", false);
            s.ShowWidgetsOn("B", false);
            s.Set("neon", "uHiz", new[] { 1.5f });
            s.Widgets = new List<WidgetCfg> { WKind.Of("not").New() };
            s.Widgets[0].Set("metin", "bir\niki");
            Settings t = Settings.Parse(s.ToJson());
            Same(60, t.Fps);
            Same("en", t.Lang);
            Same(s.City, t.City);
            Same(false, t.RunsOn("A"));
            Same(false, t.WidgetsOn("B"));
            Same(1.5f, t.Get("neon", "uHiz")[0]);
            Same("bir\niki", t.Widgets[0].Get("metin"));
            Same(s.ToJson(), t.ToJson());
        }

        static void BozukAyarTest()
        {
            foreach (string bad in new[] { "", "{", "null", "[]", "{}", "{\"Quality\":", "merhaba" })
                True(Settings.Parse(bad) == null, bad);
        }

        static void GecersizDegerlerDuzelirTest()
        {
            Settings s = Settings.Parse("{\"Quality\":99,\"Fps\":17,\"Soft\":-4,\"Lang\":\"xx\",\"WRadius\":1e9,\"Off\":null,\"WOff\":null,\"Favs\":null,"
                + "\"DayScenes\":[null],\"Widgets\":[null,{\"Kind\":\"yok\"},{\"Kind\":\"saat\",\"X\":7,\"Scale\":90,\"Size\":\"Q\",\"Opt\":null},"
                + "{\"Id\":\"a\",\"Kind\":\"not\"},{\"Id\":\"a\",\"Kind\":\"not\"}]}");
            Same(1, s.Quality);
            Same(-1, s.Fps);
            Same(0f, s.Soft);
            Same("", s.Lang);
            Same(60f, s.WRadius);
            Same(4, s.DayScenes.Length);
            Same(true, s.RunsOn("A"));
            Same(3, s.Widgets.Count, "widget sayısı");
            Same(3, s.Widgets.Select(delegate(WidgetCfg c) { return c.Id; }).Distinct().Count(), "kimlikler");
            Same(1f, s.Widgets[0].X);
            Same(2.5f, s.Widgets[0].Scale);
            Same("M", s.Widgets[0].Size);
        }

        static void DosyayaYazmaTest()
        {
            new Settings { City = "Bir" }.Normalize().Save();
            new Settings { City = "İki" }.Normalize().Save();
            Same("İki", Settings.Load().City);
            string f = Path.Combine(Settings.Root, "veri", "ayarlar.json");
            File.WriteAllText(f, "yarım kalmış {");
            Same("Bir", Settings.Load().City); // son sağlam yedek
            True(File.Exists(f + ".bozuk"), "bozuk dosyanın kopyası saklanmadı");
        }

        static void EkranBasinaTest()
        {
            var s = new Settings().Normalize();
            s.RunOn("1", false);
            s.RunOn("1", false);
            Same(1, s.Off.Count);
            Same(true, s.RunsOn("2"));
            s.RunOn("1", true);
            Same(true, s.RunsOn("1"));
            s.ShowWidgetsOn("2", false);
            Same(true, s.WidgetsOn("1"));
            Same(false, s.WidgetsOn("2"));
            s.WHide = true;
            Same(false, s.WidgetsOn("1"));
        }

        static void EskiSaatAyariTasinirTest()
        {
            Settings s = Settings.Parse("{\"Quality\":1,\"Clock\":5,\"ClockStyle\":0,\"ClockSize\":1,\"Weather\":true}");
            Same("saat hava", string.Join(" ", s.Widgets.Select(delegate(WidgetCfg c) { return c.Kind; })));
            Same(0, Settings.Parse("{\"Quality\":1,\"Clock\":0}").Widgets.Count);
        }

        // ---- widget'lar ----
        static readonly Size[] screens =
        {
            new Size(1920, 1080), new Size(2560, 1440), new Size(1080, 1920), new Size(3440, 1440), new Size(1366, 768)
        };

        static void YerlesimTersiTest()
        {
            foreach (Size z in screens)
                foreach (WKind k in WKind.All)
                {
                    WidgetCfg c = k.New();
                    c.X = .3f;
                    c.Y = .7f;
                    RectangleF r = Widgets.Place(c, z.Width, z.Height);
                    Widgets.MoveTo(c, r.X, r.Y, z.Width, z.Height);
                    RectangleF q = Widgets.Place(c, z.Width, z.Height);
                    True(Math.Abs(r.X - q.X) < .1 && Math.Abs(r.Y - q.Y) < .1, k.Id + " " + z);
                    True(q.X >= 0 && q.Y >= 0 && q.Right <= z.Width + 1 && q.Bottom <= z.Height + 1, k.Id + " ekran dışında " + z);
                }
        }

        static bool Overlap(List<WidgetCfg> l, Size z)
        {
            var r = l.Select(delegate(WidgetCfg c)
            {
                RectangleF q = Widgets.Place(c, z.Width, z.Height);
                q.Inflate(-1, -1);
                return q;
            }).ToList();
            for (int i = 0; i < r.Count; i++)
                for (int j = i + 1; j < r.Count; j++)
                    if (r[i].IntersectsWith(r[j])) return true;
            return false;
        }

        static void OtomatikHizalamaTest()
        {
            var rnd = new Random(7);
            string[] kinds = { "saat", "hava", "takvim", "not", "liste", "sistem", "kontrol" };
            foreach (Size z in new[] { screens[0], screens[1], screens[3] })
                for (int n = 0; n < 40; n++)
                {
                    var l = kinds.Select(delegate(string k)
                    {
                        WidgetCfg c = WKind.Of(k).New();
                        c.X = (float)rnd.NextDouble();
                        c.Y = (float)rnd.NextDouble();
                        return c;
                    }).ToList();
                    Align.Tidy(l, z.Width, z.Height);
                    True(!Overlap(l, z), "hizalanan widget'lar üst üste: " + z + " deneme " + n);
                    WidgetCfg m = l[n % l.Count];
                    m.X = (float)rnd.NextDouble();
                    m.Y = (float)rnd.NextDouble();
                    Align.Settle(l, m, z.Width, z.Height);
                    True(!Overlap(l, z), "bırakılan widget üst üste: " + z + " deneme " + n);
                }
        }

        static void WidgetCizimleriTest()
        {
            Weather.Sample(1);
            Sys.Fake();
            Controls.Fake();
            Care.Fake();
            foreach (string lang in new[] { "tr", "en" })
            {
                L.Init(lang);
                foreach (WKind k in WKind.All)
                    foreach (char size in k.Sizes)
                        for (int theme = 0; theme < 4; theme++)
                        {
                            var s = new Settings { WTheme = theme }.Normalize();
                            WidgetCfg c = k.New();
                            c.Size = size.ToString();
                            try
                            {
                                using (Sheet.Draw(c, s, new DateTime(2026, 12, 22, 9, 41, 7), 1.33f) as IDisposable) { }
                            }
                            catch (Exception e) { throw new Exception(lang + " " + k.Id + size + " tema " + theme + ": " + e); }
                        }
            }
        }

        /// <summary>Yazı büyüyünce hiçbir widget'ta taşma olmaz, küçülünce hepsi küçülür.</summary>
        static void YaziBoyutuTest()
        {
            Weather.Sample(1);
            Sys.Fake();
            Controls.Fake();
            Care.Fake();
            foreach (WKind k in WKind.All)
                foreach (char size in k.Sizes)
                {
                    WidgetCfg c = k.New();
                    c.Size = size.ToString();
                    foreach (float text in new[] { .7f, 1, 1.5f, 2 })
                    {
                        c.Text = text;
                        Sheet s = Sheet.Draw(c, new Settings().Normalize(), new DateTime(2026, 12, 22, 9, 41, 7), 1);
                        True(text >= 1 ? s.Grown >= 1 && s.Grown <= text + .01f : s.Grown <= 1, k.Id + size + " " + text + ": " + s.Grown);
                        foreach (Hit h in s.Hits)
                            True(h.R.Width > 0 && h.R.Height > 0, k.Id + size + " " + text + " boş düğme " + h.Act);
                        s.Color.Dispose();
                        if (s.Mask != null) s.Mask.Dispose();
                    }
                }
            c1.Text = 1.8f;
            Same(1.8f, c1.Copy().Text);
            Same(2f, Settings.Parse("{\"Quality\":1,\"Widgets\":[{\"Kind\":\"not\",\"Text\":9}]}").Widgets[0].Text);
        }

        static readonly WidgetCfg c1 = new WidgetCfg();

        /// <summary>Penceredeki her renk açık temada karşılık bulmalı; yoksa koyu bir parça açık zeminde kalır.</summary>
        static void AcikTemaRenkleriTest()
        {
            string x = File.ReadAllText(Path.Combine(root, "src", "pencere.xaml")) + File.ReadAllText(Path.Combine(root, "kurulum", "kurulum.xaml"));
            var missing = Regex.Matches(x, "(?<=\")#[0-9A-Fa-f]{6,8}(?=\")").Cast<Match>().Select(delegate(Match m) { return m.Value;
                }).Distinct() .Where(delegate(string c)
            {
                return !Theme.Map.ContainsKey(c) && c != "#B0131316" && c != "#A0131316";
            }).ToList();
            True(missing.Count == 0, "karşılığı olmayan renkler: " + string.Join(" ", missing));
            Theme.Init("light");
            Same(true, Theme.Light);
            True(!Theme.Xaml(x).Contains("\"#FF131316\""), "koyu zemin kaldı");
            Theme.Init("dark");
            Same(x, Theme.Xaml(x));
            Same("dark", Settings.Parse("{\"Quality\":1,\"Theme\":\"mor\"}").Theme);
            Same("", Settings.Parse("{\"Quality\":1,\"Theme\":\"\"}").Theme);
        }

        static void TarihTest()
        {
            Same(new DateTime(2027, 3, 5), Sheet.ParseDate(" 5.3.2027 "));
            Same(new DateTime(2027, 3, 5, 18, 30, 0), Sheet.ParseDate("5.3.2027 18:30"));
            foreach (string bad in new[] { null, "", "32.13.2026", "yarın", "29.02.2027" })
                True(Sheet.ParseDate(bad) == null, "kabul edildi: " + bad);
        }

        static void ResmiTatilTest()
        {
            Same("Cumhuriyet Bayramı", Widgets.Holiday(new DateTime(2026, 10, 29)));
            Same(null, Widgets.Holiday(new DateTime(2026, 10, 30)));
        }

        // ---- gün ve güneş ----
        static void GununBolumuTest()
        {
            Same(0, Engine.DayPart(3, -.4f));
            Same(1, Engine.DayPart(40, 0));
            Same(2, Engine.DayPart(3, .4f));
            Same(3, Engine.DayPart(-20, .9f));
        }

        static void GunesTest()
        {
            Weather.Lat = 41;
            Weather.Lon = 29;
            DateTime noon = new DateTime(2026, 6, 21, 10, 5, 0, DateTimeKind.Utc).ToLocalTime();
            float[] s = Engine.Sun(noon);
            True(Math.Abs(s[0] - 72.4) < 1, "yaz gündönümünde öğle yüksekliği " + s[0]);
            True(Engine.Sun(noon.AddHours(12))[0] < -20, "gece yarısı güneş ufkun üstünde");
        }

        // ---- sahneler ----
        static SceneDef[] Scenes()
        {
            return Directory.GetFiles(Path.Combine(root, "sahneler"), "*.glsl").Select(new Func<string, SceneDef>(SceneDef.Load)).ToArray();
        }

        static void SahnelerOkunurTest()
        {
            SceneDef[] all = Scenes();
            True(all.Length >= 22, "sahne sayısı " + all.Length);
            foreach (SceneDef d in all)
            {
                True(d.Name != d.Id && d.Desc != "", d.Id + ": ad ya da açıklama yok");
                True(d.Tags.Count > 0, d.Id + ": etiket yok");
                True(d.Passes.Count > 0, d.Id + ": geçiş yok");
                foreach (Param p in d.Params)
                {
                    True(!string.IsNullOrEmpty(p.Label), d.Id + "/" + p.Name + ": etiketi yok");
                    True(p.Kind != "slider" || p.Def[0] >= p.Min && p.Def[0] <= p.Max, d.Id + "/" + p.Name + ": varsayılan aralık dışında");
                }
            }
            foreach (string id in new Settings().Normalize().DayScenes)
                True(all.Any(delegate(SceneDef d) { return d.Id == id; }), "gün planında olmayan sahne " + id);
        }

        // ---- dil ----
        static void DilSecimiTest()
        {
            CultureInfo tr = CultureInfo.GetCultureInfo("tr-TR"), en = CultureInfo.GetCultureInfo("en-US"), de = CultureInfo.GetCultureInfo("de-DE");
            L.Init("", en, tr, tr);
            Same("tr", L.Code);
            L.Init("", tr, en, tr);
            Same("en", L.Code);
            Same("en-US", L.Culture.Name);
            L.Init("", de, de, de);
            Same("en", L.Code);
            L.Init("tr", en, en, en);
            Same("tr", L.Code);
            L.Init("en", tr, tr, CultureInfo.GetCultureInfo("en-GB"));
            Same("en-GB", L.Culture.Name);
            Same("50%", L.Percent(50));
            L.Init("tr");
            Same("%50", L.Percent(50));
        }

        // ---- oyunlar ----
        static double Autoplay(string id, int seed, double sec, out Game g)
        {
            g = Game.New(id, seed);
            double t = 0;
            for (; t < sec && !g.Over; t += 1 / 60.0)
            {
                Ornek.Pilot(g);
                g.Step(1 / 60.0);
            }
            return t;
        }

        /// <summary>Basit bir oyuncu her oyunda bir süre dayanabilmeli; yoksa trafik yolu kapatıyor demektir.</summary>
        static void OyunlarOynanabilirTest()
        {
            foreach (string id in Game.Ids)
            {
                double all = 0;
                for (int seed = 1; seed <= 12; seed++)
                {
                    Game g;
                    all += Autoplay(id, seed, 90, out g);
                    True(g.Score > 0, id + " puan vermiyor");
                }
                True(all / 12 > 25, id + " ortalama " + (all / 12).ToString("0.0") + " sn sürdü");
            }
        }

        /// <summary>Hiçbir şey yapmayan oyuncu sonunda kaybetmeli.</summary>
        static void OyunlarBiterTest()
        {
            foreach (string id in Game.Ids)
            {
                Game g = Game.New(id, 3);
                for (int k = 0; k < 60 * 300 && !g.Over; k++) g.Step(1 / 60.0);
                True(g.Over, id + " bitmiyor");
                double s = g.Score;
                g.Left = g.Fire = true;
                for (int k = 0; k < 120; k++) g.Step(1 / 60.0);
                Same(s, g.Score, id + " bittikten sonra puan yazıyor");
            }
        }

        static void TrafikYoluKapatmazTest()
        {
            for (int seed = 1; seed <= 30; seed++)
            {
                var d = new Drive(seed);
                for (int k = 0; k < 60 * 120; k++)
                {
                    d.Cars.RemoveAll(delegate(Drive.Car c) { return c.Z < Drive.Z0 + 1; }); // çarpmadan izler
                    d.Step(1 / 60.0);
                    foreach (Drive.Car c in d.Cars)
                    {
                        int lanes = d.Cars.Where(delegate(Drive.Car o) { return Math.Abs(o.Z - c.Z) < 1.2f; }).Select(delegate(Drive.Car o)
                        {
                            return (int)Math.Round(o.To / Drive.Lane + 1.5f);
                        }).Distinct().Count();
                        True(lanes < 4, "yol kapandı, tohum " + seed);
                    }
                }
            }
        }

        static void OyunTuslariTest()
        {
            foreach (int k in new[] { (int)'W', 'A', 'S', 'D', 'P', 0x20, 0x0D, 0x1B, 0x25, 0x26, 0x27, 0x28 })
                True(Engine.IsGameKey(k), "tuş " + k);
            // Oyunun kullanmadığı tuşlar masaüstünde her zamanki işini yapar.
            foreach (int k in new[] { (int)'Q', 'E', 0x09, 0x10, 0x11, 0x12, 0x5B, 0x2E, 0x70, 0xAD, 0x400 })
                True(!Engine.IsGameKey(k), "tuş " + k);
        }

        static void SahneOyunlariTest()
        {
            foreach (SceneDef d in Scenes())
            {
                Match m = Regex.Match(d.Source, @"@oyun ([\w ]+)");
                Same(m.Success ? m.Groups[1].Value.Trim() : "", string.Join(" ", d.Games), d.Id);
                Same(d.Games.Count > 0, d.Tags.Contains("oyun"), d.Id);
            }
            Same("surus", Scenes().First(delegate(SceneDef d) { return d.Id == "neon"; }).Games[0]);
            Same(0, SceneDef.Parse("x", "// @oyun olmayan").Games.Count);
            Same("tilt,kus", string.Join(",", SceneDef.Parse("x", "// @oyun tilt olmayan kus tilt").Games));
        }

        /// <summary>Aynı Windows nesnesini iki ayrı ComImport sınıfı açarsa ikincisi çöker (ses ayarı böyle bozulmuştu).</summary>
        static void ComSiniflariTekTest()
        {
            var twice = typeof(Engine).Assembly.GetTypes().Where(delegate(Type t) { return t.IsClass && t.IsImport; }) .GroupBy(delegate(Type t)
            {
                return t.GUID;
            }).Where(delegate(IGrouping<Guid, Type> g) { return g.Count() > 1; }).ToList();
            True(twice.Count == 0, twice.Count + " sınıf iki kez tanımlı");
        }

        static IEnumerable<string> Texts()
        {
            var call = new Regex("\\bL\\.(?:T|N|F)\\(\"((?:\\\\.|[^\"\\\\])*)\"");
            foreach (string f in Directory.GetFiles(Path.Combine(root, "src"),
                "*.cs").Concat(Directory.GetFiles(Path.Combine(root, "kurulum"), "*.cs")))
                foreach (Match m in call.Matches(File.ReadAllText(f))) yield return Unescape(m.Groups[1].Value);
            var attr = new Regex(" (?:Text|Content|ToolTip|AutomationProperties\\.Name)=\"([^\"{]+)\"");
            foreach (Match m in attr.Matches(File.ReadAllText(Path.Combine(root, "src", "pencere.xaml"))
                + File.ReadAllText(Path.Combine(root, "kurulum", "kurulum.xaml"))))
                yield return WebUtility.HtmlDecode(m.Groups[1].Value);
            // Açılır kutuların ve düğme sıralarının seçenekleri, çevirisi çizim anında yapılan listeler.
            var row = new Regex("(?:Combo|Seg)\\(\\s*new\\[\\] \\{([^}]*)\\}");
            var word = new Regex("\"((?:\\\\.|[^\"\\\\])*)\"");
            foreach (string f in Directory.GetFiles(Path.Combine(root, "src"), "*.cs"))
                foreach (Match m in row.Matches(File.ReadAllText(f)))
                    foreach (Match q in word.Matches(m.Groups[1].Value)) yield return Unescape(q.Groups[1].Value);
            foreach (string t in new[] { Rotations.Names, Fades.Names, SceneRule.KindNames, SceneRule.Values("gunes"), SceneRule.Values("hava"),
                SceneRule.Values("mevsim"), Shortcut.Names }.SelectMany(delegate(string[] l)
            {
                return l;
            })) yield return t;
            foreach (string t in Ui.Wishes) yield return t;
            foreach (Care.Kind k in Care.Kinds)
            {
                yield return k.Name;
                yield return k.Desc;
            }
            foreach (WKind k in WKind.All)
            {
                yield return k.Name;
                yield return k.Desc;
                foreach (WOpt o in k.Options)
                {
                    yield return o.Label;
                    foreach (string i in o.Items) yield return i;
                }
            }
            foreach (SceneDef d in Scenes())
            {
                yield return d.Name;
                yield return d.Desc;
                foreach (Param p in d.Params)
                {
                    yield return p.Label;
                    if (p.Options != null)
                        foreach (string o in p.Options) yield return o;
                }
            }
        }

        static string Unescape(string s) { return Regex.Unescape(s.Replace("\\\"", "\"")); }

        /// <summary>Türkçeye özgü bir metnin İngilizcesi yoksa pencerede Türkçe kalır.</summary>
        static void CeviriEksiksizTest()
        {
            Dictionary<string, string> en = L.Read("en.json");
            // Birçok şehrin adı iki dilde de aynı; yalnızca Türkçe harfliler zorunlu.
            var cities = WKind.Cities.Select(delegate(string c) { return c.Split('|')[0]; }).Where(delegate(string c)
            {
                return Regex.IsMatch(c, "^[A-Za-zã ]+$");
            }).ToList();
            var missing = Texts().Where(delegate(string t)
            {
                return Regex.IsMatch(t, "\\p{L}{2}") && !en.ContainsKey(t) && !same.Contains(t) && !cities.Contains(t);
            }).Distinct().ToList();
            True(missing.Count == 0, missing.Count + " metnin çevirisi yok: " + string.Join(" | ", missing));
        }

        // İki dilde de aynı yazılan metinler.
        static readonly HashSet<string> same = new HashSet<string>
        {
            "WP MOTOR", "Wi-Fi", "Bluetooth", "English", "Türkçe", "Ctrl+S", "Segoe UI", "Bahnschrift", "Cambria", "Century Gothic", "Consolas"
        };

        static void CeviriYerTutuculariTest()
        {
            var slot = new Regex("\\{\\d[^}]*\\}");
            foreach (KeyValuePair<string, string> p in L.Read("en.json"))
            {
                True(p.Value.Trim() != "", "boş çeviri: " + p.Key);
                if (p.Key.Contains("#")) continue;
                Func<string, string> slots = delegate(string s)
                {
                    return string.Join(",", slot.Matches(s).Cast<Match>().Select(delegate(Match m) { return m.Value.Substring(1, 1);
                        }).Distinct().OrderBy( delegate(string x)
                    {
                        return x;
                    }));
                };
                Same(slots(p.Key), slots(p.Value), p.Key);
                Same(p.Key.Count(delegate(char c) { return c == '|'; }), p.Value.Count(delegate(char c) { return c == '|'; }), p.Key);
            }
        }
    }
}
