using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;

namespace WpMotor
{
    /// <summary>Bakım: silme yalnızca geçici bir sahte klasörde denenir; gerçek dosyalara, çöp kutusuna ve programlara dokunulmaz.</summary>
    static partial class Testler
    {
        static readonly DateTime cleanDay = new DateTime(2026, 12, 23, 12, 0, 0, DateTimeKind.Utc);

        static string Put(string dir, string name, int days, int size = 1000)
        {
            string f = Path.Combine(dir, name);
            Directory.CreateDirectory(Path.GetDirectoryName(f));
            File.WriteAllBytes(f, new byte[size]);
            Age(f, days);
            return f;
        }

        /// <summary>Dosyayı ve üstündeki klasörleri eskitir.</summary>
        static void Age(string f, int days)
        {
            DateTime t = cleanDay.AddDays(-days);
            File.SetCreationTimeUtc(f, t);
            File.SetLastWriteTimeUtc(f, t);
            for (DirectoryInfo d = Directory.GetParent(f); d.FullName.StartsWith(Care.Local) && d.FullName != Care.Local; d = d.Parent)
            {
                d.CreationTimeUtc = t;
                d.LastWriteTimeUtc = t;
            }
        }

        /// <summary>Bakım'ı sahte bir klasöre, boş çöp kutusuna ve çalışmayan tarayıcılara bağlar; sonunda geri alır.</summary>
        static void Sandbox(Action<string> run)
        {
            string old = Care.Local, dir = Path.Combine(Path.GetTempPath(), "wpmotor-bakim-" + Guid.NewGuid().ToString("N"));
            Func<string, bool> running = Care.Running;
            Func<KeyValuePair<long, long>> bin = Care.Bin;
            Func<DateTime> clock = Care.Clock;
            Func<bool> empty = Care.BinEmpty;
            Directory.CreateDirectory(dir);
            Care.Local = dir;
            Care.Running = delegate { return false; };
            Care.Bin = delegate { return new KeyValuePair<long, long>(); };
            Care.FakeAsk();
            Care.BinEmpty = delegate { throw new Exception("çöp kutusu istenmeden boşaltıldı"); };
            try { run(dir); }
            finally
            {
                Care.Local = old;
                Care.Running = running;
                Care.Bin = bin;
                Care.Clock = clock;
                Care.FakeAsk();
                Care.BinEmpty = empty;
                Directory.Delete(dir, true);
            }
        }

        static void BakimGeciciDosyalarTest()
        {
            Sandbox(delegate(string dir)
            {
                string temp = Path.Combine(dir, "Temp"), outside = Put(dir, @"Belgeler\onemli.txt", 90);
                string old = Put(temp, "eski.tmp", 30), fresh = Put(temp, "yeni.tmp", 2), whole = Put(temp, @"eski\ic\a.dat", 30);
                string mixed = Put(temp, @"karisik\eski.dat", 30), live = Put(temp, @"karisik\yeni.dat", 1);
                string locked = Put(temp, @"acik\kitaplik.dll", 30), beside = Put(temp, @"acik\veri.dat", 30);
                string unpacked = Put(temp, @"arsiv\a.txt", 30);
                File.SetCreationTimeUtc(unpacked, cleanDay.AddHours(-1)); // eski tarihli, ama az önce çıkarılmış

                Same(4000L, Care.Sizes(cleanDay)["gecici"], "taranan boyut");
                int left;
                bool moved;
                using (new FileStream(locked, FileMode.Open, FileAccess.Read, FileShare.Read))
                    Same(2000L, Care.Remove(Care.Make(new[] { "gecici" }, cleanDay), out left, out moved), "silinen boyut");
                Same(1, left);
                True(!File.Exists(old) && !Directory.Exists(Path.Combine(temp, "eski")), "eskiler kaldı");
                foreach (string f in new[] { fresh, mixed, live, locked, beside, unpacked, outside }) True(File.Exists(f), f + " silindi");
                True(Directory.Exists(temp), "Temp klasörü silindi");
            });
        }

