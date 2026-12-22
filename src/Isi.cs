using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace WpMotor
{
    /// <summary>
    /// İşlemci ve ekran kartı sıcaklığı, yönetici izni olmadan. İşlemci için anakartın bildirdiği ısı bölgesi, ekran kartı için
    /// Görev Yöneticisi'nin kullandığı sürücü bilgisi okunur. Bilgisayar bildirmiyorsa değer 0 kalır ve gösterilmez.
    /// </summary>
    static class Heat
    {
        [StructLayout(LayoutKind.Sequential)]
        struct Adapter
        {
            public uint Handle, LuidLow;
            public int LuidHigh;
            public uint Sources;
            public int Precise;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct EnumAdapters
        {
            public uint Count;
            public IntPtr List;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct Query
        {
            public uint Handle;
            public int Type;
            public IntPtr Data;
            public uint Size;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct Perf
        {
            public uint Index;
            public ulong MemoryClock, MaxMemoryClock, MaxMemoryClockOc, MemoryBandwidth, PcieBandwidth;
            public uint Fan, Power, Temperature; // onda bir °C
            public byte PowerState;
        }

        [DllImport("gdi32.dll")] static extern int D3DKMTEnumAdapters2(ref EnumAdapters e);
        [DllImport("gdi32.dll")] static extern int D3DKMTQueryAdapterInfo(ref Query q);
        [DllImport("gdi32.dll")] static extern int D3DKMTCloseAdapter(ref uint handle);
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern int PdhOpenQuery(string s, IntPtr u, out IntPtr q);
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern int PdhAddEnglishCounter(IntPtr q, string path, IntPtr u, out IntPtr c);
        [DllImport("pdh.dll")] static extern int PdhCollectQueryData(IntPtr q);
        [DllImport("pdh.dll", EntryPoint = "PdhGetFormattedCounterArrayW")]
        static extern int PdhArray(IntPtr c, uint fmt, ref int size, out int count, IntPtr buf);

        static List<uint> cards;
        static IntPtr query, zones;

        static float Sane(double c) { return c > 5 && c < 125 ? (float)c : 0; }

        /// <summary>Birden çok kart varsa en sıcağı, yani çalışanı.</summary>
        public static float Gpu()
        {
            if (cards == null) cards = Open();
            float best = 0;
            int size = Marshal.SizeOf(typeof(Perf));
            IntPtr b = Marshal.AllocHGlobal(size);
            try
            {
                foreach (uint h in cards)
                {
                    Marshal.StructureToPtr(new Perf(), b, false);
                    var q = new Query { Handle = h, Type = 62, Data = b, Size = (uint)size }; // KMTQAITYPE_ADAPTERPERFDATA
                    if (D3DKMTQueryAdapterInfo(ref q) != 0) continue;
                    best = Math.Max(best, Sane(((Perf)Marshal.PtrToStructure(b, typeof(Perf))).Temperature / 10.0));
                }
            }
            finally { Marshal.FreeHGlobal(b); }
            return best;
        }

        static List<uint> Open()
        {
            var l = new List<uint>();
            var e = new EnumAdapters();
            try
            {
                if (D3DKMTEnumAdapters2(ref e) != 0 || e.Count == 0) return l;
                int size = Marshal.SizeOf(typeof(Adapter));
                e.List = Marshal.AllocHGlobal(size * (int)e.Count);
                try
                {
                    if (D3DKMTEnumAdapters2(ref e) != 0) return l;
                    for (int i = 0; i < e.Count; i++)
                        l.Add(((Adapter)Marshal.PtrToStructure(new IntPtr(e.List.ToInt64() + i * size), typeof(Adapter))).Handle);
                }
                finally { Marshal.FreeHGlobal(e.List); }
            }
            catch (EntryPointNotFoundException) { } // eski Windows 10
            return l;
        }

        /// <summary>Ekran kartı eklenip çıkarıldıysa liste yeniden kurulur.</summary>
        public static void Forget()
        {
            if (cards == null) return;
            foreach (uint h in cards)
            {
                uint x = h;
                D3DKMTCloseAdapter(ref x);
            }
            cards = null;
        }

        public static float Cpu()
        {
            if (query == IntPtr.Zero)
            {
                if (PdhOpenQuery(null, IntPtr.Zero, out query) != 0) query = new IntPtr(-1);
                else if (PdhAddEnglishCounter(query, @"\Thermal Zone Information(*)\High Precision Temperature", IntPtr.Zero, out zones) != 0)
                    zones = IntPtr.Zero;
            }
            if (zones == IntPtr.Zero || PdhCollectQueryData(query) != 0) return 0;
            int size = 0, n;
            PdhArray(zones, 0x200, ref size, out n, IntPtr.Zero);
            if (size <= 0) return 0;
            IntPtr b = Marshal.AllocHGlobal(size);
            try
            {
                if (PdhArray(zones, 0x200, ref size, out n, b) != 0) return 0;
                float best = 0;
                for (int i = 0; i < n; i++)
                    if (Marshal.ReadInt32(b, i * 24 + 8) == 0)
                        best = Math.Max(best, Sane(BitConverter.Int64BitsToDouble(Marshal.ReadInt64(b, i * 24 + 16)) / 10 - 273.15));
                return best;
            }
            finally { Marshal.FreeHGlobal(b); }
        }
    }
}
