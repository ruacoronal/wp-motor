using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace WpMotor
{
    /// <summary>
    /// Bilgisayarın ve bağlı bluetooth aygıtlarının pili. Düzeyi Windows zaten bilir ve aygıt ağacına yazar; buradan yalnızca okunur,
    /// aygıtla konuşulmaz.
    /// </summary>
    public static class Batteries
    {
        public class Cell
        {
            public string Name;
            public int Level;
            public bool Charging, Pc;
        }

        public static volatile List<Cell> Now = new List<Cell>();
        public static int Version;

        [StructLayout(LayoutKind.Sequential)] struct Prop
        {
            public Guid Set;
            public uint Id;
            public Prop(string set, uint id)
            {
                Set = new Guid(set);
                Id = id;
            }
        }

        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
        static extern int CM_Get_Device_ID_List_SizeW(out int length, string filter, uint flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
        static extern int CM_Get_Device_ID_ListW(string filter, [Out] char[] list, int length, uint flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Locate_DevNodeW(out uint node, string id, uint flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
        static extern int CM_Get_DevNode_PropertyW(uint node, ref Prop key, out uint type, byte[] data, ref int size, uint flags);

        static Prop level = new Prop("104EA319-6EE2-4701-BD47-8DDBF425BBE5", 2), name = new Prop("B725F130-47EF-101A-A5F2-02608C9EEBAC", 10),
            container = new Prop("8C7ED206-3F8A-4827-B3AB-AE9E1FAEFC6C", 2), connected = new Prop("83DA6326-97A6-4088-9453-A1923F573B29", 15);

        static byte[] Get(uint node, Prop key)
        {
            uint type;
            int size = 0;
            CM_Get_DevNode_PropertyW(node, ref key, out type, null, ref size, 0);
            if (size <= 0 || size > 4096) return null;
            var b = new byte[size];
            return CM_Get_DevNode_PropertyW(node, ref key, out type, b, ref size, 0) == 0 ? b : null;
        }

        class Found
        {
            public string Name;
            public int Level = -1;
            public bool On;
        }

        static int looked = Environment.TickCount - 60000;
        /// <summary>Yarım dakikada bir yeter; widget yeni eklendiyse hemen.</summary>
        internal static void Look()
        {
            int t = Environment.TickCount;
            if (unchecked(t - looked) < 30000) return;
            looked = t;
            var l = new List<Cell>();
            Win.POWERSTATUS p;
            if (Win.GetSystemPowerStatus(out p) && (p.Flag & 128) == 0 && p.Percent <= 100)
                l.Add(new Cell { Name = L.T("Bu bilgisayar"), Level = p.Percent, Charging = p.AC == 1, Pc = true });
            l.AddRange(Bluetooth());
            Set(l);
        }

        static void Set(List<Cell> l)
        {
            if (l.Count == Now.Count && l.Zip(Now, delegate(Cell a, Cell b)
            {
                return a.Name == b.Name && a.Level == b.Level && a.Charging == b.Charging;
            }).All(delegate(bool same) { return same; })) return;
            Now = l;
            Version++;
        }

        static IEnumerable<Cell> Bluetooth()
        {
            // Pil düzeyi aygıtın alt düğümlerinden birinde, adı ve bağlantısı ana düğümdedir; aynı kapsayıcı numarası onları birleştirir.
            var all = new Dictionary<Guid, Found>();
            foreach (string bus in new[] { "BTHENUM", "BTHLE", "BTHLEDEVICE" })
            {
                int n;
                if (CM_Get_Device_ID_List_SizeW(out n, bus, 0x101) != 0 || n < 2) continue; // adlandırıcıya göre, takılı olanlar
                var list = new char[n];
                if (CM_Get_Device_ID_ListW(bus, list, n, 0x101) != 0) continue;
                foreach (string id in new string(list).Split(new[] { '\0' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    uint node;
                    if (CM_Locate_DevNodeW(out node, id, 0) != 0) continue;
                    byte[] box = Get(node, container);
                    if (box == null || box.Length != 16) continue;
                    Found f;
                    if (!all.TryGetValue(new Guid(box), out f)) all[new Guid(box)] = f = new Found();
                    byte[] v = Get(node, level), on = Get(node, connected);
                    if (v != null && v[0] <= 100) f.Level = Math.Max(f.Level, v[0]);
                    if (on != null && on[0] != 0) f.On = true;
                    if (id.IndexOf(@"\DEV_", StringComparison.OrdinalIgnoreCase) < 0) continue;
                    byte[] s = Get(node, name);
                    if (s != null) f.Name = Encoding.Unicode.GetString(s).TrimEnd('\0');
                }
            }
            return all.Values.Where(delegate(Found f) { return f.On && f.Level >= 0 && !string.IsNullOrEmpty(f.Name); }).OrderBy( delegate(Found f)
            {
                return f.Name;
            }).Select(delegate(Found f) { return new Cell { Name = f.Name, Level = f.Level }; });
        }

        internal static void Fake()
        {
            Set(new List<Cell> { new Cell { Name = L.T("Bu bilgisayar"), Level = 82, Charging = true, Pc = true },
                new Cell { Name = L.English ? "Headphones" : "Kulaklık", Level = 64 },
                new Cell { Name = L.English ? "Mouse" : "Fare", Level = 17 } });
        }
    }
}