        /// <summary>Temp içindeki bağlantı başka bir klasörü gösterebilir; oradaki dosyalar silinmemeli.</summary>
        static void BakimBaglantiyaGirmezTest()
        {
            Sandbox(delegate(string dir)
            {
                string target = Put(dir, @"Belgeler\onemli.txt", 90), temp = Path.Combine(dir, "Temp"), a = Put(temp, @"paket\a.dat", 90);
                string dumps = Path.Combine(dir, "CrashDumps"), d = Put(dumps, "x.dmp", 1);
                foreach (string link in new[] { Path.Combine(temp, "bag"), Path.Combine(temp, @"paket\bag"), Path.Combine(dumps, "bag"),
                    Path.Combine(dir, "D3DSCache") })
                {
                    var o = new ProcessStartInfo("cmd.exe", "/c mklink /J \"" + link + "\" \"" + Path.GetDirectoryName(target) + "\"")
                    {
                        UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true
                    };
                    using (Process p = Process.Start(o)) p.WaitForExit();
                    True(Directory.Exists(link), "bağlantı kurulamadı");
                }
                Age(a, 90);
                try
                {
                    int left;
                bool moved;
                    Same(1000L, Care.Remove(Care.Make(Care.Kinds.Select(delegate(Care.Kind k) { return k.Id; }).ToArray(), cleanDay), out left, out moved));
                    True(File.Exists(target), "bağlantının gösterdiği dosya silindi");
                    True(File.Exists(a) && !File.Exists(d), "yanlış dosya silindi");
                }
                finally
                {
                    foreach (string link in new[] { @"Temp\bag", @"Temp\paket\bag", @"CrashDumps\bag", "D3DSCache" })
                        if (Directory.Exists(Path.Combine(dir, link))) Directory.Delete(Path.Combine(dir, link)); // yalnızca bağlantı
                }
            });
        }

        static void BakimTarayiciTest()
        {
            Sandbox(delegate(string dir)
            {
                string chrome = Path.Combine(dir, @"Google\Chrome\User Data"), edge = Path.Combine(dir, @"Microsoft\Edge\User Data");
                string fox = Path.Combine(dir, @"Mozilla\Firefox\Profiles\ab.default");
                string[] keep =
                {
                    Put(chrome, @"Default\Login Data", 1), Put(chrome, @"Default\Network\Cookies", 1), Put(chrome, @"Default\History", 1),
                    Put(chrome, @"Default\Service Worker\CacheStorage\a", 1), Put(chrome, @"Baska\Cache\a", 1),
                    Put(edge, @"Default\Cache\a", 1), Put(fox, "logins.json", 1)
                };
                string[] go =
                {
                    Put(chrome, @"Default\Cache\Cache_Data\f_1", 1), Put(chrome, @"Profile 2\Code Cache\js\b", 1), Put(fox, @"cache2\entries\c", 1)
                };
                Care.Running = delegate(string name) { return name == "msedge"; };
                int left;
                bool moved;
                Same(3000L, Care.Sizes(cleanDay)["tarayici"]);
                Same(3000L, Care.Remove(Care.Make(new[] { "tarayici" }, cleanDay), out left, out moved));
                foreach (string f in keep) True(File.Exists(f), f + " silindi");
                foreach (string f in go) True(!File.Exists(f), f + " kaldı");
            });
        }

        static void BakimYalnizSecileniSilerTest()
        {
            Sandbox(delegate(string dir)
            {
                string dump = Put(Path.Combine(dir, "CrashDumps"), "a.dmp", 1), shader = Put(dir, @"D3DSCache\x\a.bin", 1);
                bool emptied = false;
                Care.Bin = delegate { return new KeyValuePair<long, long>(500, 2); };
                int left;
                bool moved;
                Same(0L, Care.Remove(Care.Make(new string[0], cleanDay), out left, out moved), "hiçbir tür seçili değilken");
                Same(0L, Care.Remove(Care.Make(new[] { "uydurma" }, cleanDay), out left, out moved));
                Same(1000L, Care.Remove(Care.Make(new[] { "rapor" }, cleanDay), out left, out moved)); // çöp kutusu boşaltılırsa deneme düşer
                True(!File.Exists(dump) && File.Exists(shader), "seçilmeyen tür silindi");
                Care.BinEmpty = delegate { return emptied = true; };
                Same(500L, Care.Remove(Care.Make(new[] { "kutu" }, cleanDay), out left, out moved));
                True(emptied, "çöp kutusu boşaltılmadı");
            });
        }

