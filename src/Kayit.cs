using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace WpMotor
{
    /// <summary>
    /// Programın Windows'taki kayıtları: başlangıç, "Birlikte aç", sağ tık menüsü ve Varsayılan uygulamalar. Hepsi yalnızca bu
    /// kullanıcı için yazılır, yönetici izni istemez. Kurulum programı da bu dosyayı kullanır.
    /// </summary>
    static class Registration
    {
        public static readonly string[] Photos = { ".jpg", ".jpeg", ".png", ".bmp", ".tif", ".tiff", ".gif", ".webp" };
        public static readonly string[] Videos = { ".mp4", ".m4v", ".mov", ".mkv", ".wmv", ".avi", ".webm" };
        /// <summary>Uygulamalar listesindeki kayıt. Kurulum programı yazar, program kurulu olup olmadığına buradan bakar.</summary>
        internal const string Uninstall = "Microsoft\\Windows\\CurrentVersion\\Uninstall\\WP MOTOR";
        const string App = "WP MOTOR", PhotoId = "WpMotor.Foto", VideoId = "WpMotor.Video", SceneId = "WpMotor.Sahne", SceneExt = ".wpsahne",
            Verb = "WpMotor";

        /// <summary>Kayıtların kökü. Testler gerçek kayıtlara dokunmamak için değiştirir.</summary>
        internal static string Root = "Software";

        [DllImport("shell32.dll")] static extern void SHChangeNotify(int what, uint flags, IntPtr a, IntPtr b);

        internal static RegistryKey Key(string path) { return Registry.CurrentUser.CreateSubKey(Root + "\\" + path); }

        internal static void Drop(string path) { Registry.CurrentUser.DeleteSubKeyTree(Root + "\\" + path, false); }

        internal static void Put(string path, string name, object value) { using (RegistryKey k = Key(path)) k.SetValue(name, value); }

        internal static string Read(string path, string name)
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Root + "\\" + path))
                return k == null ? null : k.GetValue(name) as string;
        }

        static string Open(string exe) { return "\"" + exe + "\" \"%1\""; }

        // ---- dosya türleri ----
        public static bool HasFiles(string exe)
        {
            return string.Equals(Read("Classes\\" + VideoId + "\\shell\\open\\command", ""), Open(exe), StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Programı fotoğraf ve videolar için aday yapar. Windows varsayılanı programların değiştirmesine izin vermez;
        /// seçimi kullanıcı Varsayılan uygulamalar sayfasında yapar.
        /// </summary>
        public static void AddFiles(string exe)
        {
            const string Caps = "WpMotor\\Capabilities";
            Put(Caps, "ApplicationName", App);
            Put(Caps, "ApplicationDescription", L.T("Fotoğraf ve videoları duvar kağıdı yapar."));
            Put(Caps, "ApplicationIcon", exe + ",0");
            Put("RegisteredApplications", App, Root + "\\" + Caps);
            Type(exe, PhotoId, L.T("Fotoğraf"), Photos);
            Type(exe, VideoId, L.T("Video"), Videos);
            foreach (string e in Photos.Concat(Videos))
                Put(Caps + "\\FileAssociations", e, Photos.Contains(e) ? PhotoId : VideoId);
            Put("Classes\\" + SceneId, "", L.T("WP MOTOR sahnesi"));
            Put("Classes\\" + SceneId + "\\DefaultIcon", "", exe + ",0");
            Put("Classes\\" + SceneId + "\\shell\\open\\command", "", Open(exe));
            Put("Classes\\" + SceneExt, "", SceneId);
            Changed();
        }

        static void Type(string exe, string id, string name, string[] ext)
        {
            Put("Classes\\" + id, "", name);
            Put("Classes\\" + id + "\\DefaultIcon", "", exe + ",0");
            Put("Classes\\" + id + "\\shell\\open\\command", "", Open(exe));
            foreach (string e in ext)
            {
                Put("Classes\\" + e + "\\OpenWithProgids", id, "");
                string menu = "Classes\\SystemFileAssociations\\" + e + "\\shell\\" + Verb;
                Put(menu, "", L.T("Duvar kağıdı yap (WP MOTOR)"));
                Put(menu, "Icon", exe + ",0");
                Put(menu, "MultiSelectModel", "Single");
                Put(menu + "\\command", "", Open(exe));
            }
        }

        public static void RemoveFiles()
        {
            foreach (string e in Photos.Concat(Videos))
            {
                Drop("Classes\\SystemFileAssociations\\" + e + "\\shell\\" + Verb);
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Root + "\\Classes\\" + e + "\\OpenWithProgids", true))
                    if (k != null) k.DeleteValue(Photos.Contains(e) ? PhotoId : VideoId, false);
            }
            Drop("Classes\\" + PhotoId);
            Drop("Classes\\" + VideoId);
            Drop("Classes\\" + SceneId);
            if (Read("Classes\\" + SceneExt, "") == SceneId) Drop("Classes\\" + SceneExt);
            Drop("WpMotor");
            using (RegistryKey k = Key("RegisteredApplications")) k.DeleteValue(App, false);
            Changed();
        }

        /// <summary>Gezgin simgeleri ve menüleri oturum kapanmadan yenilesin.</summary>
        static void Changed() { if (Root == "Software") SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero); }

        // ---- başlangıç ----
        const string Run = "Microsoft\\Windows\\CurrentVersion\\Run";
        static string Hidden(string exe) { return "\"" + exe + "\" --gizli"; }

        public static bool StartsWithWindows(string exe) { return string.Equals(Read(Run, App), Hidden(exe), StringComparison.OrdinalIgnoreCase); }

        public static void StartWithWindows(string exe, bool on)
        {
            using (RegistryKey k = Key(Run))
                if (on) k.SetValue(App, Hidden(exe));
            else k.DeleteValue(App, false);
        }
    }

    /// <summary>
    /// İkinci kez açılan programın çalışana söyledikleri: pencereyi göster, şu dosyayı duvar kağıdı yap ya da kapan.
    /// </summary>
    static class Handoff
    {
        public const string ShowEvent = "WpMotor.Goster", QuitEvent = "WpMotor.Kapat";
        internal static string Box = Path.Combine(Path.GetTempPath(), "wpmotor-ac.txt");

        public static void Leave(string file) { File.WriteAllText(Box, Path.GetFullPath(file)); }

        /// <summary>Bırakılan dosya; yoksa null. Bir kez okunur.</summary>
        public static string Take()
        {
            try
            {
                if (!File.Exists(Box)) return null;
                string f = File.ReadAllText(Box);
                File.Delete(Box);
                return f;
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }
    }
}
