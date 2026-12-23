using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace WpMotor
{
    /// <summary>Adlı widget düzeni. Kullanılan düzenin güncel hali Settings.Widgets'tadır; buraya başka düzene geçerken yazılır.</summary>
    public class WLayout
    {
        public string Id = WidgetCfg.NewId(), Name = "";
        /// <summary>Düzenin kendiliğinden açıldığı aralık, gece yarısından dakika; -1 yok. Bitiş başlangıçtan önceyse geceyi aşar.</summary>
        public int From = -1, To = -1;
        public List<WidgetCfg> Widgets = new List<WidgetCfg>();

        public bool Timed { get { return From >= 0 && To >= 0 && From != To; } }

        public bool Covers(int minute) { return Timed && (From < To ? minute >= From && minute < To : minute >= From || minute < To); }
    }

    public static class Layouts
    {
        const string Mark = "wp-motor-duzen";
        public const int MaxFile = 256 * 1024, MaxWidgets = 60, MaxLayouts = 40;

        public static List<WidgetCfg> Clone(List<WidgetCfg> l)
        {
            var js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            return js.Deserialize<List<WidgetCfg>>(js.Serialize(l));
        }

        /// <summary>
        /// Paylaşılabilen seçenekler: görünüş ve ölçü seçimleri. Notlar, işler, adresler, dosya yolları ve kaynak seçimi ne dosyaya yazılır
        /// ne de dosyadan alınır; başkasının dosyası bu bilgisayarda program açtıramaz, ağa çıkaramaz.
        /// </summary>
        static bool Shared(string kind, WOpt o)
        {
            return (o.Kind == "toggle" || o.Kind == "select" || o.Kind == "combo") && !(kind == "doviz" && o.Key == "kaynak");
        }

        public static string Export(WLayout l)
        {
            var all = l.Widgets.Select(delegate(WidgetCfg c)
            {
                var opt = new Dictionary<string, object>();
                foreach (WOpt o in WKind.Of(c.Kind).Options)
                    if (Shared(c.Kind, o) && c.Opt.ContainsKey(o.Key)) opt[o.Key] = c.Get(o.Key);
                return new Dictionary<string, object>
                {
                    { "tur", c.Kind }, { "boy", c.Size }, { "x", c.X }, { "y", c.Y }, { "olcek", c.Scale }, { "yazi", c.Text }, { "secenek", opt }
                };
            }).ToArray();
            return new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(new Dictionary<string,
                object> { { "tur", Mark }, { "surum", 1 }, { "ad", l.Name }, { "widgetlar", all } });
        }

        static float Num(Dictionary<string, object> d, string k, float def)
        {
            object o;
            if (!d.TryGetValue(k, out o) || !(o is int || o is decimal || o is double)) return def;
            return Convert.ToSingle(o);
        }

        static string Text(Dictionary<string, object> d, string k)
        {
            object o;
            return d.TryGetValue(k, out o) ? o as string ?? "" : "";
        }

        /// <summary>Dosyadaki düzen; geçersizse null. Bilinmeyen tür, seçenek ve değerler atlanır.</summary>
        public static WLayout Import(string json)
        {
            try
            {
                var js = new JavaScriptSerializer { MaxJsonLength = MaxFile, RecursionLimit = 8 };
                var d = js.DeserializeObject(json) as Dictionary<string, object>;
                if (d == null || Text(d, "tur") != Mark) return null;
                object list;
                d.TryGetValue("widgetlar", out list);
                var rows = list as object[];
                if (rows == null) return null;
                string name = new string(Text(d, "ad").Where(delegate(char c) { return !char.IsControl(c); }).Take(60).ToArray()).Trim();
                var l = new WLayout { Name = name };
                foreach (Dictionary<string, object> r in rows.OfType<Dictionary<string, object>>().Take(MaxWidgets))
                {
                    if (!WKind.Known(Text(r, "tur"))) continue;
                    WKind k = WKind.Of(Text(r, "tur"));
                    var c = new WidgetCfg
                    {
                        Kind = k.Id, Size = Text(r, "boy"), X = Num(r, "x", 0), Y = Num(r, "y", 0), Scale = Num(r, "olcek", 1),
                        Text = Num(r, "yazi", 1)
                    };
                    object opts;
                    r.TryGetValue("secenek", out opts);
                    var given = opts as Dictionary<string, object> ?? new Dictionary<string, object>();
                    foreach (WOpt o in k.Options)
                    {
                        int v;
                        if (!Shared(k.Id, o) || !int.TryParse(Text(given, o.Key), out v)) continue;
                        if (v >= 0 && v < (o.Kind == "toggle" ? 2 : o.Items.Length)) c.Opt[o.Key] = v.ToString();
                    }
                    l.Widgets.Add(c);
                }
                Settings.FixWidgets(l.Widgets);
                return l;
            }
            catch (ArgumentException) { return null; }
            catch (InvalidOperationException) { return null; }
            catch (FormatException) { return null; } // bozuk \u kodu
            catch (OverflowException) { return null; }
        }

        public static WLayout Read(string file) { return new FileInfo(file).Length > MaxFile ? null : Import(File.ReadAllText(file, Encoding.UTF8)); }
    }
}
