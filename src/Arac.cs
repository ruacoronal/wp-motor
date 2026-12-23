using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace WpMotor
{
    /// <summary>Masaüstündeki tek bir widget. X ve Y, ekranda kalan boşluğun oranıdır: 0 sol/üst kenar, 1 sağ/alt kenar.</summary>
    public class WidgetCfg
    {
        public static string NewId() { return Guid.NewGuid().ToString("N").Substring(0, 8); }
        public string Id = NewId(), Kind = "saat", Mon = "*", Size = "M";
        public float X, Y, Scale = 1, Text = 1;
        public Dictionary<string, string> Opt = new Dictionary<string, string>();

        public string Get(string k)
        {
            string v;
            if (Opt.TryGetValue(k, out v) && v != null) return v;
            WOpt o = WKind.Of(Kind).Options.FirstOrDefault(delegate(WOpt q) { return q.Key == k; });
            return o == null ? "" : o.Kind == "text" ? L.T(o.Def) : o.Def;
        }

        public int Int(string k)
        {
            int i;
            return int.TryParse(Get(k), out i) ? i : 0;
        }

        public bool On(string k) { return Get(k) == "1"; }
        // Çizim ayrı iş parçacığında okur; sözlük yerinde değiştirilmez, kopyası konur.
        public void Set(string k, string v)
        {
            var n = new Dictionary<string, string>(Opt);
            n[k] = v;
            Opt = n;
            Widgets.Touch();
        }

        [System.Web.Script.Serialization.ScriptIgnore]
        public SizeF Units
        {
            get
            {
                if (Kind == "saat") return new SizeF(356, (Get("tarih") == "2" ? 116 : 152) + (On("zemin") ? 24 : 0));
                return Size == "S" ? new SizeF(170, 170) : Size == "L" ? new SizeF(356, 356) : new SizeF(356, 170);
            }
        }

        public WidgetCfg Copy()
        {
            return new WidgetCfg
            {
                Kind = Kind, Mon = Mon, Size = Size, X = X, Y = Y, Scale = Scale, Text = Text, Opt = new Dictionary<string, string>(Opt)
            };
        }
    }

    public class WOpt
    {
        public string Key, Label, Kind, Def;
        public string[] Items; // Kind: select, combo, toggle, text, lines, date, file, link, folder, apps, habits
        public WOpt(string k, string l, string kind, string def, params string[] items)
        {
            Key = k;
            Label = l;
            Kind = kind;
            Def = def;
            Items = items;
        }
    }

    /// <summary>Eklenebilen widget türleri ve seçenekleri.</summary>
    public class WKind
    {
        public string Id, Name, Desc, Icon, Sizes;
        public WOpt[] Options;
        public static readonly string[] Cities =
        {
            "İstanbul|Turkey Standard Time", "Londra|GMT Standard Time", "Paris|Romance Standard Time", "Berlin|W. Europe Standard Time",
            "Moskova|Russian Standard Time", "Bakü|Azerbaijan Standard Time", "Dubai|Arabian Standard Time", "Delhi|India Standard Time",
            "Singapur|Singapore Standard Time", "Pekin|China Standard Time", "Seul|Korea Standard Time", "Tokyo|Tokyo Standard Time",
            "Sidney|AUS Eastern Standard Time", "New York|Eastern Standard Time", "Chicago|Central Standard Time",
            "Los Angeles|Pacific Standard Time", "São Paulo|E. South America Standard Time", "Kahire|Egypt Standard Time"
        };
        static readonly string[] CityNames = Cities.Select(delegate(string s) { return s.Split('|')[0]; }).ToArray();

        public static readonly WKind[] All =
        {
            new WKind { Id = "saat", Name = "Dijital saat", Desc = "Büyük saat ve tarih", Icon = "\uE823", Sizes = "M",
                Options = new[] { new WOpt("stil", "Görünüm", "select", "0", "Kalın", "İnce", "Cam"),
                new WOpt("font", "Yazı tipi", "combo", "0", "Segoe UI", "Bahnschrift", "Cambria", "Century Gothic", "Consolas"),
                new WOpt("tarih", "Tarih", "select", "0", "Üstte", "Altta", "Gizli"), new WOpt("bicim", "Biçim", "select", "0", "24 saat", "12 saat"),
                new WOpt("saniye", "Saniyeyi göster", "toggle", "0"), new WOpt("vurgu", "Vurgu renginde", "toggle", "0"),
                new WOpt("zemin", "Arkasına panel koy", "toggle", "0") } },
            new WKind { Id = "analog", Name = "Analog saat", Desc = "Akıcı saniye ibresi", Icon = "\uE121", Sizes = "SL",
                Options = new[] { new WOpt("kadran", "Kadran", "select", "0", "Rakamlı", "Çizgili", "Sade"),
                new WOpt("koyu", "Koyu kadran", "toggle", "0"), new WOpt("saniye", "Saniye ibresi", "toggle", "1") } },
            new WKind { Id = "takvim", Name = "Takvim", Desc = "Ay görünümü ve resmî tatiller", Icon = "\uE787", Sizes = "SML",
                Options = new[] { new WOpt("tatil", "Resmî tatilleri işaretle", "toggle", "1"),
                new WOpt("pazar", "Haftayı pazardan başlat", "toggle", "0") } },
            new WKind { Id = "hava", Name = "Hava durumu", Desc = "Anlık, saatlik ve 7 günlük", Icon = "\uE706", Sizes = "SML",
                Options = new[] { new WOpt("icerik", "Orta boyda göster", "select", "0", "7 gün", "Saatlik"),
                new WOpt("birim", "Birim", "select", "0", "°C", "°F") } },
            new WKind { Id = "gunes", Name = "Güneş ve ay", Desc = "Doğuş, batış ve ay evresi", Icon = "\uE708", Sizes = "SM",
                Options = new WOpt[0] },
            new WKind { Id = "sistem", Name = "Sistem", Desc = "Yük, ısı, bellek ve ağ", Icon = "\uE9D9", Sizes = "SML", Options = new WOpt[0] },
            new WKind { Id = "muzik", Name = "Şu an çalan", Desc = "Kapak, canlı video, ses dalgası", Icon = "\uE8D6", Sizes = "SML",
                Options = new[] { new WOpt("gorunum", "Görünüm", "select", "0", "Kapak", "Plak", "Halka"),
                new WOpt("video", "Videoyu canlı göster", "toggle", "1"), new WOpt("tayf", "Ses dalgası", "toggle", "1"),
                new WOpt("renk", "Renkleri kapaktan al", "toggle", "1") } },
            new WKind { Id = "liste", Name = "Yapılacaklar", Desc = "Masaüstünde tıklayıp işaretle", Icon = "\uE9D5", Sizes = "SML",
                Options = new[] { new WOpt("baslik", "Başlık", "text", "Yapılacaklar"), new WOpt("satirlar", "Her satıra bir iş", "lines", "") } },
            new WKind { Id = "not", Name = "Not", Desc = "Kısa bir metin", Icon = "\uE70B", Sizes = "SML",
                Options = new[] { new WOpt("baslik", "Başlık", "text", ""), new WOpt("metin", "Metin", "lines", "") } },
            new WKind { Id = "sayac", Name = "Geri sayım", Desc = "Önemli bir güne kalan süre", Icon = "\uE916", Sizes = "SM",
                Options = new[] { new WOpt("baslik", "Başlık", "text", "Yılbaşı"),
                new WOpt("tarih", "Tarih (gg.aa.yyyy)", "date", "01.01." + (DateTime.Today.Year + 1)) } },
            new WKind { Id = "dunya", Name = "Dünya saati", Desc = "Dört şehrin saati", Icon = "\uE774", Sizes = "ML",
                Options = new[] { new WOpt("s1", "1. şehir", "combo", "0", CityNames), new WOpt("s2", "2. şehir", "combo", "1", CityNames),
                new WOpt("s3", "3. şehir", "combo", "13", CityNames), new WOpt("s4", "4. şehir", "combo", "11", CityNames) } },
            new WKind { Id = "kontrol", Name = "Windows kontrolleri", Desc = "Ses, parlaklık, Wi-Fi, tema", Icon = "\uE9E9", Sizes = "SM",
                Options = new WOpt[0] },
            new WKind { Id = "odak", Name = "Odak sayacı", Desc = "Çalışma ve mola süreleri", Icon = "\uE7C1", Sizes = "SM",
                Options = new[] { new WOpt("sure", "Çalışma süresi", "combo", "2", "15 dk", "20 dk", "25 dk", "30 dk", "45 dk", "60 dk", "90 dk"),
                new WOpt("mola", "Mola süresi", "combo", "1", "3 dk", "5 dk", "10 dk", "15 dk", "20 dk") } },
            new WKind { Id = "cerceve", Name = "Fotoğraf", Desc = "Bir fotoğraf ya da klasör gösterisi", Icon = "\uE91B", Sizes = "SML",
                Options = new[] { new WOpt("dosya", "Fotoğraf", "file", ""), new WOpt("klasor", "Gösteri klasörü", "folder", ""),
                new WOpt("sure", "Fotoğraf değişsin", "combo", "1", "Dakikada bir", "5 dakikada bir", "15 dakikada bir", "Saatte bir", "Günde bir"),
                new WOpt("karisik", "Karışık sıra", "toggle", "0") } },
            new WKind { Id = "ilerleme", Name = "Zaman", Desc = "Günün, ayın, yılın yüzdesi", Icon = "\uE9D2", Sizes = "SM",
                Options = new[] { new WOpt("kalan", "Kalanı göster", "toggle", "0") } },
            new WKind { Id = "kisayol", Name = "Kısayollar", Desc = "Program, dosya ve klasörler", Icon = "\uE71D", Sizes = "SML",
                Options = new[] { new WOpt("yollar", "Kısayollar", "apps", "") } },
            new WKind { Id = "aliskanlik", Name = "Alışkanlıklar", Desc = "Günlük işaret ve seri", Icon = "\uE73E", Sizes = "ML",
                Options = new[] { new WOpt("kayit", "Alışkanlıklar", "habits", "") } },
            new WKind { Id = "bakim", Name = "Bakım", Desc = "Belleği boşalt, diski temizle", Icon = "\uEA99", Sizes = "SML",
                Options = new[] { new WOpt("icerik", "Küçük boyda göster", "select", "0", "Bellek", "Disk") } },
            new WKind { Id = "pil", Name = "Pil", Desc = "Bilgisayar ve bluetooth aygıtları", Icon = "\uE83F", Sizes = "SM", Options = new WOpt[0] },
            new WKind { Id = "rss", Name = "Haber başlıkları", Desc = "Seçtiğin RSS kaynağından", Icon = "\uE789", Sizes = "ML",
                Options = new[] { new WOpt("adres", "RSS ya da Atom adresi", "link", "") } },
            new WKind { Id = "doviz", Name = "Döviz", Desc = "Günlük resmî kurlar", Icon = "\uE8C7", Sizes = "SM",
                Options = new[] { new WOpt("kaynak", "Kaynak", "combo", "0", "Seçilmedi", "TCMB", "Avrupa Merkez Bankası"),
                new WOpt("temel", "Karşılığı", "combo", "0", Feeds.Codes), new WOpt("k1", "1. birim", "combo", "1", Feeds.Codes),
                new WOpt("k2", "2. birim", "combo", "2", Feeds.Codes), new WOpt("k3", "3. birim", "combo", "3", Feeds.Codes),
                new WOpt("k4", "4. birim", "combo", "4", Feeds.Codes) } },
            new WKind { Id = "soz", Name = "Şarkı sözü", Desc = "Kendi .lrc dosyalarından", Icon = "\uE90B", Sizes = "ML",
                Options = new[] { new WOpt("klasor", "Söz klasörü", "folder", ""),
                new WOpt("kayma", "Zamanlama", "combo", "2", "1 sn geç", "0,5 sn geç", "Dosyadaki gibi", "0,5 sn erken", "1 sn erken") } },
        };
        public static bool Known(string id)
        {
            return All.Any(delegate(WKind k) { return k.Id == id; });
        }

        public static WKind Of(string id)
        {
            return All.FirstOrDefault(delegate(WKind k) { return k.Id == id; }) ?? All[0];
        }

        /// <summary>Bölgeye göre başlangıç değerleri: 12 saat, Fahrenheit, pazarla başlayan hafta, Türkiye tatilleri.</summary>
        public WidgetCfg New()
        {
            var c = new WidgetCfg { Kind = Id, Size = Sizes.Contains("M") ? "M" : Sizes.Substring(0, 1) };
            CultureInfo r = CultureInfo.CurrentCulture;
            if (Id == "saat" && r.DateTimeFormat.ShortTimePattern.Contains("h")) c.Opt["bicim"] = "1";
            if (Id == "hava" && !r.IsNeutralCulture && !new RegionInfo(r.LCID).IsMetric) c.Opt["birim"] = "1";
            if (Id == "takvim" && r.DateTimeFormat.FirstDayOfWeek == DayOfWeek.Sunday) c.Opt["pazar"] = "1";
            if (Id == "takvim" && !r.Name.EndsWith("-TR")) c.Opt["tatil"] = "0";
            if (Id == "doviz" && !r.IsNeutralCulture)
            {
                int own = Array.IndexOf(Feeds.Codes, new RegionInfo(r.LCID).ISOCurrencySymbol);
                if (own < 0) own = 1;
                c.Opt["temel"] = own.ToString();
                if (own > 0 && own < 5) c.Opt["k" + own] = "5"; // kendi birimi yerine yen
            }
            return c;
        }
    }

    public static class Widgets
    {
        public const float Side = 32, Top = 32, Bottom = 72;
        static int rev;
        public static int Rev { get { return rev; } }
        public static void Touch() { Interlocked.Increment(ref rev); }
        public static float Unit(int W, int H) { return Math.Min(H / 1080f, W / 1080f); }
        /// <summary>Widget'ın ekrandaki yeri (sol üst köşeden, gölge payı hariç).</summary>
        public static RectangleF Place(WidgetCfg c, int W, int H)
        {
            float u = Unit(W, H);
            SizeF s = c.Units;
            float w = s.Width * c.Scale * u, h = s.Height * c.Scale * u;
            return new RectangleF(Side * u + c.X * Math.Max(0, W - 2 * Side * u - w), Top * u + c.Y * Math.Max(0, H - (Top + Bottom) * u - h), w, h);
        }

        public static void MoveTo(WidgetCfg c, float x, float y, int W, int H)
        {
            float u = Unit(W, H);
            SizeF s = c.Units;
            float fw = W - 2 * Side * u - s.Width * c.Scale * u, fh = H - (Top + Bottom) * u - s.Height * c.Scale * u;
            c.X = fw < 1 ? 0 : Math.Max(0, Math.Min(1, (x - Side * u) / fw));
            c.Y = fh < 1 ? 0 : Math.Max(0, Math.Min(1, (y - Top * u) / fh));
        }

        public static List<WidgetCfg> For(Settings s, string mon)
        {
            var l = s.Widgets;
            return l == null ? new List<WidgetCfg>() : l.Where(delegate(WidgetCfg c)
            {
                return mon == null || c.Mon == "*" || c.Mon == mon;
            }).ToList();
        }

        public static bool Uses(Settings s, params string[] kinds)
        {
            var l = s.Widgets;
            return l != null && l.Any(delegate(WidgetCfg c) { return kinds.Contains(c.Kind); });
        }

        /// <summary>Eski tek parça saat bloğu ayarını widget'lara çevirir.</summary>
        public static List<WidgetCfg> Migrate(Settings s)
        {
            var l = new List<WidgetCfg>();
            if (s.Clock == 0) return l;
            float k = s.ClockSize, fx = s.Clock == 1 ? 0 : s.Clock == 3 || s.Clock == 5 ? 1 : .5f, fy = s.Clock == 2 ? .5f : s.Clock == 3 ? 1 : 0,
                y = 0;
            float bw = 356 * k, th = (s.ClockStyle == 3 ? 170 : 152) * k, all = th + (s.Weather ? 186 * k : 0),
                x0 = Side + fx * (1920 - 2 * Side - bw), y0 = Top + fy * (1080 - Top - Bottom - all);
            Action<WidgetCfg, float> add = delegate(WidgetCfg c, float dx)
            {
                c.Scale = k;
                MoveTo(c, x0 + dx * k, y0 + y, 1920, 1080);
                l.Add(c);
            };
            if (s.ClockStyle == 3)
            {
                add(new WidgetCfg { Kind = "analog", Size = "S" }, 0);
                add(new WidgetCfg { Kind = "takvim", Size = "S" }, 186);
            }
            else
            {
                var c = new WidgetCfg { Kind = "saat" };
                c.Opt["stil"] = s.ClockStyle == 4 ? "1" : s.ClockStyle.ToString();
                if (s.ClockStyle == 4) c.Opt["tarih"] = "1";
                add(c, 0);
            }
            y = th + 16 * k;
            if (s.Weather) add(new WidgetCfg { Kind = "hava" }, 0);
            return l;
        }

        static readonly Dictionary<int, string> holidays = new Dictionary<int, string>
        {
            { 101, "Yılbaşı" }, { 423, "Ulusal Egemenlik ve Çocuk Bayramı" }, { 501, "Emek ve Dayanışma Günü" }, { 519, "Gençlik ve Spor Bayramı" },
            { 715, "Demokrasi ve Millî Birlik Günü" }, { 830, "Zafer Bayramı" }, { 1029, "Cumhuriyet Bayramı" }
        };
        public static string Holiday(DateTime d)
        {
            string s;
            return holidays.TryGetValue(d.Month * 100 + d.Day, out s) ? L.T(s) : null;
        }

        public static readonly Dictionary<string, int> MonthOffset = new Dictionary<string, int>(); // masaüstünde gezilen ay
    }

    /// <summary>Sistem ölçümleri. Yalnızca bir sistem widget'ı varken saniyede bir okunur.</summary>
    public static class Sys
    {
        public class Info
        {
            /// <summary>°C; bilgisayar bildirmiyorsa 0.</summary>
            public float CpuHeat, GpuHeat;
            public float Cpu, Gpu, Ram, RamUsed, RamTotal, Disk, DiskFree;
            public double Down, Up;
            public int Battery = -1;
            public bool Charging;
            public TimeSpan Uptime;
            public float[] CpuH = new float[60], GpuH = new float[60], RamH = new float[60];
        }

        public static volatile Info Now = new Info();
        public static int Version;

        [StructLayout(LayoutKind.Sequential)] struct MEM
        {
            public uint len, load;
            public ulong total, avail, a, b, c, d, e;
        }

        [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MEM m);
        [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
        [DllImport("kernel32.dll")] static extern ulong GetTickCount64();
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern int PdhOpenQuery(string s, IntPtr u, out IntPtr q);
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern int PdhAddEnglishCounter(IntPtr q, string path, IntPtr u, out IntPtr c);
        [DllImport("pdh.dll")] static extern int PdhCollectQueryData(IntPtr q);
        [DllImport("pdh.dll", EntryPoint = "PdhGetFormattedCounterArrayW")]
        static extern int PdhArray(IntPtr c, uint fmt, ref int size, out int count, IntPtr buf);

        static IntPtr query, counter;
        static long pi, pk, pu;
        static long rx, tx;
        static DateTime netAt;
        public static void Start(Settings s)
        {
            new Thread(delegate()
            {
                ThreadName.Set("sistem");
                while (true)
                {
                    if (Widgets.Uses(s, "sistem"))
                        try { Sample(); }
                    catch (Exception) { }
                    Thread.Sleep(1000);
                }
            }) { IsBackground = true, Name = "sistem", Priority = ThreadPriority.BelowNormal }.Start();
        }

        static float Gpu()
        {
            if (query == IntPtr.Zero)
            {
                if (PdhOpenQuery(null, IntPtr.Zero, out query) != 0)
                {
                    query = new IntPtr(-1);
                    return 0;
                }
                if (PdhAddEnglishCounter(query, @"\GPU Engine(*engtype_3D)\Utilization Percentage", IntPtr.Zero, out counter) != 0)
                    counter = IntPtr.Zero;
            }
            if (counter == IntPtr.Zero || PdhCollectQueryData(query) != 0) return 0;
            int size = 0, n;
            PdhArray(counter, 0x200, ref size, out n, IntPtr.Zero);
            if (size <= 0) return 0;
            IntPtr b = Marshal.AllocHGlobal(size);
            try
            {
                if (PdhArray(counter, 0x200, ref size, out n, b) != 0) return 0;
                double t = 0;
                for (int i = 0; i < n; i++)
                    if (Marshal.ReadInt32(b, i * 24 + 8) == 0)
                        t += BitConverter.Int64BitsToDouble(Marshal.ReadInt64(b, i * 24 + 16));
                return (float)Math.Min(100, t);
            }
            finally { Marshal.FreeHGlobal(b); }
        }

        static float[] Push(float[] h, float v)
        {
            var n = new float[60];
            Array.Copy(h, 1, n, 0, 59);
            n[59] = v;
            return n;
        }

        static void Sample()
        {
            Info o = Now, i = new Info();
            long a, k, u;
            GetSystemTimes(out a, out k, out u);
            if (pk != 0 && k + u - pk - pu > 0) i.Cpu = 100f * (1 - (a - pi) / (float)(k + u - pk - pu));
            pi = a;
            pk = k;
            pu = u;
            i.Gpu = Gpu();
            i.CpuHeat = o.CpuHeat;
            i.GpuHeat = o.GpuHeat;
            if (Version % 3 == 0) // ısı yavaş değişir
                {
                    i.CpuHeat = Heat.Cpu();
                    i.GpuHeat = Heat.Gpu();
                }
            var m = new MEM();
            m.len = (uint)Marshal.SizeOf(typeof(MEM));
            GlobalMemoryStatusEx(ref m);
            i.Ram = m.load;
            i.RamTotal = m.total / 1073741824f;
            i.RamUsed = (m.total - m.avail) / 1073741824f;
            try
            {
                var d = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory));
                i.DiskFree = d.TotalFreeSpace / 1073741824f;
                i.Disk = 100f * (1 - d.TotalFreeSpace / (float)d.TotalSize);
            }
            catch (IOException) { }
            long r = 0, t = 0;
            foreach (NetworkInterface n in NetworkInterface.GetAllNetworkInterfaces())
                if (n.OperationalStatus == OperationalStatus.Up
                    && (n.NetworkInterfaceType == NetworkInterfaceType.Ethernet || n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211)
                    && n.GetIPProperties().GatewayAddresses.Count > 0)
                {
                    var s = n.GetIPStatistics();
                    r += s.BytesReceived;
                    t += s.BytesSent;
                }
            double dt = (DateTime.UtcNow - netAt).TotalSeconds;
            if (rx > 0 && dt > .2 && dt < 10 && r >= rx && t >= tx)
            {
                i.Down = (r - rx) / dt;
                i.Up = (t - tx) / dt;
            }
            rx = r;
            tx = t;
            netAt = DateTime.UtcNow;
            Win.POWERSTATUS p;
            if (Win.GetSystemPowerStatus(out p) && (p.Flag & 128) == 0 && p.Percent <= 100)
            {
                i.Battery = p.Percent;
                i.Charging = p.AC == 1;
            }
            i.Uptime = TimeSpan.FromMilliseconds(GetTickCount64());
            i.CpuH = Push(o.CpuH, i.Cpu);
            i.GpuH = Push(o.GpuH, i.Gpu);
            i.RamH = Push(o.RamH, i.Ram);
            Now = i;
            Version++;
        }

        public static void Fake()
        {
            var i = new Info
            {
                CpuHeat = 62, GpuHeat = 57, Cpu = 34, Gpu = 58, Ram = 61, RamUsed = 19.4f, RamTotal = 31.8f, Disk = 72, DiskFree = 264, Down = 3.4e6,
                Up = 2.1e5, Uptime = TimeSpan.FromHours(29.4)
            };
            for (int k = 0; k < 60; k++)
            {
                i.CpuH[k] = 34 + 22 * (float)Math.Sin(k * .31) * (float)Math.Sin(k * .077);
                i.GpuH[k] = 55 + 25 * (float)Math.Sin(k * .19 + 1);
                i.RamH[k] = 58 + k * .05f;
            }
            Now = i;
        }

        public static string Rate(double b)
        {
            CultureInfo tr = L.Culture;
            return b >= 1e6 ? (b / 1e6).ToString("0.0", tr) + L.T(" MB/sn") : (b / 1e3).ToString("0", tr) + L.T(" KB/sn");
        }
    }
}
