using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Windows.Input;

namespace WpMotor
{
    /// <summary>1.3 ile gelenler: çalma listesi, sahne kuralları, yeni widget'lar, düzenler, sahne paketi, kısayollar, boşta gösterim.</summary>
    static partial class Testler
    {
        // ---- kare hızı ve bellek ----
        static void KareHiziTest()
        {
            foreach (int hz in new[] { 60, 75, 100, 120, 144, 165 })
            {
                double top = Engine.Pace(-1, hz, false), calm = Engine.Calm(-1, hz, false);
                True(top >= 45 && top <= 83, hz + " Hz: " + top);
                True(calm >= 27 && calm <= 38, hz + " Hz boşta: " + calm);
                double each = hz / calm;
                True(Math.Abs(each - Math.Round(each)) < 1e-9, hz + " Hz ekranın tam böleni değil: " + calm);
                Same(24.0, Engine.Calm(-1, hz, true), "pilde");
            }
            Same(144.0, Engine.Calm(0, 144, false), "elle seçilen ekran hızına dokunuldu");
            Same(60.0, Engine.Calm(60, 144, false), "elle seçilen 60 kareye dokunuldu");

            Same(36.0, Engine.RateOf(72, 36, 0, false, false));
            Same(12.0, Engine.RateOf(72, 36, 12, false, false), "sahnenin kendi sınırı");
            Same(36.0, Engine.RateOf(72, 36, 60, false, false), "sahne boştaki hızı yükseltemez");
            Same(72.0, Engine.RateOf(72, 36, 12, false, true), "dokunulan masaüstü");
            True(Engine.RateOf(72, 36, 0, true, true) > 0, "örtülü ekranda sahne durdu");
            Same(15.0, Engine.RateOf(72, 36, 0, true, true));
        }

        static void BellekBosaltmaTest()
        {
            True(Memory.Rest(), "Windows boşaltmayı geri çevirdi");
            Memory.RestSoon(60);
            Memory.RestSoon(60); // yinelenen istek öncekini bırakır
            Memory.Keep();
            Memory.Keep();
        }

        // ---- sahne sırası ----
        static void CalmaListesiTest()
        {
            Func<string, bool> all = delegate { return true; };
            var bag = new Queue<string>();
            var rnd = new Random(5);
            var p = new Playlist { Items = new List<string> { "a", "b", "c", "d" } };
            Same("b", p.After("a", bag, rnd, all));
            Same("a", p.After("d", bag, rnd, all), "sondan başa dönmedi");
            Same("a", p.After("listede yok", bag, rnd, all));
            Same("d", p.After("b", bag, rnd, delegate(string s) { return s != "c"; }), "gösterilemeyen atlanmadı");
            Same(null, p.After("a", bag, rnd, delegate(string s) { return s == "a"; }), "geçilecek sahne yokken");
            Same(null, new Playlist().After("a", bag, rnd, all), "boş liste");

            p.Random = true;
            string now = "a";
            var seen = new List<string>();
            for (int i = 0; i < 40; i++)
            {
                string next = p.After(now, bag, rnd, all);
                True(next != now, "aynı sahne üst üste geldi");
                seen.Add(now = next);
            }
            Same(4, seen.Distinct().Count());
            True(seen.GroupBy(delegate(string s) { return s; }).All(delegate(IGrouping<string, string> g) { return g.Count() >= 7; }),
                "karışık sıra bir sahneyi unutuyor");
        }

        static void SahneKurallariTest()
        {
            Same("0 1 2 3 3 4 5 -1", string.Join(" ", new[] { 0, 3, 45, 55, 81, 75, 96, -1 }.Select(Facts.SkyOf).ToArray()));
            Same(3, Facts.SeasonOf(new DateTime(2026, 12, 23), 41));
            Same(1, Facts.SeasonOf(new DateTime(2026, 12, 23), -33), "güney yarımküre");
            Same(0, Facts.SeasonOf(new DateTime(2026, 3, 1), 41));

            var rules = new List<SceneRule>
            {
                new SceneRule { Kind = "uygulama", Value = "Code.exe", Pick = "yok" },
                new SceneRule { Kind = "hava", Value = "3", Pick = "yagmur" },
                new SceneRule { Kind = "gunes", Value = "3", Pick = "ufuk" }
            };
            True(rules.All(delegate(SceneRule r) { return r.Fix(); }), "geçerli kural reddedildi");
            Func<string, bool> ok = delegate(string s) { return s != "yok"; };
            var f = new Facts { Part = 3, Sky = 3, Season = 3, Apps = new HashSet<string> { rules[0].Value } };
            Same(1, f.Winner(rules, ok), "gösterilemeyen sahnenin kuralı kazandı ya da sıra bozuk");
            f.Sky = -1;
            Same(2, f.Winner(rules, ok), "bilinmeyen havaya bakan kural tuttu");
            f.Part = 1;
            Same(-1, f.Winner(rules, ok));
            foreach (SceneRule r in rules) True(Facts.Why(r) != "", "neden yazılmıyor");
            True(!new SceneRule { Kind = "hava", Value = "9" }.Fix() && !new SceneRule { Kind = "olmayan" }.Fix()
                && !new SceneRule { Kind = "uygulama", Value = " " }.Fix(), "bozuk kural kabul edildi");
        }

        /// <summary>Kural sahneyi değiştirir, bırakınca herkesin kendi sahnesi döner; kural sürerken bağlanan ekranınki de.</summary>
        static void KuralSahneyiGeriVerirTest()
        {
            var s = new Settings().Normalize();
            s.SetScene("A", "ufuk");
            s.SetScene("B", "lav");
            Engine.JoinRules(s, new List<string> { "A" }, "ipek");
            Same("ipek lav", s.SceneFor("A") + " " + s.SceneFor("B"));
            Engine.JoinRules(s, new List<string> { "A", "B" }, "ipek"); // B şimdi bağlandı
            Same("ipek", s.SceneFor("B"), "yeni ekrana kural uygulanmadı");
            s.HoldScenes(new[] { "A", "B" });
            foreach (string k in new[] { "A", "B" }) s.AutoScene(k, "neon"); // başka bir kural kazandı
            s = Settings.Parse(s.ToJson()); // program bu sırada kapanıp açıldı
            s.SetScene("A", "bogaz"); // kullanıcı kural sürerken seçti
            s.ReleaseScenes();
            Same("bogaz lav 0", s.SceneFor("A") + " " + s.SceneFor("B") + " " + s.Before.Count, "seçilen sahne kayboldu");

            s = new Settings().Normalize(); // önce saklanmış, sonra ekran eklenmiş
            s.SetScene("A", "ufuk");
            s.SetScene("B", "lav");
            s.HoldScenes(new[] { "A" });
            s.AutoScene("A", "ipek");
            s.HoldScenes(new[] { "A", "B" });
            s.AutoScene("B", "ipek");
            s.ReleaseScenes();
            Same("ufuk lav", s.SceneFor("A") + " " + s.SceneFor("B"), "eksik ekran saklanmadı");
        }