        /// <summary>Masaüstünde sorulmadan silinmez; çift tıklamanın ikincisi ne siler ne soruyu kapatır.</summary>
        static void BakimOnaysizSilmezTest()
        {
            Sandbox(delegate(string dir)
            {
                string dump = Put(Path.Combine(dir, "CrashDumps"), "a.dmp", 1);
                var s = new Settings().Normalize();
                DateTime t = cleanDay;
                Care.Clock = delegate { return t; };
                Action<string, double> tap = delegate(string what, double after)
                {
                    t = t.AddSeconds(after);
                    Care.Command(what, s);
                    BakimBekle();
                };
                tap("sil", 0);
                True(File.Exists(dump), "sorulmadan silindi");

                tap("sor", 0);
                True(Care.Asking != null, "sorulmadı");
                tap("sil", .1);
                True(File.Exists(dump), "çift tıklama sildi");
                tap("vazgec", .1);
                True(Care.Asking != null, "çift tıklama soruyu kapattı");
                s.Clean = new List<string> { "rapor", "kutu" };
                tap("sil", 2);
                True(File.Exists(dump) && Care.Asking == null, "değişen seçimle silindi");

                tap("sor", 0);
                tap("vazgec", 2);
                tap("sil", 2);
                True(File.Exists(dump), "vazgeçilince silindi");
                tap("sor", 0);
                tap("sil", Care.AskTime);
                True(File.Exists(dump), "süresi geçmiş soruyla silindi");

                tap("sor", 0);
                tap("sil", 1);
                True(!File.Exists(dump), "onaylanınca silinmedi");
                Same(0L, Care.Sum(s.Clean), "silinenler hâlâ sayılıyor");
            });
        }

        /// <summary>"Temizle"nin durduğu yerin her noktasında, soru açılınca "Vazgeç" vardır.</summary>
        static void BakimCiftTiklamaVazgecirirTest()
        {
            Care.Fake();
            var set = new Settings().Normalize();
            foreach (string size in new[] { "S", "M", "L" })
            {
                WidgetCfg c = WKind.Of("bakim").New();
                c.Size = size;
                c.Set("icerik", "1");
                Care.FakeAsk();
                System.Drawing.RectangleF was = Sheet.Draw(c, set, cleanDay, 1).Hits.First(delegate(Hit h) { return h.Act == "bakim:sor"; }).R;
                Care.FakeAsk("gecici", "kutu");
                List<Hit> now = Sheet.Draw(c, set, cleanDay, 1).Hits;
                for (float x = was.Left + 1; x < was.Right; x += 5)
                    for (float y = was.Top + 1; y < was.Bottom; y += 3)
                        Same("bakim:vazgec", now.First(delegate(Hit h) { return h.R.Contains(x, y); }).Act, size);
                True(now.Any(delegate(Hit h) { return h.Act == "bakim:sil"; }), size + ": sil düğmesi yok");
            }
            Care.FakeAsk();
        }

        /// <summary>Sorudaki sayılar taze taramadan gelir ve yalnızca sorulan silinir.</summary>
        static void BakimYalnizSorulaniSilerTest()
        {
            Sandbox(delegate(string dir)
            {
                string dumps = Path.Combine(dir, "CrashDumps"), chrome = Path.Combine(dir, @"Google\Chrome\User Data"), a = Put(dumps, "a.dmp", 1);
                string cache = Put(chrome, @"Default\Cache\a", 1);
                var kinds = new List<string> { "rapor", "tarayici", "kutu" };
                bool open = true, emptied = false;
                var bin = new KeyValuePair<long, long>();
                Care.Running = delegate { return open; };
                Care.Bin = delegate { return bin; };
                Care.BinEmpty = delegate { return emptied = true; };
                Care.Found = new Dictionary<string, long> { { "rapor", 7 }, { "kutu", 0 } }; // saatler önceki tarama
                Care.Offer o = null, again = null;
                Action<Care.Offer> redo = delegate(Care.Offer n) { again = n; };
                Care.Ask(kinds, delegate(Care.Offer n) { o = n; });
                BakimBekle();
                Same("rapor 1000", Listed(o), "eski tarama soruldu");
                Same(1000L, Care.Sum(new[] { "rapor" }), "widget eski boyutu gösteriyor");

                // Soru dururken: yeni rapor düştü, tarayıcı kapandı, çöp kutusu doldu.
                string b = Put(dumps, "b.dmp", 0);
                open = false;
                bin = new KeyValuePair<long, long>(900, 3);
                Care.Clean(o, redo);
                BakimBekle();
                True(!File.Exists(a), "sorulan silinmedi");
                True(File.Exists(b) && File.Exists(cache) && !emptied && again == null, "sorulmayan silindi");

                Care.Ask(kinds, delegate(Care.Offer n) { o = n; });
                BakimBekle();
                Same("kutu 900, rapor 1000, tarayici 1000", Listed(o));
                bin = new KeyValuePair<long, long>(5000, 4);
                Care.Clean(o, redo);
                BakimBekle();
                True(!emptied && File.Exists(b) && File.Exists(cache), "değişen çöp kutusu yeniden sorulmadı");
                Same("kutu 5000, rapor 1000, tarayici 1000", Listed(again));
                Care.Clean(again, redo);
                BakimBekle();
                True(emptied && !File.Exists(b) && !File.Exists(cache), "ikinci onayda silinmedi");
            });
        }

