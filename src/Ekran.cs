using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace WpMotor
{
    /// <summary>
    /// Ekranların kalıcı kimliği. Windows'un \\.\DISPLAY1 adları ekran takılıp çıkarılınca yer değiştirir; ayarlar bu yüzden
    /// ekranın aygıt yoluna bağlanır (model + bağlı olduğu çıkış).
    /// </summary>
    static class DisplayIds
    {
        [StructLayout(LayoutKind.Sequential)]
        struct Luid
        {
            public uint Lo;
            public int Hi;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct PathInfo
        {
            public Luid SrcAdapter;
            public uint SrcId, SrcMode, SrcStatus;
            public Luid DstAdapter;
            public uint DstId, DstMode, Tech, Rotation, Scaling, RateNum, RateDen, Scan;
            public int Available;
            public uint DstStatus, Flags;
        }

        [StructLayout(LayoutKind.Sequential, Size = 64)]
        struct ModeInfo { public uint Type; }

        [StructLayout(LayoutKind.Sequential)]
        struct Head
        {
            public uint Type, Size;
            public Luid Adapter;
            public uint Id;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct SourceName
        {
            public Head H;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct TargetName
        {
            public Head H;
            public uint Flags, Tech;
            public ushort Maker, Product;
            public uint Connector;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string Friendly;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Path;
        }

        [DllImport("user32.dll")] static extern int GetDisplayConfigBufferSizes(uint flags, out uint paths, out uint modes);
        [DllImport("user32.dll")] static extern int QueryDisplayConfig(uint flags, ref uint np, [In, Out] PathInfo[] p, ref uint nm,
            [In, Out] ModeInfo[] m, IntPtr topology);
        [DllImport("user32.dll")] static extern int DisplayConfigGetDeviceInfo(ref SourceName s);
        [DllImport("user32.dll")] static extern int DisplayConfigGetDeviceInfo(ref TargetName t);

        /// <summary>\\.\DISPLAYn adından kalıcı kimliğe ve ekranın model adına. Okunamazsa boş döner, eski adlar kullanılır.</summary>
        public static Dictionary<string, KeyValuePair<string, string>> Read()
        {
            var r = new Dictionary<string, KeyValuePair<string, string>>();
            try
            {
                PathInfo[] p;
                uint np, nm;
                int hr;
                int tries = 0;
                do
                {
                    if (GetDisplayConfigBufferSizes(2, out np, out nm) != 0) return r; // QDC_ONLY_ACTIVE_PATHS
                    p = new PathInfo[np];
                    hr = QueryDisplayConfig(2, ref np, p, ref nm, new ModeInfo[nm], IntPtr.Zero);
                } while (hr == 122 && ++tries < 4); // iki çağrı arasında ekran takıldı
                if (hr != 0) return r;
                for (int i = 0; i < np; i++)
                {
                    var s = new SourceName
                    {
                        H = new Head { Type = 1, Size = (uint)Marshal.SizeOf(typeof(SourceName)), Adapter = p[i].SrcAdapter, Id = p[i].SrcId }
                    };
                    var t = new TargetName
                    {
                        H = new Head { Type = 2, Size = (uint)Marshal.SizeOf(typeof(TargetName)), Adapter = p[i].DstAdapter, Id = p[i].DstId }
                    };
                    if (DisplayConfigGetDeviceInfo(ref s) != 0 || DisplayConfigGetDeviceInfo(ref t) != 0) continue;
                    string id = Short(t.Path);
                    if (id != "" && !r.ContainsKey(s.Name))
                        r[s.Name] = new KeyValuePair<string, string>(id, t.Friendly ?? ""); // yansıtılan ekranda ilki
                }
            }
            catch (Exception e) { Log.Write("ekran kimliği", e); }
            return r;
        }

        /// <summary>\\?\DISPLAY#GSM5B09#5&amp;1a2b&amp;0&amp;UID4353#{...} yolundan yalnızca ayırt edici orta kısım.</summary>
        internal static string Short(string path)
        {
            string[] w = (path ?? "").Split('#');
            return w.Length < 3 ? "" : w[1] + "#" + w[2];
        }
    }
}