        static void AgirSahneSiniriTest()
        {
            const long hd = 1920L * 1080, uhd = 3840L * 2160;
            True(!Engine.TooHeavy(60, 960, hd, 400) && Engine.TooHeavy(60, 960, uhd, 400), "4K ekranda bir saniye süren kare geçti");
            True(Engine.TooHeavy(140, 960, hd, 400) && !Engine.TooHeavy(40, 960, uhd, 400), "sınır");
            True(Engine.TooHeavy(140, 96, hd, 400), "küçük boyda ağırken büyüğe geçildi");
        }

        /// <summary>Bilgisayar meşgulken takılan tek kare sağlam sahneyi geri çevirtmez; her karesi yavaş olan yine çevrilir.</summary>
        static void DenemeSuresiTest()
        {
            const long uhd = 3840L * 2160;
            foreach (int count in new[] { 4, 90 })
            {
                int n = 0;
                Func<Func<int, double>, bool> heavy = delegate(Func<int, double> ms)
                {
                    n = 0;
                    double t = Engine.FrameTime(count, 400, delegate { return ms(n++); });
                    return t > 400 || Engine.TooHeavy(t, 960, uhd, 400);
                };
                True(!heavy(delegate(int k) { return k == count - 1 ? 300 : 3; }), "son kare takılınca sahne geri çevrildi");
                Same(count, n, "kare sayısı");
                True(!heavy(delegate(int k) { return k == 0 ? 900 : 3; }), "ilk kare sayıldı");
                True(heavy(delegate { return 60; }), "bütün kareleri yavaş sahne geçti");
                True(heavy(delegate(int k) { return k == 1 ? 500 : 3; }), "sürücüyü zorlayan kare geçti");
                Same(2, n, "uzun kareden sonra çizim sürdü");
            }
        }

        /// <summary>1.2.0'ın yazdığı ayar dosyası kayıpsız açılır; yeni özelliklerin hepsi kapalı gelir.</summary>
        static void EskiAyarKayipsizTest()
        {
            const string old = "{\"Quality\":2,\"Default\":\"neon\",\"SameOnAll\":true,\"Shuffle\":30,\"ShuffleFavs\":true,\"Hotkeys\":true,\"WAccent\":\"#30D158\","
                + "\"Favs\":[\"ipek\",\"neon\"],\"Params\":{\"neon/uHiz\":[1.5]},\"Rules\":[{\"App\":\"oyun\",\"Do\":1,\"When\":1}],"
                + "\"Widgets\":[{\"Id\":\"n1\",\"Kind\":\"not\",\"Size\":\"M\",\"Mon\":\"*\",\"X\":0.1,\"Y\":0.2,\"Scale\":1.5,\"Opt\":{\"metin\":\"süt al\"}},"
                + "{\"Id\":\"c1\",\"Kind\":\"cerceve\",\"Size\":\"L\",\"Mon\":\"*\",\"X\":0.5,\"Y\":0.2,\"Scale\":1,\"Opt\":{\"dosya\":\"C:\\\\a.jpg\"}}]}";
            Settings s = Settings.Parse(old);
            True(s != null, "eski dosya açılmadı");
            Same("neon", s.SceneFor("*"));
            Same(Rotations.Shuffle, s.Rotation);
            Same("30 True", s.Shuffle + " " + s.ShuffleFavs);
            Same(1.5f, s.Get("neon", "uHiz")[0]);
            Same("süt al", s.Widgets[0].Get("metin"));
            Same("C:\\a.jpg", s.Widgets[1].Get("dosya"));
            Same("", s.Widgets[1].Get("klasor"), "eski fotoğraf widget'ı gösteriye döndü");
            Same("#30D158", s.WAccent);
            Same("Ctrl+Alt+F9 Ctrl+Alt+F10 Ctrl+Alt+F11", s.Shortcuts["durakla"] + " " + s.Shortcuts["sonraki"] + " " + s.Shortcuts["widget"],
                "eski kısayollar kayboldu");
            Same("0 False False False 0", s.IdleMin + " " + s.AccentScene + " " + s.UseRules + " " + s.LayoutAuto + " " + s.Layouts.Count);

            Settings again = Settings.Parse(s.ToJson());
            Same(s.ToJson(), again.ToJson(), "yeniden yazınca değişti");
            Same(0, new Settings().Normalize().Shortcuts.Count, "yeni kurulumda kısayol dolu");
            s.Shortcuts.Clear();
            Same(0, Settings.Parse(s.ToJson()).Shortcuts.Count, "silinen kısayollar geri geldi");
        }

        static void BozukYeniAyarlarTest()
        {
            Settings s = Settings.Parse("{\"Quality\":1,\"Lists\":[null,{\"Name\":null,\"Items\":null,\"Minutes\":-5,\"Fade\":99}],\"ListOn\":null,\"SceneRules\":[null,"
                + "{\"Kind\":\"hava\",\"Value\":\"77\"}],\"Layouts\":[null,{\"Id\":null,\"From\":9999,\"Widgets\":[null,{\"Kind\":\"yok\"},{\"Kind\":\"saat\"}]}],"
                + "\"IdleMin\":7,\"Shortcuts\":{\"sonraki\":\"A\",\"yok\":\"Ctrl+B\",\"widget\":\"Ctrl+Alt+W\"},\"Fade\":-3,\"FadeTime\":1e30}");
            True(s != null, "açılmadı");
            Same(1, s.Layouts.Count);
            Same("1 -1", s.Layouts[0].Widgets.Count + " " + s.Layouts[0].From);
            Same("0 1", s.IdleMin + " " + s.Shortcuts.Count);
            True(s.Fade >= 0 && s.Fade < Fades.Names.Length && s.FadeTime < 60, "geçiş ayarı sınırsız");
            True(s.Lists.All(delegate(Playlist p) { return p != null && p.Items != null && p.Minutes > 0 && p.Fade < Fades.Names.Length; }),
                "bozuk liste düzelmedi");
            Same(0, s.SceneRules.Count);
        }

        // ---- ağ kullanan widget'lar ----
        static byte[] Bytes(string s) { return Encoding.UTF8.GetBytes(s); }

        static bool Throws(Action a)
        {
            try { a(); }
            catch (Exception) { return true; }
            return false;
        }