        /// <summary>Öbür türler silinirken kutuya atılan dosya onaylanmamıştır: kutu boşaltılmaz, yeni haliyle yeniden sorulur.</summary>
        static void BakimKutuSilerkenDegisirseTest()
        {
            Sandbox(delegate(string dir)
            {
                string dump = Put(Path.Combine(dir, "CrashDumps"), "a.dmp", 1);
                int emptied = 0;
                // Rapor silindiği anda kullanıcı bir dosyayı kutuya atar.
                Care.Bin = delegate { return File.Exists(dump) ? new KeyValuePair<long, long>(500, 2) : new KeyValuePair<long, long>(800, 3); };
                Care.BinEmpty = delegate
                {
                    emptied++;
                    return true;
                };
                Care.Offer o = null, again = null;
                Care.Ask(new List<string> { "rapor", "kutu" }, delegate(Care.Offer n) { o = n; });
                BakimBekle();
                Same("kutu 500, rapor 1000", Listed(o));
                Care.Clean(o, delegate(Care.Offer n) { again = n; });
                BakimBekle();
                True(!File.Exists(dump), "onaylanan rapor silinmedi");
                Same(0, emptied, "onaylanmayan dosya kutuyla birlikte silindi");
                True(again != null, "yeniden sorulmadı");
                Same("kutu 800", Listed(again));
                Care.Clean(again, delegate { });
                BakimBekle();
                Same(1, emptied, "ikinci onayda boşaltılmadı");
            });
        }

        static string Listed(Care.Offer o)
        {
            return string.Join(", ", o.Sizes.OrderBy(delegate(KeyValuePair<string, long> k) { return k.Key; }).Select(delegate(KeyValuePair<string, long> k)
            {
                return k.Key + " " + k.Value;
            }));
        }

        /// <summary>Ayarlar sayfasındaki onay: "Hayır" silmez, metin silinecek her türü adıyla ve boyutuyla sayar.</summary>
        static void BakimSayfaOnayiTest()
        {
            Sandbox(delegate(string dir)
            {
                string dump = Put(Path.Combine(dir, "CrashDumps"), "a.dmp", 1, 3 << 20);
                Care.Bin = delegate { return new KeyValuePair<long, long>(5L << 20, 1); };
                bool emptied = false;
                Care.BinEmpty = delegate { return emptied = true; };
                Sta(delegate
                {
                    Ui u = Bare(new Settings().Normalize());
                    string asked = null;
                    bool answer = false;
                    u.Confirm = delegate(string t)
                    {
                        asked = t;
                        return answer;
                    };
                    Care.Offer o = Care.Make(new[] { "gecici", "rapor", "kutu" }, cleanDay);
                    Call(u, "Offered", o, false);
                    BakimBekle();
                    True(File.Exists(dump) && !emptied, "hayır denince silindi");
                    True(asked.Contains("Hata raporları, 3 MB") && asked.Contains("Geri dönüşüm kutusu, 5 MB") && !asked.Contains("Geçici"), asked);
                    answer = true;
                    Call(u, "Offered", o, false);
                    BakimBekle();
                    True(!File.Exists(dump) && emptied, "evet denince silinmedi");
                });
            });
        }

        static void BakimBekle()
        {
            for (int i = 0; i < 200 && Care.Job != ""; i++) Thread.Sleep(20);
            Same("", Care.Job, "iş bitmedi");
        }

