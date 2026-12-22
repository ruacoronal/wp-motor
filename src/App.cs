using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;

[assembly: AssemblyTitle("WP MOTOR")]
[assembly: AssemblyProduct("WP MOTOR")]
[assembly: AssemblyVersion("1.1.0.0")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8", FrameworkDisplayName = ".NET Framework 4.8")]

namespace WpMotor
{
    static class App
    {
        [STAThread]
        static int Main(string[] a)
        {
            if (a.Length >= 3 && a[0] == "--shot") return Ornek.Shot(a);
            if (a.Length >= 1 && a[0] == "--olc")
                return Ui.Measure(a.Length > 1 ? double.Parse(a[1], CultureInfo.InvariantCulture) : 6);
            string file = a.FirstOrDefault(delegate(string x) { return !x.StartsWith("--"); }); // "Birlikte aç" ya da sağ tık
            bool first;
            using (var mtx = new Mutex(true, "WpMotor.TekOrnek", out first))
                using (var ev = new EventWaitHandle(false, EventResetMode.AutoReset, Handoff.ShowEvent))
                {
                    if (!first)
                    {
                        if (file != null) Handoff.Leave(file);
                        ev.Set();
                        return 0;
                    }
                    return Ui.Run(ev, a.Contains("--gizli") || file != null, file);
                }
        }
    }
}
