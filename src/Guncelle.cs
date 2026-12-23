using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;

namespace WpMotor
{
    /// <summary>Yayımlanmış bir sürümün kurulum dosyası. İnen dosya kurulana dek ayarlarda da durur.</summary>
    public class Release
    {
        public string V = "", Url = "", Sha = "";
        public long Size;
    }

    /// <summary>
    /// Yeni sürümü indirir, GitHub'ın bildirdiği SHA-256 özetiyle karşılaştırır ve kurulum programını sessizce çalıştırır. Çalışan program
    /// kendi dosyalarının üstüne yazamaz; değiştirmeyi, yarıda kalırsa geri almayı ve yeniden açmayı kurulum programı yapar.
    /// </summary>
    static class Ota
    {
        const string From = "https://github.com/ruacoronal/wp-motor/releases/download/v";
        const long Biggest = 200L << 20;

        static string Folder { get { return Path.Combine(Settings.Root, "veri", "guncelleme"); } }

        internal static string Name(string v) { return "WP-MOTOR-Setup-" + v + ".exe"; }

        /// <summary>Yalnızca kurulum programıyla kurulan kopya kendini güncelleyebilir; zip'ten çalışan kopyanın kaydı yoktur.</summary>
        internal static Func<bool> Installed = delegate
        {
            string f = Registration.Read(Registration.Uninstall, "InstallLocation"), here = Settings.Root.TrimEnd('\\');
            return f != null && string.Equals(f.TrimEnd('\\'), here, StringComparison.OrdinalIgnoreCase)
                && File.Exists(Path.Combine(here, "kurulum.txt"));
        };

        /// <summary>
        /// Eksiksiz ve bu deponun yayınını gösteren bir kayıt mı? Adres yanıttan geldiği gibi kullanılmaz, beklenenle aynı olmalıdır.
        /// </summary>
        internal static bool Sound(Release r)
        {
            return r != null && Regex.IsMatch(r.V ?? "", "^\\d{1,5}\\.\\d{1,5}\\.\\d{1,5}$") && r.Url == From + r.V + "/" + Name(r.V)
                && Regex.IsMatch(r.Sha ?? "", "^[0-9a-f]{64}$") && r.Size > 0 && r.Size <= Biggest;
        }

        /// <summary>Testler ağa çıkmasın diye değiştirir.</summary>
        internal static Func<string, Stream> Open = delegate(string url)
        {
            var r = (HttpWebRequest)WebRequest.Create(url);
            r.UserAgent = "WP-MOTOR";
            r.Timeout = r.ReadWriteTimeout = 30000;
            WebResponse a = r.GetResponse();
            if (a.ResponseUri.Scheme == Uri.UriSchemeHttps) return a.GetResponseStream();
            a.Close();
            throw new WebException("https değil: " + a.ResponseUri.Host);
        };

        /// <summary>Dosya bu sürümün kurulum dosyasının tıpatıp aynısı mı?</summary>
        static bool Same(Stream s, Release r)
        {
            if (s.Length != r.Size) return false;
            s.Position = 0;
            using (SHA256 h = SHA256.Create())
                return BitConverter.ToString(h.ComputeHash(s)).Replace("-", "").ToLowerInvariant() == r.Sha;
        }

        /// <summary>
        /// Kurulum dosyasının yolu; daha önce indiyse yeniden indirmez. Özeti tutmayan dosya silinir ve InvalidDataException fırlatılır.
        /// progress: yüzde.
        /// </summary>
        public static string Get(Release r, Action<int> progress)
        {
            if (!Sound(r)) throw new InvalidDataException("yayın kaydı eksik");
            string file = Path.Combine(Folder, Name(r.V)), part = file + ".part";
            Directory.CreateDirectory(Folder);
            if (File.Exists(file))
            {
                using (var s = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read)) if (Same(s, r)) return file;
                File.Delete(file);
            }
            bool ok;
            using (Stream net = Open(r.Url))
                using (var s = new FileStream(part, FileMode.Create, FileAccess.ReadWrite, FileShare.None))
                {
                    var b = new byte[65536];
                    long all = 0;
                    for (int n; all <= r.Size && (n = net.Read(b, 0, b.Length)) > 0;)
                    {
                        s.Write(b, 0, n);
                        all += n;
                        progress((int)Math.Min(100, all * 100 / r.Size));
                    }
                    ok = Same(s, r);
                }
            if (!ok)
            {
                File.Delete(part);
                throw new InvalidDataException("özet tutmuyor");
            }
            File.Move(part, file);
            return file;
        }

