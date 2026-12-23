using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading;
using System.Xml;

namespace WpMotor
{
    /// <summary>Haber başlıkları ve döviz kuru. Yalnızca widget'ı varken ve kullanıcı kaynağı seçtiyse ağa çıkar.</summary>
    public static class Feeds
    {
        public class News
        {
            public string Title, Link;
            public DateTime? At;
        }

        public class Channel
        {
            public string Title = "", Error;
            public List<News> Items = new List<News>();
            internal DateTime Next;
        }

        public class Rates
        {
            /// <summary>Her birimin aynı ortak birimdeki değeri; iki birimin oranı kuru verir.</summary>
            public Dictionary<string, double> Worth = new Dictionary<string, double>();
            public DateTime Day;
            public string Error;
            internal DateTime Next;

            /// <summary>1 birim "of", kaç "into" eder; bilinmiyorsa null.</summary>
            public double? Of(string of, string into)
            {
                double a, b;
                return Worth.TryGetValue(of, out a) && Worth.TryGetValue(into, out b) && b > 0 ? a / b : (double?)null;
            }
        }

        public static readonly string[] Codes = { "TRY", "USD", "EUR", "GBP", "CHF", "JPY", "CAD", "AUD", "CNY", "SEK", "NOK", "DKK" };
        /// <summary>Sıra, döviz widget'ının "kaynak" seçeneğindeki değerdir; 0 seçilmedi.</summary>
        static readonly string[] Banks =
        {
            null, "https://www.tcmb.gov.tr/kurlar/today.xml", "https://www.ecb.europa.eu/stats/eurofxref/eurofxref-daily.xml"
        };
        const int MaxBytes = 2 << 20, MaxItems = 40;
        public static int Version;
        static volatile Dictionary<string, object> data = new Dictionary<string, object>(); // yerinde değiştirilmez

        public static Channel Of(string address)
        {
            object o;
            return address != null && data.TryGetValue(address, out o) ? o as Channel : null;
        }

        public static Rates Bank(int source)
        {
            object o;
            return data.TryGetValue("kur" + source, out o) ? o as Rates : null;
        }

        /// <summary>Kullanıcının yazdığı adres; yalnızca http ve https. Geçersizse null.</summary>
        public static string Address(string typed)
        {
            string s = (typed ?? "").Trim();
            if (s == "") return null;
            if (!s.Contains("://")) s = "https://" + s;
            Uri u;
            return Uri.TryCreate(s, UriKind.Absolute, out u) && (u.Scheme == "http" || u.Scheme == "https")
                && u.Host.Contains(".") ? u.AbsoluteUri : null;
        }

        static readonly AutoResetEvent wake = new AutoResetEvent(false);
        static volatile bool force;
        public static void Kick() { wake.Set(); }
        public static void Refresh()
        {
            force = true;
            wake.Set();
        }

        public static void Start(Settings s)
        {
            new Thread(delegate()
            {
                ThreadName.Set("veri");
                while (true)
                {
                    try
                    {
                        Round(s, DateTime.UtcNow);
                        if (Widgets.Uses(s, "pil")) Batteries.Look();
                        Care.Tick(s, DateTime.UtcNow);
                    }
                    catch (Exception e) { Log.Write("veri", e); }
                    wake.WaitOne(3000);
                }
            }) { IsBackground = true, Name = "veri", Priority = ThreadPriority.BelowNormal }.Start();
        }

        /// <summary>Süresi gelen kaynakları yeniler; artık kullanılmayanları unutur.</summary>
        internal static void Round(Settings s, DateTime now)
        {
            var want = new HashSet<string>();
            foreach (WidgetCfg c in s.Widgets)
            {
                if (c.Kind == "rss" && Address(c.Get("adres")) != null) want.Add(Address(c.Get("adres")));
                if (c.Kind == "doviz" && c.Int("kaynak") > 0 && c.Int("kaynak") < Banks.Length)
                    want.Add("kur" + c.Int("kaynak"));
            }
            bool all = force;
            force = false;
            foreach (string k in want)
            {
                object old;
                data.TryGetValue(k, out old);
                var ch = old as Channel;
                var r = old as Rates;
                if (!all && (ch != null && now < ch.Next || r != null && now < r.Next)) continue;
                Put(k, k.StartsWith("kur") ? (object)Bank(k, r, now) : Read(k, ch, now));
            }
            if (data.Keys.Any(delegate(string k) { return !want.Contains(k); }))
                data = data.Where(delegate(KeyValuePair<string, object> d) { return want.Contains(d.Key);
                    }).ToDictionary( delegate(KeyValuePair<string, object> d)
                {
                    return d.Key;
                }, delegate(KeyValuePair<string, object> d) { return d.Value; });
        }

