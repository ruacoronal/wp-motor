using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace WpMotor
{
    /// <summary>İş parçacıklarına ad verir; Görev Yöneticisi, hata ayıklayıcılar ve --olc bu adları gösterir.</summary>
    static class ThreadName
    {
        [DllImport("kernel32.dll")] static extern IntPtr GetCurrentThread();
        [DllImport("kernel32.dll")] static extern IntPtr OpenThread(uint access, bool inherit, int id);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr p);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int SetThreadDescription(IntPtr thread, string name);
        [DllImport("kernel32.dll")] static extern int GetThreadDescription(IntPtr thread, out IntPtr name);

        public static void Set(string name)
        {
            try { SetThreadDescription(GetCurrentThread(), name); }
            catch (EntryPointNotFoundException) { } // Windows 10 1607 öncesi
        }

        public static string Get(int id)
        {
            IntPtr h = OpenThread(0x0800, false, id);
            if (h == IntPtr.Zero) return "";
            try
            {
                IntPtr s;
                if (GetThreadDescription(h, out s) < 0) return "";
                string r = Marshal.PtrToStringUni(s);
                LocalFree(s);
                return r;
            }
            catch (EntryPointNotFoundException) { return ""; }
            finally { CloseHandle(h); }
        }
    }

    /// <summary>--olc: gerçek çizim yolunu görünmez yüzeylerde çalıştırıp her durumun yükünü yazar.</summary>
    partial class Ui
    {
        public static int Measure(double seconds)
        {
            var u = new Ui { app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown } };
            u.set = Settings.Load();
            L.Init(u.set.Lang);
            u.set.ReadOnly = true;
            u.eng = new Engine(u.set) { Bench = true };
            u.Shell();
            u.tray.Visible = false;
            u.StartAll();

            Wait(4);
            Sample(u, "Pencere kapalı", seconds);
            Action open = delegate
            {
                u.Build();
                u.w.ShowActivated = false;
                u.w.ShowInTaskbar = false;
                u.w.WindowState = WindowState.Normal;
                u.w.WindowStartupLocation = WindowStartupLocation.Manual;
                u.w.Left = -9000;
                u.w.Top = 0;
                u.w.Show();
            };
            open();
            Wait(5);
            Sample(u, "Galeri", seconds);
            u.F<RadioButton>("SekWidget").IsChecked = true;
            Wait(3);
            Sample(u, "Widget'lar", seconds);
            u.F<RadioButton>("SekAyar").IsChecked = true;
            Wait(2);
            Sample(u, "Ayarlar", seconds);
            u.w.Close();
            Wait(5);
            Sample(u, "Pencere yeniden kapalı", seconds);
            for (int i = 1; i <= 10; i++) // düz kalmalı; artıyorsa pencereden bir şey kalıyordur
                {
                    open();
                    Wait(4);
                    u.F<RadioButton>("SekWidget").IsChecked = true;
                    Wait(1);
                    u.AyarSec("genel");
                    u.F<RadioButton>("SekAyar").IsChecked = true;
                    Wait(1);
                    u.w.Close();
                    Wait(5);
                    Sample(u, i + ". açıp kapatma", 1);
                }
            u.quitting = true;
            u.eng.Stop();
            u.app.Shutdown();
            return u.eng.Fatal == null ? 0 : 1;
        }

        static void Wait(double seconds)
        {
            var frame = new DispatcherFrame();
            var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(seconds) };
            t.Tick += delegate
            {
                t.Stop();
                frame.Continue = false;
            };
            t.Start();
            Dispatcher.PushFrame(frame);
        }

        static Dictionary<int, double> ThreadTimes(Process p)
        {
            var d = new Dictionary<int, double>();
            foreach (ProcessThread t in p.Threads)
            {
                try { d[t.Id] = t.TotalProcessorTime.TotalMilliseconds; }
                catch (Exception) { } // sayım sırasında biten iş parçacığı
            }
            return d;
        }

        static void Sample(Ui u, string name, double seconds)
        {
            Process p = Process.GetCurrentProcess();
            Dictionary<int, double> before = ThreadTimes(p);
            double cpu = p.TotalProcessorTime.TotalMilliseconds;
            int gc = GC.CollectionCount(0);
            Stopwatch sw = Stopwatch.StartNew();
            Wait(seconds);
            p.Refresh();
            double ms = sw.Elapsed.TotalMilliseconds;
            string threads = string.Join(", ", ThreadTimes(p) .Select(delegate(KeyValuePair<int, double> t)
            {
                double b;
                before.TryGetValue(t.Key, out b);
                return new KeyValuePair<string, double>(ThreadName.Get(t.Key), (t.Value - b) / ms * 100);
            }) .Where(delegate(KeyValuePair<string, double> t) { return t.Value >= .5; }) .OrderByDescending(delegate(KeyValuePair<string, double> t)
            {
                return t.Value;
            }) .Select(delegate(KeyValuePair<string, double> t)
            {
                return (t.Key == "" ? "?" : t.Key) + " " + t.Value.ToString("0.0", CultureInfo.InvariantCulture);
            }).ToArray());
            string screens = string.Join(" + ", u.eng.Stats.Select(delegate(ScreenStat s)
            {
                return Math.Round(s.Fps).ToString(CultureInfo.InvariantCulture);
            }).ToArray());
            Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                "{0,-24} islemci %{1,5:0.0} (tek cekirdek)  ozel {2,4:0} MB  calisma {3,4:0} MB  yonetilen {4,3:0} MB  GC {5}/sn  kare {6}  [{7}]",
                name, (p.TotalProcessorTime.TotalMilliseconds - cpu) / ms * 100, p.PrivateMemorySize64 / 1048576.0, p.WorkingSet64 / 1048576.0,
                GC.GetTotalMemory(false) / 1048576.0, Math.Round((GC.CollectionCount(0) - gc) / seconds, 1), screens, threads));
            Console.Out.Flush();
        }
    }
}
