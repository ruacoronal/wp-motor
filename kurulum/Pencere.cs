using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media.Imaging;
using WF = System.Windows.Forms;

namespace WpMotor
{
    /// <summary>
    /// Kurulum programı. Seçenekler: --sessiz (pencere açmaz), --hedef KLASÖR, --kaldir. Çıkış kodu 0 ise iş tamamdır.
    /// </summary>
    static class Setup
    {
        static string Self { get { return Assembly.GetExecutingAssembly().Location; } }
        static string Version { get { return Assembly.GetExecutingAssembly().GetName().Version.ToString(3); } }

        static string Resource(string name)
        {
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
                using (var r = new StreamReader(s)) return r.ReadToEnd();
        }

        [STAThread]
        static int Main(string[] a)
        {
            L.Init("");
            bool quiet = a.Contains("--sessiz"), remove = a.Contains("--kaldir");
            int i = Array.IndexOf(a, "--hedef");
            string target = i >= 0 && i + 1 < a.Length ? a[i + 1] : null;
            if (remove && target == null) return Relaunch(quiet);

            var o = new Installer.Options { Folder = target ?? Installer.Installed ?? Installer.Default };
            if (Installer.Installed != null)
            {
                string exe = Path.Combine(Installer.Installed, Installer.Exe);
                o.WithWindows = Registration.StartsWithWindows(exe);
                o.Files = Registration.HasFiles(exe);
                o.OnDesktop = File.Exists(Path.Combine(Installer.Desktop, "WP MOTOR.lnk"));
            }
            try
            {
                if (!quiet)
                    new Application { ShutdownMode = ShutdownMode.OnMainWindowClose }.Run(new SetupWindow(o, remove).W);
                else if (remove) Installer.Uninstall(o.Folder, false);
                else Install(o, delegate { });
                return 0;
            }
            catch (Installer.Trouble e)
            {
                Console.Error.WriteLine(e.Message);
                return 1;
            }
            finally { if (remove) DeleteSelf(); }
        }

        public static void Install(Installer.Options o, Action<double> progress)
        {
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("paket.zip"))
                Installer.Install(o, s, Self, Version, progress);
        }

        /// <summary>Kaldırıcı kendi klasörünü silebilsin diye geçici klasördeki kopyasından çalışır.</summary>
        static int Relaunch(bool quiet)
        {
            string copy = Path.Combine(Path.GetTempPath(), "WP-MOTOR-Kaldir-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".exe");
            File.Copy(Self, copy);
            using (Process p = Process.Start(new ProcessStartInfo(copy,
                "--kaldir --hedef \"" + Path.GetDirectoryName(Self) + "\"" + (quiet ? " --sessiz" : "")) { UseShellExecute = false }))
                return p == null ? 1 : 0;
        }

        static void DeleteSelf()
        {
            if (!Path.GetFileName(Self).StartsWith("WP-MOTOR-Kaldir-")) return;
            Process.Start(new ProcessStartInfo("cmd.exe", "/c ping -n 3 127.0.0.1 >nul & del \"" + Self + "\"") { UseShellExecute = false,
                CreateNoWindow = true, WorkingDirectory = Path.GetTempPath() });
        }

        /// <summary>Uygulama penceresinin stilleriyle kurulur; ikisi hep aynı görünür.</summary>
        internal static Window Parse()
        {
            string app = Resource("pencere.xaml"), x = Resource("kurulum.xaml");
            const string Open = "<Window.Resources>", Close = "</Window.Resources>";
            int i = app.IndexOf(Open), j = app.IndexOf(Close);
            return (Window)XamlReader.Parse(Theme.Xaml(L.Xaml(x.Replace("<!--STILLER-->", app.Substring(i, j + Close.Length - i)))));
        }
    }

    class SetupWindow
    {
        public readonly Window W;
        readonly Installer.Options o;
        readonly bool remove;
        bool busy, done;

        T F<T>(string n) where T : class { return (T)W.FindName(n); }