        static void Put(string k, object v)
        {
            var n = new Dictionary<string, object>(data);
            n[k] = v;
            data = n;
            Interlocked.Increment(ref Version);
        }

        static Channel Read(string address, Channel old, DateTime now)
        {
            Channel c;
            try
            {
                c = Parse(Fetch(address));
                c.Next = now.AddMinutes(30);
            }
            catch (Exception e)
            {
                // Eski başlıklar kalır; hata yalnızca gösterecek bir şey yoksa yazılır.
                c = new Channel
                {
                    Title = old == null ? "" : old.Title, Items = old == null ? new List<News>() : old.Items, Error = Why(e), Next = now.AddMinutes(5)
                };
            }
            return c;
        }

        static Rates Bank(string key, Rates old, DateTime now)
        {
            int source = int.Parse(key.Substring(3));
            try
            {
                Rates r = source == 1 ? Tcmb(Fetch(Banks[source])) : Ecb(Fetch(Banks[source]));
                r.Next = now.AddHours(3);
                return r;
            }
            catch (Exception e)
            {
                return new Rates
                {
                    Worth = old == null ? new Dictionary<string, double>() : old.Worth, Day = old == null ? new DateTime() : old.Day, Error = Why(e),
                    Next = now.AddMinutes(10)
                };
            }
        }

        static string Why(Exception e) { return e is WebException || e is IOException ? L.T("Bağlanılamadı") : L.T("Yanıt okunamadı"); }

        /// <summary>Testler ağa çıkmasın diye değiştirir.</summary>
        internal static Func<string, byte[]> Fetch = delegate(string url)
        {
            var r = (HttpWebRequest)WebRequest.Create(url);
            r.UserAgent = "WP-MOTOR"; // sürüm ya da bilgisayar bilgisi eklenmez
            r.Timeout = r.ReadWriteTimeout = 15000;
            r.MaximumAutomaticRedirections = 5;
            r.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            using (WebResponse a = r.GetResponse())
                using (Stream s = a.GetResponseStream()) return Limited(s, MaxBytes);
        };

        /// <summary>Akışı okur; sınırı aşarsa hata verir. Sıkıştırılmış yanıt açıldıktan sonra ölçülür.</summary>
        internal static byte[] Limited(Stream s, int max)
        {
            var m = new MemoryStream();
            var b = new byte[16384];
            int n, start = Environment.TickCount;
            while ((n = s.Read(b, 0, b.Length)) > 0)
            {
                if (unchecked(Environment.TickCount - start) > 60000) throw new IOException("çok yavaş");
                if (m.Length + n > max) throw new InvalidDataException("çok büyük");
                m.Write(b, 0, n);
            }
            return m.ToArray();
        }

        static XmlDocument Xml(byte[] b)
        {
            var o = new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null, MaxCharactersInDocument = 4 * MaxBytes };
            var d = new XmlDocument { XmlResolver = null };
            using (XmlReader r = XmlReader.Create(new MemoryStream(b), o)) d.Load(r);
            return d;
        }

        static string Child(XmlNode n, params string[] names)
        {
            foreach (string k in names)
                foreach (XmlNode c in n.ChildNodes)
                    if (c.LocalName == k && c.InnerText.Trim() != "") return c.InnerText;
            return "";
        }

        /// <summary>Başlıktaki etiketleri ve kodlanmış harfleri düz yazıya çevirir.</summary>
        static string Clean(string s)
        {
            s = Regex.Replace(WebUtility.HtmlDecode(s), "<[^>]{0,300}>", "");
            s = Regex.Replace(s, @"[\s\p{C}]+", " ").Trim();
            return s.Length > 300 ? s.Substring(0, 300) : s;
        }

        static string Web(string s)
        {
            Uri u;
            return Uri.TryCreate((s ?? "").Trim(), UriKind.Absolute, out u) && (u.Scheme == "http" || u.Scheme == "https") ? u.AbsoluteUri : null;
        }

