using System;
using System.Collections;
using System.Collections.Generic;
using System.Device.Location;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace WpMotor
{
    public class Day
    {
        public DateTime Date;
        public int Code, Rain;
        public double Hi, Lo;
    }

    public class Hour
    {
        public DateTime Time;
        public int Code, Rain;
        public double Temp;
        public bool IsDay;
    }

    public class Forecast
    {
        public string Place;
        public double Temp, Feels, Hum, Wind, Uv;
        public int Code;
        public bool IsDay;
        public int Offset;
        public List<Day> Days = new List<Day>();
        public List<Hour> Hours = new List<Hour>();
    }

    public class Place
    {
        public string Name, Detail, Country, Region, District;
        public double Lat, Lon;
        /// <summary>İlin ya da ilçenin merkezi mi?</summary>
        public bool Central { get { return Name == Region || Name == (District ?? "").Replace(" İlçesi", ""); } }
    }

    /// <summary>Konumu bulur, Open-Meteo'dan 7 günlük tahmini alır. Tahmin yalnızca masaüstünde gösterilecekse istenir.</summary>
    public static class Weather
    {
        public static volatile Forecast Now;
        /// <summary>Son tahminin alındığı yer. Windows konumunda ad boştur.</summary>
        public static volatile Place At;
        public static volatile string Error;
        public static int Version;
        /// <summary>Güneş hesabı için; konum bulunana dek saat diliminden tahmin edilir.</summary>
        public static double Lat = 41.02, Lon = GuessLon(TimeZoneInfo.Local);
        /// <summary>Bir sahne ya da gün planı güneşi kullanıyor; widget olmasa da konum gerekir. Motor günceller.</summary>
        public static volatile bool SunWanted;

        /// <summary>Türkiye için İstanbul, öteki yerler için saat diliminin orta boylamı.</summary>
        internal static double GuessLon(TimeZoneInfo z)
        {
            return z.Id == "Turkey Standard Time" ? 28.98 : Math.Max(-180, Math.Min(180, z.BaseUtcOffset.TotalHours * 15));
        }

        /// <summary>Seçilmiş şehrin yeri ağa çıkmadan bilinir ve hemen kullanılır.</summary>
        internal static bool TakeCity(Settings s)
        {
            if (s.LocMode != 2 || string.IsNullOrEmpty(s.City)) return false;
            Lat = s.CityLat;
            Lon = s.CityLon;
            At = new Place { Name = s.City, Lat = s.CityLat, Lon = s.CityLon };
            return true;
        }

        static Settings set;
        static readonly AutoResetEvent wake = new AutoResetEvent(false);

        class Trouble : Exception
        {
            public Trouble(string m) : base(m) { }
        }

        public static void Start(Settings s)
        {
            set = s;
            TakeCity(s);
            try { ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; }
            catch (NotSupportedException) { }
            new Thread(Loop) { IsBackground = true, Name = "hava", Priority = ThreadPriority.BelowNormal }.Start();
        }

        /// <summary>Hava durumuna bakan bir sahne kuralı yürürlükte mi?</summary>
        internal static bool RulesNeed(Settings s)
        {
            return s.UseRules && s.SceneRules.Any(delegate(SceneRule r) { return r.Kind == "hava"; });
        }

        static volatile bool force;
        public static void Kick() { wake.Set(); }
        /// <summary>20 dakikayı beklemeden yeniler.</summary>
        public static void Refresh()
        {
            force = true;
            wake.Set();
        }

        static void Loop()
        {
            ThreadName.Set("hava");
            string key = null;
            DateTime next = DateTime.MinValue, good = DateTime.MinValue, place = DateTime.MinValue;
            while (true)
            {
                string k = set.LocMode + "|" + (set.LocMode == 2 ? set.City + set.CityLat + set.CityLon : "");
                if (k != key)
                {
                    key = k;
                    Now = null;
                    At = null;
                    Error = null;
                    Version++;
                    next = place = DateTime.MinValue;
                    TakeCity(set);
                }
                if (Widgets.Uses(set, "hava", "gunes") || RulesNeed(set))
                {
                    if (DateTime.UtcNow >= next || force)
                    {
                        force = false;
                        string err = null;
                        Forecast f = null;
                        try { f = Get(Locate()); }
                        catch (Trouble e) { err = e.Message; }
                        catch (Exception) { err = "Hava durumu alınamadı"; }
                        if (f != null)
                        {
                            Now = f;
                            Error = null;
                            good = DateTime.UtcNow;
                        }
                        else
                        {
                            Error = err;
                            if (DateTime.UtcNow - good > TimeSpan.FromHours(3)) Now = null;
                        } // kısa kopmada son tahmin kalır
                        Version++;
                        next = DateTime.UtcNow.AddMinutes(f != null ? 20 : 2);
                    }
                }
                else if (SunWanted && set.LocMode != 2 && DateTime.UtcNow >= place)
                {
                    // Yalnızca yer: tahmin istenmez, konum bilgisayardan çıkmaz (internet adresi seçilmediyse).
                    try
                    {
                        Use(Locate());
                        Error = null;
                        place = DateTime.UtcNow.AddHours(6);
                    }
                    catch (Exception e)
                    {
                        Trouble t = e as Trouble;
                        Error = t != null ? t.Message : "Konum bulunamadı";
                        place = DateTime.UtcNow.AddMinutes(15);
                    }
                    Version++;
                }
                wake.WaitOne(5000);
            }
        }

        static Place Locate()
        {
            if (set.LocMode == 2)
            {
                if (string.IsNullOrEmpty(set.City)) throw new Trouble("Şehir seçilmedi");
                return new Place { Name = set.City, Lat = set.CityLat, Lon = set.CityLon };
            }
            if (set.LocMode == 1)
            {
                var o = Json("https://ipwho.is/?fields=success,city,latitude,longitude&lang=" + L.Code);
                object ok;
                if (!o.TryGetValue("success", out ok) || !(ok is bool) || !(bool)ok)
                    throw new Trouble("Konum bulunamadı");
                return new Place { Name = o["city"] as string, Lat = Num(o["latitude"]), Lon = Num(o["longitude"]) };
            }
            using (var g = new GeoCoordinateWatcher(GeoPositionAccuracy.Default))
            {
                g.TryStart(true, TimeSpan.FromSeconds(10));
                for (int i = 0; i < 60; i++)
                {
                    if (g.Permission == GeoPositionPermission.Denied || g.Status == GeoPositionStatus.Disabled)
                        throw new Trouble("Windows konumu kapalı");
                    GeoCoordinate c = g.Position.Location;
                    if (c != null && !c.IsUnknown)
                        return new Place { Name = L.T("Konumum"), Lat = c.Latitude, Lon = c.Longitude };
                    Thread.Sleep(250);
                }
                throw new Trouble("Windows konumu bulunamadı");
            }
        }

        static void Use(Place p)
        {
            At = set.LocMode == 0 ? new Place { Lat = p.Lat, Lon = p.Lon } : p;
            Lat = p.Lat;
            Lon = p.Lon;
        }

        static Forecast Get(Place p)
        {
            Use(p); // hizmete yaklaşık 1 km'ye yuvarlanmış konum gider
            var o = Json("https://api.open-meteo.com/v1/forecast?latitude=" + p.Lat.ToString("0.00", CultureInfo.InvariantCulture) + "&longitude="
                + p.Lon.ToString("0.00", CultureInfo.InvariantCulture)
                + "&current=temperature_2m,apparent_temperature,relative_humidity_2m,wind_speed_10m,weather_code,is_day&hourly=temperature_2m,weather_code,is_day,precipitation_probability&daily=weather_code,temperature_2m_max,temperature_2m_min,precipitation_probability_max,uv_index_max&timezone=auto&forecast_days=7");
            var c = (Dictionary<string, object>)o["current"];
            var d = (Dictionary<string, object>)o["daily"];
            var f = new Forecast
            {
                Place = p.Name, Temp = Num(c["temperature_2m"]), Code = (int)Num(c["weather_code"]), IsDay = Num(c["is_day"]) > 0,
                Feels = Num(c["apparent_temperature"]), Hum = Num(c["relative_humidity_2m"]), Wind = Num(c["wind_speed_10m"]),
                Uv = Num(((IList)d["uv_index_max"])[0]), Offset = (int)Num(o["utc_offset_seconds"])
            };
            IList t = (IList)d["time"], w = (IList)d["weather_code"], hi = (IList)d["temperature_2m_max"], lo = (IList)d["temperature_2m_min"],
                r = (IList)d["precipitation_probability_max"];
            for (int i = 0; i < t.Count; i++)
                if (hi[i] != null && lo[i] != null)
                    f.Days.Add(new Day { Date = DateTime.ParseExact((string)t[i], "yyyy-MM-dd", CultureInfo.InvariantCulture), Code = (int)Num(w[i]),
                        Hi = Num(hi[i]), Lo = Num(lo[i]), Rain = (int)Num(r[i]) });
            var h = (Dictionary<string, object>)o["hourly"];
            IList ht = (IList)h["time"], hc = (IList)h["weather_code"], he = (IList)h["temperature_2m"], hd = (IList)h["is_day"],
                hr = (IList)h["precipitation_probability"];
            for (int i = 0; i < ht.Count; i++)
                if (he[i] != null)
                    f.Hours.Add(new Hour { Time = DateTime.ParseExact((string)ht[i], "yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture),
                        Code = (int)Num(hc[i]), Temp = Num(he[i]), IsDay = Num(hd[i]) > 0, Rain = (int)Num(hr[i]) });
            return f;
        }

        public static List<Place> Search(string q) { return Search(q, 100); }
        /// <summary>Aynı adı taşıyan köyler çok olabildiği için il ve ilçe merkezleri öne alınır.</summary>
        public static List<Place> Search(string q, int count)
        {
            var l = new List<Place>();
            object rs;
            var o = Json("https://geocoding-api.open-meteo.com/v1/search?count=100&language=" + L.Code + "&name=" + Uri.EscapeDataString(q));
            if (o.TryGetValue("results", out rs))
                foreach (Dictionary<string, object> r in (IList)rs)
                {
                    object a, c, code, sub;
                    r.TryGetValue("admin1", out a);
                    r.TryGetValue("country", out c);
                    r.TryGetValue("country_code", out code);
                    r.TryGetValue("admin2", out sub);
                    string n = (string)r["name"], s = a as string;
                    string dt = (s != null && s != n ? s + ", " : "") + ((c as string) ?? "").Replace("Türkiye Cumhuriyeti", "Türkiye");
                    if (l.Exists(delegate(Place x) { return x.Name == n && x.Detail == dt; })) continue;
                    l.Add(new Place { Name = n, Detail = dt, Lat = Num(r["latitude"]), Lon = Num(r["longitude"]), Country = code as string,
                        Region = s, District = sub as string });
                }
            return l.OrderBy(delegate(Place x) { return x.Central ? 0 : 1; }).Take(count).ToList();
        }

        static Dictionary<string, object> Json(string url)
        {
            using (var w = new WebClient { Encoding = Encoding.UTF8 })
                return new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(w.DownloadString(url));
        }

        static double Num(object o) { return o == null ? 0 : Convert.ToDouble(o, CultureInfo.InvariantCulture); }

        public static string Text(int c)
        {
            return L.T(c == 0 ? "Açık" : c == 1 ? "Az bulutlu" : c == 2 ? "Parçalı bulutlu" : c == 3 ? "Bulutlu" : c == 45
                || c == 48 ? "Sisli" : c >= 51 && c <= 57 ? "Çisenti" : c == 61 ? "Hafif yağmur" : c >= 62 && c <= 67 ? "Yağmurlu" : c >= 71
                && c <= 77 ? "Karlı" : c >= 80 && c <= 82 ? "Sağanak" : c == 85 || c == 86 ? "Kar sağanağı" : c >= 95 ? "Gök gürültülü" : "");
        }

        /// <summary>Ekrana çıkmadan çizim denemesi için örnek veri.</summary>
        public static void Sample(int kind)
        {
            Version++;
            if (kind == 2)
            {
                Error = "Windows konumu kapalı";
                return;
            }
            int[] c = { 1, 61, 95, 71, 45, 3, 0 }, r = { 5, 70, 90, 60, 10, 15, 0 };
            Now = new Forecast
            {
                Place = L.T("İstanbul"), Temp = 15.6, Feels = 12.3, Hum = 73, Wind = 14, Uv = 2, Code = 2, IsDay = true, Offset = 10800
            };
            for (int i = 0; i < 48; i++)
                Now.Hours.Add(new Hour { Time = DateTime.Today.AddHours(i), Temp = 12 + 4 * Math.Sin((i % 24 - 8) * .26),
                    Code = new[] { 1, 2, 3, 61, 61, 0 }[i % 6], IsDay = i % 24 > 7 && i % 24 < 18, Rain = i % 6 > 2 && i % 6 < 5 ? 60 : 0 });
            for (int i = 0; i < 7; i++)
                Now.Days.Add(new Day { Date = DateTime.Today.AddDays(i), Code = c[i], Rain = r[i], Hi = 16 - i * 2.2, Lo = 9 - i * 1.9 });
        }
    }
}