        public SetupWindow(Installer.Options options, bool uninstall)
        {
            o = options;
            remove = uninstall;
            Theme.Init("");
            W = Setup.Parse();
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("wpmotor.ico"))
            {
                BitmapDecoder d = BitmapDecoder.Create(s, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                F<Image>("Logo").Source = d.Frames.First(delegate(BitmapFrame f) { return f.PixelWidth == 256; });
                W.Icon = d.Frames.First(delegate(BitmapFrame f) { return f.PixelWidth == 48; });
            }
            Version v = Assembly.GetExecutingAssembly().GetName().Version;
            F<TextBlock>("Surum").Text = L.F("Sürüm {0}", v.ToString(3));
            F<Button>("Kapat").Click += delegate { W.Close(); };
            F<Button>("Degistir").Click += delegate { Browse(); };
            F<Button>("Ana").Click += delegate { Main_(); };
            F<Button>("Ikinci").Click += delegate { Links_("ms-settings:defaultapps?registeredAppUser=WP%20MOTOR"); };
            W.Closing += delegate(object s, System.ComponentModel.CancelEventArgs e) { e.Cancel = busy; };
            F<CheckBox>("Masa").IsChecked = o.OnDesktop;
            F<CheckBox>("Baslat").IsChecked = o.WithWindows;
            F<CheckBox>("Dosya").IsChecked = o.Files;
            F<TextBlock>("Klasor").Text = o.Folder;
            bool update = !remove && Installer.Installed != null;
            F<StackPanel>("Secenek").Visibility = remove ? Visibility.Collapsed : Visibility.Visible;
            F<StackPanel>("Silme").Visibility = remove ? Visibility.Visible : Visibility.Collapsed;
            F<TextBlock>("Mesaj").Text = remove ? L.T("WP MOTOR bu bilgisayardan kaldırılacak.") : update
                ? L.T("WP MOTOR kurulu. Ayarların ve sahnelerin yerinde kalır.") : L.T("Canlı duvar kağıtları ve masaüstü widget'ları");
            F<Button>("Ana").Content = remove ? L.T("Kaldır") : update ? L.T("Güncelle") : L.T("Kur");
        }

        static void Links_(string uri) { Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true }); }

        void Browse()
        {
            using (var d = new WF.FolderBrowserDialog { SelectedPath = o.Folder, Description = L.T("WP MOTOR nereye kurulsun?") })
                if (d.ShowDialog() == WF.DialogResult.OK)
                    F<TextBlock>("Klasor").Text = o.Folder = Installer.Own(d.SelectedPath);
        }

        void Main_()
        {
            if (busy) return;
            if (done)
            {
                if (!remove) Links_(Path.Combine(o.Folder, Installer.Exe)); // zaten çalışıyorsa yalnızca penceresi açılır
                W.Close();
                return;
            }
            o.OnDesktop = F<CheckBox>("Masa").IsChecked == true;
            o.WithWindows = F<CheckBox>("Baslat").IsChecked == true;
            o.Files = F<CheckBox>("Dosya").IsChecked == true;
            bool settings = F<CheckBox>("Ayar").IsChecked == true;
            busy = true;
            F<Button>("Ana").IsEnabled = false;
            F<TextBlock>("Hata").Visibility = Visibility.Collapsed;
            F<TextBlock>("Mesaj").Text = remove ? L.T("Kaldırılıyor…") : L.T("Kuruluyor…");
            var task = new Task(delegate
            {
                if (remove) Installer.Uninstall(o.Folder, settings);
                else Setup.Install(o, delegate { });
            });
            task.ContinueWith(delegate(Task t) { Finished(t.Exception == null ? null : t.Exception.GetBaseException()); },
                TaskScheduler.FromCurrentSynchronizationContext());
            task.Start();
        }

        internal void Finished(Exception e)
        {
            busy = false;
            F<Button>("Ana").IsEnabled = true;
            if (e != null)
            {
                F<TextBlock>("Mesaj").Text = remove ? L.T("Kaldırma tamamlanamadı.") : L.T("Kurulum tamamlanamadı.");
                F<TextBlock>("Hata").Text = e.Message;
                F<TextBlock>("Hata").Visibility = Visibility.Visible;
                F<Button>("Ana").Content = L.T("Yeniden dene");
                return;
            }
            done = true;
            F<StackPanel>("Secenek").Visibility = Visibility.Collapsed;
            F<StackPanel>("Silme").Visibility = Visibility.Collapsed;
            F<TextBlock>("Mesaj").Text = remove ? L.T("WP MOTOR kaldırıldı.")
                : L.T("WP MOTOR kuruldu. Pencereyi saatin yanındaki simgeden açabilirsin.");
            F<Button>("Ana").Content = remove ? L.T("Kapat") : L.T("WP MOTOR'u aç");
            F<Button>("Ikinci").Visibility = !remove && o.Files ? Visibility.Visible : Visibility.Collapsed;
        }
    }
}