        /// <summary>
        /// Kurulum programını başlatır. Program bu sırada kapanacağı için exited yalnızca kurulum başaramadığında işe yarar.
        /// Testler değiştirir.
        /// </summary>
        internal static Action<string, string, Action<int>> Launch = delegate(string file, string folder, Action<int> exited)
        {
            var p = new Process
            {
                StartInfo = new ProcessStartInfo(file, "--sessiz --hedef \"" + folder + "\"")
                {
                    UseShellExecute = false, WorkingDirectory = Path.GetTempPath()
                },
                EnableRaisingEvents = true
            };
            p.Exited += delegate
            {
                int code = p.ExitCode;
                p.Dispose();
                exited(code);
            };
            p.Start();
        };

        /// <summary>Özete başlatmadan hemen önce yeniden bakar; bakarken ve başlatırken dosya değiştirilemesin diye açık tutar.</summary>
        public static void Run(Release r, Action<int> exited)
        {
            string file = Path.Combine(Folder, Name(r.V));
            using (var s = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                if (!Sound(r) || !Same(s, r)) throw new InvalidDataException("özet tutmuyor");
                Launch(file, Settings.Root.TrimEnd('\\'), exited);
            }
        }

        public static void Clear()
        {
            try { if (Directory.Exists(Folder)) Directory.Delete(Folder, true); }
            catch (IOException) { } // kurulum programı daha kapanmamış; sonraki açılışta silinir
            catch (UnauthorizedAccessException) { }
        }
    }

    partial class Ui
    {
        /// <summary>Güncelleme programı yeniden başlatınca geri gelecekler (Settings.UpdateBack).</summary>
        const int BackPaused = 1, BackWindow = 2;

        bool updating; // iniyor ya da kuruluyor
        bool updateNow; // inince beklemeden kur
        bool reopen;
        System.Windows.Threading.DispatcherTimer calm;

        bool CanInstall(Release r) { return Ota.Sound(r) && Ota.Installed(); }

        // ---- indirme ----
        /// <summary>now: kullanıcı istedi, iner inmez kurulur. Değilse bilgisayarın boş kalması beklenir.</summary>
        void GetUpdate(Release r, bool now)
        {
            if (now && dirty)
            {
                Tell("surum", delegate
                {
                    return L.T("Güncelleme programı yeniden başlatır. Önce düzenleyicideki değişiklikleri kaydet.");
                }, delegate { return L.T("Şimdi kur"); }, delegate { GetUpdate(r, true); }, false);
                return;
            }
            updateNow |= now;
            if (now) Progress(r, 0);
            if (updating) return;
            updating = true;
            int last = 0;
            ThreadPool.QueueUserWorkItem(delegate
            {
                string why = null;
                try
                {
                    Ota.Get(r, delegate(int p)
                    {
                        if (p < last + 10) return;
                        last = p;
                        UiRun(delegate { if (updateNow) Progress(r, p); });
                    });
                }
                catch (Exception e)
                {
                    Log.Write("güncelleme indirme", e);
                    why = e is InvalidDataException ? "bozuk" : "ag";
                }
                UiRun(delegate { Fetched(r, why); });
            });
        }

        void Progress(Release r, int p)
        {
            Tell("surum", delegate { return L.F("WP MOTOR {0} indiriliyor… %{1}", r.V, p); }, null, null, false);
        }

        void Fetched(Release r, string why)
        {
            bool now = updateNow;
            updating = updateNow = false;
            if (why != null)
            {
                if (now)
                    Tell("surum", delegate
                    {
                        return why == "ag" ? L.T("Güncelleme indirilemedi. İnternet bağlantını denetle.")
                            : L.T("İnen güncelleme GitHub'daki dosyayla aynı değil; silindi ve kurulmadı.");
                    }, delegate { return L.T("Yeniden dene"); }, delegate { GetUpdate(r, true); }, false);
                return;
            }
            set.Pending = r;
            Later();
            if (now) Install(r);
            else WaitCalm();
        }

        // ---- kurma ----
        /// <summary>
        /// Kendiliğinden kurmak için uygun an: pencere kapalı, kimse bilgisayarı kullanmıyor ve yeniden başlayınca yarım kalacak iş yok.
        /// </summary>
        bool Calm()
        {
            return !updating && !dirty && w == null && !eng.GameOpen && !Care.Working
                && !set.Widgets.Any(delegate(WidgetCfg c) { return c.Kind == "odak" && FocusTimer.Of(c).Running; })
                && Engine.IdleLong((uint)Environment.TickCount, eng.InputTick(), 3) && !eng.Occupied();
        }

        void WaitCalm()
        {
            if (calm == null) calm = Timer(60000, delegate { TryCalm(); });
            calm.Start();
        }

        void TryCalm()
        {
            if (set.UpdateAuto && set.Pending != null && set.Pending.V != set.UpdateBad && CanInstall(set.Pending))
            {
                if (Calm()) Install(set.Pending);
            }
            else if (calm != null) calm.Stop();
        }

        void Install(Release r)
        {
            // Yazılanlar indirme sürerken değişmiş olabilir; kapanışta soru çıkarsa kurulum programı beklemekten vazgeçerdi.
            if (dirty)
            {
                GetUpdate(r, true);
                return;
            }
            updating = true;
            set.UpdateTo = r.V;
            set.UpdateBack = (eng.Paused ? BackPaused : 0) | (w != null && w.IsVisible ? BackWindow : 0);
            TrySave();
            Tell("surum", delegate { return L.F("WP MOTOR {0} kuruluyor. Program birazdan yeniden açılacak.", r.V); }, null, null, false);
            try { Ota.Run(r, delegate(int code) { UiRun(delegate { NotInstalled(r.V); }); }); }
            catch (Exception e)
            {
                Log.Write("güncelleme kurma", e);
                NotInstalled(r.V);
            }
        }

        /// <summary>Kurulum olmadı. Aynı sürüm kendiliğinden bir daha denenmez; kullanıcı isterse dener.</summary>
        void NotInstalled(string v)
        {
            updating = false;
            set.UpdateBad = v;
            set.UpdateTo = "";
            set.Pending = null;
            Later();
            Tell("surum", delegate { return L.F("WP MOTOR {0} kurulamadı; şimdiki sürüm çalışmayı sürdürüyor.", v); },
                delegate { return L.T("Sayfasını aç"); }, delegate
            {
                Untell("surum");
                Updates.Open();
            }, true);
        }

        /// <summary>Açılışta: önceki süreç bir güncelleme başlattıysa sonucunu bildirir, pencereyi ve duraklatmayı geri getirir.</summary>
        void UpdateResult()
        {
            if (set.Pending != null && !Updates.Newer(Updates.Parse(set.Pending.V), Updates.Here)) set.Pending = null;
            string v = set.UpdateTo;
            if (v != "")
            {
                if ((set.UpdateBack & BackPaused) != 0) eng.Paused = true;
                reopen = (set.UpdateBack & BackWindow) != 0;
                if (Updates.Newer(Updates.Parse(v), Updates.Here)) NotInstalled(v);
                else
                {
                    set.UpdateTo = "";
                    set.Pending = null;
                    Later();
                    Tell("surum", delegate { return L.F("WP MOTOR {0} kuruldu.", v); }, delegate { return L.T("Yenilikler"); }, delegate
                    {
                        Untell("surum");
                        Updates.Open();
                    }, !reopen);
                }
            }
            if (set.Pending == null) return;
            Announce(set.Pending.V, set.Pending, false);
            WaitCalm();
        }

        /// <summary>Kurulu kopyada, pencere ilk açıldığında bir kez sorulur. Kabul edilmedikçe ağa çıkılmaz.</summary>
        void OfferUpdates()
        {
            if (set.UpdateAsked || set.UpdateCheck || safe || !Ota.Installed()) return;
            set.UpdateAsked = true;
            Later();
            Tell("otomatik", delegate
            {
                return L.T("WP MOTOR yeni sürümleri kendisi indirip kurabilir. Bunun için günde bir kez GitHub'a sorar.");
            }, delegate { return L.T("Otomatik güncellemeyi aç"); }, delegate
            {
                Untell("otomatik");
                AutoUpdate(true);
                AskDaily();
            }, false);
        }

        void AutoUpdate(bool on)
        {
            set.UpdateAuto = on;
            if (on) set.UpdateCheck = true;
            Later();
            if (showUpdate != null) showUpdate();
            if (on && set.Pending != null) WaitCalm();
        }
    }
}
