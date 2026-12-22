using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace WpMotor
{
    /// <summary>
    /// Arayüz dili. Kaynak dil Türkçedir; metnin kendisi anahtardır, karşılığı dil\en.json içindedir.
    /// Karşılığı olmayan metin olduğu gibi döner.
    /// </summary>
    static class L
    {
        static volatile Dictionary<string, string> table;
        static volatile CultureInfo culture = CultureInfo.GetCultureInfo("tr-TR");

        /// <summary>Tarih, sayı ve büyük harf kuralları için.</summary>
        public static CultureInfo Culture { get { return culture; } }
        public static bool English { get { return table != null; } }
        public static string Code { get { return English ? "en" : "tr"; } }

        /// <summary>lang: "tr", "en" ya da boş. Boşsa Windows'un dili Türkçeyse Türkçe, değilse İngilizce seçilir.</summary>
        public static void Init(string lang) { Init(lang, CultureInfo.InstalledUICulture, CultureInfo.CurrentUICulture, CultureInfo.CurrentCulture); }

        internal static void Init(string lang, CultureInfo installed, CultureInfo ui, CultureInfo region)
        {
            bool turkish = lang == "tr" || lang != "en" && (ui ?? installed).TwoLetterISOLanguageName == "tr";
            culture = turkish ? CultureInfo.GetCultureInfo("tr-TR") : region.TwoLetterISOLanguageName == "en" ? region
                : CultureInfo.GetCultureInfo("en-US");
            table = turkish ? null : Read("en.json");
        }

        internal static Dictionary<string, string> Read(string name)
        {
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
                using (var r = new StreamReader(s))
                    return new JavaScriptSerializer().Deserialize<Dictionary<string, string>>(r.ReadToEnd());
        }

        public static string T(string text)
        {
            Dictionary<string, string> t = table;
            string v;
            return t != null && text != null && t.TryGetValue(text, out v) ? v : text;
        }

        /// <summary>Sayıya bağlı metin: İngilizcede 1 için ayrı karşılık ("anahtar#1") varsa onu kullanır.</summary>
        public static string N(string text, int n)
        {
            Dictionary<string, string> t = table;
            string v;
            return n == 1 && t != null && t.TryGetValue(text + "#1", out v) ? v : T(text);
        }

        public static string F(string format, params object[] args)
        {
            string f = args.Length > 0 && args[0] is int ? N(format, (int)args[0]) : T(format);
            return string.Format(culture, f, args);
        }

        public static string[] All(IEnumerable<string> items) { return items.Select(new Func<string, string>(T)).ToArray(); }

        /// <summary>Türkçede %50, İngilizcede 50%.</summary>
        public static string Percent(double v, string format = "0")
        {
            string n = v.ToString(format, culture);
            return English ? n + "%" : "%" + n;
        }

        static readonly Regex attributes = new Regex("(?<= (?:Text|Content|ToolTip|Tag|AutomationProperties\\.Name)=\")[^\"{]+(?=\")");

        /// <summary>Pencere tanımındaki görünen metinleri çevirir.</summary>
        public static string Xaml(string xaml)
        {
            if (!English) return xaml;
            return attributes.Replace(xaml, delegate(Match m)
            {
                string key = WebUtility.HtmlDecode(m.Value), v = T(key);
                return v == key ? m.Value : v.Replace("&", "&amp;").Replace("<", "&lt;").Replace("\"", "&quot;").Replace("\n", "&#x0a;");
            });
        }
    }
}