        static void HaberOkuyucuTest()
        {
            Feeds.Channel c = Feeds.Parse(Bytes("<?xml version='1.0'?><!DOCTYPE rss [<!ENTITY x SYSTEM 'file:///c:/windows/win.ini'>]><rss><channel><title>A &amp;amp; B</title>"
                + "<item><title><![CDATA[<b>Bir</b>  iki]]></title><link>https://a.example/1</link><pubDate>Tue, 22 Dec 2026 10:00:00 GMT</pubDate></item>"
                + "<item><title>Kötü</title><link>javascript:alert(1)</link></item><item><title>Dosya</title><link>file:///c:/x.exe</link></item>"
                + "<item><title> </title></item></channel></rss>"));
            Same("A & B|Bir iki,Kötü,Dosya", c.Title + "|" + string.Join(",", c.Items.Select(delegate(Feeds.News n) { return n.Title; })));
            Same("https://a.example/1||", string.Join("|", c.Items.Select(delegate(Feeds.News n) { return n.Link; })), "tehlikeli bağlantı kaldı");
            Same(new DateTime(2026, 12, 22, 10, 0, 0, DateTimeKind.Utc).ToLocalTime(), c.Items[0].At.Value);

            c = Feeds.Parse(Bytes("<feed xmlns='http://www.w3.org/2005/Atom'><title>Atom</title><entry><title>Yazı</title><link rel='self' href='https://a.example/x'/>"
                + "<link href='https://a.example/2'/><updated>2026-12-22T10:00:00Z</updated></entry></feed>"));
            Same("Atom Yazı https://a.example/2", c.Title + " " + c.Items[0].Title + " " + c.Items[0].Link);
            c = Feeds.Parse(Bytes("<rdf:RDF xmlns:rdf='r' xmlns='http://purl.org/rss/1.0/'><channel><title>Rdf</title></channel><item><title>Bir</title></item></rdf:RDF>"));
            Same("Rdf 1", c.Title + " " + c.Items.Count);

            True(Throws(delegate { Feeds.Parse(Bytes("<html><body/></html>")); }), "web sayfası haber sayıldı");
            True(Throws(delegate
            {
                Feeds.Parse(Bytes("<!DOCTYPE rss [<!ENTITY a 'aaaaaaaaaa'><!ENTITY b '&a;&a;&a;&a;&a;&a;'>]><rss><channel><title>&b;</title></channel></rss>"));
            }), "tanımlı varlık açıldı");
            True(Throws(delegate { Feeds.Limited(new MemoryStream(new byte[1001]), 1000); }), "sınır aşıldı");
            Same(1000, Feeds.Limited(new MemoryStream(new byte[1000]), 1000).Length);

            Same("https://ornek.example/rss", Feeds.Address(" ornek.example/rss "));
            foreach (string bad in new[] { "", "  ", null, "file:///c:/a.xml", "ftp://a.b/c", "yalnız", "javascript://a.b/%0aalert(1)" })
                Same(null, Feeds.Address(bad), bad);
        }

        static void KurOkuyucuTest()
        {
            Feeds.Rates r = Feeds.Tcmb(Bytes("<Tarih_Date Tarih=\"22.12.2026\"><Currency CurrencyCode=\"USD\"><Unit>1</Unit><ForexBuying>50</ForexBuying><ForexSelling>52</ForexSelling></Currency>"
                + "<Currency CurrencyCode=\"JPY\"><Unit>100</Unit><ForexBuying>30</ForexBuying><ForexSelling>30</ForexSelling></Currency><Currency CurrencyCode=\"XDR\"><Unit>1</Unit><ForexBuying/></Currency></Tarih_Date>"));
            Same("51 0,3 170 22.12.2026", r.Of("USD", "TRY") + " " + (double)Math.Round((decimal)r.Of("JPY", "TRY").Value, 6) + " "
                + Math.Round(r.Of("USD", "JPY").Value, 6) + " " + r.Day.ToString("dd.MM.yyyy"));
            Same(null, r.Of("XDR", "TRY"), "kuru olmayan birim");
            r = Feeds.Ecb(Bytes("<g:Envelope xmlns:g='g' xmlns='e'><Cube><Cube time='2026-12-22'><Cube currency='USD' rate='1.25'/><Cube currency='TRY' rate='50'/></Cube></Cube></g:Envelope>"));
            Same("40 50", Math.Round(r.Of("USD", "TRY").Value, 6) + " " + Math.Round(r.Of("EUR", "TRY").Value, 6));
            True(Throws(delegate { Feeds.Ecb(Bytes("<a/>")); }), "boş yanıt kur sayıldı");
        }

        /// <summary>Kaynak seçilmeden ağa çıkılmaz; seçilince yalnızca o adrese gidilir, süresi dolmadan yinelenmez.</summary>
        static void AgaYalnizSecilinceCikilirTest()
        {
            var asked = new List<string>();
            Func<string, byte[]> real = Feeds.Fetch;
            Feeds.Fetch = delegate(string u)
            {
                asked.Add(u);
                if (u.Contains("bozuk")) throw new System.Net.WebException("yok");
                return Bytes("<rss><channel><title>T</title><item><title>Bir</title></item></channel></rss>");
            };
            try
            {
                Settings s = new Settings().Normalize();
                s.Widgets = new List<WidgetCfg>
                {
                    WKind.Of("rss").New(), WKind.Of("doviz").New(), WKind.Of("soz").New(), WKind.Of("pil").New(), WKind.Of("kisayol").New()
                };
                DateTime t = new DateTime(2026, 12, 23, 9, 0, 0);
                Feeds.Round(s, t);
                Same(0, asked.Count, "yeni eklenen widget ağa çıktı");
                s.Widgets[0].Set("adres", "file:///c:/a");
                Feeds.Round(s, t);
                Same(0, asked.Count);
                s.Widgets[0].Set("adres", "a.example/rss");
                Feeds.Round(s, t);
                Feeds.Round(s, t.AddMinutes(20));
                Same("https://a.example/rss", string.Join(" ", asked));
                Same("Bir", Feeds.Of("https://a.example/rss").Items[0].Title);
                Feeds.Round(s, t.AddMinutes(31));
                Same(2, asked.Count, "yarım saat sonra yenilenmedi");
                s.Widgets[0].Set("adres", "bozuk.example");
                Feeds.Round(s, t);
                Same(null, Feeds.Of("https://a.example/rss"), "kullanılmayan kaynak bellekte kaldı");
                True(Feeds.Of("https://bozuk.example/").Error != null, "hata söylenmiyor");
                asked.Clear();
                s.Widgets[1].Set("kaynak", "2");
                s.Widgets.RemoveAt(0);
                Feeds.Round(s, t);
                Same("https://www.ecb.europa.eu/stats/eurofxref/eurofxref-daily.xml", string.Join(" ", asked));
            }
            finally
            {
                Feeds.Fetch = real;
                Feeds.Round(new Settings { Widgets = new List<WidgetCfg>() }, DateTime.UtcNow);
            }
        }

