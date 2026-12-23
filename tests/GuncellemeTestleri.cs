using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading;
using System.Windows.Threading;

namespace WpMotor
{
    /// <summary>Kendiliğinden güncelleme. Hiçbiri ağa çıkmaz ve gerçek kurulum yapmaz.</summary>
    static partial class Testler
    {
        static int FakeSetup(string folder)
        {
            File.WriteAllText(Path.Combine(folder, "kuruldu.txt"), folder);
            return 7;
        }

        static Release Pack(string v, byte[] data)
        {
            using (SHA256 h = SHA256.Create())
                return new Release
                {
                    V = v, Size = data.Length, Sha = BitConverter.ToString(h.ComputeHash(data)).Replace("-", "").ToLowerInvariant(),
                    Url = "https://github.com/ruacoronal/wp-motor/releases/download/v" + v + "/WP-MOTOR-Setup-" + v + ".exe"
                };
        }

        static string Reply(Release r)
        {
            return "{\"tag_name\":\"v" + r.V + "\",\"assets\":[{\"name\":\"WP-MOTOR-" + r.V + ".zip\",\"size\":1,\"digest\":\"sha256:00\"},{\"name\":\""
                + "WP-MOTOR-Setup-" + r.V + ".exe\",\"size\":" + r.Size + ",\"digest\":\"sha256:" + r.Sha + "\",\"browser_download_url\":\"" + r.Url
                + "\"}]}";
        }

        /// <summary>Ağ, kurulum denetimi ve kurulum programı yerine sahteleri koyar; bitince geri alır.</summary>
        static void FakeOta(Func<string, Stream> net, Action<string, string, Action<int>> launch, Action a)
        {
            var open = Ota.Open;
            var installed = Ota.Installed;
            var run = Ota.Launch;
            Version here = Updates.Here;
            try
            {
                Ota.Open = net;
                Ota.Installed = delegate { return true; };
                Ota.Launch = launch;
                Updates.Here = new Version(1, 0, 0, 0);
                Fresh(a);
            }
            finally
            {
                Ota.Open = open;
                Ota.Installed = installed;
                Ota.Launch = run;
                Updates.Here = here;
            }
        }

        static void OtaYayinOkunurTest()
        {
            Release a = Pack("2.0.0", new byte[] { 1, 2 }), b = Updates.Read(Reply(a));
            True(Ota.Sound(b), "yayın okunamadı");
            Same(a.Url + a.Sha + a.Size, b.Url + b.Sha + b.Size);
            // Başka depo, başka sunucu, http, başka sürümün dosyası, eksik özet ve boyut kabul edilmez.
            foreach (Action<Release> spoil in new Action<Release>[]
            {
                delegate(Release r) { r.Url = r.Url.Replace("ruacoronal", "baskasi"); }, delegate(Release r) { r.Url = r.Url.Replace("https", "http"); },
                delegate(Release r) { r.Url = r.Url.Replace("github.com", "github.com.ornek.net"); },
                delegate(Release r) { r.Url = r.Url.Replace("2.0.0", "1.9.0"); }, delegate(Release r) { r.Url += "?a"; },
                delegate(Release r) { r.Sha = ""; }, delegate(Release r) { r.Sha = r.Sha.Substring(1); }, delegate(Release r) { r.Size = 0; },
                delegate(Release r) { r.Size = 1L << 40; }
            })
            {
                Release c = Updates.Read(Reply(a));
                spoil(c);
                True(!Ota.Sound(Updates.Read(Reply(c))), "kabul edildi: " + Reply(c));
            }
            Same(false, Ota.Sound(null));
            Same(null, Settings.Parse("{\"Quality\":1,\"Pending\":{\"V\":\"2.0.0\",\"Url\":\"http://x\"}}").Normalize().Pending, "bozuk kayıt ayarlarda kaldı");
        }

