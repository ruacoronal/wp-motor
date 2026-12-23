using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace WpMotor
{
    /// <summary>
    /// İsteğe bağlı sürüm denetimi. GitHub'daki son yayını okur; indirme ve kurma Ota'dadır. Kapalıyken ağa çıkmaz.
    /// </summary>
    static class Updates
    {
        public const string Page = "https://github.com/ruacoronal/wp-motor/releases/latest";
        const string Api = "https://api.github.com/repos/ruacoronal/wp-motor/releases/latest";

        /// <summary>Testler ağa çıkmasın diye değiştirir.</summary>
        internal static Func<string> Fetch = delegate
        {
            var r = (HttpWebRequest)WebRequest.Create(Api);
            r.UserAgent = "WP-MOTOR"; // GitHub adsız isteği geri çevirir; sürüm ya da bilgisayar bilgisi eklenmez
            r.Accept = "application/vnd.github+json";
            r.Timeout = r.ReadWriteTimeout = 15000;
            using (WebResponse a = r.GetResponse())
                using (var s = new StreamReader(a.GetResponseStream())) return s.ReadToEnd();
        };

        /// <summary>Çalışan sürüm. Testler değiştirir.</summary>
        internal static Version Here = Assembly.GetExecutingAssembly().GetName().Version;

        /// <summary>"1.2.0" ya da "v1.2.0"; başka biçimse null.</summary>
        internal static Version Parse(string v)
        {
            Match m = Regex.Match(v ?? "", "^v?(\\d{1,5})\\.(\\d{1,5})\\.(\\d{1,5})$");
            return m.Success ? new Version(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value), int.Parse(m.Groups[3].Value)) : null;
        }

        /// <summary>
        /// GitHub'ın yanıtındaki yayın; sürümü okunamıyorsa null. Kurulum dosyası ya da özeti yoksa yalnızca V doludur (Ota.Sound false).
        /// </summary>
        internal static Release Read(string json)
        {
            Dictionary<string, object> d;
            try { d = new JavaScriptSerializer { MaxJsonLength = 8 << 20 }.DeserializeObject(json ?? "") as Dictionary<string, object>; }
            catch (ArgumentException) { return null; }
            catch (InvalidOperationException) { return null; }
            Version v = d == null ? null : Parse(Text(d, "tag_name"));
            if (v == null) return null;
            var r = new Release { V = v.ToString() };
            object list;
            if (!d.TryGetValue("assets", out list) || !(list is IEnumerable)) return r;
            foreach (object o in (IEnumerable)list)
            {
                var a = o as Dictionary<string, object>;
                if (a == null || Text(a, "name") != Ota.Name(r.V)) continue;
                string sha = Text(a, "digest") ?? "";
                r.Url = Text(a, "browser_download_url") ?? "";
                r.Sha = sha.StartsWith("sha256:") ? sha.Substring(7) : "";
                long.TryParse(Text(a, "size"), out r.Size);
            }
            return r;
        }

        static string Text(Dictionary<string, object> d, string k)
        {
            object o;
            return d.TryGetValue(k, out o) && o != null ? o.ToString() : null;
        }

        /// <summary>last: önceki denetimin anı (UTC), 0 hiç yapılmadı. Saat geri alınmışsa gelecekteki an sayılmaz.</summary>
        internal static bool Due(long last, DateTime now) { return last > now.Ticks || now.Ticks - last >= TimeSpan.TicksPerDay; }

        internal static bool Newer(Version there, Version here) { return there != null && there > new Version(here.Major, here.Minor, here.Build); }

        /// <summary>
        /// Arka planda sorar. Sonuç: yeni sürümün adı ve yayını, "" güncel, null sorulamadı (internet yok ya da yayın bulunamadı).
        /// </summary>
        public static void Ask(Action<string, Release> done)
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                string v = null;
                Release r = null;
                try
                {
                    r = Read(Fetch());
                    if (r != null) v = Newer(Parse(r.V), Here) ? r.V : "";
                }
                catch (Exception e) { if (!(e is WebException)) Log.Write("sürüm denetimi", e); }
                done(v, r);
            });
        }

        public static void Open() { Process.Start(new ProcessStartInfo(Page) { UseShellExecute = true }); }
    }

    partial class Ui
    {
        System.Windows.Threading.DispatcherTimer daily;
        Action showUpdate; // Hakkında sayfasındaki anahtarlar; şeritten açılınca da doğru görünsün

        /// <summary>
        /// Başlangıçtan bir dakika sonra, sonra her saat son denetimin üstünden bir gün geçti mi diye bakar. Son denetim ayarlarda durur;
        /// program günde kaç kez açılırsa açılsın GitHub'a en çok bir kez sorulur.
        /// </summary>
        void UpdateTimer()
        {
            daily = Timer(60000, delegate
            {
                daily.Interval = TimeSpan.FromHours(1);
                if (!updating && set.Pending == null) Ota.Clear(); // biten güncellemenin kurulum dosyası
                AskDaily();
            });
            daily.Start();
        }

        /// <summary>Yanıt gelmese de o günkü hak kullanılmış sayılır. Güvenli modda ağa hiç çıkılmaz.</summary>
        void AskDaily()
        {
            if (safe || updating || !set.UpdateCheck || !Updates.Due(set.UpdateAt, DateTime.UtcNow)) return;
            set.UpdateAt = DateTime.UtcNow.Ticks;
            Later();
            Updates.Ask(delegate(string v, Release r)
            {
                UiRun(delegate { if (!string.IsNullOrEmpty(v)) Found(v, r); });
            });
        }

        /// <summary>Günlük denetim yeni sürüm buldu: haber verir, istenmişse indirmeye başlar.</summary>
        void Found(string v, Release r)
        {
            if (updating) return;
            bool auto = set.UpdateAuto && v != set.UpdateBad && CanInstall(r);
            Announce(v, r, !auto);
            if (auto) GetUpdate(r, false);
        }

        void Announce(string v, Release r, bool balloon)
        {
            bool fresh = set.UpdateSeen != v, can = CanInstall(r);
            set.UpdateSeen = v;
            if (fresh) Later();
            Tell("surum", delegate { return L.F("WP MOTOR {0} çıktı.", v); }, delegate
            {
                return can ? L.T("Şimdi kur") : L.T("Sayfasını aç");
            }, delegate
            {
                if (can) GetUpdate(r, true);
                else
                {
                    Untell("surum");
                    Updates.Open();
                }
            }, false);
            if (fresh && balloon && w == null) Balloon(L.F("WP MOTOR {0} çıktı.", v), can ? new Action(Show) : Updates.Open);
        }

        void UpdateRows()
        {
            var ask = new System.Windows.Controls.Button { Content = L.T("Şimdi denetle") };
            Release found = null;
            ask.Click += delegate
            {
                if (updating) return;
                if (found != null)
                {
                    GetUpdate(found, true);
                    return;
                }
                ask.IsEnabled = false;
                ask.Content = L.T("Bakılıyor…");
                Updates.Ask(delegate(string v, Release r)
                {
                    UiRun(delegate
                    {
                        ask.IsEnabled = true;
                        bool can = !string.IsNullOrEmpty(v) && CanInstall(r);
                        ask.Content = v == null ? L.T("Bakılamadı, yeniden dene") : v == "" ? L.T("Güncel")
                            : can ? L.F("{0} sürümünü kur", v) : L.F("{0} sürümü var", v);
                        if (can) found = r;
                        if (!string.IsNullOrEmpty(v) && !updating) Announce(v, r, false);
                    });
                });
            };
            Head(L.T("Güncelleme"));
            bool ours = Ota.Installed();
            var auto = new System.Windows.Controls.CheckBox { IsChecked = ours && set.UpdateAuto, IsEnabled = ours };
            var check = new System.Windows.Controls.CheckBox { IsChecked = set.UpdateCheck };
            check.Click += delegate
            {
                set.UpdateCheck = check.IsChecked == true;
                if (!set.UpdateCheck) auto.IsChecked = set.UpdateAuto = false; // sormadan kuramaz
                Later();
            };
            auto.Click += delegate { AutoUpdate(auto.IsChecked == true); };
            showUpdate = delegate
            {
                check.IsChecked = set.UpdateCheck;
                auto.IsChecked = set.UpdateAuto;
            };
            Group(Item(L.T("Yeni sürümü günde bir kez denetle"), L.T("GitHub'a sorar ve haber verir. Kapalıyken hiç bağlanmaz."), check),
                Item(L.T("Yeni sürümü kendiliğinden kur"), ours
                    ? L.T("İndirir, doğrular ve sen bilgisayarı kullanmazken kurar. Ayarların ve sahnelerin yerinde kalır.")
                    : L.T("Yalnızca kurulum programıyla kurulan kopyada çalışır."), auto),
                Item(L.T("Sürüm denetimi"), null, ask));
        }
    }
}
