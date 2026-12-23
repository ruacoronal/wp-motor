using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace WpMotor
{
    /// <summary>Kısayol widget'ındaki programların Windows'tan alınan simgeleri.</summary>
    static class Icons
    {
        [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellItemImageFactory { [PreserveSig] int GetImage(Size size, int flags, out IntPtr bitmap); }

        [StructLayout(LayoutKind.Sequential)] struct Dib
        {
            public int Type, Width, Height, Stride;
            public short Planes, Bits;
            public IntPtr Data;
            public int HeaderSize, HeaderWidth, HeaderHeight;
            public short HeaderPlanes, HeaderBits;
            public int C, Si, X, Y, Used, Important, M0, M1, M2;
            public IntPtr Section;
            public int Offset;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
        static extern void SHCreateItemFromParsingName(string path, IntPtr bind, ref Guid iid,
            [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory item);
        [DllImport("gdi32.dll", EntryPoint = "GetObjectW")] static extern int GetObject(IntPtr h, int size, out Dib d);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr h);

        const int Side = 96;
        static readonly Dictionary<string, Bitmap> cache = new Dictionary<string, Bitmap>();

        /// <summary>Çizim kilidi altında çağrılır. Dosya yoksa null; sonradan geri gelirse yeniden denenir.</summary>
        public static Bitmap Of(string path)
        {
            Bitmap b;
            if (cache.TryGetValue(path, out b)) return b;
            if (!File.Exists(path) && !Directory.Exists(path)) return null;
            if (cache.Count > 64)
            {
                foreach (Bitmap old in cache.Values) old.Dispose();
                cache.Clear();
            }
            return cache[path] = Load(path);
        }

        static Bitmap Load(string path)
        {
            IntPtr h = IntPtr.Zero;
            IShellItemImageFactory f = null;
            try
            {
                Guid iid = typeof(IShellItemImageFactory).GUID;
                SHCreateItemFromParsingName(path, IntPtr.Zero, ref iid, out f);
                if (f.GetImage(new Size(Side, Side), 4, out h) != 0) return null; // yalnızca simge, küçük resim değil
                Dib d;
                if (GetObject(h, Marshal.SizeOf(typeof(Dib)), out d) == 0 || d.Bits != 32 || d.Data == IntPtr.Zero)
                    return null;
                using (var view = new Bitmap(d.Width, d.Height, d.Stride, PixelFormat.Format32bppPArgb, d.Data))
                {
                    var copy = new Bitmap(d.Width, d.Height, PixelFormat.Format32bppPArgb);
                    using (Graphics g = Graphics.FromImage(copy))
                        g.DrawImage(view, new Rectangle(0, 0, d.Width, d.Height));
                    if (d.HeaderHeight > 0) copy.RotateFlip(RotateFlipType.RotateNoneFlipY); // satırlar alttan başlar
                    return copy;
                }
            }
            catch (Exception) { return null; } // Windows her hatayı başka türde bildirir; simgesiz de gösterilir
            finally
            {
                if (h != IntPtr.Zero) DeleteObject(h);
                if (f != null) Marshal.ReleaseComObject(f);
            }
        }

        public static string NameOf(string path)
        {
            string n = path.TrimEnd('\\');
            string s = Directory.Exists(path) ? Path.GetFileName(n) : Path.GetFileNameWithoutExtension(n);
            return s == "" ? path : s;
        }
    }

    /// <summary>Fotoğraf widget'ının klasör gösterisi.</summary>
    static class Slides
    {
        class Folder
        {
            public string[] Files = new string[0];
            public int Read;
        }

        const int MaxFiles = 5000, Again = 300000;
        static readonly int[] Seconds = { 60, 300, 900, 3600, 86400 };
        static readonly Dictionary<string, Folder> folders = new Dictionary<string, Folder>();
        static readonly Dictionary<string, int> moved = new Dictionary<string, int>(); // tıklayınca ilerletilen

        public static void Next(WidgetCfg c)
        {
            lock (moved)
            {
                int n;
                moved.TryGetValue(c.Id, out n);
                moved[c.Id] = n + 1;
            }
            Widgets.Touch();
        }

        /// <summary>Kaçıncı fotoğrafta olunduğu. Klasör okunmadan bilinir; yalnızca değişince yeniden çizilir.</summary>
        public static long Step(WidgetCfg c, DateTime now)
        {
            int n;
            lock (moved) moved.TryGetValue(c.Id, out n);
            int every = Seconds[Math.Max(0, Math.Min(Seconds.Length - 1, c.Int("sure")))];
            return (long)Math.Floor((now - new DateTime(2020, 1, 1)).TotalSeconds / every) + n;
        }

        /// <summary>Gösterilecek dosya; klasörde fotoğraf yoksa null.</summary>
        public static string File_(WidgetCfg c, DateTime now)
        {
            string[] all = List(c.Get("klasor"));
            if (all.Length == 0) return null;
            return all[Pick(Step(c, now), all.Length, c.On("karisik"))];
        }

        /// <summary>Karışıkta her turda bütün fotoğraflar birer kez gelir; sıra turdan tura değişir.</summary>
        internal static int Pick(long step, int count, bool random)
        {
            int at = (int)(step % count);
            if (!random || count < 3) return at;
            var r = new Random((int)(step / count % int.MaxValue));
            int[] o = Enumerable.Range(0, count).ToArray();
            for (int i = count - 1; i > 0; i--)
            {
                int k = r.Next(i + 1), t = o[i];
                o[i] = o[k];
                o[k] = t;
            }
            return o[at];
        }

        static string[] List(string dir)
        {
            lock (folders)
            {
                Folder f;
                int t = Environment.TickCount;
                if (folders.TryGetValue(dir, out f) && unchecked(t - f.Read) < Again && f.Files.Length > 0)
                    return f.Files;
                f = new Folder { Read = t };
                try
                {
                    f.Files = Directory.EnumerateFiles(dir).Where(delegate(string p)
                    {
                        return Registration.Photos.Contains(Path.GetExtension(p).ToLowerInvariant());
                    }).Take(MaxFiles).OrderBy(delegate(string p) { return p; }, StringComparer.OrdinalIgnoreCase).ToArray();
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                if (folders.Count > 16) folders.Clear();
                folders[dir] = f;
                return f.Files;
            }
        }
    }

    /// <summary>Alışkanlık widget'ının kaydı: her satır "Ad|20261222,20261223".</summary>
    public class Habit
    {
        const int Keep = 400;
        public string Name = "";
        public HashSet<int> Days = new HashSet<int>();

        static int Key(DateTime d) { return d.Year * 10000 + d.Month * 100 + d.Day; }

        public static List<Habit> Read(string s)
        {
            return Sheet.Lines(s).Select(delegate(string row)
            {
                int cut = row.LastIndexOf('|'), n = 0;
                var h = new Habit { Name = (cut < 0 ? row : row.Substring(0, cut)).Trim() };
                if (cut >= 0)
                    foreach (string d in row.Substring(cut + 1).Split(','))
                        if (int.TryParse(d, out n)) h.Days.Add(n);
                return h;
            }).Where(delegate(Habit h) { return h.Name != ""; }).ToList();
        }

        public static string Write(IEnumerable<Habit> all, DateTime today)
        {
            int old = Key(today.AddDays(-Keep));
            return string.Join("\n", all.Where(delegate(Habit h) { return h.Name.Trim() != ""; }).Select(delegate(Habit h)
            {
                return h.Name.Replace('|', '/').Replace('\n', ' ').Trim() + "|" + string.Join(",", h.Days.Where(delegate(int d)
                {
                    return d >= old;
                }).OrderBy(delegate(int d) { return d; }).Select(delegate(int d) { return d.ToString(); }).ToArray());
            }).ToArray());
        }

        public bool Done(DateTime d) { return Days.Contains(Key(d)); }
        public void Toggle(DateTime d) { if (!Days.Remove(Key(d))) Days.Add(Key(d)); }

        /// <summary>Art arda kaç gün yapıldığı. Bugün daha işaretlenmemişse seri bozulmuş sayılmaz.</summary>
        public int Streak(DateTime today)
        {
            DateTime d = Done(today) ? today : today.AddDays(-1);
            int n = 0;
            while (Done(d))
            {
                n++;
                d = d.AddDays(-1);
            }
            return n;
        }
    }
}