        // ---- yerel widget'lar ----
        static void SarkiSozuTest()
        {
            List<Lyrics.Line> l = Lyrics.Parse("[ar:Biri]\n[offset:+500]\n[00:10.50]Bir\n[00:20.00][01:00:25] Nakarat \n[00:30]<00:30.10>Üç <00:31.00>söz\nzamansız\n[99999:1]yok");
            Same("10:Bir 19,5:Nakarat 29,5:Üç söz 59,75:Nakarat", string.Join(" ", l.Select(delegate(Lyrics.Line x)
            {
                return x.At + ":" + x.Text;
            })));
            Same("-1 0 0 1 3", string.Join(" ", new[] { 9.9, 10, 19.4, 20, 500 }.Select(delegate(double t) { return Lyrics.At(l, t); })));
            Same(-1, Lyrics.At(new List<Lyrics.Line>(), 5));

            string d = Path.Combine(Settings.Root, "soz");
            Directory.CreateDirectory(Path.Combine(d, "alt"));
            foreach (string n in new[] { "alt\\Şebnem Örnek - Güneş.lrc", "Başka - Güneş Batarken.lrc", "Yağmur.lrc" })
                File.WriteAllText(Path.Combine(d, n), "");
            Func<string, string, string> find = delegate(string a, string t) { return Path.GetFileName(Lyrics.Find(d, a, t) ?? "yok"); };
            Same("Şebnem Örnek - Güneş.lrc", find("sebnem ornek", "Güneş (Official Video)"));
            Same("Yağmur.lrc", find("Herhangi", "yağmur [Live] feat. Biri"));
            Same("yok", find("Şebnem Örnek", "Gün"));
            Same("yok", find("", ""));
        }

        static void AliskanlikTest()
        {
            var today = new DateTime(2026, 1, 2);
            var h = new Habit { Name = "Kitap | oku" };
            for (int i = 1; i < 4; i++) h.Toggle(today.AddDays(-i)); // yıl başını aşar
            Same(3, h.Streak(today), "bugün işaretlenmedi diye seri bozuldu");
            h.Toggle(today);
            Same(4, h.Streak(today));
            h.Toggle(today.AddDays(-2));
            Same(2, h.Streak(today));
            h.Toggle(today.AddDays(-900));
            List<Habit> back = Habit.Read(Habit.Write(new[] { h, new Habit { Name = " " } }, today));
            Same("1 Kitap / oku 2 3", back.Count + " " + back[0].Name + " " + back[0].Streak(today) + " " + back[0].Days.Count,
                "eski günler birikiyor");
            Same("Elle yazılmış", Habit.Read("Elle yazılmış\n\n|202")[0].Name);
        }

        static void FotografGosterisiTest()
        {
            for (int turn = 0; turn < 3; turn++)
                Same(10, Enumerable.Range(turn * 10, 10).Select(delegate(int i) { return Slides.Pick(i, 10, true); }).Distinct().Count(),
                    "karışık sıra yineliyor");
            Same("0 1 2 0", string.Join(" ", Enumerable.Range(0, 4).Select(delegate(int i) { return Slides.Pick(i, 3, false); })));
            string d = Path.Combine(Settings.Root, "gosteri");
            Directory.CreateDirectory(d);
            WidgetCfg c = WKind.Of("cerceve").New();
            c.Set("klasor", d);
            DateTime t = new DateTime(2026, 12, 23, 9, 0, 0);
            Same(null, Slides.File_(c, t));
            foreach (string n in new[] { "a.jpg", "b.png", "c.txt" }) File.WriteAllText(Path.Combine(d, n), "");
            c.Set("sure", "0");
            string first = Slides.File_(c, t), next = Slides.File_(c, t.AddMinutes(1));
            Same("a.jpg b.png", string.Join(" ", new[] { first, next }.Select(Path.GetFileName).OrderBy(delegate(string s) { return s; })));
            Slides.Next(c);
            Same(next, Slides.File_(c, t), "tıklayınca ilerlemedi");
        }

        // ---- düzenler ----
        static void DuzenPaylasmaTest()
        {
            var l = new WLayout { Name = "İş", Widgets = new List<WidgetCfg>() };
            Action<string, string, string> add = delegate(string kind, string key, string v)
            {
                WidgetCfg c = WKind.Of(kind).New();
                c.Set(key, v);
                l.Widgets.Add(c);
            };
            add("not", "metin", "GİZLİ not");
            add("liste", "satirlar", "GİZLİ iş");
            add("aliskanlik", "kayit", "GİZLİ|20261223");
            add("rss", "adres", "https://GİZLİ.example");
            add("kisayol", "yollar", "C:\\GİZLİ.exe");
            add("cerceve", "klasor", "C:\\GİZLİ");
            add("doviz", "kaynak", "1");
            add("saat", "saniye", "1");
            l.Widgets[7].X = .25f;
            l.Widgets[7].Mon = "GİZLİ ekran";
            string json = Layouts.Export(l);
            True(!json.Contains("G\\u0130ZL") && !json.Contains("GİZLİ"), "kişisel içerik dosyaya girdi: " + json);
            WLayout back = Layouts.Import(json);
            Same("İş 8 0,25 *", back.Name + " " + back.Widgets.Count + " " + back.Widgets[7].X + " " + back.Widgets[7].Mon);
            Same("0", back.Widgets[6].Get("kaynak"), "içe aktarılan düzen ağa çıkabiliyor");

            back = Layouts.Import("{\"tur\":\"wp-motor-duzen\",\"ad\":\"x\\u0007\",\"widgetlar\":[{\"tur\":\"kisayol\",\"boy\":\"XXL\",\"x\":1e30,\"olcek\":-4,"
                + "\"secenek\":{\"yollar\":\"C:\\\\kotu.exe\"}},{\"tur\":\"rss\",\"secenek\":{\"adres\":\"http://kotu.example\"}},{\"tur\":\"yok\"},5,null,"
                + "{\"tur\":\"doviz\",\"secenek\":{\"kaynak\":\"1\",\"k1\":\"999\",\"k2\":\"3\"}}]}");
            Same("x 3", back.Name + " " + back.Widgets.Count);
            Same("  0 3", back.Widgets[0].Get("yollar") + " " + back.Widgets[1].Get("adres") + " " + back.Widgets[2].Get("kaynak") + " "
                + back.Widgets[2].Get("k2"));
            True(back.Widgets.All(delegate(WidgetCfg c) { return c.X >= 0 && c.X <= 1 && c.Scale >= .5f && c.Size.Length == 1; }),
                "sınır dışı değer kaldı");
            foreach (string bad in new[] { "", "null", "[]", "{}", "{\"tur\":\"wp-motor-duzen\"}", "{\"tur\":\"wp-motor-duzen\",\"widgetlar\":5}",
                "{\"tur\":" })
                Same(null, Layouts.Import(bad), bad);
            Same(Layouts.MaxWidgets, Layouts.Import("{\"tur\":\"wp-motor-duzen\",\"widgetlar\":["
                + string.Join(",", Enumerable.Repeat("{\"tur\":\"saat\"}", 500)) + "]}").Widgets.Count);
        }

