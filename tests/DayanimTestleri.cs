using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace WpMotor
{
    /// <summary>Bozuk girdi, yarım kalan iş ve kaybolan aygıtlarla ilgili testler; kitaplık ve kurallar da burada.</summary>
    static partial class Testler
    {
        static string File_ { get { return Path.Combine(Settings.Root, "veri", "ayarlar.json"); } }

        /// <summary>Her test kendi boş ayar klasöründe çalışır; testlerin sırası sonucu değiştirmez.</summary>
        static void Fresh(Action test)
        {
            string old = Settings.Root;
            Settings.Root = Path.Combine(old, Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(Settings.Root, "veri"));
            try { test(); }
            finally { Settings.Root = old; }
        }

        // ---- bozuk sahneler ----
        static void BozukSahneFirlatmazTest()
        {
            string[] bad =
            {
                null, "", "#pass", "#pass A size=0x0", "#pass A size=x", "#pass A size=999999x9", "#pass points count=-5",
                "#pass points count=99999999999", "#pass A scale=NaN", "#pass A scale=", "#pass A size=h", "uniform float a; // @slider \"A\"",
                "uniform float a; // @slider \"A\" x y z", "uniform float a; // @select \"A\" \"\" 9999999999999",
                "uniform vec3 c; // @color \"C\" #zz", "uniform float t; // @toggle \"T\"", "uniform float a; // @bilinmeyen \"A\" 1",
                "// @order abc", "// @name", string.Concat(Enumerable.Repeat("#pass A\n", 200))
            };
            foreach (string s in bad)
            {
                SceneDef d = SceneDef.Parse("x", s);
                True(d.Passes.Count >= 1 && d.Passes.Count <= SceneDef.MaxPasses, "geçiş sayısı: " + s);
                foreach (PassDef p in d.Passes)
                    True(p.FixedW >= 0 && p.FixedW <= SceneDef.MaxSize && p.FixedH <= SceneDef.MaxSize && p.Scale >= .01f && p.Scale <= 4
                        && p.Count <= SceneDef.MaxPoints, "sınır dışı: " + s);
            }
            SceneDef w = SceneDef.Parse("x", "// @name A\nuniform float a; // @slider \"A\" x y z\nuniform float b; // @slider \"B\" 0 1 0.5\n");
            Same(1, w.Params.Count);
            True(w.Warning != null && w.Warning.Contains("2"), "satır bildirilmedi: " + w.Warning);

            // Gerçek sahneleri rastgele bozmak da hata fırlatmamalı.
            var rnd = new Random(5);
            foreach (string f in Directory.GetFiles(Path.Combine(root, "sahneler"), "*.glsl"))
                for (int k = 0; k < 20; k++)
                {
                    var s = new StringBuilder(File.ReadAllText(f));
                    for (int i = 0; i < 40; i++) s[rnd.Next(s.Length)] = (char)rnd.Next(32, 127);
                    SceneDef.Parse("x", s.ToString());
                }
        }

        static void HazirSahnelerUyarisizTest() { foreach (SceneDef d in Scenes()) True(d.Warning == null, d.Id + ": " + d.Warning); }

        // ---- ayar dosyası ----
        static void YedektenDonerTest()
        {
            Fresh(delegate
            {
                new Settings { City = "Bir" }.Normalize().Save();
                new Settings { City = "İki" }.Normalize().Save(); // ilk yedek burada alınır
                File.WriteAllText(File_, "yarım {");
                Settings s = Settings.Load();
                Same("Bir", s.City);
                Same(Settings.LoadResult.Restored, s.Loaded);

                // Yedek bir günde bir döner; aynı gün içindeki kayıtlar onu ezmez.
                s.City = "Üç";
                s.Save();
                Same("Bir", Settings.Parse(File.ReadAllText(File_ + ".yedek1")).City);
                for (int i = 0; i < 5; i++)
                {
                    File.SetLastWriteTimeUtc(File_ + ".yedek1", DateTime.UtcNow.AddDays(-2));
                    s.City = "gün" + i;
                    s.Save();
                }
                Same("gün3", Settings.Parse(File.ReadAllText(File_ + ".yedek1")).City);
                Same("gün1", Settings.Parse(File.ReadAllText(File_ + ".yedek3")).City);
                Same(Settings.Backups, Directory.GetFiles(Path.GetDirectoryName(File_), "*.yedek*").Length);

                // Yeni yedek alınamıyor (disk dolu gibi): eski yedekler silinmez, kayıt sürer.
                Directory.CreateDirectory(File_ + ".yedek");
                File.SetLastWriteTimeUtc(File_ + ".yedek1", DateTime.UtcNow.AddDays(-2));
                for (int i = 0; i < 4; i++) s.Save();
                Same(Settings.Backups, Directory.GetFiles(Path.GetDirectoryName(File_), "*.yedek*").Length);
            });
        }

        static void YedeksizBozukAyarTest()
        {
            Fresh(delegate
            {
                File.WriteAllText(File_, "{}");
                Settings s = Settings.Load();
                Same(Settings.LoadResult.Lost, s.Loaded);
                Same("{}", File.ReadAllText(File_ + ".bozuk"));
                Same(false, s.GamePause);
            });
        }

        /// <summary>Kilitli dosya varsayılanlarla ezilmemeli; kilit kalkınca gerçek ayarlar alınmalı.</summary>
        static void KilitliAyarEzilmezTest()
        {
            Fresh(delegate
            {
                new Settings { City = "Asıl" }.Normalize().Save();
                Settings s;
                using (new FileStream(File_, FileMode.Open, FileAccess.Read, FileShare.None))
                {
                    s = Settings.Load();
                    Same(Settings.LoadResult.Unreadable, s.Loaded);
                    Same(false, s.Retry());
                }
                s.City = "Yanlış";
                s.Save();
                Same("Asıl", Settings.Parse(File.ReadAllText(File_)).City);
                Same(true, s.Retry());
                Same("Asıl", s.City);
                s.City = "Yeni";
                s.Save();
                Same("Yeni", Settings.Load().City);
            });
        }

        static void AnlikKilitAyariKaybettirmezTest()
        {
            Fresh(delegate
            {
                new Settings { City = "Bir" }.Normalize().Save();
                var hold = new FileStream(File_, FileMode.Open, FileAccess.Read, FileShare.Read); // tarayıcı gibi: silinmesine izin vermez
                var t = new System.Threading.Thread(delegate()
                {
                    System.Threading.Thread.Sleep(80);
                    hold.Dispose();
                });
                t.Start();
                new Settings { City = "İki" }.Normalize().Save();
                t.Join();
                Same("İki", Settings.Load().City);
            });
        }

        static void YeniKurulumTest()
        {
            Fresh(delegate
            {
                Settings s = Settings.Load();
                Same(Settings.LoadResult.Ok, s.Loaded);
                Same(true, s.GamePause, "yeni kurulumda oyunda duraklama açık olmalı");
                Same(false, Settings.Parse("{\"Quality\":1}").GamePause, "eski kullanıcının davranışı değişmemeli");
            });
        }

        static void GorunumSifirlamaTest()
        {
            var s = new Settings { Lang = "en", Theme = "light", City = "İzmir", LocMode = 2, Fps = 30, Soft = 1, SameOnAll = true }.Normalize();
            s.Scores["surus"] = 1200;
            s.Rules.Add(new AppRule { App = "blender" });
            s.Widgets.Add(WKind.Of("not").New());
            string own = s.AddOwn("foto", "C:\\a.jpg");
            s.Set(own, "uParlak", new[] { .5f });
            int widgets = s.Widgets.Count;
            Settings n = s.LookReset();
            Same("en light İzmir 2 1200 1 " + widgets,
                string.Join(" ", n.Lang, n.Theme, n.City, n.LocMode, n.Scores["surus"], n.Rules.Count, n.Widgets.Count));
            Same(-1, n.Fps);
            Same(false, n.SameOnAll);
            Same(0, n.Params.Count);
            Same("C:\\a.jpg", n.GetFile(own));
            Same(30, s.Fps, "asıl ayarlar değişti");
        }

        // ---- açılış ve günlük ----
        static void GuvenliAcilisTest()
        {
            Fresh(delegate
            {
                Same(false, StartGuard.Enter());
                Same(false, StartGuard.Enter());
                Same(true, StartGuard.Enter(), "iki başarısız açılıştan sonra");
                Same(false, StartGuard.Enter(), "güvenli moddan sonra bir kez olağan açılış denenmeli");
                Same(true, StartGuard.Enter(), "o da başaramayınca");
                StartGuard.Passed();
                Same(false, StartGuard.Enter());
                StartGuard.Passed();
                StartGuard.Passed();
            });
        }

        static void GunlukSinirliTest()
        {
            Fresh(delegate
            {
                for (int i = 0; i < 150; i++) Log.Write("yer", new Exception("aynı"));
                Same(3, Regex.Matches(File.ReadAllText(Log.File_), "yer: ").Count);
                for (int i = 0; i < 60; i++) Log.Write("yer", new Exception(i + new string('x', 20000)));
                long all = Directory.GetFiles(Settings.Root, "hata*.txt").Sum(delegate(string f) { return new FileInfo(f).Length; });
                True(all < 2 * (Log.Limit + 25000), "günlük büyüdü: " + all);
                using (new FileStream(Log.File_, FileMode.Open, FileAccess.Read, FileShare.None))
                    Log.Write("kilitli", new Exception("a"));
            });
        }

        static void BeklemelerArtarTest()
        {
            for (int i = 0; i < 12; i++)
            {
                True(Engine.RestartDelay(i + 1) >= Engine.RestartDelay(i) && Engine.RestartDelay(i) <= 300, "motor " + i);
                True(Music.Backoff(i + 1) >= Music.Backoff(i) && Music.Backoff(i) <= 60, "müzik " + i);
            }
            Same(1, Music.Backoff(0));
        }

        // ---- ekranlar ----
        static void EkranKimligiTest()
        {
            Same("GSM5B09#5&1a2b&0&UID4353", DisplayIds.Short("\\\\?\\DISPLAY#GSM5B09#5&1a2b&0&UID4353#{e6f07b5f-ee97-4a90-b076-33f57bf4eaa7}"));
            Same("", DisplayIds.Short(""));
            Same("", DisplayIds.Short(null));

            var s = new Settings().Normalize();
            s.SetScene("\\\\.\\DISPLAY1", "neon");
            s.SetScene("\\\\.\\DISPLAY2", "ipek");
            s.SetScene("YENI2", "lav");
            s.RunOn("\\\\.\\DISPLAY1", false);
            s.ShowWidgetsOn("\\\\.\\DISPLAY2", false);
            s.Widgets.Clear();
            s.Widgets.Add(WKind.Of("saat").New());
            s.Widgets.Add(WKind.Of("not").New());
            s.Widgets[0].Mon = "\\\\.\\DISPLAY2";
            s.Widgets[1].Mon = "*";
            var map = new Dictionary<string, string> { { "\\\\.\\DISPLAY1", "YENI1" }, { "\\\\.\\DISPLAY2", "YENI2" } };
            Same(true, s.MoveDisplays(map));
            Same("neon lav", s.SceneFor("YENI1") + " " + s.SceneFor("YENI2"));
            Same(false, s.RunsOn("YENI1"));
            Same(false, s.WidgetsOn("YENI2"));
            Same("YENI2 *", s.Widgets[0].Mon + " " + s.Widgets[1].Mon);
            Same(false, s.MoveDisplays(map), "ikinci kez değişecek bir şey kalmamalı");
            Same(false, s.MoveDisplays(new Dictionary<string, string> { { "\\\\.\\DISPLAY1", "\\\\.\\DISPLAY1" } }));
        }

        static void YaymaDikdortgeniTest()
        {
            RECT u = Engine.Around(new[] { new RECT { L = 0, T = 0, R = 1920, B = 1080 }, new RECT { L = -2560, T = -200, R = 0, B = 1240 } });
            Same("-2560 -200 1920 1240", u.L + " " + u.T + " " + u.R + " " + u.B);
            Dictionary<string, SceneDef> all = Scenes().ToDictionary(delegate(SceneDef d) { return d.Id; });
            Same(true, Engine.CanSpan(all["foto"]));
            Same(true, Engine.CanSpan(all["video"]));
            Same(false, Engine.CanSpan(SceneDef.Parse("x", "#pass image scale=0.5\nvoid mainImage(out vec4 o, in vec2 p) { o = vec4(1.); }")));
        }

        // ---- güneş ve konum ----
        static void KonumTahminiTest()
        {
            Same(28.98, Weather.GuessLon(TimeZoneInfo.CreateCustomTimeZone("Turkey Standard Time", TimeSpan.FromHours(3), "a", "a")));
            Same(-75.0, Weather.GuessLon(TimeZoneInfo.CreateCustomTimeZone("x", TimeSpan.FromHours(-5), "a", "a")));
            Same(180.0, Weather.GuessLon(TimeZoneInfo.CreateCustomTimeZone("x", TimeSpan.FromHours(14), "a", "a")));
            double lat = Weather.Lat, lon = Weather.Lon;
            try
            {
                Same(false, Weather.TakeCity(new Settings { LocMode = 0, City = "Oslo", CityLat = 59.9, CityLon = 10.7 }));
                Same(true, Weather.TakeCity(new Settings { LocMode = 2, City = "Oslo", CityLat = 59.9, CityLon = 10.7 }));
                Same(59.9, Weather.Lat);
                Same("Oslo", Weather.At.Name);
            }
            finally
            {
                Weather.Lat = lat;
                Weather.Lon = lon;
                Weather.At = null;
            }
            Same("bogaz bulutlar col okyanus ufuk", string.Join(" ", Scenes().Where(delegate(SceneDef d)
            {
                return d.Uses.Contains("sun");
            }) .Select(delegate(SceneDef d) { return d.Id; }).OrderBy(delegate(string i) { return i; }, StringComparer.Ordinal)));
        }

        // ---- kitaplık ----
        static void KitaplikTasimaTest()
        {
            Settings s = Settings.Parse("{\"Quality\":1,\"Default\":\"video\",\"Files\":{\"video\":\"C:\\\\a.mp4\",\"foto\":\"C:\\\\b.jpg\",\"yagmur\":\"C:\\\\c.jpg\"},"
                + "\"Params\":{\"video/uParlak\":[0.5],\"foto/uParlak\":[0.7],\"yagmur/uArka\":[1]},\"Monitors\":{\"M1\":\"foto\",\"M2\":\"ipek\",\"*\":\"video\"},"
                + "\"Favs\":[\"foto\",\"neon\"],\"DayScenes\":[\"video\",\"neon\",\"foto\",\"lav\"]}");
            Same("@foto-1 @video-1", string.Join(" ",
                s.Library().Select(delegate(KeyValuePair<string, string> f) { return f.Key; }) .OrderBy(delegate(string k)
            {
                return k;
            }, StringComparer.Ordinal)));
            Same("C:\\a.mp4", s.GetFile("@video-1"));
            Same("C:\\c.jpg", s.GetFile("yagmur"));
            Same(.5f, s.Get("@video-1", "uParlak")[0]);
            True(s.Get("video", "uParlak") == null && s.Get("yagmur", "uArka") != null, "ayarlar karıştı");
            Same("@video-1 @foto-1 ipek @video-1", string.Join(" ", s.Default, s.SceneFor("M1"), s.SceneFor("M2"), s.SceneFor("*")));
            Same("@foto-1 neon", string.Join(" ", s.Favs));
            Same("@video-1 neon @foto-1 lav", string.Join(" ", s.DayScenes));
            Same(2, Settings.Parse(s.ToJson()).Library().Count, "ikinci okuma kitaplığı değiştirdi");

            Same("@foto-1", s.AddOwn("foto", "c:\\B.JPG"), "aynı dosya iki kez eklendi");
            Same("@foto-2", s.AddOwn("foto", "C:\\d.jpg"));
            s.RemoveOwn("@foto-1");
            Same("bogaz neon akşam", s.SceneFor("M1").Replace("@video-1", "bogaz") + " " + string.Join(" ", s.Favs) + " akşam");
            Same(null, s.Get("@foto-1", "uParlak"));
            Same(new Settings().DayScenes[2], s.DayScenes[2]);
            Same("foto", Settings.KindOf("@foto-12"));
        }

        /// <summary>Her kitaplık öğesi motorda ayrı bir sahne olur: kendi adı, dosyası ve ayarları vardır.</summary>
        static void KitaplikSahneleriTest()
        {
            Fresh(delegate
            {
                Directory.CreateDirectory(Engine.BuiltinDir);
                foreach (string f in new[] { "foto", "video", "ipek" })
                    File.Copy(Path.Combine(root, "sahneler", f + ".glsl"), Path.Combine(Engine.BuiltinDir, f + ".glsl"));
                string pic = Path.Combine(Settings.Root, "Tatil 2026.png");
                using (var b = new Bitmap(8, 4)) b.Save(pic);
                var s = new Settings().Normalize();
                var eng = new Engine(s);
                Same(3, eng.Scenes.Count);
                string id = s.AddOwn("foto", pic), gone = s.AddOwn("video", "C:\\yok\\film.mp4");
                eng.Reload();
                SceneDef d = eng.Find(id);
                Same("Tatil 2026 photo True", d.Title + " " + d.FileKind + " " + (d.Params.Count > 0));
                Same(pic, Engine.FileFor(s, d));
                Same(true, eng.Showable(d));
                Same(false, eng.Showable(eng.Find(gone)), "kaybolan dosya sırayla değişime girmemeli");
                Same(null, Engine.FileFor(s, eng.Find(gone)));
                eng.Reload();
                True(ReferenceEquals(d, eng.Find(id)), "değişmeyen öğe yeniden kuruldu");
                s.RenameOwn(id, "  Yaz tatili ");
                eng.Reload();
                Same("Yaz tatili", eng.Find(id).Title);
                True(ReferenceEquals(d, eng.Find(id)), "ad değişince sahne yeniden derlendi");
                Same("Yaz tatili", Settings.Parse(s.ToJson()).OwnName(id));
                s.RenameOwn(id, " ");
                eng.Reload();
                Same("Tatil 2026", eng.Find(id).Title);
                s.RenameOwn(id, "Silinecek");
                s.RemoveOwn(id);
                eng.Reload();
                Same(null, eng.Find(id));
                Same(null, s.OwnName(id), "ad geride kaldı");
                Same("a-b-c", Ui.FileNameOf("a/b:c."));
                Same("WP MOTOR", Ui.FileNameOf("???"));
            });
        }

        /// <summary>Okunamayan tek sahne dosyası galeriyi her saniye yeniden kurdurmamalı.</summary>
        static void KilitliSahneGaleriyiYenilemezTest()
        {
            Fresh(delegate
            {
                Directory.CreateDirectory(Engine.BuiltinDir);
                foreach (string f in Directory.GetFiles(Path.Combine(root, "sahneler"), "*.glsl"))
                    File.Copy(f, Path.Combine(Engine.BuiltinDir, Path.GetFileName(f)));
                var eng = new Engine(new Settings().Normalize());
                string bad = Path.Combine(Engine.BuiltinDir, "a_kilitli.glsl");
                File.WriteAllText(bad, "void mainImage(out vec4 o, in vec2 p) { o = vec4(1.); }");
                using (new FileStream(bad, FileMode.Open, FileAccess.Read, FileShare.None))
                {
                    eng.Reload();
                    List<SceneDef> before = eng.Scenes;
                    eng.Reload();
                    True(ReferenceEquals(before, eng.Scenes), "liste boşuna yenilendi");
                }
                eng.Reload();
                True(eng.Find("a_kilitli") != null, "kilit kalkınca okunmadı");
            });
        }

        static void SurukleBirakTest()
        {
            Fresh(delegate
            {
                string dir = Path.Combine(Settings.Root, "albüm");
                Directory.CreateDirectory(dir);
                foreach (string f in new[] { "b.jpg", "a.MP4", "not.txt", "c.webp" })
                    File.WriteAllText(Path.Combine(dir, f), "");
                Same("a.MP4 b.jpg c.webp x.png",
                    string.Join(" ", Ui.Expand(new[] { dir, "C:\\x.png", "C:\\y.doc" }).Select(new Func<string, string>(Path.GetFileName))));
            });
        }

        // ---- GIF ----
        /// <summary>1×1 pikselli, kare süreleri verilen hareketli GIF.</summary>
        static byte[] Gif(params int[] hundredths)
        {
            var m = new MemoryStream();
            Action<string> hex = delegate(string s) { foreach (string b in s.Split(' ')) m.WriteByte(Convert.ToByte(b, 16)); };
            hex("47 49 46 38 39 61 01 00 01 00 80 00 00 00 00 00 FF FF FF");
            for (int i = 0; i < hundredths.Length; i++)
            {
                hex("21 F9 04 00 " + (hundredths[i] & 255).ToString("X2") + " " + (hundredths[i] >> 8).ToString("X2") + " 00 00");
                hex("2C 00 00 00 00 01 00 01 00 00 02 02 " + (i % 2 == 0 ? "44" : "4C") + " 01 00");
            }
            hex("3B");
            return m.ToArray();
        }

        static void GifTest()
        {
            using (var tall = new Bitmap(1, 2))
            {
                tall.SetPixel(0, 0, Color.Red);
                tall.SetPixel(0, 1, Color.Blue);
                int tw, th;
                byte[] p = PhotoMedia.Pixels(tall, 100, out tw, out th);
                Same("1 2", tw + " " + th);
                True(p[0] > p[2] && p[6] > p[4], "satırlar alttan üste olmalı");
            }
            Fresh(delegate
            {
                string many = Path.Combine(Settings.Root, "a.gif"), one = Path.Combine(Settings.Root, "b.gif"),
                    bad = Path.Combine(Settings.Root, "c.gif");
                File.WriteAllBytes(many, Gif(5, 0, 300));
                File.WriteAllBytes(one, Gif(5));
                File.WriteAllText(bad, "gif değil");
                Same("True True False", string.Join(" ", GifMedia.Is(many), GifMedia.Is("X.GIF"), GifMedia.Is("x.png")));
                using (Image i = Image.FromFile(one)) Same(1, GifMedia.Count(i));
                using (var i = new Bitmap(2, 2))
                    Same("1 1", GifMedia.Count(i) + " " + GifMedia.Delays(i).Length, "zaman boyutu olmayan resim");
                using (Image i = Image.FromFile(many))
                {
                    Same("0.05 0.1 3", string.Join(" ", GifMedia.Delays(i).Select(delegate(double d)
                    {
                        return d.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    })));
                    int w, h;
                    i.SelectActiveFrame(System.Drawing.Imaging.FrameDimension.Time, 1);
                    byte[] px = PhotoMedia.Pixels(i, 100, out w, out h);
                    Same("1 1 255", w + " " + h + " " + px[0]);
                    Bitmap canvas = null;
                    byte[] a = PhotoMedia.Pixels(i, 100, ref canvas, null, out w, out h);
                    i.SelectActiveFrame(System.Drawing.Imaging.FrameDimension.Time, 0);
                    byte[] b = PhotoMedia.Pixels(i, 100, ref canvas, a, out w, out h);
                    canvas.Dispose();
                    True(ReferenceEquals(a, b) && b[0] == 0, "kare dizisi yeniden kullanılmıyor");
                }
            });
        }

        static void OkunamayanResimTest()
        {
            Fresh(delegate
            {
                string bad = Path.Combine(Settings.Root, "c.jpg");
                File.WriteAllText(bad, "resim değil");
                string why = null;
                try { PhotoMedia.LoadUpright(bad).Dispose(); }
                catch (Exception e) { why = e.Message; }
                Same("Dosya bozuk ya da Windows bu resim türünü açamıyor.", why);
            });
        }

        // ---- video sesi ----
        static string Wav(double seconds, int rate, int channels)
        {
            string f = Path.Combine(Settings.Root, "ses.wav");
            int n = (int)(seconds * rate), bytes = n * channels * 2;
            using (var w = new BinaryWriter(File.Create(f)))
            {
                w.Write(Encoding.ASCII.GetBytes("RIFF"));
                w.Write(36 + bytes);
                w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
                w.Write(16);
                w.Write((short)1);
                w.Write((short)channels);
                w.Write(rate);
                w.Write(rate * channels * 2);
                w.Write((short)(channels * 2));
                w.Write((short)16);
                w.Write(Encoding.ASCII.GetBytes("data"));
                w.Write(bytes);
                for (int i = 0; i < n; i++)
                    for (int c = 0; c < channels; c++) w.Write((short)(i * 30000L / n)); // değeri, dosyadaki yerini söyler
            }
            return f;
        }

        static void SesOkuyucuTest()
        {
            var o = new float[4];
            SoundReader.Mix(new[] { .5f, -.5f }, 1, 2, o);
            Same("0.5 0.5 -0.5 -0.5", string.Join(" ", o.Select(delegate(float v)
            {
                return v.ToString(System.Globalization.CultureInfo.InvariantCulture);
            })));
            SoundReader.Mix(new[] { 1f, 1, 1, 1, 1, 1 }, 6, 1, o);
            Same("1 1", o[0] + " " + o[1]);
            Fresh(delegate
            {
                SoundReader r;
                try { r = new SoundReader(Wav(2, 44100, 1)); }
                catch (DllNotFoundException)
                {
                    Console.WriteLine("atlandı SesOkuyucuTest: Media Foundation yok");
                    return;
                }
                using (r)
                {
                    Same(true, r.Found);
                    Same(44100, r.Rate);
                    float[] px = new float[0];
                    int n, all = 0;
                    while ((n = r.Read(ref px, 1000)) > 0) all += n;
                    True(Math.Abs(all - 88200) < 200 && r.Ended, "örnek sayısı " + all);
                    r.Seek(1);
                    r.Read(ref px, 10);
                    True(Math.Abs(px[0] - 15000 / 32768f) < .005, "sarma yanlış yere gitti: " + px[0]);
                    True(Math.Abs(r.At - 1) < .01, "yer " + r.At);
                    r.Seek(60);
                    Same(0, r.Read(ref px, 10), "sondan ötesi sessiz olmalı");
                    r.Seek(.5);
                    True(r.Read(ref px, 10) == 10, "başa dönünce ses gelmedi");
                }
            });
        }

        // ---- uygulama kuralları ----
        static void UygulamaKurallariTest()
        {
            Same("photoshop", AppRule.Plain("C:\\Program Files\\Adobe\\Photoshop.EXE"));
            Same("oyun.adı", AppRule.Plain(" \"oyun.adı\" "));
            Same("", AppRule.Plain(null));
            var run = new HashSet<string> { "blender", "chrome" };
            Func<string, bool, AppRule[], string> of = delegate(string front, bool game, AppRule[] rules)
            {
                RuleState s = RuleState.Of(rules, run, front, game);
                return (s.Pause ? "P" : "") + (s.Stop ? "S" : "") + (s.Mute ? "M" : "") + ":" + s.App;
            };
            Same("P:blender", of(null, false, new[] { new AppRule { App = "blender" } }));
            Same(":", of(null, false, new[] { new AppRule { App = "yok" } }));
            Same(":", of("chrome", false, new[] { new AppRule { App = "blender", When = 1 } }));
            Same("PSM:chrome", of("chrome", false,
                new[] { new AppRule { App = "blender" }, new AppRule { App = "chrome", Do = 1, When = 1 }, new AppRule { App = "chrome", Do = 2 } }));
            Same("P:", of(null, true, new AppRule[0]));
            True(RuleWatch.Running().ContainsValue("testler"), "çalışan uygulamalar okunamadı");
            Settings t = Settings.Parse("{\"Quality\":1,\"Rules\":[null,{\"App\":\"\"},{\"App\":\"C:\\\\A.exe\",\"Do\":9,\"When\":-1}]}");
            Same("1 a 0 0", t.Rules.Count + " " + t.Rules[0].App + " " + t.Rules[0].Do + " " + t.Rules[0].When);
        }

        // ---- sürüm denetimi ----
        static void SurumDenetimiTest()
        {
            Same("1.12.3 False", Updates.Read("{\"url\":\"x\",\"tag_name\": \"v1.12.3\",\"name\":\"a\"}").V + " "
                + Ota.Sound(Updates.Read("{\"tag_name\":\"v1.12.3\"}")));
            Same(null, Updates.Read("{\"tag_name\":\"son\"}"));
            foreach (string bad in new[] { null, "", "<html>", "[1]", "{\"tag_name\":", "{\"tag_name\":null}" }) Same(null, Updates.Read(bad), bad);
            Same(true, Updates.Newer(new Version(1, 10, 0), new Version(1, 9, 9, 0)));
            Same(false, Updates.Newer(new Version(1, 2, 0), new Version(1, 2, 0, 0)));
            Same(false, new Settings().Normalize().UpdateCheck, "kullanıcı açmadan ağa çıkmamalı");
        }

        // ---- yüksek karşıtlık ----
        static void YuksekKarsitlikTest()
        {
            string x = File.ReadAllText(Path.Combine(root, "src", "pencere.xaml")) + File.ReadAllText(Path.Combine(root, "kurulum", "kurulum.xaml"));
            var missing = Regex.Matches(x, "(?<=\")#[0-9A-Fa-f]{6,8}(?=\")").Cast<Match>().Select(delegate(Match m) { return m.Value;
                }).Distinct() .Where(delegate(string c)
            {
                return !Theme.HasRole(c) && c != "#B0131316" && c != "#A0131316";
            }).ToList();
            True(missing.Count == 0, "görevi olmayan renkler: " + string.Join(" ", missing));
            Func<bool> real = Theme.SystemContrast;
            try
            {
                Theme.SystemContrast = delegate { return true; };
                True(Theme.Init("dark"), "değişiklik bildirilmedi");
                string y = Theme.Xaml(x);
                Color back = SystemColors.Window;
                True(y.Contains("Background=\"#FF" + back.R.ToString("X2") + back.G.ToString("X2") + back.B.ToString("X2") + "\""),
                    "zemin sistem rengi değil");
                Same(SystemColors.WindowText.ToArgb(), Theme.MenuInk.ToArgb());
            }
            finally
            {
                Theme.SystemContrast = real;
                Theme.Init("dark");
            }
        }

        // ---- geri alınabilir güncelleme ----
        static void GuncellemeGeriAlinirTest()
        {
            string dir = Path.Combine(Settings.Root, "geri"), to = Path.Combine(dir, "WP"), self = Path.Combine(dir, "kur.exe");
            Directory.CreateDirectory(Path.Combine(dir, "masa"));
            File.WriteAllText(self, "kurucu");
            Registration.Root = "Software\\WpMotorTest-" + Guid.NewGuid().ToString("N");
            string p1 = Installer.Programs, p2 = Installer.Desktop;
            Func<string> r = Installer.RunningFolder;
            Action c = Installer.CloseRunning;
            Action<string> launch = Installer.Launch;
            var log = new List<string>();
            try
            {
                Installer.Programs = Path.Combine(dir, "menu");
                Installer.Desktop = Path.Combine(dir, "masa");
                Installer.RunningFolder = delegate { return null; };
                Installer.CloseRunning = delegate { log.Add("kapat"); };
                Installer.Launch = delegate(string f) { log.Add("aç " + File.ReadAllText(f)); };
                var o = new Installer.Options { Folder = to, Files = false, WithWindows = false };
                Func<string> state = delegate
                {
                    return string.Join(" ", Directory.GetFiles(to, "*", SearchOption.AllDirectories).Select(delegate(string f)
                    {
                        return f.Substring(to.Length + 1) + "=" + new FileInfo(f).Length;
                    }).OrderBy(delegate(string f) { return f; }, StringComparer.Ordinal));
                };
                Installer.Install(o, Zip(Installer.Exe, "sahneler/a.glsl", "sahneler/z.glsl"), self, "1.0.0", delegate { });
                Same("kapat", string.Join(",", log), "kapalı program açılmamalı");
                string before = state();
                True(!before.Contains("kurulum.yeni") && !before.Contains("kurulum.eski"), "ara klasör kaldı: " + before);

                // Son dosya kilitli: değişim yarıda kalır, hepsi geri döner ve eski sürüm yeniden açılır.
                Installer.RunningFolder = delegate { return to; };
                log.Clear();
                string why = null;
                using (new FileStream(Path.Combine(to, "sahneler", "z.glsl"), FileMode.Open, FileAccess.Read, FileShare.Read))
                    try
                    {
                        Installer.Install(o, Zip(Installer.Exe, "sahneler/a.glsl", "sahneler/yeni.glsl", "sahneler/z.glsl"), self, "2.0.0", delegate
                        {
                        });
                    }
                catch (Installer.Trouble e) { why = e.Message; }
                True(why != null, "hata bildirilmedi");
                Same(before, state(), "eski dosyalar geri gelmedi");
                Same("kapat,aç paket WP MOTOR.exe", string.Join(",", log));

                // Yeni dosyalar konurken hata: yeni sürümün o ana dek konan dosyaları ve açtığı klasör de geri alınır.
                log.Clear();
                why = null;
                FileStream busy = null;
                try
                {
                    Installer.Install(o, Zip(Installer.Exe, "ek/yeni.dll", "sahneler/a.glsl", "sahneler/yeni.glsl", "sahneler/z.glsl"), self, "2.0.0",
                        delegate(double done)
                    {
                        if (done >= 1)
                            busy = new FileStream(Path.Combine(to, "kurulum.yeni", "sahneler", "z.glsl"), FileMode.Open, FileAccess.Read,
                                FileShare.Read);
                    });
                }
                catch (Installer.Trouble e) { why = e.Message; }
                finally { if (busy != null) busy.Dispose(); }
                True(why != null, "hata bildirilmedi");
                Directory.Delete(Path.Combine(to, "kurulum.yeni"), true); // kilitli dosya yüzünden kaldı; sonraki kurulum siler
                Same(before, state(), "geri alınan güncelleme dosya bıraktı");
                True(!Directory.Exists(Path.Combine(to, "ek")), "yeni sürümün boş klasörü kaldı");
                Same("kapat,aç paket WP MOTOR.exe", string.Join(",", log));

                // Bozuk paket: çalışan programa hiç dokunulmaz.
                log.Clear();
                why = null;
                try
                {
                    Installer.Install(o, new MemoryStream(new byte[] { 1, 2, 3 }), self, "2.0.0", delegate { });
                }
                catch (Installer.Trouble e) { why = e.Message; }
                Same("Kurulum dosyası bozuk. Yeniden indir.", why);
                Same("", string.Join(",", log));
                Same(before, state());

                // Elektrik gitti: saklananlar duruyor, tamam işareti yok. Sonraki kurulum önce eskiyi yerine koyar.
                string saved = Path.Combine(to, "kurulum.eski", "sahneler");
                Directory.CreateDirectory(saved);
                File.Move(Path.Combine(to, "sahneler", "a.glsl"), Path.Combine(saved, "a.glsl"));
                log.Clear();
                Installer.Install(o, Zip(Installer.Exe, "sahneler/a.glsl"), self, "2.0.0", delegate { });
                Same("kapat,aç paket WP MOTOR.exe", string.Join(",", log), "açık olan program yeniden açılmalı");
                True(!Directory.Exists(Path.Combine(to, "kurulum.eski")) && !File.Exists(Path.Combine(to, "sahneler", "z.glsl"))
                    && File.Exists(Path.Combine(to, "sahneler", "a.glsl")), "güncelleme tamamlanmadı: " + state());

                // Salt okunur dosya güncellemeyi engellemez, ardında bir şey bırakmaz.
                File.SetAttributes(Path.Combine(to, "sahneler", "a.glsl"), FileAttributes.ReadOnly);
                File.SetAttributes(self, FileAttributes.ReadOnly);
                for (int k = 0; k < 2; k++)
                    Installer.Install(o, Zip(Installer.Exe, "sahneler/a.glsl"), self, "2.1.0", delegate { });
                File.SetAttributes(self, FileAttributes.Normal);
                True(!Directory.Exists(Path.Combine(to, "kurulum.eski")) && !Directory.Exists(Path.Combine(to, "kurulum.yeni")),
                    "artık kaldı: " + state());

                // Kısayol yazılamıyor: kurulum yine de biter ve açık olan program yeniden açılır.
                log.Clear();
                Installer.Programs = Path.Combine(self, "menu");
                Installer.Install(o, Zip(Installer.Exe, "sahneler/a.glsl"), self, "2.2.0", delegate { });
                Installer.Programs = Path.Combine(dir, "menu");
                Same("kapat,aç paket WP MOTOR.exe", string.Join(",", log));
                Same("2.2.0", Registration.Read("Microsoft\\Windows\\CurrentVersion\\Uninstall\\WP MOTOR", "DisplayVersion"));

                // Dosyaların hepsi kurulum.eski içindeyken bile klasör bizim sayılır; yoksa kurucu başka klasöre kurardı.
                string half = Path.Combine(dir, "yarım");
                Directory.CreateDirectory(Path.Combine(half, "kurulum.eski"));
                Same(half, Installer.Own(half));

                // Ayarlar taşınırken bir dosya kilitli: yarım "veri" kalmaz, sonraki deneme bütününü taşır.
                string zip = Path.Combine(dir, "zip"), fresh = Path.Combine(dir, "taze");
                Directory.CreateDirectory(Path.Combine(zip, "veri", "sahnelerim"));
                File.WriteAllText(Path.Combine(zip, "veri", "ayarlar.json"), "ayar");
                File.WriteAllText(Path.Combine(zip, "veri", "sahnelerim", "z.glsl"), "sahne");
                Installer.RunningFolder = delegate { return zip; };
                o.Folder = fresh;
                why = null;
                using (new FileStream(Path.Combine(zip, "veri", "sahnelerim", "z.glsl"), FileMode.Open, FileAccess.Read, FileShare.None))
                    try
                    {
                        Installer.Install(o, Zip(Installer.Exe), self, "2.2.0", delegate { });
                    }
                catch (Installer.Trouble e) { why = e.Message; }
                True(why != null && !Directory.Exists(Path.Combine(fresh, "veri")), "yarım kopya kaldı");
                Installer.Install(o, Zip(Installer.Exe), self, "2.2.0", delegate { });
                Same("ayar sahne", File.ReadAllText(Path.Combine(fresh, "veri", "ayarlar.json")) + " "
                    + File.ReadAllText(Path.Combine(fresh, "veri", "sahnelerim", "z.glsl")));
                True(!Directory.Exists(Path.Combine(fresh, "veri.yeni")) && File.Exists(Path.Combine(zip, "veri", "ayarlar.json")),
                    "taşıma temiz değil");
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
    }
}