        static void BakimBellekTest()
        {
            List<Care.App> all = Care.Apps();
            int me = Process.GetCurrentProcess().Id;
            Care.App own = all.Find(delegate(Care.App a) { return a.Id == me; });
            True(own != null && own.Bytes > 1 << 20 && own.Session == Process.GetCurrentProcess().SessionId, "kendi sürecimiz okunamadı");
            True(Care.Shrink(me), "kendi belleğimiz boşaltılamadı");

            Func<string, int, int, int, Care.App> app = delegate(string n, int id, int parent, int cpu)
            {
                return new Care.App { Name = n, Id = id, Parent = parent, Session = 1, Bytes = 100L << 20, Cpu = cpu * 100000L };
            };
            Func<int, List<Care.App>> at = delegate(int t) // t: geçen süre; işlemci kullananların sayacı artar
            {
                var l = new List<Care.App> { app("explorer", 1, 0, 0), app("Editor", 10, 1, 0), app("editor-yardimci", 11, 10, 0),
                    app("torun", 12, 11, 0), app("chrome", 20, 1, 0), app("chrome", 21, 20, 0), app("gorusme", 30, 1, 0),
                    app("gorusme", 31, 30, 5 * t), app("EasyAntiCheat_EOS", 40, 1, 0), app("SecurityHealthSystray", 41, 1, 0),
                    app("WP MOTOR", 50, 1, 0), app("mail", 60, 1, 0), app("hizmet", 61, 0, 0), app("kucuk", 62, 1, 0) };
                l[12].Session = 0;
                l[13].Bytes = 5 << 20;
                if (t > 0) l.Add(app("yeni", 70, 1, 0));
                return l;
            };
            Func<int[], string> pick = delegate(int[] front)
            {
                return string.Join(",", Care.Idle(at(0), at(1), front, 1, 50).Select(delegate(Care.App a) { return a.Id; }));
            };
            Same("1,20,21,60", pick(new[] { 10 }), "öndeki, çalışan, koruma ya da kendi süreci seçildi");
            Same("10,11,12,20,21,60", pick(new[] { 1 }), "masaüstü öndeyken");
            Same("1,10,11,12,60", pick(new[] { 21 }), "öndeki programın öteki süreçleri");
            Same("chrome 200", Care.Biggest(at(0), 1).Select(delegate(Care.App a) { return a.Name + " " + (a.Bytes >> 20); }).First());

            DateTime never = DateTime.MinValue;
            True(!Care.Due(0, 99, cleanDay, never, 15), "kapalıyken boşaltıyor");
            True(!Care.Due(80, 79, cleanDay, never, 15) && Care.Due(80, 80, cleanDay, never, 15), "sınır");
            True(!Care.Due(80, 95, cleanDay, cleanDay.AddMinutes(-29), 30) && Care.Due(80, 95, cleanDay, cleanDay.AddMinutes(-30), 30), "ara verilmedi");
            Same(30, Care.NextGap(15, 100L << 20, 9999), "kazanç azken ara açılmadı");
            Same(60, Care.NextGap(30, 4L << 30, 31), "hemen yeniden dolunca ara açılmadı");
            Same(Care.MaxGap, Care.NextGap(Care.MaxGap, 0, 9999), "ara sınırsız büyüdü");
            Same(Care.MinGap, Care.NextGap(120, 4L << 30, 9999), "işe yarayınca ara kısalmadı");
        }

        static void BakimAyarlariTest()
        {
            var s = Settings.Parse("{\"Quality\":1}");
            Same("gecici,rapor", string.Join(",", s.Clean), "eski dosyada varsayılan");
            Same(0, s.RamAuto);
            s = Settings.Parse("{\"Quality\":1,\"Clean\":[\"kutu\",\"C:\\\\\",\"kutu\",null],\"RamAuto\":5}");
            Same("kutu", string.Join(",", s.Clean), "bilinmeyen tür kaldı");
            Same(0, s.RamAuto, "geçersiz sınır");
            s.Clean = new List<string>();
            s.RamAuto = 90;
            s = Settings.Parse(s.ToJson());
            Same(0, s.Clean.Count, "hiçbiri seçilmemişken varsayılana döndü");
            Same(90, s.RamAuto);
        }

        /// <summary>Her durumda doğru düğme durur; sil düğmesi yalnızca soru açıkken vardır.</summary>
        static void BakimDugmeleriTest()
        {
            Care.Fake();
            Func<string, Settings, string> acts = delegate(string size, Settings s)
            {
                WidgetCfg c = WKind.Of("bakim").New();
                c.Size = size;
                using (Sheet.Draw(c, s, cleanDay, 1).Color) { }
                return string.Join(" ", Sheet.Draw(c, s, cleanDay, 1).Hits.Select(delegate(Hit h) { return h.Act; }));
            };
            var set = new Settings().Normalize();
            Care.FakeAsk();
            Same("bakim:ram bakim:sor bakim:ayar", acts("M", set));
            Care.FakeAsk("gecici", "rapor");
            Same("bakim:ram bakim:sil bakim:vazgec bakim:ayar", acts("L", set));
            Care.FakeAsk();
            set.Clean = new List<string>();
            Same("bakim:ram bakim:ayar bakim:ayar", acts("M", set));
            Care.Found = null;
            set = new Settings().Normalize();
            Same("bakim:ram bakim:tara bakim:ayar", acts("M", set));
            Care.Fake();
        }
    }
}
