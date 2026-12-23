using System;
using System.IO;
using System.Text;

namespace WpMotor
{
    /// <summary>Hata günlüğü: program klasöründeki hata.txt. Boyutu sınırlıdır ve hiçbir zaman hata fırlatmaz.</summary>
    public static class Log
    {
        public const int Limit = 256 * 1024;
        static readonly object gate = new object();
        static string last;
        static int again;

        public static string File_ { get { return Path.Combine(Settings.Root, "hata.txt"); } }

        /// <summary>Aynı hata üst üste gelirse yalnızca 1., 10., 100. ... tekrarı yazılır.</summary>
        public static void Write(string where, Exception e)
        {
            string text = where + ": " + e;
            lock (gate)
            {
                again = text == last ? again + 1 : 1;
                last = text;
                if (!Power(again)) return;
                try
                {
                    var f = new FileInfo(File_);
                    if (f.Exists && f.Length > Limit)
                    {
                        string old = Path.Combine(Settings.Root, "hata.eski.txt");
                        File.Delete(old);
                        File.Move(File_, old);
                    }
                    File.AppendAllText(File_, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + text
                        + (again > 1 ? "\r\n(" + again + " kez)" : "") + "\r\n", Encoding.UTF8);
                }
                catch (Exception) { } // günlük yazılamıyorsa program yine de sürer
            }
        }

        static bool Power(int n)
        {
            while (n % 10 == 0) n /= 10;
            return n == 1;
        }
    }

    /// <summary>
    /// İlk kare çizilmeden önce bırakılan işaret. Program art arda iki kez ilk kareye varamadan kapanırsa
    /// (ör. ekran kartı sürücüsü süreci düşürürse) sonraki açılış güvenli modda olur.
    /// </summary>
    public static class StartGuard
    {
        public const int Tries = 2;
        static string File_ { get { return Path.Combine(Settings.Root, "veri", "acilis.txt"); } }
        static string Again { get { return Path.Combine(Settings.Root, "veri", "yeniden.txt"); } }

        /// <summary>İşareti koyar; bu açılış güvenli modda olmalıysa true döner.</summary>
        public static bool Enter()
        {
            int n = 0;
            try
            {
                if (File.Exists(File_)) int.TryParse(File.ReadAllText(File_).Trim(), out n);
                Directory.CreateDirectory(Path.GetDirectoryName(File_));
                // Güvenli açılıştan sonra bir kez olağan açılış denenir; o da başaramazsa yine güvenli moda geçilir.
                File.WriteAllText(File_, (n >= Tries ? Tries - 1 : Math.Max(0, n) + 1).ToString());
            }
            catch (Exception e) { Log.Write("açılış işareti", e); }
            return n >= Tries;
        }

        /// <summary>Çizim art arda çöktü: kullanıcı yeniden denemeden sonraki açılış da güvenli modda olur.</summary>
        public static void Blame()
        {
            try { File.WriteAllText(File_, Tries.ToString()); }
            catch (Exception e) { Log.Write("açılış işareti", e); }
        }

        /// <summary>
        /// Program kendini yeniden başlatabilir mi? Bir saat içinde ikinci kez başlatmaz. Yeni süreç eskisinin sayaçlarını bilmediği için
        /// zaman dosyada durur; yazılamıyorsa sınır da konamaz, o yüzden başlatılmaz.
        /// </summary>
        public static bool MayRelaunch(DateTime now)
        {
            long at;
            try
            {
                return !File.Exists(Again) || !long.TryParse(File.ReadAllText(Again).Trim(), out at)
                    || Math.Abs((double)now.Ticks - at) >= TimeSpan.FromHours(1).Ticks;
            }
            catch (Exception e)
            {
                Log.Write("yeniden başlatma", e);
                return false;
            }
        }

        public static bool Relaunching(DateTime now)
        {
            try
            {
                File.WriteAllText(Again, now.Ticks.ToString());
                return true;
            }
            catch (Exception e)
            {
                Log.Write("yeniden başlatma", e);
                return false;
            }
        }

        /// <summary>Çizim yürüyor ya da program düzgün kapandı.</summary>
        public static void Passed()
        {
            try { File.Delete(File_); }
            catch (Exception e) { Log.Write("açılış işareti", e); }
        }
    }
}
