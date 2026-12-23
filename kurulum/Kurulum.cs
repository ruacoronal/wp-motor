using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Threading;

namespace WpMotor
{
    /// <summary>
    /// Kurma, güncelleme ve kaldırma. Yalnızca bu kullanıcı için kurar, yönetici izni istemez. Kaldırırken yalnızca
    /// kurulum.txt içinde yazan, yani kendi koyduğu dosyaları siler.
    /// </summary>
    static class Installer
    {
        public const string Exe = "WP MOTOR.exe", Remover = "Kaldir.exe", List = "kurulum.txt";
        const string Entry = "Microsoft\\Windows\\CurrentVersion\\Uninstall\\WP MOTOR",
            AppPath = "Microsoft\\Windows\\CurrentVersion\\App Paths\\WP MOTOR.exe";

        /// <summary>Kısayolların yeri. Testler değiştirir.</summary>
        internal static string Programs = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
        internal static string Desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);

        public class Options
        {
            public string Folder;
            public bool OnDesktop, WithWindows = true, Files = true;
        }

        /// <summary>Kullanıcıya olduğu gibi gösterilecek hata.</summary>
        public class Trouble : Exception
        {
            public Trouble(string m) : base(m) { }
        }

        public static string Default
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "WP MOTOR"); }
        }

        /// <summary>Kurulu olduğu klasör; kurulu değilse null.</summary>
        public static string Installed
        {
            get
            {
                string f = Registration.Read(Entry, "InstallLocation");
                return f != null && Ours(f) ? f : null;
            }
        }

        /// <summary>Kurulu ya da güncellemesi yarıda kalmış klasör (o zaman dosyalar kurulum.eski içindedir).</summary>
        static bool Ours(string folder) { return File.Exists(Path.Combine(folder, List)) || Directory.Exists(Path.Combine(folder, Saved)); }

        /// <summary>Başka dosyaların durduğu bir klasör seçilirse program onlara karışmasın diye alt klasöre kurulur.</summary>
        public static string Own(string folder)
        {
            if (!Directory.Exists(folder) || !Directory.EnumerateFileSystemEntries(folder).Any()) return folder;
            return File.Exists(Path.Combine(folder, Exe)) || Ours(folder) ? folder : Path.Combine(folder, "WP MOTOR");
        }

        // ---- çalışan program ----
        static List<Process> Running()
        {
            int session = Process.GetCurrentProcess().SessionId;
            return Process.GetProcessesByName("WP MOTOR").Where(delegate(Process p) { return p.SessionId == session; }).ToList();
        }

        static string FolderOf(Process p)
        {
            try { return Path.GetDirectoryName(p.MainModule.FileName); }
            catch (System.ComponentModel.Win32Exception) { return null; }
            catch (InvalidOperationException) { return null; }
        }

        /// <summary>Açık olan WP MOTOR'un klasörü; ayarlar oradan taşınır.</summary>
        internal static Func<string> RunningFolder = delegate
        {
            return Running().Select(new Func<Process, string>(FolderOf)).FirstOrDefault(delegate(string f) { return f != null; });
        };

        /// <summary>Çalışan programdan kapanmasını ister. Zorla kapatmaz: kaydedilmemiş bir sahne olabilir.</summary>
        internal static Action CloseRunning = delegate
        {
            List<Process> all = Running();
            if (all.Count == 0) return;
            EventWaitHandle e;
            if (EventWaitHandle.TryOpenExisting(Handoff.QuitEvent, out e)) using (e) e.Set();
            DateTime until = DateTime.UtcNow.AddSeconds(15);
            foreach (Process p in all)
                if (!p.WaitForExit(Math.Max(1, (int)(until - DateTime.UtcNow).TotalMilliseconds)))
                    throw new Trouble(L.T("WP MOTOR hâlâ açık. Tepsi simgesine sağ tıklayıp Çıkış'ı seç, sonra yeniden dene."));
        };

        /// <summary>Programı pencere açmadan başlatır. Testler değiştirir.</summary>
        internal static Action<string> Launch = delegate(string exe)
        {
            using (Process.Start(new ProcessStartInfo(exe, "--gizli") { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(exe) })) { }
        };

        // ---- kurma ----
        const string Stage = "kurulum.yeni", Saved = "kurulum.eski", Whole = "kurulum.tamam", Placed = "kurulum.konan";

        /// <summary>
        /// Paket önce ayrı bir klasöre açılır; çalışan program ancak ondan sonra kapatılır. Değişim yarıda kalırsa eski dosyalar
        /// geri konur. Program açıktıysa iş bitince (başarısız olsa da) yeniden açılır.
        /// </summary>
        public static void Install(Options o, Stream package, string self, string version, Action<double> progress)
        {
            string folder = Path.GetFullPath(o.Folder), running = RunningFolder(), old = running ?? Installed, exe = Path.Combine(folder, Exe);
            bool closed = false;
            try
            {
                Directory.CreateDirectory(folder);
                string stage = Path.Combine(folder, Stage);
                Recover(folder);
                Wipe(Path.Combine(folder, Saved)); // silinemiyorsa program kapatılmadan burada durulur
                Wipe(stage);
                List<string> now = Unpack(package, stage, progress);
                File.Copy(self, Path.Combine(stage, Remover), true);
                now.Add(Remover);
                now.Add(List);
                File.WriteAllLines(Path.Combine(stage, List), now);
                CloseRunning();
                closed = running != null;
                Swap(folder, now);
                Bring(old, folder);
            }
            catch (Exception e)
            {
                try { Wipe(Path.Combine(folder, Stage)); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                string was = running == null ? null : Path.Combine(running, Exe);
                if (closed && File.Exists(was)) Again(was);
                if (e is UnauthorizedAccessException)
                    throw new Trouble(L.T("Bu klasöre yazılamıyor. Kendi kullanıcı klasöründe bir yer seç."));
                if (e is IOException) throw new Trouble(L.F("Dosyalar yazılamadı: {0}", e.Message));
                if (e is InvalidDataException) throw new Trouble(L.T("Kurulum dosyası bozuk. Yeniden indir."));
                throw;
            }

            // Dosyalar yerinde: buradan sonra ne olursa olsun açık olan program yeniden açılır.
            try { Register(o, folder, exe, version); }
            catch (UnauthorizedAccessException e) { throw new Trouble(L.F("Program kuruldu ama Windows'a kaydedilemedi: {0}", e.Message)); }
            catch (IOException e) { throw new Trouble(L.F("Program kuruldu ama Windows'a kaydedilemedi: {0}", e.Message)); }
            finally { if (closed) Again(exe); }
        }

        /// <summary>Açılamaması kurulumu başarısız yapmaz; kullanıcı kendisi açar.</summary>
        static void Again(string exe)
        {
            try { Launch(exe); }
            catch (System.ComponentModel.Win32Exception) { }
        }

        static void Register(Options o, string folder, string exe, string version)
        {
            Shortcut(Path.Combine(Programs, "WP MOTOR.lnk"), exe, true);
            Shortcut(Path.Combine(Desktop, "WP MOTOR.lnk"), exe, o.OnDesktop);
            Registration.StartWithWindows(exe, o.WithWindows);
            if (o.Files) Registration.AddFiles(exe);
            else Registration.RemoveFiles();
            Registration.Put(AppPath, "", exe);
            Registration.Put(AppPath, "Path", folder);

            string un = "\"" + Path.Combine(folder, Remover) + "\" --kaldir";
            Registration.Put(Entry, "DisplayName", "WP MOTOR");
            Registration.Put(Entry, "DisplayVersion", version);
            Registration.Put(Entry, "DisplayIcon", exe + ",0");
            Registration.Put(Entry, "Publisher", "WP MOTOR contributors");
            Registration.Put(Entry, "InstallLocation", folder);
            Registration.Put(Entry, "InstallDate", DateTime.Now.ToString("yyyyMMdd"));
            Registration.Put(Entry, "UninstallString", un);
            Registration.Put(Entry, "QuietUninstallString", un + " --sessiz");
            Registration.Put(Entry, "EstimatedSize", (int)(Listed(folder).Sum(delegate(string f)
            {
                return new FileInfo(Path.Combine(folder, f)).Length;
            }) / 1024));
            Registration.Put(Entry, "NoModify", 1);
            Registration.Put(Entry, "NoRepair", 1);
        }

        /// <summary>
        /// Hazırlanan dosyaları yerlerine taşır. Yerinden oynayan her eski dosya önce saklanır; bir adım başarısız olursa hepsi geri döner.
        /// </summary>
        static void Swap(string folder, List<string> now)
        {
            string stage = Path.Combine(folder, Stage), saved = Path.Combine(folder, Saved);
            List<string> before = Listed(folder);
            try
            {
                foreach (string f in before.Union(now, StringComparer.OrdinalIgnoreCase)) Shift(folder, saved, f);
                // Buradan sonra bu adların yerinde yalnızca yeni sürümün dosyaları olabilir; geri dönülürse silinirler.
                Directory.CreateDirectory(saved);
                File.WriteAllLines(Path.Combine(saved, Placed), now);
                foreach (string f in now) Shift(stage, folder, f);
                File.WriteAllText(Path.Combine(saved, Whole), "");
            }
            catch (Exception)
            {
                Recover(folder);
                throw;
            }
            // Değişim bitti. Temizlik yapılamazsa sonraki kurulum tamamlar; kurulum yine de başarılıdır.
            Recover(folder);
            Try(delegate { Wipe(stage); });
            foreach (string f in before.Except(now, StringComparer.OrdinalIgnoreCase))
            {
                string gone = f;
                Try(delegate { Remove(folder, gone); }); // boş kalan klasörler
            }
        }

        static void Try(Action a)
        {
            try { a(); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        static void Shift(string from, string to, string rel)
        {
            string a = Inside(from, rel), b = Inside(to, rel);
            if (a == null || b == null || !File.Exists(a)) return;
            Directory.CreateDirectory(Path.GetDirectoryName(b));
            Delete(b);
            File.Move(a, b);
        }

        /// <summary>
        /// Yarıda kalmış bir değişimin (hata, elektrik kesintisi) eski dosyalarını geri koyar. Değişim tamamlandıysa saklananları siler.
        /// </summary>
        static void Recover(string folder)
        {
            string saved = Path.Combine(folder, Saved);
            if (!Directory.Exists(saved)) return;
            string placed = Path.Combine(saved, Placed);
            bool whole = File.Exists(Path.Combine(saved, Whole));
            if (!whole && File.Exists(placed))
            {
                foreach (string f in File.ReadAllLines(placed))
                {
                    string mine = f;
                    if (Inside(folder, f) != null) Try(delegate { Remove(folder, mine); });
                }
                Delete(placed); // eskiler dönmeden önce: yarıda kesilirse sonraki geri dönüş onları silmesin
            }
            if (!whole)
                foreach (string f in Directory.GetFiles(saved, "*", SearchOption.AllDirectories))
                    Shift(saved, folder, f.Substring(saved.Length + 1));
            Try(delegate { Wipe(saved); });
        }

        /// <summary>"Tamam" işareti en son silinir; yoksa yarıda kalan bir temizlik sonradan yarıda kalmış değişim sanılırdı.</summary>
        static void Wipe(string dir)
        {
            if (!Directory.Exists(dir)) return;
            foreach (string f in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
                if (f != Path.Combine(dir, Whole)) Delete(f);
            Directory.Delete(dir, true);
        }

        /// <summary>Salt okunur dosyayı da siler.</summary>
        static void Delete(string f)
        {
            if (!File.Exists(f)) return;
            File.SetAttributes(f, FileAttributes.Normal);
            File.Delete(f);
        }

        static List<string> Unpack(Stream package, string folder, Action<double> progress)
        {
            var names = new List<string>();
            using (var zip = new ZipArchive(package, ZipArchiveMode.Read, true))
            {
                int n = 0;
                foreach (ZipArchiveEntry e in zip.Entries)
                {
                    n++;
                    string rel = e.FullName.Replace('/', '\\');
                    if (rel.EndsWith("\\")) continue;
                    string to = Inside(folder, rel);
                    if (to == null) throw new Trouble(L.T("Kurulum dosyası bozuk. Yeniden indir."));
                    Directory.CreateDirectory(Path.GetDirectoryName(to));
                    e.ExtractToFile(to, true);
                    names.Add(rel);
                    progress((double)n / zip.Entries.Count);
                }
            }
            return names;
        }

        /// <summary>Klasörün içindeki tam yol; ad klasörün dışını gösteriyorsa null.</summary>
        internal static string Inside(string folder, string rel)
        {
            string root = Path.GetFullPath(folder).TrimEnd('\\') + "\\", f = Path.GetFullPath(Path.Combine(root, rel));
            return f.StartsWith(root, StringComparison.OrdinalIgnoreCase) && f.Length > root.Length ? f : null;
        }

        static List<string> Listed(string folder)
        {
            string f = Path.Combine(folder, List);
            return File.Exists(f) ? File.ReadAllLines(f).Where(delegate(string x) { return Inside(folder, x) != null; }).ToList()
                : new List<string>();
        }

        /// <summary>Zip'ten kullanılan WP MOTOR'un ayarlarını ve kendi sahnelerini yeni yere kopyalar; eskisi yerinde kalır.</summary>
        static void Bring(string from, string to)
        {
            if (from == null || string.Equals(Path.GetFullPath(from), to, StringComparison.OrdinalIgnoreCase)) return;
            string a = Path.Combine(from, "veri"), b = Path.Combine(to, "veri");
            if (Directory.Exists(a) && !Directory.Exists(b))
            {
                string part = b + ".yeni"; // yarıda kalan kopya tamam sanılmasın diye bitince adını alır
                Wipe(part);
                Directory.CreateDirectory(part);
                foreach (string f in Directory.GetFiles(a, "*", SearchOption.AllDirectories))
                {
                    string t = Path.Combine(part, f.Substring(a.Length + 1));
                    Directory.CreateDirectory(Path.GetDirectoryName(t));
                    File.Copy(f, t);
                }
                Directory.Move(part, b);
            }
            string scenes = Path.Combine(from, "sahneler");
            if (!Directory.Exists(scenes)) return;
            foreach (string f in Directory.GetFiles(scenes, "*.glsl"))
            {
                string t = Path.Combine(to, "sahneler", Path.GetFileName(f));
                if (!File.Exists(t)) File.Copy(f, t);
            }
        }

        static void Shortcut(string link, string exe, bool wanted)
        {
            // Kısayol olmadan da program çalışır; güvenlik yazılımı masaüstüne yazmayı engelleyebilir.
            try { Link(link, exe, wanted); }
            catch (Exception e)
            {
                if (!(e is IOException || e is UnauthorizedAccessException || e is TargetInvocationException || e is ArgumentException
                    || e is System.Runtime.InteropServices.COMException))
                    throw;
            }
        }

        static void Link(string link, string exe, bool wanted)
        {
            if (!wanted)
            {
                File.Delete(link);
                return;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(link));
            Type t = Type.GetTypeFromProgID("WScript.Shell");
            object shell = Activator.CreateInstance(t);
            object s = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { link });
            Type q = s.GetType();
            q.InvokeMember("TargetPath", BindingFlags.SetProperty, null, s, new object[] { exe });
            q.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, s, new object[] { Path.GetDirectoryName(exe) });
            q.InvokeMember("Save", BindingFlags.InvokeMethod, null, s, null);
        }

        // ---- kaldırma ----
        public static void Uninstall(string folder, bool settingsToo)
        {
            string exe = Path.Combine(folder, Exe);
            if (!File.Exists(Path.Combine(folder, List)))
                throw new Trouble(L.T("Bu klasörde kurulu bir WP MOTOR yok."));
            CloseRunning();
            try
            {
                if (settingsToo)
                {
                    string data = Path.Combine(folder, "veri"), scenes = Path.Combine(folder, "sahneler");
                    if (Directory.Exists(data)) Directory.Delete(data, true);
                    File.Delete(Path.Combine(folder, "hata.txt"));
                    File.Delete(Path.Combine(folder, "hata.eski.txt"));
                    if (Directory.Exists(scenes))
                    {
                        foreach (string f in Directory.GetFiles(scenes, "*.glsl")) File.Delete(f);
                        if (!Directory.EnumerateFileSystemEntries(scenes).Any()) Directory.Delete(scenes);
                    }
                }
                foreach (string f in Listed(folder)) Remove(folder, f);
                if (Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any())
                    Directory.Delete(folder);
            }
            catch (UnauthorizedAccessException e) { throw new Trouble(L.F("Dosyalar silinemedi: {0}", e.Message)); }
            catch (IOException e) { throw new Trouble(L.F("Dosyalar silinemedi: {0}", e.Message)); }

            File.Delete(Path.Combine(Programs, "WP MOTOR.lnk"));
            File.Delete(Path.Combine(Desktop, "WP MOTOR.lnk"));
            // Başka klasördeki bir kopya kendini kaydettiyse onun kayıtlarına dokunulmaz.
            if (Registration.StartsWithWindows(exe)) Registration.StartWithWindows(exe, false);
            if (Registration.HasFiles(exe)) Registration.RemoveFiles();
            Registration.Drop(AppPath);
            Registration.Drop(Entry);
        }

        static void Remove(string folder, string rel)
        {
            string f = Inside(folder, rel);
            if (f == null) return;
            Delete(f);
            string d = Path.GetDirectoryName(f);
            if (!string.Equals(d, Path.GetFullPath(folder).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase) && Directory.Exists(d)
                && !Directory.EnumerateFileSystemEntries(d).Any())
                Directory.Delete(d);
        }
    }
}
