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
                return f != null && File.Exists(Path.Combine(f, List)) ? f : null;
            }
        }

        /// <summary>Başka dosyaların durduğu bir klasör seçilirse program onlara karışmasın diye alt klasöre kurulur.</summary>
        public static string Own(string folder)
        {
            if (!Directory.Exists(folder) || !Directory.EnumerateFileSystemEntries(folder).Any()) return folder;
            return File.Exists(Path.Combine(folder, Exe)) || File.Exists(Path.Combine(folder, List)) ? folder : Path.Combine(folder, "WP MOTOR");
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

        // ---- kurma ----
        public static void Install(Options o, Stream package, string self, string version, Action<double> progress)
        {
            string folder = Path.GetFullPath(o.Folder), old = RunningFolder() ?? Installed, exe = Path.Combine(folder, Exe);
            CloseRunning();
            try
            {
                Directory.CreateDirectory(folder);
                List<string> before = Listed(folder), now = Unpack(package, folder, progress);
                foreach (string f in before.Except(now, StringComparer.OrdinalIgnoreCase)) Remove(folder, f); // yeni sürümde olmayanlar
                File.Copy(self, Path.Combine(folder, Remover), true);
                now.Add(Remover);
                now.Add(List);
                File.WriteAllLines(Path.Combine(folder, List), now);
                Bring(old, folder);
            }
            catch (UnauthorizedAccessException) { throw new Trouble(L.T("Bu klasöre yazılamıyor. Kendi kullanıcı klasöründe bir yer seç.")); }
            catch (IOException e) { throw new Trouble(L.F("Dosyalar yazılamadı: {0}", e.Message)); }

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
                foreach (string f in Directory.GetFiles(a, "*", SearchOption.AllDirectories))
                {
                    string t = Path.Combine(b, f.Substring(a.Length + 1));
                    Directory.CreateDirectory(Path.GetDirectoryName(t));
                    File.Copy(f, t);
                }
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
            if (File.Exists(f)) File.Delete(f);
            string d = Path.GetDirectoryName(f);
            if (!string.Equals(d, Path.GetFullPath(folder).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase) && Directory.Exists(d)
                && !Directory.EnumerateFileSystemEntries(d).Any())
                Directory.Delete(d);
        }
    }
}
