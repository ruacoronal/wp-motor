using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace WpMotor
{
    /// <summary>
    /// Tek dosyalık sahne paketi (.wpsahne): kod, ayarlar ve küçük resim taşıyan bir zip. Gelen dosyaya güvenilmez: içindekiler diske
    /// açılmaz, yalnızca bilinen üç ad belleğe, sınırla okunur.
    /// </summary>
    public class ScenePack
    {
        public const string Ext = ".wpsahne";
        const string Code = "sahne.glsl", Info = "ayarlar.json", Picture = "kucuk.png";
        public const int MaxFile = 2 << 20, MaxCode = 256 * 1024, MaxInfo = 64 * 1024, MaxPicture = 1 << 20;
        /// <summary>Paketteki sahnenin 1080p'de isteyebileceği en çok ara yüzey belleği.</summary>
        public const long MaxMemory = 512L << 20;

        public string Source;
        public SceneDef Def;
        public Dictionary<string, float[]> Values = new Dictionary<string, float[]>();

        public static bool Is(string file) { return Path.GetExtension(file).ToLowerInvariant() == Ext; }

        public static byte[] Write(SceneDef d, Func<string, float[]> value, byte[] png)
        {
            string src = d.Source;
            if (d.Title != d.Name) // çevrilen hazır sahne, gönderenin gördüğü adla gitsin
                src = new Regex(@"^(//[ \t]*@name[ \t]+).*$", RegexOptions.Multiline).Replace(src, "${1}" + d.Title.Replace("$", "$$"), 1);
            var v = new Dictionary<string, object>();
            foreach (Param p in d.Params)
                if (value(p.Name) != null) v[p.Name] = value(p.Name);
            var m = new MemoryStream();
            using (var z = new ZipArchive(m, ZipArchiveMode.Create, true))
            {
                Add(z, Code, new UTF8Encoding(false).GetBytes(src));
                Add(z, Info, new UTF8Encoding(false).GetBytes(new JavaScriptSerializer().Serialize(new Dictionary<string,
                    object> { { "tur", "wp-motor-sahne" }, { "surum", 1 }, { "ayarlar", v } })));
                if (png != null && png.Length <= MaxPicture) Add(z, Picture, png);
            }
            return m.ToArray();
        }

        static void Add(ZipArchive z, string name, byte[] data) { using (Stream s = z.CreateEntry(name).Open()) s.Write(data, 0, data.Length); }

        /// <summary>Paketi okur. Uygun değilse null döner, bad nedenini söyler.</summary>
        public static ScenePack Read(string file, out string bad)
        {
            bad = L.T("Bu dosya sahne paketi değil ya da bozuk.");
            try
            {
                using (var f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    if (f.Length > MaxFile)
                    {
                        bad = L.T("Sahne paketi çok büyük.");
                        return null;
                    }
                    using (var z = new ZipArchive(f, ZipArchiveMode.Read))
                    {
                        // Fazladan, yinelenen ya da klasörlü her ad reddedilir; resmin içeriği hiç açılmaz, önizlemeyi program kendi çizer.
                        string[] names = z.Entries.Select(delegate(ZipArchiveEntry e) { return e.FullName; }).ToArray();
                        if (names.Length > 3 || names.Distinct().Count() != names.Length || !names.Contains(Code) || !names.Contains(Info)
                            || names.Any(delegate(string n)
                        {
                            return n != Code && n != Info && n != Picture;
                        })) return null;
                        var p = new ScenePack { Source = Text(z.GetEntry(Code), MaxCode) };
                        var info = new JavaScriptSerializer { MaxJsonLength = MaxInfo,
                            RecursionLimit = 6 }.DeserializeObject( Text(z.GetEntry(Info), MaxInfo)) as Dictionary<string, object>;
                        object kind, values;
                        if (info == null || !info.TryGetValue("tur", out kind) || !"wp-motor-sahne".Equals(kind))
                            return null;
                        p.Def = SceneDef.Parse("paket", p.Source);
                        info.TryGetValue("ayarlar", out values);
                        p.Take(values as Dictionary<string, object>);
                        if (Memory(p.Def, 1920, 1080) > MaxMemory)
                        {
                            bad = L.T("Bu sahne çok fazla ekran kartı belleği istiyor.");
                            return null;
                        }
                        bad = null;
                        return p;
                    }
                }
            }
            catch (InvalidDataException) { }
            catch (IOException) { bad = L.T("Dosya okunamadı."); }
            catch (UnauthorizedAccessException) { bad = L.T("Dosya okunamadı."); }
            catch (ArgumentException) { }
            catch (InvalidOperationException) { }
            catch (NotSupportedException) { }
            catch (FormatException) { } // bozuk \u kodu
            return null;
        }

        static string Text(ZipArchiveEntry e, int max)
        {
            using (Stream s = e.Open())
                return new UTF8Encoding(false).GetString(Feeds.Limited(s, max)).TrimStart('\uFEFF').Replace("\0", "");
        }

        /// <summary>Yalnızca sahnenin tanıdığı ayarlar, kendi aralıklarına çekilerek alınır.</summary>
        void Take(Dictionary<string, object> from)
        {
            if (from == null) return;
            foreach (Param p in Def.Params)
            {
                object o;
                if (!from.TryGetValue(p.Name, out o)) continue;
                var a = o as object[];
                if (a == null || a.Length != p.Def.Length) continue;
                var v = new float[a.Length];
                bool ok = true;
                for (int i = 0; i < a.Length; i++)
                {
                    ok &= a[i] is int || a[i] is decimal || a[i] is double;
                    if (!ok) break;
                    v[i] = Convert.ToSingle(a[i], CultureInfo.InvariantCulture);
                    ok = !float.IsNaN(v[i]) && !float.IsInfinity(v[i]);
                    float lo = p.Kind == "slider" ? p.Min : 0, hi = p.Kind == "slider" || p.Kind == "select" ? p.Max : 1;
                    v[i] = Math.Max(lo, Math.Min(hi, v[i]));
                }
                if (ok) Values[p.Name] = v;
            }
        }

        internal static long Memory(SceneDef d, int w, int h)
        {
            long sum = 0;
            foreach (PassDef p in d.Passes)
            {
                long pw = (long)(w * p.Scale), ph = (long)(h * p.Scale);
                if (p.FixedH > 0)
                {
                    ph = p.FixedH;
                    pw = p.FixedW > 0 ? p.FixedW : (long)p.FixedH * w / h;
                }
                sum += pw * ph * (p.F32 ? 16 : 8) * 2; // her geçişin bir önceki karesi de tutulur
            }
            return sum;
        }
    }

    /// <summary>
    /// Yabancı sahneyi ayrı ve kısa ömürlü bir süreçte dener. Takılan, çöken ya da belleği dolduran sahne yalnızca o süreci düşürür;
    /// masaüstünü çizen motora ancak buradan geçen sahne ulaşır.
    /// </summary>
    static class Trial
    {
        public class Result
        {
            /// <summary>null: sahne çalıştı.</summary>
            public string Bad;
            /// <summary>Sorun yalnızca derleme hatası; sahne hiç çalışmadı.</summary>
            public bool Compile;
            public byte[] Picture;
            /// <summary>1080p'de bir karenin yaklaşık süresi.</summary>
            public double Ms;
        }

        internal static int Limit = 20000;
        internal const long MaxPrivate = 1536L << 20;
        internal static double Slow = 400;

        /// <summary>Arka plan iş parçacığından çağrılır.</summary>
        public static Result Run(string source, Dictionary<string, float[]> values)
        {
            string dir = Path.Combine(Path.GetTempPath(), "wpmotor-dene-" + Guid.NewGuid().ToString("N"));
            var r = new Result { Bad = L.T("Sahne denenirken çizim durdu; eklenmedi.") };
            try
            {
                Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "sahne.glsl"), source, new UTF8Encoding(false));
                File.WriteAllText(Path.Combine(dir, "ayarlar.json"), new JavaScriptSerializer().Serialize(values));
                var o = new ProcessStartInfo(Assembly.GetExecutingAssembly().Location, "--dene \"" + dir + "\" " + Slow.ToString(CultureInfo.InvariantCulture))
                {
                    UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, StandardOutputEncoding = Encoding.UTF8
                };
                using (Process p = Process.Start(o))
                {
                    var said = new StringBuilder();
                    p.OutputDataReceived += delegate(object s, DataReceivedEventArgs e)
                    {
                        if (e.Data != null && said.Length < 8000) said.Append(e.Data).Append('\n');
                    };
                    p.BeginOutputReadLine();
                    Stopwatch t = Stopwatch.StartNew();
                    while (!p.WaitForExit(100))
                    {
                        p.Refresh();
                        bool big = !p.HasExited && p.PrivateMemorySize64 > MaxPrivate;
                        if (!big && t.ElapsedMilliseconds < Limit) continue;
                        try { p.Kill(); }
                        catch (InvalidOperationException) { }
                        catch (System.ComponentModel.Win32Exception) { }
                        r.Bad = big ? L.T("Bu sahne çok fazla bellek istiyor; eklenmedi.") : L.T("Sahne takıldı; eklenmedi.");
                        p.WaitForExit(5000);
                        return r;
                    }
                    p.WaitForExit(); // kalan çıktı da gelsin
                    string text = said.ToString();
                    string[] w = (text + " ").Split(new[] { ' ', '\n' }, 2);
                    if (w[0] == "tamam" && double.TryParse(w[1], NumberStyles.Float, CultureInfo.InvariantCulture, out r.Ms))
                    {
                        r.Picture = File.ReadAllBytes(Path.Combine(dir, "resim.png"));
                        r.Bad = null;
                    }
                    else if (w[0] == "agir") r.Bad = L.T("Bu sahne ekran kartını kilitleyecek kadar ağır; eklenmedi.");
                    else if (w[0] == "derlenmedi")
                    {
                        r.Bad = L.T("Bu sahne derlenemedi: ") + w[1].Split('\n')[0];
                        r.Compile = true;
                    }
                }
            }
            catch (Exception e) { Log.Write("sahne denemesi", e); } // süreç tam o anda kapanabilir; arka plandaki hata programı düşürmesin
            finally
            {
                try { Directory.Delete(dir, true); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            return r;
        }

        /// <summary>Deneme sürecinin kendisi. Ayarlara ve kitaplığa dokunmaz.</summary>
        internal static int Child(string dir, string slow)
        {
            string r;
            try
            {
                Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.BelowNormal;
                SceneDef d = SceneDef.Parse("paket", File.ReadAllText(Path.Combine(dir, "sahne.glsl")));
                var v = new JavaScriptSerializer().Deserialize<Dictionary<string, float[]>>(File.ReadAllText(Path.Combine(dir, "ayarlar.json")));
                r = new Engine(new Settings { ReadOnly = true }).TryOut(d, v, Path.Combine(dir, "resim.png"), double.Parse(slow, CultureInfo.InvariantCulture), MonitorInfo.All().Max(delegate(MonitorInfo m)
                {
                    return (long)m.R.W * m.R.H;
                }));
            }
            catch (Exception e) { r = "hata " + e.GetType().Name; }
            var o = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false));
            o.WriteLine(r);
            o.Flush();
            return r.StartsWith("tamam") ? 0 : 1;
        }
    }
}
