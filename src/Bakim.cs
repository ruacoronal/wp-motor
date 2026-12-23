using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace WpMotor
{
    /// <summary>
    /// Bellek boşaltma ve disk temizliği. Yönetici izni istemez, ağa çıkmaz. Dosya silme yalnızca kullanıcının onayıyla başlar; ne silineceği
    /// Kinds'taki sabit yerlerle sınırlıdır.
    /// </summary>
    public static class Care
    {
        /// <summary>Geçici dosya bu kadar gündür değişmediyse artık sayılır.</summary>
        public const int Old = 7;
        /// <summary>Kendiliğinden bellek boşaltmalar arasındaki en kısa ve en uzun süre, dakika.</summary>
        internal const int MinGap = 15, MaxGap = 240;

        public class Kind
        {
            public string Id, Name, Desc;
        }

        public static readonly Kind[] Kinds =
        {
            new Kind { Id = "gecici", Name = "Geçici dosyalar", Desc = "Bir haftadır değişmemiş ve kullanımda olmayanlar." },
            new Kind { Id = "rapor", Name = "Hata raporları", Desc = "Çöken programların bıraktığı kayıtlar." },
            new Kind { Id = "tarayici", Name = "Tarayıcı önbelleği",
                Desc = "Chrome, Edge, Brave ve Firefox. Parola, çerez ve geçmiş silinmez. Açık olan tarayıcı atlanır." },
            new Kind { Id = "ekran", Name = "Ekran kartı önbelleği", Desc = "Yeniden oluşur; oyunlar ilk açılışta takılabilir." },
            new Kind { Id = "kutu", Name = "Geri dönüşüm kutusu", Desc = "İçindeki her şey kalıcı olarak silinir." }
        };

        public class App
        {
            public string Name;
            public int Id, Session, Parent;
            /// <summary>Başladığından beri kullandığı işlemci süresi, 100 ns.</summary>
            public long Cpu;
            /// <summary>Yalnızca o programa ait bellek; Görev Yöneticisi'nin gösterdiği değer.</summary>
            public long Bytes;
        }

        public class Info
        {
            public float Ram, RamUsed, RamTotal, Disk, DiskFree;
            public List<App> Top = new List<App>();
        }

        public static volatile Info Now = new Info();
        /// <summary>Son taramada bulunan boyutlar; hiç taranmadıysa null.</summary>
        public static volatile Dictionary<string, long> Found;
        /// <summary>Süren iş: ram, tara, sil ya da boş.</summary>
        public static volatile string Job = "";
        static int version, busy;
        /// <summary>Tarama, silme ya da bellek boşaltma sürüyor.</summary>
        public static bool Working { get { return busy != 0; } }

        // Testler gerçek klasörlere, çöp kutusuna ve programlara dokunmasın diye değiştirilebilir.
        internal static string Local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        internal static Func<string, bool> Running = delegate(string name)
        {
            Process[] l = Process.GetProcessesByName(name);
            foreach (Process p in l) p.Dispose();
            return l.Length > 0;
        };
        /// <summary>Geri dönüşüm kutusundaki bayt ve öğe sayısı.</summary>
        internal static Func<KeyValuePair<long, long>> Bin = delegate
        {
            var i = new BININFO { Size = Marshal.SizeOf(typeof(BININFO)) };
            return SHQueryRecycleBin(null, ref i) == 0 ? new KeyValuePair<long, long>(i.Bytes, i.Count) : new KeyValuePair<long, long>();
        };
        internal static Func<bool> BinEmpty = delegate { return SHEmptyRecycleBin(IntPtr.Zero, null, 7) == 0; }; // soru, pencere ve ses yok
        internal static Func<DateTime> Clock = delegate { return DateTime.UtcNow; };
        /// <summary>Kilitliyken ve oyun açıkken kendiliğinden boşaltılmaz; arayüz bağlar.</summary>
        internal static Func<bool> Hold = delegate { return false; };

        [StructLayout(LayoutKind.Sequential)] struct BININFO
        {
            public int Size;
            public long Bytes, Count;
        }

        [StructLayout(LayoutKind.Sequential)] struct MEM
        {
            public uint len, load;
            public ulong total, avail, a, b, c, d, e;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHQueryRecycleBin(string root, ref BININFO info);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHEmptyRecycleBin(IntPtr owner, string root, uint flags);
        [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MEM m);
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, int id);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll")] static extern bool SetProcessWorkingSetSize(IntPtr process, IntPtr min, IntPtr max);
        [DllImport("kernel32.dll")] static extern IntPtr GetCurrentThread();
        [DllImport("kernel32.dll")] static extern bool SetThreadPriority(IntPtr thread, int priority);
        [DllImport("ntdll.dll")] static extern int NtQuerySystemInformation(int what, IntPtr buffer, int size, out int need);
        [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int state);
        delegate bool EnumProc(IntPtr h, IntPtr data);
        [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr parent, EnumProc each, IntPtr data);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr h, out int pid);

        // ---- durum ----
        static string ramNote, diskNote;
        static DateTime ramUntil, diskUntil;

        public static string RamNote { get { return DateTime.UtcNow < ramUntil ? ramNote : null; } }
        public static string DiskNote { get { return DateTime.UtcNow < diskUntil ? diskNote : null; } }
        /// <summary>Widget'taki açık soru; yoksa ya da süresi geçtiyse null.</summary>
        public static Offer Asking
        {
            get
            {
                Offer o = offered;
                return o != null && Clock() < askAt.AddSeconds(AskTime) ? o : null;
            }
        }

        public static string Key { get { return version + Job + (Asking != null ? "?" : "") + (RamNote != null ? "r" : "") + (DiskNote != null ? "d" : ""); } }

        static void SayRam(string s)
        {
            ramNote = s;
            ramUntil = DateTime.UtcNow.AddSeconds(8);
            Interlocked.Increment(ref version);
        }

        static void SayDisk(string s)
        {
            diskNote = s;
            diskUntil = DateTime.UtcNow.AddSeconds(8);
            Interlocked.Increment(ref version);
        }

        /// <summary>Seçilen türlerde bulunan toplam.</summary>
        public static long Sum(IEnumerable<string> kinds)
        {
            Dictionary<string, long> f = Found;
            long n;
            return f == null ? 0 : kinds.Sum(delegate(string k) { return f.TryGetValue(k, out n) ? n : 0; });
        }

        public static string Size(long b)
        {
            if (b >= 1L << 30) return (b / 1073741824.0).ToString("0.0", L.Culture) + " GB";
            return b >= 1 << 20 || b <= 0 ? b / 1048576 + " MB" : Math.Max(1, b / 1024) + " KB";
        }

        // ---- onay ----
        /// <summary>
        /// Kullanıcıya gösterilen ve onaylanınca silinecek olanın kendisi. Sorudan hemen önceki taramadan çıkar; sonradan beliren hiçbir şey
        /// buna eklenmez.
        /// </summary>
        public class Offer
        {
            internal string[] Kinds;
            internal DateTime At;
            internal KeyValuePair<long, long> Bin;
            internal readonly Dictionary<string, HashSet<string>> Parts = new Dictionary<string, HashSet<string>>();
            /// <summary>Yalnızca silinecek bir şeyi olan türler.</summary>
            public readonly Dictionary<string, long> Sizes = new Dictionary<string, long>();
            public long Total { get { return Sizes.Values.Sum(); } }
        }

        internal const int AskTime = 20;
        /// <summary>Çift tıklamanın ikincisi soruya cevap sayılmasın.</summary>
        internal const double AskGuard = 1;
        static volatile Offer offered;
        static DateTime askAt;

        internal static Offer Make(IEnumerable<string> kinds, DateTime now)
        {
            var o = new Offer { Kinds = kinds.ToArray(), At = now };
            foreach (string k in o.Kinds)
            {
                long n = 0;
                if (k == "kutu")
                {
                    o.Bin = Bin();
                    n = o.Bin.Key;
                }
                else
                {
                    var names = new HashSet<string>();
                    foreach (Tree t in Parts(k, now))
                    {
                        names.Add(t.Name);
                        n += t.Size;
                    }
                    o.Parts[k] = names;
                }
                if (n > 0) o.Sizes[k] = n;
            }
            return o;
        }

        /// <summary>Seçilen türleri yeniden tarar ve sonucu sorması için geri verir.</summary>
        public static void Ask(List<string> kinds, Action<Offer> show)
        {
            Start("tara", delegate
            {
                Offer o = Make(kinds, Clock());
                Learn(o);
                if (o.Total == 0) SayDisk(L.T("Silinecek bir şey yok"));
                else show(o);
            });
        }

        /// <summary>Onaylananı siler. Geri dönüşüm kutusu sorudan sonra değiştiyse boşaltmaz, yeniden sorulmasını ister.</summary>
        public static void Clean(Offer o, Action<Offer> again)
        {
            Start("sil", delegate
            {
                if (o.Sizes.ContainsKey("kutu") && !Bin().Equals(o.Bin))
                {
                    AskAgain(o, again);
                    return;
                }
                int left;
                bool moved;
                long won = Remove(o, out left, out moved);
                SayDisk(left > 0 && won == 0 ? L.T("Dosyalar kullanımda") : L.F("{0} silindi", Size(won)));
                if (moved) AskAgain(o, again);
                else Scan();
            });
        }

        static void AskAgain(Offer o, Action<Offer> again)
        {
            Offer n = Make(o.Kinds, Clock());
            Learn(n);
            if (n.Total > 0) again(n);
        }

        static void Learn(Offer o)
        {
            var f = Found == null ? new Dictionary<string, long>() : new Dictionary<string, long>(Found);
            long n;
            foreach (string k in o.Kinds) f[k] = o.Sizes.TryGetValue(k, out n) ? n : 0;
            Found = f;
        }

        // ---- masaüstünden gelen istekler ----
        static void Show(Offer o)
        {
            askAt = Clock();
            offered = o;
        }

        public static void Command(string what, Settings s)
        {
            if (what == "ram") Start("ram", delegate { FreeMemory(); });
            else if (what == "tara") Look();
            else if (what == "sor") Ask(s.Clean, Show);
            else if (what == "sil" || what == "vazgec")
            {
                Offer o = Asking;
                if (o == null || Clock() < askAt.AddSeconds(AskGuard)) return;
                offered = null;
                if (what == "sil" && o.Kinds.SequenceEqual(s.Clean)) Clean(o, Show);
                Interlocked.Increment(ref version);
            }
        }

        public static void Look() { Start("tara", Scan); }

        /// <summary>Aynı anda tek iş; sürerken gelen istek yok sayılır.</summary>
        static void Start(string job, Action run)
        {
            if (Interlocked.CompareExchange(ref busy, 1, 0) != 0) return;
            Job = job;
            new Thread(delegate()
            {
                ThreadName.Set("bakim");
                if (job != "ram") SetThreadPriority(GetCurrentThread(), 0x10000); // diski de arka plan önceliğiyle kullanır
                try { run(); }
                catch (Exception e) { Log.Write("bakım", e); }
                Job = "";
                if (job != "ram" && !Watched) Memory.RestSoon(5); // binlerce dosyanın listesi elde kalmasın
                Interlocked.Exchange(ref busy, 0);
                Interlocked.Increment(ref version);
            }) { IsBackground = true, Name = "bakim", Priority = ThreadPriority.BelowNormal }.Start();
        }

        // ---- düzenli ölçüm ----
        /// <summary>Ayarlar sayfası açıkken widget olmasa da ölçülür.</summary>
        public static volatile bool Watched;
        static DateTime lookedAt, autoAt, topAt;

        /// <summary>Veri iş parçacığı birkaç saniyede bir çağırır.</summary>
        internal static void Tick(Settings s, DateTime now)
        {
            bool shown = Watched || Widgets.Uses(s, "bakim");
            if (!shown && s.RamAuto == 0) return;
            bool list = Widgets.Uses(s, "bakim") && s.Widgets.Any(delegate(WidgetCfg c) { return c.Kind == "bakim" && c.Size == "L"; });
            float load = Measure(shown, list, now);
            if (Due(s.RamAuto, load, now, autoAt, autoGap) && !Hold() && Interruptible())
            {
                double since = (now - autoAt).TotalMinutes;
                autoAt = now;
                Start("ram", delegate { autoGap = NextGap(autoGap, FreeMemory(), since); });
            }
            if (!shown || now < lookedAt.AddHours(6)) return;
            lookedAt = now;
            Look();
        }

        static volatile int autoGap = MinGap;

        internal static bool Due(int limit, float load, DateTime now, DateTime last, int gap)
        {
            return limit > 0 && load >= limit && now >= last.AddMinutes(gap);
        }

        /// <summary>Kazanç azsa ya da bellek hemen yeniden dolduysa boşaltmak yalnızca yavaşlatıyordur; ara ikiye katlanır.</summary>
        internal static int NextGap(int gap, long won, double since)
        {
            return won < 256L << 20 || since < 2 * gap ? Math.Min(MaxGap, gap * 2) : MinGap;
        }

        /// <summary>Tam ekran oyun, video ya da sunum yok ve oturum açık; Windows'un bildirim göstermeye uygun saydığı durum.</summary>
        static bool Interruptible()
        {
            int s;
            return SHQueryUserNotificationState(out s) == 0 && s >= 5;
        }

        static float Measure(bool all, bool list, DateTime now)
        {
            MEM m = Status();
            if (!all) return m.load;
            Info o = Now;
            var i = new Info { Ram = m.load, RamTotal = m.total / 1073741824f, RamUsed = (m.total - m.avail) / 1073741824f, Top = o.Top };
            try
            {
                var d = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory));
                i.DiskFree = d.TotalFreeSpace / 1073741824f;
                i.Disk = 100f * (1 - d.TotalFreeSpace / (float)d.TotalSize);
            }
            catch (IOException) { }
            if (list && now >= topAt.AddSeconds(9))
            {
                topAt = now;
                i.Top = Biggest(Apps(), 5);
            }
            // Gösterilen basamaklar aynıysa widget yeniden çizilmesin.
            bool same = i.Ram == o.Ram && Math.Abs(i.RamUsed - o.RamUsed) < .1f && Math.Abs(i.DiskFree - o.DiskFree) < 1 && i.Top == o.Top;
            if (same) return m.load;
            Now = i;
            Interlocked.Increment(ref version);
            return m.load;
        }

        static MEM Status()
        {
            var m = new MEM();
            m.len = (uint)Marshal.SizeOf(typeof(MEM));
            GlobalMemoryStatusEx(ref m);
            return m;
        }

        // ---- bellek ----
        /// <summary>Çalışan programlar. Tek çağrıda hepsi gelir; süreçler tek tek açılmaz.</summary>
        internal static List<App> Apps()
        {
            var l = new List<App>();
            int size = 1 << 20, need;
            for (int turn = 0; turn < 5; turn++)
            {
                IntPtr b = Marshal.AllocHGlobal(size);
                try
                {
                    int r = NtQuerySystemInformation(5, b, size, out need);
                    if (r == unchecked((int)0xC0000004)) // yer yetmedi
                    {
                        size = Math.Max(size, need) + (1 << 18);
                        continue;
                    }
                    if (r != 0) return l;
                    for (int at = 0; ;)
                    {
                        int id = (int)Marshal.ReadInt64(b, at + 80), len = (ushort)Marshal.ReadInt16(b, at + 56) / 2;
                        IntPtr name = Marshal.ReadIntPtr(b, at + 64);
                        if (id > 4 && name != IntPtr.Zero)
                        {
                            string s = Marshal.PtrToStringUni(name, len);
                            if (s.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) s = s.Substring(0, s.Length - 4);
                            l.Add(new App { Name = s, Id = id, Session = Marshal.ReadInt32(b, at + 100),
                                Parent = (int)Marshal.ReadInt64(b, at + 88), Bytes = Marshal.ReadInt64(b, at + 8),
                                Cpu = Marshal.ReadInt64(b, at + 40) + Marshal.ReadInt64(b, at + 48) });
                        }
                        int next = Marshal.ReadInt32(b, at);
                        if (next == 0) return l;
                        at += next;
                    }
                }
                finally { Marshal.FreeHGlobal(b); }
            }
            return l;
        }

        /// <summary>Aynı programın süreçleri toplanır.</summary>
        internal static List<App> Biggest(List<App> all, int n)
        {
            return all.GroupBy(delegate(App a) { return a.Name; }, StringComparer.OrdinalIgnoreCase).Select(delegate(IGrouping<string, App> g)
            {
                return new App { Name = g.Key, Bytes = g.Sum(delegate(App a) { return a.Bytes; }) };
            }).OrderByDescending(delegate(App a) { return a.Bytes; }).Take(n).ToList();
        }

        // Güvenlik ve hile koruması programları belleklerine dokunulmasını saldırı sayabilir.
        static readonly string[] guards =
        {
            "anticheat", "security", "defender", "antivirus", "battleye", "beservice", "vgtray", "vgc", "faceit", "msmpeng", "avp", "ekrn", "egui",
            "bdagent", "avast", "avgui", "mbam", "norton", "mcafee", "sophos", "sentinel", "csfalcon"
        };

        /// <summary>
        /// Boşaltılacaklar: aynı oturumda, iki ölçüm arasında işlemciyi neredeyse hiç kullanmamış büyük programlar. Süren görüşme, kayıt ya da
        /// simge durumundaki oyun işlemci kullandığı için dışarıda kalır; öndeki program da başlattığı yardımcılarla birlikte.
        /// </summary>
        internal static List<App> Idle(List<App> before, List<App> after, ICollection<int> front, int session, int me)
        {
            var skip = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Dictionary<int, App> was = before.ToDictionary(delegate(App a) { return a.Id; });
            foreach (IGrouping<string, App> g in after.GroupBy(delegate(App a) { return a.Name; }, StringComparer.OrdinalIgnoreCase))
            {
                long used = 0;
                foreach (App a in g)
                {
                    App b;
                    used += was.TryGetValue(a.Id, out b) && b.Name == a.Name ? a.Cpu - b.Cpu : Busy; // yeni açılan çalışıyor sayılır
                }
                if (used >= Busy) skip.Add(g.Key);
            }
            var family = new HashSet<int>(front);
            family.Add(me);
            foreach (App a in after.Where(delegate(App a) { return front.Contains(a.Id); })) skip.Add(a.Name);
            // Masaüstü öndeyse bütün programlar Gezgin'in çocuğudur; o zaman yalnızca Gezgin atlanır.
            bool shell = after.Any(delegate(App a) { return front.Contains(a.Id) && a.Name.Equals("explorer", StringComparison.OrdinalIgnoreCase); });
            for (bool more = !shell; more;)
                more = after.Count(delegate(App a) { return family.Contains(a.Parent) && family.Add(a.Id); }) > 0;
            return after.Where(delegate(App a)
            {
                string n = a.Name.ToLowerInvariant();
                return a.Session == session && a.Bytes > 16 << 20 && !skip.Contains(a.Name) && !family.Contains(a.Id)
                    && !guards.Any(delegate(string g) { return n.Contains(g); });
            }).ToList();
        }

        /// <summary>Bir saniyede tek çekirdeğin yüzde ikisi.</summary>
        internal const long Busy = 200000;

        /// <summary>Öndeki pencerenin süreçleri. Mağaza uygulamalarında çerçeve başka, içerik başka süreçtir.</summary>
        static HashSet<int> Front()
        {
            var l = new HashSet<int>();
            IntPtr h = GetForegroundWindow();
            int id;
            GetWindowThreadProcessId(h, out id);
            l.Add(id);
            EnumProc each = delegate(IntPtr c, IntPtr data)
            {
                int q;
                GetWindowThreadProcessId(c, out q);
                l.Add(q);
                return true;
            };
            EnumChildWindows(h, each, IntPtr.Zero);
            GC.KeepAlive(each);
            return l;
        }

        internal static bool Shrink(int id)
        {
            IntPtr h = OpenProcess(0x100, false, id); // yalnızca bellek payını değiştirme izni
            if (h == IntPtr.Zero) return false;
            try { return SetProcessWorkingSetSize(h, new IntPtr(-1), new IntPtr(-1)); }
            finally { CloseHandle(h); }
        }

        /// <summary>Artan boş bellek, bayt.</summary>
        static long FreeMemory()
        {
            List<App> first = Apps();
            Thread.Sleep(1000);
            ulong before = Status().avail;
            using (Process me = Process.GetCurrentProcess())
                foreach (App a in Idle(first, Apps(), Front(), me.SessionId, me.Id)) Shrink(a.Id);
            Thread.Sleep(700); // Windows sayfaları boş listeye alsın
            long won = (long)Status().avail - (long)before;
            topAt = DateTime.MinValue;
            SayRam(won < 32 << 20 ? L.T("Fark olmadı") : L.F("+{0} boş", Size(won)));
            return won;
        }

        // ---- disk ----
        /// <summary>Türün klasörleri. Tarayıcılarda yalnızca yeniden indirilebilen önbellekler vardır; açık tarayıcı listeye girmez.</summary>
        internal static List<string> Places(string kind)
        {
            var l = new List<string>();
            if (kind == "gecici") l.Add(Path.Combine(Local, "Temp"));
            else if (kind == "rapor")
                l.AddRange(new[] { @"CrashDumps", @"Microsoft\Windows\WER\ReportArchive", @"Microsoft\Windows\WER\ReportQueue" }.Select(In));
            else if (kind == "ekran")
                l.AddRange(new[] { @"D3DSCache", @"NVIDIA\DXCache", @"NVIDIA\GLCache", @"AMD\DxCache", @"AMD\GLCache" }.Select(In));
            else if (kind == "tarayici")
            {
                string[] browsers =
                {
                    @"chrome|Google\Chrome\User Data", @"msedge|Microsoft\Edge\User Data", @"brave|BraveSoftware\Brave-Browser\User Data"
                };
                foreach (string b in browsers)
                {
                    string[] p = b.Split('|');
                    if (Running(p[0])) continue;
                    foreach (string profile in Folders(In(p[1])))
                    {
                        string n = Path.GetFileName(profile);
                        if (n != "Default" && !n.StartsWith("Profile ")) continue;
                        l.AddRange(new[] { "Cache", "Code Cache", "GPUCache" }.Select(delegate(string c) { return Path.Combine(profile, c); }));
                    }
                }
                if (!Running("firefox"))
                    l.AddRange(Folders(In(@"Mozilla\Firefox\Profiles")).Select(delegate(string p) { return Path.Combine(p, "cache2"); }));
            }
            return l.Where(delegate(string d) { return Directory.Exists(d) && !Linked(new DirectoryInfo(d)); }).ToList();
        }

        static string In(string path) { return Path.Combine(Local, path); }

        static string[] Folders(string d)
        {
            try { return Directory.Exists(d) ? Directory.GetDirectories(d) : new string[0]; }
            catch (UnauthorizedAccessException) { return new string[0]; }
            catch (IOException) { return new string[0]; }
        }

        /// <summary>Bağlantı başka bir yeri gösterir; içine hiç girilmez.</summary>
        static bool Linked(FileSystemInfo f) { return (f.Attributes & FileAttributes.ReparsePoint) != 0; }

        /// <summary>Bir klasörün içindekiler. Bağlantı, okunamayan yer ya da limit'ten yeni bir şey varsa Whole false olur.</summary>
        class Tree
        {
            public List<FileInfo> Files = new List<FileInfo>();
            public List<DirectoryInfo> Dirs = new List<DirectoryInfo>(); // üstteki önce
            public bool Whole = true;
            public readonly string Name;
            readonly DateTime limit;

            public Tree(FileSystemInfo root, DateTime newest)
            {
                limit = newest;
                Name = root.FullName;
                Add(root);
            }

            void Add(FileSystemInfo f)
            {
                if (Linked(f))
                {
                    Whole = false;
                    return;
                }
                // Arşivden çıkan dosyanın değişme anı eskidir, oluşma anı yenidir; ikisine de bakılır.
                if (f.LastWriteTimeUtc > limit || f.CreationTimeUtc > limit)
                {
                    Whole = false;
                    return;
                }
                var d = f as DirectoryInfo;
                if (d == null)
                {
                    Files.Add((FileInfo)f);
                    return;
                }
                Dirs.Add(d);
                try
                {
                    foreach (FileSystemInfo x in d.EnumerateFileSystemInfos())
                    {
                        Add(x);
                        if (!Whole && limit != DateTime.MaxValue) return; // parça zaten kalacak; gerisini okumak boşuna
                    }
                }
                catch (UnauthorizedAccessException) { Whole = false; }
                catch (IOException) { Whole = false; }
            }

            public long Size { get { return Files.Sum(delegate(FileInfo f) { return f.Length; }); } }
        }

        /// <summary>
        /// Silinebilecek parçalar. Geçici klasörde her üst öğe tek parçadır: içinde yeni bir şey, bağlantı ya da okunamayan yer varsa
        /// bütünüyle kalır. Böylece çalışan bir programın açtığı klasörün yarısı silinmez.
        /// </summary>
        static IEnumerable<Tree> Parts(string kind, DateTime now)
        {
            bool temp = kind == "gecici";
            foreach (string place in Places(kind))
            {
                FileSystemInfo[] top;
                try { top = new DirectoryInfo(place).GetFileSystemInfos(); }
                catch (UnauthorizedAccessException) { continue; }
                catch (IOException) { continue; }
                foreach (FileSystemInfo f in top)
                {
                    var t = new Tree(f, temp ? now.AddDays(-Old) : DateTime.MaxValue);
                    if (temp && !t.Whole) continue;
                    yield return t;
                }
            }
        }

        static void Scan() { Found = Sizes(DateTime.UtcNow); }

        internal static Dictionary<string, long> Sizes(DateTime now)
        {
            var d = new Dictionary<string, long>();
            foreach (Kind k in Kinds)
                d[k.Id] = k.Id == "kutu" ? Bin().Key : Parts(k.Id, now).Sum(delegate(Tree t) { return t.Size; });
            return d;
        }

        /// <summary>Onaylananları siler; silinen bayt döner, left kullanımda olduğu için kalan parça ya da dosya sayısıdır. moved: kutu bu arada değişti, boşaltılmadı.</summary>
        internal static long Remove(Offer o, out int left, out bool moved)
        {
            long n = 0;
            left = 0;
            moved = false;
            foreach (Kind k in Kinds.Where(delegate(Kind x) { return o.Sizes.ContainsKey(x.Id); }))
            {
                if (k.Id == "kutu")
                {
                    // Öbür türler dakikalarca sürebilir; o sırada kutuya atılan dosya onaylanmadı.
                    if (!Bin().Equals(o.Bin)) moved = true;
                    else if (BinEmpty()) n += o.Bin.Key;
                    else left++;
                    continue;
                }
                foreach (Tree t in Parts(k.Id, o.At))
                {
                    if (!o.Parts[k.Id].Contains(t.Name)) continue; // sorudan sonra geldi
                    if (k.Id == "gecici" && !t.Files.All(Free))
                    {
                        left++;
                        continue;
                    }
                    foreach (FileInfo f in t.Files)
                    {
                        long size = f.Length;
                        if (Try(f.Delete)) n += size;
                        else left++;
                    }
                    for (int i = t.Dirs.Count - 1; i >= 0; i--) Try(t.Dirs[i].Delete); // dolu klasör silinmez
                }
            }
            return n;
        }

        static bool Try(Action a)
        {
            try
            {
                a();
                return true;
            }
            catch (UnauthorizedAccessException) { return false; }
            catch (IOException) { return false; }
        }

        /// <summary>Dosyayı başka bir program açık tutmuyor mu? Yüklü kitaplıklar da burada yakalanır.</summary>
        static bool Free(FileInfo f)
        {
            return Try(delegate { using (new FileStream(f.FullName, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { } });
        }

        internal static void Fake()
        {
            Now = new Info
            {
                Ram = 61, RamUsed = 19.4f, RamTotal = 31.8f, Disk = 72, DiskFree = 264,
                Top = new List<App>
                {
                    new App { Name = "chrome", Bytes = 2900L << 20 }, new App { Name = "Photoshop", Bytes = 2100L << 20 },
                    new App { Name = "Spotify", Bytes = 640L << 20 }, new App { Name = "explorer", Bytes = 310L << 20 },
                    new App { Name = "WP MOTOR", Bytes = 42L << 20 }
                }
            };
            Found = new Dictionary<string, long>
            {
                { "gecici", 1240L << 20 }, { "rapor", 86L << 20 }, { "tarayici", 910L << 20 }, { "ekran", 730L << 20 }, { "kutu", 2300L << 20 }
            };
            Interlocked.Increment(ref version);
        }

        /// <summary>Örnek çizimlerde ve testlerde onay sorusunu açar ya da kapatır.</summary>
        internal static void FakeAsk(params string[] kinds)
        {
            var o = new Offer { Kinds = kinds };
            foreach (string k in kinds) o.Sizes[k] = Found[k];
            askAt = Clock();
            offered = kinds.Length > 0 ? o : null;
        }
    }
}
