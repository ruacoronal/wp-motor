using System;
using System.Collections.Generic;
using System.Linq;
using System.Management;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32;
using Windows.Devices.Radios;
using Windows.Foundation;

namespace WpMotor
{
    /// <summary>Windows kontrolleri widget'ının verisi ve komutları: ses, parlaklık, Wi-Fi, Bluetooth, tema. Yalnızca widget varken çalışır.</summary>
    public static class Controls
    {
        public class Info
        {
            /// <summary>0-1; aygıt yoksa -1.</summary>
            public float Volume = -1, Light = -1;
            public bool Muted, Dark;
            /// <summary>1 açık, 0 kapalı, -1 aygıt yok.</summary>
            public int Wifi = -1, Bluetooth = -1;

            public bool Same(Info o)
            {
                return o != null && Math.Abs(Volume - o.Volume) < .004f && Math.Abs(Light - o.Light) < .004f && Muted == o.Muted && Dark == o.Dark
                    && Wifi == o.Wifi && Bluetooth == o.Bluetooth;
            }
        }

        public static volatile Info Now = new Info();
        public static int Version;
        static readonly AutoResetEvent wake = new AutoResetEvent(false);
        static readonly Queue<string> commands = new Queue<string>();
        static readonly object gate = new object();
        static float wantVolume = -1, wantLight = -1;

        public static void Start(Settings s)
        {
            var t = new Thread(delegate() { Loop(s); }) { IsBackground = true, Priority = ThreadPriority.BelowNormal };
            t.SetApartmentState(ApartmentState.MTA);
            t.Start();
        }

        public static void Kick() { wake.Set(); }
        /// <summary>Sürgü hareketi: ses ya da isik. Hızlı sürüklemede yalnızca son değer uygulanır.</summary>
        public static void Slide(string what, float v)
        {
            v = Math.Max(0, Math.Min(1, v));
            lock (gate)
                if (what == "ses") wantVolume = v;
            else wantLight = v;
            Info o = Now;
            Now = new Info
            {
                Volume = what == "ses" ? v : o.Volume, Light = what == "ses" ? o.Light : v, Muted = what != "ses" && o.Muted, Dark = o.Dark,
                Wifi = o.Wifi, Bluetooth = o.Bluetooth
            };
            Version++;
            wake.Set();
        }

        /// <summary>sessiz, wifi, bluetooth, tema, kilit</summary>
        public static void Command(string c)
        {
            lock (gate) commands.Enqueue(c);
            wake.Set();
        }

        static void Loop(Settings s)
        {
            ThreadName.Set("kontrol");
            int n = 0;
            while (true)
            {
                if (Widgets.Uses(s, "kontrol"))
                {
                    bool acted = Apply();
                    if (acted || n++ % 2 == 0) Read(acted || n % 10 == 1); // radyo ve parlaklık daha seyrek sorulur
                    wake.WaitOne(1000);
                }
                else
                {
                    n = 0;
                    wake.WaitOne(3000);
                }
            }
        }

        static bool Apply()
        {
            float v, l;
            string[] cs;
            lock (gate)
            {
                v = wantVolume;
                l = wantLight;
                wantVolume = wantLight = -1;
                cs = commands.ToArray();
                commands.Clear();
            }
            if (v >= 0)
                Try(delegate
                {
                    IVolume e = Endpoint();
                    Guid g = Guid.Empty;
                    e.SetMasterVolumeLevelScalar(v, ref g);
                    e.SetMute(false, ref g);
                });
            if (l >= 0) Try(delegate { SetLight(l); });
            foreach (string c in cs)
            {
                string cmd = c;
                Try(delegate
                {
                    Guid g = Guid.Empty;
                    if (cmd == "sessiz") Endpoint().SetMute(!Now.Muted, ref g);
                    else if (cmd == "wifi") Toggle(RadioKind.WiFi, "ms-settings:network-wifi");
                    else if (cmd == "bluetooth") Toggle(RadioKind.Bluetooth, "ms-settings:bluetooth");
                    else if (cmd == "tema") SetDark(!Now.Dark);
                    else if (cmd == "kilit") LockWorkStation();
                });
            }
            return v >= 0 || l >= 0 || cs.Length > 0;
        }

        static void Try(Action a)
        {
            try { a(); }
            catch (Exception) { }
        } // aygıt o anda çıkarılmış olabilir; sonraki okuma gerçeği gösterir

        static void Read(bool slow)
        {
            Info o = Now;
            var i = new Info { Light = o.Light, Wifi = o.Wifi, Bluetooth = o.Bluetooth };
            Try(delegate
            {
                IVolume e = Endpoint();
                e.GetMasterVolumeLevelScalar(out i.Volume);
                e.GetMute(out i.Muted);
            });
            i.Dark = ReadDark();
            if (slow)
            {
                i.Light = -1;
                Try(delegate { i.Light = GetLight(); });
                i.Wifi = i.Bluetooth = -1;
                Try(delegate { ReadRadios(i); });
            }
            lock (gate)
                if (wantVolume >= 0 || wantLight >= 0) return; // sürükleme sürüyor, eski değer geri yazılmasın
            if (i.Same(o)) return;
            Now = i;
            Version++;
        }