        static void DuzenDegistirmeTest()
        {
            Fresh(delegate
            {
                Sta(delegate
                {
                    Settings s = Settings.Load();
                    s.Widgets = new List<WidgetCfg> { WKind.Of("not").New() };
                    s.Widgets[0].Set("metin", "kaybolmasın");
                    Ui u = Bare(s);
                    Set(u, "eng", new Engine(s) { NoDesktop = true });
                    var night = new WLayout { Name = "Gece", From = 22 * 60, To = 7 * 60, Widgets = new List<WidgetCfg> { WKind.Of("saat").New() } };
                    var work = new WLayout { Name = "İş", From = 9 * 60, To = 18 * 60 };
                    s.Layouts = new List<WLayout> { night, work };
                    s.LayoutAuto = true;
                    DateTime d = new DateTime(2026, 12, 23);
                    Call(u, "LayoutByTime", d.AddHours(20));
                    Same(null, s.LayoutOn, "aralık dışında düzen değişti");
                    Call(u, "LayoutByTime", d.AddHours(23));
                    Same(night.Id + " saat 3", s.LayoutOn + " " + s.Widgets[0].Kind + " " + s.Layouts.Count, "düzensiz widget'lar saklanmadı");
                    Same("kaybolmasın", s.Layouts[2].Widgets[0].Get("metin"));

                    s.Widgets.Add(WKind.Of("takvim").New()); // masaüstünde değişen düzen
                    Call(u, "SwitchLayout", s.Layouts[2].Id);
                    Call(u, "LayoutByTime", d.AddHours(23.5));
                    Same(s.Layouts[2].Id, s.LayoutOn, "elle seçilen düzen aynı aralıkta ezildi");
                    Same(2, night.Widgets.Count, "düzendeki değişiklik saklanmadı");
                    Same("kaybolmasın", s.Widgets[0].Get("metin"));
                    Call(u, "LayoutByTime", d.AddHours(33));
                    Same(work.Id + " 0", s.LayoutOn + " " + s.Widgets.Count);
                    Call(u, "LayoutByTime", d.AddHours(30));
                    Same(night.Id + " 2", s.LayoutOn + " " + s.Widgets.Count, "geceyi aşan aralık");
                    True(!ReferenceEquals(s.Widgets[0], night.Widgets[0]), "masaüstü ile saklanan düzen aynı nesne");

                    Settings again = Settings.Parse(s.ToJson());
                    Same("3 " + night.Id, again.Layouts.Count + " " + again.LayoutOn);
                });
            });
        }

        // ---- sahne paketi ----
        const string PackCode = "// @name Paketli\n// @desc deneme\nuniform float uHiz; // @slider \"Hız\" 0 3 1\nuniform vec3 uRenk; // @color \"Renk\" #ff0000\n"
            + "void mainImage(out vec4 o,in vec2 p){ o=vec4(uRenk*uHiz/3.,1.); }";

        static string PackFile(params object[] nameAndBody)
        {
            string f = Path.Combine(Settings.Root, Guid.NewGuid().ToString("N") + ScenePack.Ext);
            Directory.CreateDirectory(Settings.Root);
            using (var z = new ZipArchive(File.Create(f), ZipArchiveMode.Create))
                for (int i = 0; i < nameAndBody.Length; i += 2)
                    using (Stream s = z.CreateEntry((string)nameAndBody[i]).Open())
                    {
                        byte[] b = nameAndBody[i + 1] as byte[] ?? Bytes((string)nameAndBody[i + 1]);
                        s.Write(b, 0, b.Length);
                    }
            return f;
        }

        static void SahnePaketiTest()
        {
            const string info = "{\"tur\":\"wp-motor-sahne\",\"surum\":1,\"ayarlar\":{}}";
            SceneDef d = SceneDef.Parse("x", PackCode);
            string bad, f = Path.Combine(Settings.Root, "p" + ScenePack.Ext);
            Directory.CreateDirectory(Settings.Root);
            File.WriteAllBytes(f, ScenePack.Write(d, delegate(string n) { return n == "uHiz" ? new[] { 2.5f } : null; }, new byte[] { 1, 2, 3 }));
            ScenePack p = ScenePack.Read(f, out bad);
            Same("Paketli 2,5 1", p.Def.Name + " " + p.Values["uHiz"][0] + " " + p.Values.Count, bad);
            Same(PackCode, p.Source);

            Func<string, string> why = delegate(string file)
            {
                ScenePack q = ScenePack.Read(file, out bad);
                return q == null ? bad : "KABUL";
            };
            string junk = L.T("Bu dosya sahne paketi değil ya da bozuk.");
            Same(junk, why(PackFile("sahne.glsl", PackCode, "ayarlar.json", info, "..\\..\\kotu.exe", "x")), "klasör dışına çıkan ad");
            Same(junk, why(PackFile("sahne.glsl", PackCode, "ayarlar.json", info, "sahne.glsl", "y")), "yinelenen ad");
            Same(junk, why(PackFile("alt/sahne.glsl", PackCode, "ayarlar.json", info)));
            Same(junk, why(PackFile("sahne.glsl", PackCode)));
            Same(junk, why(PackFile("sahne.glsl", PackCode, "ayarlar.json", "{\"tur\":\"\\uZZZZ\"}")), "bozuk \\u kodu");
            Same(null, Layouts.Import("{\"tur\":\"\\uZZZZ\"}"), "düzende bozuk \\u kodu");
            Same(junk, why(PackFile("sahne.glsl", PackCode, "ayarlar.json", "{bozuk")));
            Same(junk, why(PackFile("sahne.glsl", PackCode, "ayarlar.json", "{\"tur\":\"başka\"}")));
            Same(junk, why(PackFile("sahne.glsl", new string(' ', ScenePack.MaxCode + 1), "ayarlar.json", info)), "şişen içerik");
            string text = Path.Combine(Settings.Root, "duz" + ScenePack.Ext);
            File.WriteAllText(text, "zip değil");
            Same(junk, why(text));
            File.WriteAllBytes(text, new byte[ScenePack.MaxFile + 1]);
            Same(L.T("Sahne paketi çok büyük."), why(text));
            Same(L.T("Dosya okunamadı."), why(Path.Combine(Settings.Root, "olmayan" + ScenePack.Ext)));
            string heavy = string.Join("", Enumerable.Range(0, 8).Select(delegate(int i)
            {
                return "#pass " + (char)('A' + i) + " size=8192x8192 fmt=32\n";
            }));
            Same(L.T("Bu sahne çok fazla ekran kartı belleği istiyor."), why(PackFile("sahne.glsl", heavy, "ayarlar.json", info)));

            p = ScenePack.Read(PackFile("sahne.glsl", PackCode, "ayarlar.json",
                "{\"tur\":\"wp-motor-sahne\",\"ayarlar\":{\"uHiz\":[99],\"uRenk\":[2,-1,0.5],\"baska\":[1]}}"), out bad);
            Same("3 | 1 0 0,5 | 2", p.Values["uHiz"][0] + " | " + string.Join(" ", p.Values["uRenk"]) + " | " + p.Values.Count);
            p = ScenePack.Read(PackFile("sahne.glsl", PackCode, "ayarlar.json",
                "{\"tur\":\"wp-motor-sahne\",\"ayarlar\":{\"uHiz\":[\"a\"],\"uRenk\":[1]}}"), out bad);
            Same(0, p.Values.Count, "yanlış türde değer alındı");
        }

