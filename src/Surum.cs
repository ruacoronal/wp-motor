using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;

namespace WpMotor
{
    /// <summary>
    /// İsteğe bağlı sürüm denetimi. GitHub'daki son yayının etiketini okur; hiçbir şey indirmez ve kurmaz. Kapalıyken ağa çıkmaz.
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

        static Version Current { get { return Assembly.GetExecutingAssembly().GetName().Version; } }

        /// <summary>"v1.2.0" ya da "1.2.0" etiketinden sürüm; başka biçimse null.</summary>
        internal static Version Tag(string json)
        {
            Match m = Regex.Match(json ?? "", "\"tag_name\"\\s*:\\s*\"v?(\\d{1,5})\\.(\\d{1,5})\\.(\\d{1,5})\"");
            return m.Success ? new Version(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value), int.Parse(m.Groups[3].Value)) : null;
        }

        /// <summary>last: önceki denetimin anı (UTC), 0 hiç yapılmadı. Saat geri alınmışsa gelecekteki an sayılmaz.</summary>
        internal static bool Due(long last, DateTime now) { return last > now.Ticks || now.Ticks - last >= TimeSpan.TicksPerDay; }

        internal static bool Newer(Version there, Version here) { return there != null && there > new Version(here.Major, here.Minor, here.Build); }

        /// <summary>
        /// Arka planda sorar. Sonuç: yeni sürümün adı, "" güncel, null sorulamadı (internet yok ya da yayın bulunamadı).
        /// </summary>
        public static void Ask(Action<string> done)
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                string r = null;
                try
                {
                    Version v = Tag(Fetch());
                    if (v != null) r = Newer(v, Current) ? v.ToString() : "";
                }
                catch (Exception e) { if (!(e is WebException)) Log.Write("sürüm denetimi", e); }
                done(r);
            });
        }

        public static void Open() { Process.Start(new ProcessStartInfo(Page) { UseShellExecute = true }); }
    }

    partial class Ui
    {
        System.Windows.Threading.DispatcherTimer daily;

        /// <summary>
        /// Başlangıçtan bir dakika sonra, sonra her saat son denetimin üstünden bir gün geçti mi diye bakar. Son denetim ayarlarda durur;
        /// program günde kaç kez açılırsa açılsın GitHub'a en çok bir kez sorulur.
        /// </summary>
        void UpdateTimer()
        {
            daily = Timer(60000, delegate
            {
                daily.Interval = TimeSpan.FromHours(1);
                AskDaily();
            });
            daily.Start();
        }

        /// <summary>Yanıt gelmese de o günkü hak kullanılmış sayılır. Güvenli modda ağa hiç çıkılmaz.</summary>
        void AskDaily()
        {
            if (safe || !set.UpdateCheck || !Updates.Due(set.UpdateAt, DateTime.UtcNow)) return;
            set.UpdateAt = DateTime.UtcNow.Ticks;
            Later();
            Updates.Ask(delegate(string v)
            {
                UiRun(delegate { if (!string.IsNullOrEmpty(v)) Announce(v); });
            });
        }

        void Announce(string v)
        {
            bool fresh = set.UpdateSeen != v;
            set.UpdateSeen = v;
            if (fresh) Later();
            Tell("surum", delegate { return L.F("WP MOTOR {0} çıktı.", v); }, delegate { return L.T("Sayfasını aç"); }, delegate
            {
                Untell("surum");
                Updates.Open();
            }, false);
            if (fresh && w == null) Balloon(L.F("WP MOTOR {0} çıktı.", v), Updates.Open);
        }

        void UpdateRows()
        {
            var ask = new System.Windows.Controls.Button { Content = L.T("Şimdi denetle") };
            ask.Click += delegate
            {
                ask.IsEnabled = false;
                ask.Content = L.T("Bakılıyor…");
                Updates.Ask(delegate(string v)
                {
                    UiRun(delegate
                    {
                        ask.IsEnabled = true;
                        ask.Content = v == null ? L.T("Bakılamadı, yeniden dene") : v == "" ? L.T("Güncel") : L.F("{0} sürümü var", v);
                        if (!string.IsNullOrEmpty(v)) Announce(v);
                    });
                });
            };
            Head(L.T("Güncelleme"));
            Group(Switch(L.T("Yeni sürümü günde bir kez denetle"),
                L.T("GitHub'a sorar ve yalnızca haber verir; kendiliğinden indirmez. Kapalıyken hiç bağlanmaz."), set.UpdateCheck, delegate(bool v)
            {
                set.UpdateCheck = v;
                Later();
            }), Item(L.T("Sürüm denetimi"), null, ask));
        }
    }
}
