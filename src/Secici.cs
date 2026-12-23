using System;
using System.Collections.Generic;
using System.Linq;

namespace WpMotor
{
    /// <summary>"Şu olunca bu sahne" kuralı. Listede üstte olan önceliklidir.</summary>
    public class SceneRule
    {
        /// <summary>gunes, hava, mevsim, uygulama</summary>
        public string Kind = "gunes";
        /// <summary>Uygulamada adı, ötekilerde seçeneğin sırası.</summary>
        public string Value = "0";
        /// <summary>Sahnenin adı ya da "liste:kimlik".</summary>
        public string Pick = "";

        public const string ListMark = "liste:";
        public static readonly string[] Kinds = { "gunes", "hava", "mevsim", "uygulama" };
        public static readonly string[] KindNames = { "Günün vakti", "Hava durumu", "Mevsim", "Açık uygulama" };
        static readonly string[][] values =
        {
            new[] { "Gün doğumu", "Gündüz", "Gün batımı", "Gece" },
            new[] { "Açık", "Bulutlu", "Sisli", "Yağmurlu", "Karlı", "Fırtınalı" },
            new[] { "İlkbahar", "Yaz", "Sonbahar", "Kış" }
        };
        /// <summary>Türün seçenekleri; uygulamada null.</summary>
        public static string[] Values(string kind)
        {
            int i = Array.IndexOf(Kinds, kind);
            return i < 0 || i > 2 ? null : values[i];
        }

        internal int Index
        {
            get
            {
                int i;
                return int.TryParse(Value, out i) ? i : -1;
            }
        }

        /// <summary>Geçerli bir kural mı? Uygulama adı bu arada düzeltilir.</summary>
        internal bool Fix()
        {
            string[] v = Values(Kind);
            Pick = Pick ?? "";
            if (Kind == "uygulama")
            {
                Value = AppRule.Plain(Value);
                return Value != "";
            }
            return v != null && Index >= 0 && Index < v.Length;
        }

        public SceneRule Copy() { return new SceneRule { Kind = Kind, Value = Value, Pick = Pick }; }
    }

    /// <summary>Kuralların baktığı o anki durum. Bilinmeyen değer -1 ya da null'dır; bilinmeyene bakan kural tutmaz.</summary>
    class Facts
    {
        public int Part = -1, Season = -1, Sky = -1;
        public ICollection<string> Apps;

        /// <summary>WMO hava kodunun kurallardaki karşılığı.</summary>
        public static int SkyOf(int code)
        {
            if (code < 0) return -1;
            if (code <= 1) return 0;
            if (code <= 3) return 1;
            if (code == 45 || code == 48) return 2;
            if (code >= 71 && code <= 77 || code == 85 || code == 86) return 4;
            if (code >= 95) return 5;
            return code >= 51 && code <= 82 ? 3 : -1;
        }

        /// <summary>Meteoroloji takvimine göre mevsim; güney yarımkürede altı ay kayar.</summary>
        public static int SeasonOf(DateTime d, double lat)
        {
            int s = (d.Month + 9) % 12 / 3; // mart 0
            return lat < 0 ? (s + 2) % 4 : s;
        }

        public bool Holds(SceneRule r)
        {
            switch (r.Kind)
            {
                case "gunes": return Part >= 0 && r.Index == Part;
                case "hava": return Sky >= 0 && r.Index == Sky;
                case "mevsim": return Season >= 0 && r.Index == Season;
                case "uygulama": return Apps != null && Apps.Contains(r.Value);
            }
            return false;
        }

        /// <summary>Tutan ve gösterilebilen ilk kuralın sırası; yoksa -1.</summary>
        public int Winner(IList<SceneRule> rules, Func<string, bool> ok)
        {
            for (int i = 0; i < rules.Count; i++)
                if (Holds(rules[i]) && ok(rules[i].Pick)) return i;
            return -1;
        }

        /// <summary>Kuralın nedeni, "çünkü" ile süren cümlenin sonu.</summary>
        public static string Why(SceneRule r)
        {
            if (r.Kind == "uygulama") return L.F("{0} açık", r.Value);
            string v = L.T(SceneRule.Values(r.Kind)[r.Index]);
            return L.F(r.Kind == "gunes" ? "günün vakti: {0}" : r.Kind == "hava" ? "hava: {0}" : "mevsim: {0}", v.ToLower(L.Culture));
        }
    }

    /// <summary>Kurallı kipin arayüzde gösterilen sonucu.</summary>
    public class SmartState
    {
        /// <summary>Kazanan kuralın sırası, -1 hiçbiri.</summary>
        public int Win = -1;
        /// <summary>O an tutan kurallar.</summary>
        public bool[] Holds = new bool[0];
        /// <summary>Hava kuralı var ama hava bilinmiyor.</summary>
        public bool NoSky;
    }
}