        /// <summary>Hazır sahnelerin hepsi paketlenip geri okunabilir ve bellek sınırına takılmaz.</summary>
        static void HazirSahnelerPaketlenirTest()
        {
            foreach (SceneDef d in Scenes())
            {
                string bad, f = Path.Combine(Settings.Root, "h" + ScenePack.Ext);
                Directory.CreateDirectory(Settings.Root);
                File.WriteAllBytes(f, ScenePack.Write(d, delegate { return null; }, null));
                ScenePack p = ScenePack.Read(f, out bad);
                True(p != null, d.Id + ": " + bad);
                Same(d.Title + " " + d.Params.Count, p.Def.Name + " " + p.Def.Params.Count);
            }
        }

        /// <summary>Yabancı sahne ayrı süreçte denenir; bozuk, ağır ve takılan sahne geçemez.</summary>
        static void MotorSahneDenemesiTest()
        {
            if (!Motor()) return;
            var none = new Dictionary<string, float[]>();
            Trial.Result r = Trial.Run(PackCode, new Dictionary<string, float[]>
            {
                { "uHiz", new[] { 3f } }, { "uRenk", new[] { 0f, 1f, 0f } }
            });
            Same(null, r.Bad);
            using (var b = new System.Drawing.Bitmap(new MemoryStream(r.Picture)))
            {
                System.Drawing.Color c = b.GetPixel(300, 200);
                Same("960x540 True", b.Width + "x" + b.Height + " " + (c.G > 240 && c.R < 15), "ayarlar önizlemeye geçmedi " + c);
            }
            r = Trial.Run("void mainImage(out vec4 o,in vec2 p){ bozuk }", none);
            True(r.Bad != null && r.Bad.StartsWith(L.T("Bu sahne derlenemedi: ")), "derlenmeyen sahne: " + r.Bad);
            Trial.Limit = 1;
            try { Same(L.T("Sahne takıldı; eklenmedi."), Trial.Run(PackCode, none).Bad); }
            finally { Trial.Limit = 20000; }
            Same(0, Directory.GetDirectories(Path.GetTempPath(), "wpmotor-dene-*").Length, "deneme klasörü kaldı");
            double slow = Trial.Slow;
            Trial.Slow = 1e-6;
            try { Same(L.T("Bu sahne ekran kartını kilitleyecek kadar ağır; eklenmedi."), Trial.Run(PackCode, none).Bad); }
            finally { Trial.Slow = slow; }
            Same(null, motor.Fatal, "deneme asıl motoru etkiledi");
        }

        // ---- yapay zekâ rehberi ----
        static List<string> GuideScenes(string lang)
        {
            return System.Text.RegularExpressions.Regex.Matches(SceneGuide.Read(lang), "```glsl\n(.*?)```",
                System.Text.RegularExpressions.RegexOptions.Singleline) .Cast<System.Text.RegularExpressions.Match>().Select(delegate(System.Text.RegularExpressions.Match m)
            {
                return m.Groups[1].Value;
            }) .Where(delegate(string c) { return c.Contains("mainImage"); }).ToList();
        }

        /// <summary>Rehberde adı geçen her girdi gerçekten vardır; iki dildeki rehber aynı şeyi anlatır.</summary>
        static void YapayZekaRehberiTest()
        {
            string tr = SceneGuide.Read("tr"), en = SceneGuide.Read("en");
            var name = new System.Text.RegularExpressions.Regex("\\bi[A-Z][A-Za-z0-9]+\\b");
            Func<string, string> inputs = delegate(string t)
            {
                return string.Join(" ", name.Matches(t).Cast<System.Text.RegularExpressions.Match>().Select(delegate(System.Text.RegularExpressions.Match m)
                {
                    return m.Value;
                }).Distinct().OrderBy(delegate(string s) { return s; }).ToArray());
            };
            Same(inputs(tr), inputs(en), "iki rehber ayrılmış");
            string head = File.ReadAllText(Path.Combine(root, "src", "Scene.cs"));
            foreach (string i in inputs(tr).Split(' '))
                True(System.Text.RegularExpressions.Regex.IsMatch(head, "\\b" + i + "\\b"), "olmayan girdi: " + i);
            foreach (string lang in new[] { "tr", "en" })
            {
                Same(2, GuideScenes(lang).Count);
                foreach (string c in GuideScenes(lang))
                {
                    SceneDef d = SceneDef.Parse("x", c);
                    Same(null, d.Warning, lang);
                    True(d.Name != "x" && d.Desc != "", "adsız örnek");
                }
                Same(6, SceneDef.Parse("x", GuideScenes(lang)[0]).Params.Count);
            }
        }