        // ---- ses ----
        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IEnumerator
        {
            [PreserveSig] int EnumAudioEndpoints(int flow, int mask, out IntPtr c);
            void GetDefaultAudioEndpoint(int flow, int role, out IDevice d);
        }

        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IDevice { void Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
        [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IVolume
        {
            [PreserveSig] int RegisterControlChangeNotify(IntPtr n);
            [PreserveSig] int UnregisterControlChangeNotify(IntPtr n);
            [PreserveSig] int GetChannelCount(out uint n);
            void SetMasterVolumeLevel(float db, ref Guid ctx);
            void SetMasterVolumeLevelScalar(float v, ref Guid ctx);
            void GetMasterVolumeLevel(out float db);
            void GetMasterVolumeLevelScalar(out float v);
            [PreserveSig] int SetChannelVolumeLevel(uint c, float db, ref Guid ctx);
            [PreserveSig] int SetChannelVolumeLevelScalar(uint c, float v, ref Guid ctx);
            [PreserveSig] int GetChannelVolumeLevel(uint c, out float db);
            [PreserveSig] int GetChannelVolumeLevelScalar(uint c, out float v);
            [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool on, ref Guid ctx); // değişmezse S_FALSE döner
            void GetMute([MarshalAs(UnmanagedType.Bool)] out bool on);
        }

        static IVolume Endpoint()
        {
            IDevice d;
            ((IEnumerator)Com.Create(Com.AudioDevices)).GetDefaultAudioEndpoint(0, 1, out d); // çalma aygıtı, çoklu ortam
            Guid id = typeof(IVolume).GUID;
            object o;
            d.Activate(ref id, 23, IntPtr.Zero, out o);
            return (IVolume)o;
        }

        // ---- parlaklık (dizüstü ekranı) ----
        static float GetLight()
        {
            using (var q = new ManagementObjectSearcher(@"root\wmi", "SELECT CurrentBrightness FROM WmiMonitorBrightness WHERE Active=TRUE"))
                using (ManagementObjectCollection r = q.Get())
                    foreach (ManagementBaseObject m in r)
                        using (m) return Convert.ToInt32(m["CurrentBrightness"]) / 100f;
            return -1;
        }

        static void SetLight(float v)
        {
            using (var q = new ManagementObjectSearcher(@"root\wmi", "SELECT * FROM WmiMonitorBrightnessMethods WHERE Active=TRUE"))
                using (ManagementObjectCollection r = q.Get())
                    foreach (ManagementBaseObject b in r)
                        using (var m = (ManagementObject)b)
                            m.InvokeMethod("WmiSetBrightness", new object[] { (uint)0, (byte)Math.Round(v * 100) });
        }

        // ---- Wi-Fi, Bluetooth ----
        static T Get<T>(IAsyncOperation<T> o)
        {
            for (int n = 0; o.Status == AsyncStatus.Started && n < 500; n++) Thread.Sleep(10);
            if (o.Status != AsyncStatus.Completed) throw new TimeoutException();
            return o.GetResults();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void ReadRadios(Info i)
        {
            foreach (Radio r in Get(Radio.GetRadiosAsync()))
            {
                int on = r.State == RadioState.On ? 1 : 0;
                if (r.Kind == RadioKind.WiFi) i.Wifi = Math.Max(i.Wifi, on);
                else if (r.Kind == RadioKind.Bluetooth) i.Bluetooth = Math.Max(i.Bluetooth, on);
            }
        }

        /// <summary>Windows izin vermezse ilgili ayar sayfası açılır.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Toggle(RadioKind kind, string page)
        {
            bool ok = false;
            try
            {
                if (Get(Radio.RequestAccessAsync()) == RadioAccessStatus.Allowed)
                    foreach (Radio r in Get(Radio.GetRadiosAsync()).Where(delegate(Radio q) { return q.Kind == kind; }))
                        ok |= Get(r.SetStateAsync(r.State == RadioState.On ? RadioState.Off : RadioState.On)) == RadioAccessStatus.Allowed;
            }
            catch (Exception) { }
            if (!ok) System.Diagnostics.Process.Start(page);
        }

        // ---- tema, kilit ----
        const string ThemeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
        [DllImport("user32.dll")] static extern bool LockWorkStation();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, string l, uint flags,
            uint ms, out IntPtr res);
        static bool ReadDark()
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(ThemeKey))
            {
                object v = k == null ? null : k.GetValue("AppsUseLightTheme");
                return v is int && (int)v == 0;
            }
        }

        static void SetDark(bool on)
        {
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(ThemeKey))
            {
                k.SetValue("AppsUseLightTheme", on ? 0 : 1, RegistryValueKind.DWord);
                k.SetValue("SystemUsesLightTheme", on ? 0 : 1, RegistryValueKind.DWord);
            }
            IntPtr r;
            SendMessageTimeout(new IntPtr(0xFFFF), 0x1A, IntPtr.Zero, "ImmersiveColorSet", 2, 300, out r); // WM_SETTINGCHANGE
        }

        public static void Fake()
        {
            Now = new Info { Volume = .62f, Light = .8f, Dark = true, Wifi = 1, Bluetooth = 0 };
            Version++;
        }
    }
}