        static void OtaIndirmeTest()
        {
            byte[] good = Enumerable.Range(0, 300000).Select(delegate(int i) { return (byte)(i * 7); }).ToArray(), serve = good;
            int asked = 0;
            FakeOta(delegate(string u)
            {
                asked++;
                if (serve == null) throw new WebException("yok");
                return new MemoryStream(serve);
            }, null, delegate
            {
                Release r = Pack("2.0.0", good);
                string dir = Path.Combine(Settings.Root, "veri", "guncelleme");
                Func<string> get = delegate
                {
                    try { return File.ReadAllBytes(Ota.Get(r, delegate { })).SequenceEqual(good) ? "tamam" : "farklı"; }
                    catch (Exception e) { return e.GetType().Name; }
                };
                Func<string> left = delegate { return string.Join(",", Directory.GetFiles(dir).Select(new Func<string, string>(Path.GetFileName))); };

                var wrong = (byte[])good.Clone();
                wrong[200000] ^= 1;
                foreach (byte[] bad in new[] { wrong, good.Take(299999).ToArray(), good.Concat(new byte[] { 0 }).ToArray(), new byte[0] })
                {
                    serve = bad;
                    Same("InvalidDataException", get(), "bozuk dosya kabul edildi");
                    Same("", left(), "bozuk dosya diskte kaldı");
                }
                serve = null;
                Same("WebException", get());
                serve = good;
                var seen = new List<int>();
                Ota.Get(r, seen.Add);
                Same(100, seen.Last());
                int before = asked;
                Same("tamam", get());
                Same(before, asked, "inmiş dosya yeniden indirildi");
                Same("WP-MOTOR-Setup-2.0.0.exe", left());

                // Diskteki dosya sonradan değişti: çalıştırılmaz, yeniden indirilir.
                File.WriteAllBytes(Path.Combine(dir, left()), wrong);
                bool ran = false;
                Ota.Launch = delegate { ran = true; };
                try { Ota.Run(r, delegate { }); }
                catch (InvalidDataException) { }
                Same(false, ran, "değişmiş dosya çalıştırıldı");
                Same("tamam", get());
                Ota.Clear();
                Same(false, Directory.Exists(dir));
            });
        }

        /// <summary>Gerçek bir süreç başlatılır: boşluklu klasör adı bozulmadan geçmeli, çıkış kodu bildirilmeli.</summary>
        static void OtaBaslatmaTest()
        {
            byte[] me = File.ReadAllBytes(Assembly.GetExecutingAssembly().Location);
            var real = Ota.Launch;
            FakeOta(delegate { return new MemoryStream(me); }, real, delegate
            {
                string was = Settings.Root, spaced = Path.Combine(was, "WP MOTOR");
                Directory.CreateDirectory(spaced);
                try
                {
                    Settings.Root = spaced + "\\"; // BaseDirectory böyle biter; tırnaktan önceki ters bölü yolu bozardı
                    Release r = Pack("2.0.0", me);
                    Ota.Get(r, delegate { });
                    int code = -1;
                    Ota.Run(r, delegate(int c) { code = c; });
                    True(Until(20, delegate { return code != -1; }), "kurulum programı bitmedi");
                    Same("7 " + spaced, code + " " + File.ReadAllText(Path.Combine(spaced, "kuruldu.txt")));
                }
                finally { Settings.Root = was; }
            });
        }

        static void OtaKurmaAkisiTest()
        {
            byte[] data = { 1, 2, 3 };
            Release r = Pack("2.0.0", data);
            int ran = 0;
            FakeOta(delegate { return new MemoryStream(data); }, delegate { ran++; }, delegate
            {
                var s = new Settings { UpdateCheck = true, UpdateAuto = true }.Normalize();
                Ui u = Bare(s);
                var eng = new Engine(s);
                Set(u, "eng", eng);
                var notes = (IList)Get(u, "notes");
                Func<string> note = delegate { return ((Func<string>)Get(notes[notes.Count - 1], "Text"))(); };

                Ota.Get(r, delegate { });
                Call(u, "Fetched", r, null);
                Same(0, ran, "beklemeden kuruldu");
                Same("2.0.0", s.Pending.V);

                // Yalnızca kimse kullanmazken: her engel tek başına yetmeli.
                uint idle = 5 * 60000;
                bool film = false;
                eng.InputTick = delegate { return unchecked((uint)Environment.TickCount - idle); };
                eng.Occupied = delegate { return film; };
                Action<string> no = delegate(string why)
                {
                    Call(u, "TryCalm");
                    Same(0, ran, why);
                };
                idle = 60000;
                no("kullanıcı daha yeni ayrılmıştı");
                idle = 5 * 60000;
                film = true;
                no("film açıktı");
                film = false;
                Set(u, "dirty", true);
                no("kaydedilmemiş sahne vardı");
                Set(u, "dirty", false);
                var focus = new WidgetCfg { Kind = "odak", Id = "ota-odak" };
                s.Widgets.Add(focus);
                FocusTimer.Toggle(focus);
                no("odak sayacı çalışıyordu");
                FocusTimer.Toggle(focus);
                s.UpdateBad = "2.0.0";
                no("kurulamayan sürüm yeniden denendi");
                s.UpdateBad = "";
                s.UpdateAuto = false;
                no("kendiliğinden kurma kapalıydı");
                s.UpdateAuto = true;
                eng.Paused = true;
                Call(u, "TryCalm");
                Same(1, ran, "uygun anda kurulmadı");
                Call(u, "TryCalm");
                Same(1, ran, "kurulum iki kez başladı");
                Settings saved = Settings.Load();
                Same("2.0.0 1", saved.UpdateTo + " " + saved.UpdateBack, "kapanmadan önce kaydedilmedi");

                // Yeni sürüm açıldı.
                Updates.Here = new Version(2, 0, 0, 0);
                Ui v = Bare(saved);
                Set(v, "eng", new Engine(saved));
                Call(v, "UpdateResult");
                notes = (IList)Get(v, "notes");
                Same("WP MOTOR 2.0.0 kuruldu.", note());
                Same("True  ", ((Engine)Get(v, "eng")).Paused + " " + saved.UpdateTo + " " + saved.UpdateBad);
                Same(null, saved.Pending);

                // Kurulum geri alındı, eski sürüm açıldı.
                Updates.Here = new Version(1, 0, 0, 0);
                saved = Settings.Load();
                Ui o = Bare(saved);
                Set(o, "eng", new Engine(saved));
                Call(o, "UpdateResult");
                notes = (IList)Get(o, "notes");
                Same("WP MOTOR 2.0.0 kurulamadı; şimdiki sürüm çalışmayı sürdürüyor.", note());
                Same(" 2.0.0", saved.UpdateTo + " " + saved.UpdateBad);
                Set(o, "updating", false);
                Call(o, "Found", "2.0.0", r);
                Same(false, Get(o, "updating"), "kurulamayan sürüm kendiliğinden yeniden indirildi");
            });
        }