        static void YapayZekaCevabiTest()
        {
            const string code = "// @name A\nvoid mainImage(out vec4 o,in vec2 p){ o=vec4(1.); }";
            Same(code + "\n", SceneGuide.Extract("İşte sahnen:\r\n```glsl\r\n" + code.Replace("\n", "\r\n") + "\r\n```\r\nBeğendin mi? {şaka}"));
            Same(code + "\n", SceneGuide.Extract("Eskisi:\n```\nvoid mainImage(){}\n```\nDüzelttim:\n```c\n" + code
                + "\n```\nŞu ayar:\n```glsl\nuniform float a;\n```"), "son sürüm seçilmedi");
            Same(code + "\n", SceneGuide.Extract("```glsl\n" + code), "yarım kalan işaret");
            Same(code + "\n", SceneGuide.Extract("Tabii, buyur.\n\n" + code + "\n\nUmarım seversin."), "işaretsiz cevap");
            Same(code + "\n", SceneGuide.Extract("#version 330 core\nprecision highp float;\nuniform vec3 iResolution;\nuniform float iTime; // zaman\nout vec4 fragColor;\n"
                + code));
            True(SceneGuide.Extract("uniform float iceBlue; // @slider \"Buz\" 0 1 1\n" + code).StartsWith("uniform float iceBlue"),
                "kullanıcının ayarı silindi");
            foreach (string lang in new[] { "tr", "en" })
                Same(null, SceneGuide.Extract(SceneGuide.Read(lang) + "yağmurlu orman"), "rehberin kendisi kod sayıldı");
            foreach (string none in new[] { null, "", "merhaba", "```glsl\nuniform float a;\n```", "void main(){}" })
                Same(null, SceneGuide.Extract(none), none);
        }

        /// <summary>Kopyalanan komut kuralları ve isteği taşır; istek "istediğim sahne" başlığının altındadır.</summary>
        static void YapayZekaKomutuTest()
        {
            foreach (string lang in new[] { "tr", "en" })
            {
                L.Init(lang);
                string c = SceneGuide.Command("  sakin bir göl \n");
                True(c.StartsWith(SceneGuide.Read(lang).TrimEnd()) && c.EndsWith("\n\nsakin bir göl\n"), lang);
                string[] heads = c.Split('\n').Where(delegate(string l) { return l.StartsWith("## "); }).ToArray();
                Same(lang == "tr" ? "## İstediğim sahne" : "## The scene I want", heads.Last());
                True(SceneGuide.IsGuide(c) && SceneGuide.Extract(c) == null, "kendi komutumuz cevap sayıldı");
            }
        }

        static void MotorRehberOrnekleriTest()
        {
            if (!Motor()) return;
            foreach (string lang in new[] { "tr", "en" })
                foreach (string c in GuideScenes(lang))
                {
                    Trial.Result r = Trial.Run(SceneGuide.Extract(c), new Dictionary<string, float[]>());
                    Same(null, r.Bad, lang);
                }
        }

        /// <summary>Kodda adı geçen her renk ve stil pencere.xaml'da tanımlıdır; değilse o sayfa ancak açılınca çöker.</summary>
        static void PencereKaynaklariTest()
        {
            string x = File.ReadAllText(Path.Combine(root, "src", "pencere.xaml"));
            var call = new System.Text.RegularExpressions.Regex("(?:\\bBr|FindResource)\\(([^()]*)\\)");
            var name = new System.Text.RegularExpressions.Regex("\"([A-Za-z]+)\"");
            int n = 0;
            foreach (string f in Directory.GetFiles(Path.Combine(root, "src"), "*.cs"))
                foreach (System.Text.RegularExpressions.Match m in call.Matches(File.ReadAllText(f)))
                    foreach (System.Text.RegularExpressions.Match k in name.Matches(m.Groups[1].Value))
                    {
                        n++;
                        True(x.Contains("x:Key=\"" + k.Groups[1].Value + "\""), Path.GetFileName(f) + ": tanımsız " + k.Groups[1].Value);
                    }
            True(n > 50, "kaynak adları bulunamadı");
        }

        // ---- kısayollar, vurgu rengi, boşta gösterim ----
        static void KisayolYazimiTest()
        {
            uint m, k;
            True(Shortcut.Parse("Ctrl+Alt+F9", out m, out k) && m == 3 && k == 0x78, "Ctrl+Alt+F9");
            True(Shortcut.Parse("Shift+Win+D1", out m, out k) && m == 12 && k == 0x31, "Shift+Win+D1");
            True(Shortcut.Parse("F13", out m, out k), "F13");
            foreach (string bad in new[] { "", null, "A", "Shift+A", "Ctrl+", "Ctrl+Ctrl+A", "Ctrl+LeftAlt", "Ctrl+5", "ctrl+a", "F5", "Ctrl+C", "Ctrl+V", "Ctrl+X", "Ctrl+Z",
                "Ctrl+A", "Alt+F4", "Ctrl+Delete", "Win+L", "Ctrl+F5" })
                True(!Shortcut.Parse(bad, out m, out k), "kabul edildi: " + bad);
            Same("Ctrl+Shift+K", Shortcut.Of(ModifierKeys.Control | ModifierKeys.Shift, Key.K));
            Same(null, Shortcut.Of(ModifierKeys.Shift, Key.K), "yazı yazarken basılan tuş");
            Same("Ctrl+Alt+1", Shortcut.Show("Ctrl+Alt+D1"));
            Same(null, Shortcut.Of(ModifierKeys.Control, Key.C), "kopyalama bütün programlardan alındı");
            var held = Settings.Parse("{\"Quality\":1,\"Shortcuts\":{\"durakla\":\"Ctrl+C\",\"sonraki\":\"Ctrl+Alt+F9\"}}").Shortcuts;
            Same("sonraki", string.Join(",", held.Keys), "1.3.0'da seçilmiş Ctrl+C kaldı");
            True(!Shortcut.Writes("Ctrl+Alt+F9") && !Shortcut.Writes("Ctrl+Shift+K"), "karakter yazmayan tuş geri çevrildi");
            Same(Shortcut.Ids.Length, Shortcut.Names.Length);
        }

        /// <summary>Metin alan her Windows çağrısı CharSet yazar; yoksa tampon yarı boyda ayrılır ve Windows belleğin dışına yazar.</summary>
        static void WindowsMetinCagrilariTest()
        {
            var call = new System.Text.RegularExpressions.Regex(@"\[DllImport\(([^\]]*)\)\]\s*(?:\[[^\]]*\]\s*)?([^;]*);");
            int n = 0;
            foreach (string f in new[] { "src", "kurulum" }.SelectMany(delegate(string d) { return Directory.GetFiles(Path.Combine(root, d), "*.cs"); }))
                foreach (System.Text.RegularExpressions.Match m in call.Matches(File.ReadAllText(f)))
                {
                    if (!System.Text.RegularExpressions.Regex.IsMatch(m.Groups[2].Value, @"\bstring\b|StringBuilder|\bchar\b")) continue;
                    n++;
                    True(m.Groups[1].Value.Contains("CharSet"), Path.GetFileName(f) + ": " + m.Groups[2].Value);
                }
            True(n > 20, "çağrılar bulunamadı: " + n);
        }

