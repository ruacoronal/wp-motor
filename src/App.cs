using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;

[assembly: AssemblyTitle("WP MOTOR")]
[assembly: AssemblyProduct("WP MOTOR")]
[assembly: AssemblyVersion("1.4.0.0")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8", FrameworkDisplayName = ".NET Framework 4.8")]

namespace WpMotor
{
    static class App
    {
        [STAThread]
        static int Main(string[] a)
        {
            if (a.Length >= 3 && a[0] == "--shot") return Ornek.Shot(a);
            if (a.Length == 3 && a[0] == "--dene") return Trial.Child(a[1], a[2]);
            if (a.Length >= 1 && a[0] == "--olc")
                return Ui.Measure(a.Length > 1 ? double.Parse(a[1], CultureInfo.InvariantCulture) : 6);
            AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e)
            {
                Log.Write("beklenmeyen hata", e.ExceptionObject as Exception ?? new Exception(e.ExceptionObject + ""));
            };
            string file = a.FirstOrDefault(delegate(string x) { return !x.StartsWith("--"); }); // "Birlikte aç" ya da sağ tık
            bool first;
            int code;
            using (var mtx = new Mutex(true, "WpMotor.TekOrnek", out first))
                using (var ev = new EventWaitHandle(false, EventResetMode.AutoReset, Handoff.ShowEvent))
                {
                    if (!first)
                    {
                        if (file != null) Handoff.Leave(file);
                        ev.Set();
                        return 0;
                    }
                    code = Ui.Run(ev, a.Contains("--gizli") || file != null, file, a.Contains("--guvenli"), a.Contains("--durakli"));
                }
            // Tek örnek kilidi bırakıldıktan sonra; yoksa yeni süreç kendini ikinci örnek sanıp kapanır.
            if (Ui.Again != null)
                using (Process.Start(new ProcessStartInfo(Assembly.GetExecutingAssembly().Location, Ui.Again) { UseShellExecute = false })) { }
            return code;
        }
    }
}
