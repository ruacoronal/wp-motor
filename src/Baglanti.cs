using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace WpMotor
{
    /// <summary>Widget'a tıklanınca açılan yerler: konumun hava sayfası, alarm ve takvim.</summary>
    public static class Links
    {
        const string ClockStore = "ms-windows-store://pdp/?ProductId=9WZDNCRFJ3PR"; // Microsoft'un Saat uygulaması
        const string OutlookWeb = "https://outlook.live.com/calendar/";

        public static void Open(string what, Settings set)
        {
            if (what == "alarm") Start(Handled("ms-clock") ? "ms-clock:" : ClockStore);
            else if (what == "takvim") Calendar(set.CalendarApp);
            else if (what == "hava") Start(Forecast(Weather.At, Weather.Search));
        }

        public static void Start(string file, string args = "")
        {
            var o = new ProcessStartInfo(file, args) { UseShellExecute = true };
            if (Path.IsPathRooted(file) && File.Exists(file)) o.WorkingDirectory = Path.GetDirectoryName(file); // Gezgin'den açılmış gibi
            try { Process.Start(o); }
            catch (Exception e) { if (!(e is System.ComponentModel.Win32Exception) && !(e is FileNotFoundException)) throw; } // uygulama kaldırılmış olabilir
        }

        // ---- takvim ----
        /// <summary>0 otomatik, 1 Windows'un takvim paneli, 2 Outlook, 3 Google Takvim</summary>
        static void Calendar(int choice)
        {
            string classic = ClassicOutlook();
            if (choice == 3) Start("https://calendar.google.com/calendar/");
            else if (choice != 1 && Handled("outlookcal")) Start("outlookcal:");
            else if (choice != 1 && classic != null) Start(classic, "/select outlook:calendar");
            else if (choice != 2 && Handled("ms-actioncenter")) Start("ms-actioncenter:");
            else Start(OutlookWeb);
        }

        /// <summary>Hesabı tanımlı masaüstü Outlook. Hesapsız açılırsa kurulum sihirbazı çıkacağı için yok sayılır.</summary>
        static string ClassicOutlook()
        {
            using (RegistryKey p = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Office\16.0\Outlook\Profiles"))
                if (p == null || p.SubKeyCount == 0) return null;
            using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\OUTLOOK.EXE"))
            {
                string f = k == null ? null : k.GetValue(null) as string;
                return f != null && File.Exists(f) ? f : null;
            }
        }

        [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)]
        static extern int AssocQueryString(uint flags, int what, string assoc, string verb, StringBuilder text, ref uint length);

        /// <summary>
        /// Bu bağlantı türünü açan bir uygulama kurulu mu? Kayıt defterindeki anahtar uygulama kaldırılınca da kalabildiği için
        /// Windows'a sorulur.
        /// </summary>
        static bool Handled(string scheme)
        {
            var b = new StringBuilder(512);
            uint n = 512;
            return AssocQueryString(0x400, 4, scheme, "open", b, ref n) == 0 && b.Length > 0;
        }

        // ---- hava ----
        /// <summary>
        /// Türkiye'de Meteoroloji Genel Müdürlüğü'nün il ya da ilçe sayfası, başka yerde yr.no'nun koordinat sayfası. Ayarlarda
        /// yalnızca ad ve koordinat durduğu için il, şehir aramasındaki en yakın sonuçtan bulunur.
        /// </summary>
        public static string Forecast(Place at, Func<string, List<Place>> search)
        {
            if (at == null) return "https://www.mgm.gov.tr/";
            Place p = null;
            if (!string.IsNullOrEmpty(at.Name))
                try
                {
                    p = search(at.Name).Where(delegate(Place q) { return Gap(q, at) < .25; }).OrderBy(delegate(Place q)
                    {
                        return Gap(q, at);
                    }) .FirstOrDefault();
                }
            catch (System.Net.WebException) { } // bağlantı yoksa koordinat sayfası denenir
            if (p != null && p.Country == "TR" && !string.IsNullOrEmpty(p.Region))
            {
                string il = Plain(p.Region), ilce = Plain((p.District ?? "").Replace(" İlçesi", ""));
                return "https://www.mgm.gov.tr/tahmin/il-ve-ilceler.aspx?il=" + Uri.EscapeDataString(il)
                    + (ilce == "" || ilce == il ? "" : "&ilce=" + Uri.EscapeDataString(ilce));
            }
            return "https://www.yr.no/en/forecast/daily-table/" + at.Lat.ToString("0.00", CultureInfo.InvariantCulture) + ","
                + at.Lon.ToString("0.00", CultureInfo.InvariantCulture);
        }

        static double Gap(Place a, Place b) { return Math.Max(Math.Abs(a.Lat - b.Lat), Math.Abs(a.Lon - b.Lon)); }

        /// <summary>MGM adresleri Türkçe harfsiz yazılır: Kadıköy, Kadikoy olur.</summary>
        public static string Plain(string s)
        {
            var b = new StringBuilder();
            foreach (char c in s.Replace('ı', 'i').Normalize(NormalizationForm.FormD))
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) b.Append(c);
            return b.ToString();
        }
    }
}
