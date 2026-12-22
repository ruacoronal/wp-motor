using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace WpMotor
{
    /// <summary>Ayarlar exe'nin yanındaki veri\ayarlar.json dosyasında durur (taşınabilir).</summary>
    public class Settings
    {
        public string Lang = ""; // boş: Windows'un dili, tr, en
        public int CalendarApp; // tarihe tıklanınca: 0 otomatik, 1 Windows, 2 Outlook, 3 Google
        public bool Taskbar; // pencere açıkken görev çubuğunda da görünsün mü
        public string Theme = "dark"; // pencerenin teması. boş: Windows'un teması, light, dark
        public int Fps = -1; // -1 akıllı, 30, 60, 0 = ekranın hızı
        public int Quality = 1; // 0 tasarruf, 1 dengeli, 2 yüksek, 3 tam çözünürlük
        public float Soft = .6f; // 0 keskin, 1 çok yumuşak; bütün sahnelerde
        public int Battery = 1; // 0 aynı, 1 tasarruf, 2 duraklat
        public bool Games = true; // oyunu olan sahnelerde alt ortadaki düğme
        public Dictionary<string, int> Scores = new Dictionary<string, int>(); // oyunların rekorları
        public bool CoverPause; // üstü bütünüyle örtülen ekran dursun mu
        public List<WidgetCfg> Widgets; // null: eski sürümden geliyor, saat ayarından çevrilir
        public int WTheme = 0; // 0 koyu cam, 1 açık cam, 2 düz koyu, 3 saydam
        public float WOpacity = .5f, WRadius = 24;
        public float WText = 1; // bütün widget yazılarının ölçeği
        public string WAccent = "#FF9F0A";
        public bool WClicks = true; // masaüstünde tıklanabilir widget'lar
        public bool WHide = false; // hepsini geçici gizle
        public bool WAlign = true; // bırakılan widget en yakın boş ve hizalı yere otursun
        public bool WLock = false; // masaüstünde sürüklenmesin
        public bool LiveThumbs = false; // galerideki bütün küçük resimler oynasın
        public int Clock = 0; // eski saat ayarı, yalnızca dönüştürmek için okunur
        public int ClockStyle = 0; // 0 Mac, 1 Mac ince, 2 Mac cam, 3 Mac araçları, 4 klasik
        public float ClockSize = 1;
        public bool Weather = true;
        public int LocMode = 0; // 0 Windows konumu, 1 internet adresi, 2 seçilen şehir
        public string City = "";
        public double CityLat, CityLon;
        public int Shuffle = 0; // dakika
        public bool ShuffleFavs = false;
        public List<string> Favs = new List<string>();
        public bool DayPlan = false; // sahne günün bölümüne göre değişsin
        public string[] DayScenes = new Defaults().Days; // sabah, gündüz, akşam, gece
        public bool Hotkeys = false;
        public double WinW, WinH;
        public bool WinMax;
        public bool SameOnAll = false;
        public List<string> Off = new List<string>(); // duvar kağıdının çalışmadığı ekranlar
        public List<string> WOff = new List<string>(); // widget'ların gizli olduğu ekranlar
        public string Default = "bogaz";
        public Dictionary<string, string> Monitors = new Dictionary<string, string>();
        public Dictionary<string, float[]> Params = new Dictionary<string, float[]>();
        public Dictionary<string, string> Files = new Dictionary<string, string>();

        public static string Root = AppDomain.CurrentDomain.BaseDirectory;
        static string File_ { get { return Path.Combine(Root, "veri", "ayarlar.json"); } }
        readonly object gate = new object();

        public static Settings Load()
        {
            string text = null;
            try { if (File.Exists(File_)) text = File.ReadAllText(File_, Encoding.UTF8); }
            catch (IOException) { } // okunamıyorsa varsayılanlarla başla, dosyaya dokunma
            if (text == null) return new Settings().Normalize();
            Settings s = Parse(text);
            if (s != null) return s;
            try { File.Copy(File_, File_ + ".bozuk", true); }
            catch (IOException) { }
            return new Settings().Normalize();
        }

        public string ToJson() { return new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(this); }

        /// <summary>Metni okur ve değerleri düzeltir; ayar dosyası değilse null döner.</summary>
        public static Settings Parse(string json)
        {
            try
            {
                var js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
                var raw = js.DeserializeObject(json) as Dictionary<string, object>;
                if (raw == null || !raw.ContainsKey("Quality")) return null;
                return js.Deserialize<Settings>(json).Normalize();
            }
            catch (Exception) { return null; } // bozuk ya da yarım kalmış dosya
        }

        static float Clamp(float v, float lo, float hi, float def)
        {
            return float.IsNaN(v) || float.IsInfinity(v) ? def : Math.Max(lo, Math.Min(hi, v));
        }

        static int In(int v, int lo, int hi, int def) { return v < lo || v > hi ? def : v; }

        /// <summary>Elle düzenlenmiş ya da eski dosyalardaki geçersiz değerleri düzeltir.</summary>
        public Settings Normalize()
        {
            if (Fps != 0 && Fps != 30 && Fps != 60) Fps = -1;
            Quality = In(Quality, 0, 3, 1);
            Battery = In(Battery, 0, 2, 1);
            WTheme = In(WTheme, 0, 3, 0);
            LocMode = In(LocMode, 0, 2, 0);
            Shuffle = In(Shuffle, 0, 1440, 0);
            Soft = Clamp(Soft, 0, 1, .6f);
            WOpacity = Clamp(WOpacity, 0, 1, .5f);
            WRadius = Clamp(WRadius, 0, 60, 24);
            WText = Clamp(WText, Sheet.MinText, Sheet.MaxText, 1);
            City = City ?? "";
            Lang = Lang == "tr" || Lang == "en" ? Lang : "";
            Theme = Theme == "light" || Theme == "" ? Theme : "dark";
            Default = Default ?? "bogaz";
            Favs = Favs ?? new List<string>();
            Scores = Scores ?? new Dictionary<string, int>();
            Off = Off ?? new List<string>();
            WOff = WOff ?? new List<string>();
            Monitors = Monitors ?? new Dictionary<string, string>();
            Params = Params ?? new Dictionary<string, float[]>();
            Files = Files ?? new Dictionary<string, string>();
            string[] days = new Defaults().Days;
            if (DayScenes == null || DayScenes.Length != 4) DayScenes = days;
            for (int i = 0; i < 4; i++) DayScenes[i] = DayScenes[i] ?? days[i];
            if (Widgets == null) Widgets = WpMotor.Widgets.Migrate(this);
            var ids = new HashSet<string>();
            Widgets.RemoveAll(delegate(WidgetCfg c) { return c == null || !WKind.Known(c.Kind); });
            foreach (WidgetCfg c in Widgets)
            {
                WKind k = WKind.Of(c.Kind);
                if (string.IsNullOrEmpty(c.Id) || !ids.Add(c.Id))
                {
                    c.Id = WidgetCfg.NewId();
                    ids.Add(c.Id);
                }
                if (c.Size == null || c.Size.Length != 1 || !k.Sizes.Contains(c.Size)) c.Size = k.New().Size;
                c.Mon = c.Mon ?? "*";
                c.Opt = c.Opt ?? new Dictionary<string, string>();
                c.X = Clamp(c.X, 0, 1, 0);
                c.Y = Clamp(c.Y, 0, 1, 0);
                c.Scale = Clamp(c.Scale, .5f, 2.5f, 1);
                c.Text = Clamp(c.Text, Sheet.MinText, Sheet.MaxText, 1);
            }
            return this;
        }

        class Defaults { public readonly string[] Days = { "kapadokya", "okyanus", "neon", "aurora" }; }

        /// <summary>Başka bir ayar kümesini bütünüyle alır.</summary>
        public void CopyFrom(Settings o)
        {
            o.Normalize();
            lock (gate)
                foreach (System.Reflection.FieldInfo f in typeof(Settings).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
                    if (f.Name != "ReadOnly") f.SetValue(this, f.GetValue(o));
        }

        [ScriptIgnore] public bool ReadOnly;
        public void Save()
        {
            if (ReadOnly) return;
            lock (gate)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(File_));
                string tmp = File_ + ".tmp";
                File.WriteAllText(tmp, ToJson(), Encoding.UTF8);
                if (File.Exists(File_)) File.Replace(tmp, File_, null);
                else File.Move(tmp, File_);
            }
        }

        /// <summary>Duvar kağıdı bu ekranda çalışıyor mu? Çalışmıyorsa Windows'un kendi duvar kağıdı görünür.</summary>
        public bool RunsOn(string mon) { return !Off.Contains(mon); }
        public bool WidgetsOn(string mon) { return !WHide && !WOff.Contains(mon); }
        public void RunOn(string mon, bool on) { Off = With(Off, mon, !on); }
        public void ShowWidgetsOn(string mon, bool on) { WOff = With(WOff, mon, !on); }
        // Motor ayrı iş parçacığında okur; liste yerinde değiştirilmez.
        static List<string> With(List<string> l, string id, bool on)
        {
            var n = new List<string>(l);
            n.Remove(id);
            if (on) n.Add(id);
            return n;
        }

        public float[] Get(string scene, string p)
        {
            float[] v;
            lock (gate) return Params.TryGetValue(scene + "/" + p, out v) ? v : null;
        }

        public void Set(string scene, string p, float[] v)
        {
            lock (gate)
            {
                if (v == null) Params.Remove(scene + "/" + p);
                else Params[scene + "/" + p] = v;
            }
        }

        public string GetFile(string scene)
        {
            string v;
            lock (gate) return Files.TryGetValue(scene, out v) ? v : null;
        }

        public void SetFile(string scene, string f) { lock (gate) Files[scene] = f; }
        public string SceneFor(string mon)
        {
            string v;
            lock (gate) return Monitors.TryGetValue(mon, out v) ? v : Default;
        }

        public void SetScene(string mon, string s) { lock (gate) Monitors[mon] = s; }
    }
}