        static void OtaKullaniciIsterseTest()
        {
            byte[] data = { 1, 2, 3 };
            Release r = Pack("2.0.0", data);
            int ran = 0;
            FakeOta(delegate { return new MemoryStream(data); }, delegate { ran++; }, delegate
            {
                var s = new Settings().Normalize();
                Ui u = Bare(s);
                Set(u, "eng", new Engine(s));
                var notes = (IList)Get(u, "notes");
                Func<string> note = delegate { return ((Func<string>)Get(notes[notes.Count - 1], "Text"))(); };
                Func<string> button = delegate
                {
                    var b = (Func<string>)Get(notes[notes.Count - 1], "Button");
                    return b == null ? "" : b();
                };
                // Kendiliğinden kurma kapalı: yalnızca haber verilir.
                Call(u, "Found", "2.0.0", r);
                Same("WP MOTOR 2.0.0 çıktı. Şimdi kur False", note() + " " + button() + " " + Get(u, "updating"));

                Set(u, "dirty", true);
                Call(u, "GetUpdate", r, true);
                True(note().StartsWith("Güncelleme programı yeniden başlatır."), note());
                Same(false, Get(u, "updating"), "kaydedilmemiş sahne varken indirildi");
                Set(u, "dirty", false);

                Set(u, "updateNow", true);
                Call(u, "Fetched", r, "ag");
                Same("Güncelleme indirilemedi. İnternet bağlantını denetle. Yeniden dene", note() + " " + button());
                Set(u, "updateNow", true);
                Call(u, "Fetched", r, "bozuk");
                True(note().Contains("aynı değil"), note());
                Same(0, ran);

                Ota.Get(r, delegate { });
                Set(u, "updateNow", true);
                Call(u, "Fetched", r, null);
                Same("1 WP MOTOR 2.0.0 kuruluyor. Program birazdan yeniden açılacak.", ran + " " + note());

                // Zip kopyası kendini güncelleyemez; sayfa açılır.
                Ota.Installed = delegate { return false; };
                Ui z = Bare(new Settings().Normalize());
                notes = (IList)Get(z, "notes");
                Call(z, "Found", "2.0.0", r);
                Same("Sayfasını aç", button());
                Call(z, "OfferUpdates");
                Same(1, notes.Count, "zip kopyasına önerildi");

                // Kurulu kopyada bir kez önerilir; kabul edilene dek ağ kapalı kalır.
                Ota.Installed = delegate { return true; };
                var t = new Settings { UpdateAt = DateTime.UtcNow.Ticks }.Normalize();
                Ui y = Bare(t);
                notes = (IList)Get(y, "notes");
                Call(y, "OfferUpdates");
                Same("1 False False", notes.Count + " " + t.UpdateCheck + " " + t.UpdateAuto);
                ((Action)Get(notes[0], "Act"))();
                Same("0 True True", notes.Count + " " + t.UpdateCheck + " " + t.UpdateAuto);
                t.UpdateCheck = false;
                Call(y, "OfferUpdates");
                Same(0, notes.Count, "ikinci kez önerildi");
            });
        }
    }
}