        /// <summary>RSS 2.0, RSS 1.0 ya da Atom.</summary>
        internal static Channel Parse(byte[] xml)
        {
            XmlElement root = Xml(xml).DocumentElement;
            if (root.LocalName != "rss" && root.LocalName != "RDF" && root.LocalName != "feed")
                throw new InvalidDataException("haber kaynağı değil");
            XmlNode head = root.ChildNodes.Cast<XmlNode>().FirstOrDefault(delegate(XmlNode n) { return n.LocalName == "channel"; }) ?? root;
            var c = new Channel { Title = Clean(Child(head, "title")) };
            foreach (XmlNode i in head.ChildNodes.Cast<XmlNode>().Concat(head == root ? new XmlNode[0] : root.ChildNodes.Cast<XmlNode>()))
            {
                if (i.LocalName != "item" && i.LocalName != "entry") continue;
                string link = Child(i, "link");
                foreach (XmlNode l in i.ChildNodes)
                    if (link == "" && l.LocalName == "link" && l.Attributes["href"] != null
                        && (l.Attributes["rel"] == null || l.Attributes["rel"].Value == "alternate"))
                        link = l.Attributes["href"].Value;
                DateTimeOffset at;
                bool dated = DateTimeOffset.TryParse(Child(i, "pubDate", "date", "published", "updated"), CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal, out at);
                string title = Clean(Child(i, "title"));
                if (title == "") continue;
                c.Items.Add(new News { Title = title, Link = Web(link), At = dated ? at.LocalDateTime : (DateTime?)null });
                if (c.Items.Count == MaxItems) break;
            }
            return c;
        }

        static double Number(string s)
        {
            double d;
            return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out d) && d > 0 && d < 1e9 ? d : 0;
        }

        /// <summary>Merkez Bankası: birimlerin lira karşılığı; döviz alış ile satışın ortası.</summary>
        internal static Rates Tcmb(byte[] xml)
        {
            XmlElement root = Xml(xml).DocumentElement;
            var r = new Rates();
            r.Worth["TRY"] = 1;
            foreach (XmlNode n in root.ChildNodes)
            {
                if (n.LocalName != "Currency" || n.Attributes["CurrencyCode"] == null) continue;
                double unit = Number(Child(n, "Unit")), buy = Number(Child(n, "ForexBuying")), sell = Number(Child(n, "ForexSelling"));
                if (unit > 0 && buy > 0)
                    r.Worth[n.Attributes["CurrencyCode"].Value] = (sell > 0 ? (buy + sell) / 2 : buy) / unit;
            }
            DateTime.TryParseExact(root.GetAttribute("Tarih"), "dd.MM.yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out r.Day);
            return Checked(r);
        }

        /// <summary>Avrupa Merkez Bankası: 1 avronun karşılığı.</summary>
        internal static Rates Ecb(byte[] xml)
        {
            var r = new Rates();
            r.Worth["EUR"] = 1;
            foreach (XmlNode n in Xml(xml).GetElementsByTagName("Cube"))
            {
                if (n.Attributes["time"] != null)
                    DateTime.TryParseExact(n.Attributes["time"].Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out r.Day);
                double v = n.Attributes["rate"] == null ? 0 : Number(n.Attributes["rate"].Value);
                if (v > 0 && n.Attributes["currency"] != null) r.Worth[n.Attributes["currency"].Value] = 1 / v;
            }
            return Checked(r);
        }

        static Rates Checked(Rates r)
        {
            if (r.Worth.Count < 3) throw new InvalidDataException("kur yok");
            return r;
        }

        /// <summary>Ekran görüntüleri ve testler için.</summary>
        internal static void Fake()
        {
            DateTime now = DateTime.Now;
            var c = new Channel { Title = L.English ? "Sample news" : "Örnek haberler" };
            string[] t = L.English ? new[]
            {
                "New tram line opens to passengers this weekend", "Library extends opening hours until midnight",
                "Rare comet visible to the naked eye tonight", "City marathon route announced", "Museum entry free on the first Sunday",
                "Volunteers plant ten thousand trees", "Old lighthouse becomes an observatory"
            } : new[]
            {
                "Yeni tramvay hattı hafta sonu yolcu almaya başlıyor", "Kütüphane gece yarısına kadar açık kalacak",
                "Nadir kuyruklu yıldız bu gece çıplak gözle görülecek", "Şehir maratonunun parkuru belli oldu", "Müzeler ayın ilk pazarı ücretsiz",
                "Gönüllüler on bin fidan dikti", "Eski deniz feneri gözlemevi oluyor"
            };
            for (int i = 0; i < t.Length; i++)
                c.Items.Add(new News { Title = t[i], Link = "https://example.com/", At = now.AddMinutes(-12 - 47 * i * i) });
            Put(Address("ornek.example"), c);
            var r = new Rates { Day = now.Date };
            double[] w = { 1, 51.42, 55.01, 65.8, 59.5, .3183, 37.6, 33.4, 7.31, 4.89, 5.19, 7.36 };
            for (int i = 0; i < w.Length; i++) r.Worth[Codes[i]] = w[i];
            Put("kur1", r);
        }
    }
}