        /// <summary>1.3.0'da seçilmiş, artık kurala uymayan kısayollar kalkar ve kullanıcıya yalnızca bir kez söylenir.</summary>
        static void EskiKisayolBildirimiTest()
        {
            Func<string, bool> real = Shortcut.Types;
            Shortcut.Types = delegate(string k) { return k == "Ctrl+Alt+Q"; }; // Türkçe klavyede @
            try
            {
                var s = Settings.Parse("{\"Quality\":1,\"Shortcuts\":{\"durakla\":\"Ctrl+F9\",\"sonraki\":\"Ctrl+Alt+Q\",\"widget\":\"Ctrl+Alt+F9\"}}");
                Same("widget", string.Join(",", s.Shortcuts.Keys));
                Same("Ctrl+F9,Ctrl+Alt+Q", string.Join(",", s.Dropped.Values));
                Sta(delegate
                {
                    Ui u = Bare(s);
                    Call(u, "SettingsNote");
                    Same(1, ((System.Collections.ICollection)Get(u, "notes")).Count, "söylenmedi");
                    True(((System.Windows.Threading.DispatcherTimer)Get(u, "save")).IsEnabled, "ayarlar kaydedilmiyor, her açılışta söylenir");
                    s = Settings.Parse(s.ToJson());
                    Same("widget 0", string.Join(",", s.Shortcuts.Keys) + " " + s.Dropped.Count);
                    u = Bare(s);
                    Call(u, "SettingsNote");
                    Same(0, ((System.Collections.ICollection)Get(u, "notes")).Count, "ikinci açılışta yeniden söylendi");
                });
            }
            finally { Shortcut.Types = real; }
        }

        static void SahneRengiTest()
        {
            Func<Func<int, int[]>, string> of = delegate(Func<int, int[]> bgr)
            {
                var px = new byte[576 * 4];
                for (int i = 0; i < 576; i++)
                    for (int c = 0; c < 3; c++) px[i * 4 + c] = (byte)bgr(i)[c];
                return Engine.Vivid(px);
            };
            Same(null, of(delegate(int i) { return new[] { i % 256, i % 256, i % 256 }; }), "gri resimden renk çıktı");
            string blue = of(delegate(int i) { return i % 5 == 0 ? new[] { 200, 60, 20 } : new[] { 30, 30, 30 }; });
            System.Drawing.Color b = System.Drawing.ColorTranslator.FromHtml(blue);
            True(b.B == 255 && b.R < 100 && b.G < 160, "koyu mavi sahne: " + blue);
            System.Drawing.Color r = System.Drawing.ColorTranslator.FromHtml(of(delegate(int i)
            {
                return i % 2 == 0 ? new[] { 12, 0, 220 } : new[] { 0, 10, 220 };
            }));
            True(r.R == 255 && r.G < 140 && Math.Abs(r.G - r.B) < 12, "kırmızının iki yanı birbirini götürdü: " + r);
            Settings s = new Settings().Normalize();
            string was = s.WAccent;
            s.AccentScene = true;
            Sheet.Accent(s);
            Same(was, s.WAccent, "seçili renk değişti");
        }

        static void BostaSuresiTest()
        {
            True(!Engine.IdleLong(100000000, 0, 0), "kapalıyken");
            True(!Engine.IdleLong(299999, 0, 5) && Engine.IdleLong(300000, 0, 5), "beş dakika");
            True(Engine.IdleLong(200000, uint.MaxValue - 200000, 5), "sayaç başa sarınca");
            True(!Engine.IdleLong(1000, 2000, 5), "girdi ölçümden yeni");
        }

        static void MotorBostaGosterimTest()
        {
            if (!Motor()) return;
            Stage("yer");
            uint tick = 1000;
            bool busy = true;
            Func<int> shown = delegate { return ((System.Collections.IList)Get(motor, "idle")).Count; };
            motor.InputTick = delegate { return tick; };
            motor.Occupied = delegate { return busy; };
            // Gerçek ekranların dışında bir alan: test sırasında hiçbir şey görünmez.
            motor.IdleScreens = delegate
            {
                return new List<MonitorInfo>
                {
                    new MonitorInfo { Id = "E0", Dev = "E0", Label = "E0", Hz = 60, R = new RECT { L = 41000, T = 41000, R = 41320, B = 41180 } }
                };
            };
            try
            {
                tick = unchecked((uint)Environment.TickCount - 600000);
                mset.IdleMin = 5;
                System.Threading.Thread.Sleep(2500);
                Same(0, shown(), "film ya da oyun sürerken açıldı");
                busy = false;
                True(Until(5, delegate { return motor.IdleOn; }), "boşta açılmadı" + State());
                System.Threading.Thread.Sleep(1000);
                IntPtr h = IntPtr.Zero;
                OnMotor(delegate
                {
                    object t = ((System.Collections.IList)Get(motor, "idle"))[0];
                    h = (IntPtr)Get(t, "Hwnd");
                    Same("True yer", Get(t, "Shown") + " " + ((SceneInst)Get(t, "Inst")).P.Def.Id);
                });
                var r = new RECT { R = 1, B = 1 };
                Win.MapWindowPoints(h, IntPtr.Zero, ref r, 2);
                True(r.L >= 32767, "pencere gerçek ekrana açıldı: " + r.L);
                True(Win.GetForegroundWindow() != h, "öne geçti");
                double[] a = Times();
                System.Threading.Thread.Sleep(300);
                Same(a[0], Times()[0], "örtülen masaüstü çizilmeye devam ediyor");
                tick++;
                True(Until(3, delegate { return !motor.IdleOn && !Win.IsWindow(h); }), "girdiyle kapanmadı");
                System.Threading.Thread.Sleep(300);
                True(Times()[0] > a[0], "masaüstü yeniden başlamadı");
                motor.Locked = true;
                tick = unchecked((uint)Environment.TickCount - 600000);
                System.Threading.Thread.Sleep(2200);
                True(!motor.IdleOn, "kilitliyken açıldı");
            }
            finally
            {
                motor.Locked = false;
                mset.IdleMin = 0;
                motor.IdleScreens = null;
                motor.EndIdle();
            }
        }
    }
}
