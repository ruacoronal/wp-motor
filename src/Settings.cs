using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
        public bool Hotkeys = false; // 1.2 ve öncesi: üç sabit kısayol; açılışta Shortcuts'a çevrilir
        public Dictionary<string, string> Shortcuts = new Dictionary<string, string>(); // iş -> "Ctrl+Alt+F9"
        public int IdleMin; // boşta kaç dakika sonra sahne pencerelerin üstünde gösterilir; 0 kapalı
        public bool AccentScene; // widget vurgu rengi sahneden; WAccent değişmez, kapatınca geri gelir
        public double WinW, WinH;
        public bool WinMax;
        public bool SameOnAll = false;
        public List<string> Off = new List<string>(); // duvar kağıdının çalışmadığı ekranlar
        public List<string> WOff = new List<string>(); // widget'ların gizli olduğu ekranlar
        public string Default = "bogaz";
        public Dictionary<string, string> Monitors = new Dictionary<string, string>();
        public Dictionary<string, float[]> Params = new Dictionary<string, float[]>();
        public Dictionary<string, string> Files = new Dictionary<string, string>(); // sahnenin dosyası; "@foto-1" gibi adlar kitaplıktır
        public Dictionary<string, string> Names = new Dictionary<string, string>(); // kitaplık öğelerine verilen adlar
        public bool Span; // tek sahne bütün ekranlara yayılsın (SameOnAll iken)
        public bool ShuffleOwn; // sırayla değişim yalnızca kitaplıkta dolaşsın
        public bool GamePause; // tam ekran oyunda duraklat; yalnızca yeni kurulumda açık başlar
        public List<AppRule> Rules = new List<AppRule>();
        public bool UpdateCheck; // günde bir kez yeni sürüm var mı diye sor
        public string UpdateSeen = ""; // bildirilen son sürüm
        public long UpdateAt; // son denetimin anı (UTC, Ticks)
        public bool UpdateAuto; // yeni sürümü kendiliğinden indir ve kur
        public bool UpdateAsked; // kendiliğinden güncelleme bir kez önerildi
        public Release Pending; // inmiş, kurulmayı bekleyen sürüm
        public string UpdateTo = ""; // kurulumu başlatılan sürüm; açılışta sonucuna bakılır
        public string UpdateBad = ""; // kurulamayan sürüm, kendiliğinden yeniden denenmez
        public int UpdateBack; // yeniden açılınca geri gelecekler (Ui.BackPaused, Ui.BackWindow)
        public List<Playlist> Lists = new List<Playlist>();
        public Dictionary<string, string> ListOn = new Dictionary<string, string>(); // ekranın çalma listesi; "*" bütün ekranlar birlikteyken
        public bool UseLists; // sahneyi çalma listesi değiştirsin
        public List<SceneRule> SceneRules = new List<SceneRule>();
        public bool UseRules; // sahneyi kurallar seçsin
        public Dictionary<string, string> Before = new Dictionary<string, string>(); // kurallar devreye girmeden önceki sahneler
        public int Fade; // sahne geçişinin türü (Fades)
        public List<WLayout> Layouts = new List<WLayout>();
        public string LayoutOn; // kullanılan düzen
        public List<string> Clean = new List<string> { "gecici", "rapor" }; // disk temizliğinde silinecek türler (Care.Kinds)
        public int RamAuto; // bellek yüzde kaça gelince kendiliğinden boşaltılsın; 0 kapalı
        public bool LayoutAuto; // saat aralığı gelen düzene kendiliğinden geç
        public float FadeTime = 1.5f; // saniye

        public static string Root = AppDomain.CurrentDomain.BaseDirectory;
        static string File_ { get { return Path.Combine(Root, "veri", "ayarlar.json"); } }
        readonly object gate = new object();

        public enum LoadResult
        {
            Ok,
            /// <summary>Dosya var ama okunamadı (kilitli, izin yok). Okunana dek hiçbir şey kaydedilmez.</summary>
            Unreadable,
            /// <summary>Dosya bozuktu, son sağlam yedek kullanıldı.</summary>
            Restored,
            /// <summary>Dosya bozuktu ve yedek yoktu; varsayılanlarla başlandı.</summary>
            Lost
        }

        /// <summary>Bu ayarların nasıl okunduğu. Unreadable iken Save dosyaya dokunmaz.</summary>
        [ScriptIgnore] public LoadResult Loaded;

        /// <summary>Kurala uymadığı için yüklenirken kaldırılan kısayollar; kullanıcıya bir kez söylenir.</summary>
        [ScriptIgnore] public Dictionary<string, string> Dropped = new Dictionary<string, string>();

        public const int Backups = 3;
        static string Backup(int i) { return File_ + ".yedek" + i; }

        static string Read(string path)
        {
            // Virüs tarayıcısı ya da eşitleme programı dosyayı kısa süre kilitleyebilir.
            for (int i = 0; ; i++)
                try { return File.Exists(path) ? File.ReadAllText(path, Encoding.UTF8) : null; }
            catch (Exception e)
            {
                if (!(e is IOException || e is UnauthorizedAccessException) || i == 4) throw;
                System.Threading.Thread.Sleep(60);
            }
        }

        static Settings Newest()
        {
            for (int i = 1; i <= Backups; i++)
                try
                {
                    string t = Read(Backup(i));
                    Settings s = t == null ? null : Parse(t);
                    if (s != null) return s;
                }
            catch (Exception e) { Log.Write("ayar yedeği", e); }
            return null;
        }

        /// <summary>Hata fırlatmaz; ne olduğu Loaded alanındadır.</summary>
        public static Settings Load()
        {
            string text;
            try { text = Read(File_); }
            catch (Exception e)
            {
                Log.Write("ayarlar okunamadı", e);
                Settings t = Newest() ?? new Settings().Normalize();
                t.Loaded = LoadResult.Unreadable;
                return t;
            }
            Settings s = text == null ? null : Parse(text);
            if (s != null) return s;
            if (text != null)
                try { File.Copy(File_, File_ + ".bozuk", true); }
            catch (Exception e) { Log.Write("bozuk ayar kopyası", e); }
            s = Newest(); // dosya hiç yoksa: değiştirme sırasında elektrik gitmiş olabilir
            if (s != null)
            {
                s.Loaded = LoadResult.Restored;
                return s;
            }
            s = new Settings().Normalize();
            if (text != null) s.Loaded = LoadResult.Lost;
            else s.GamePause = true; // ilk kurulum; eski kullanıcının alıştığı davranış değişmez
            return s;
        }

        /// <summary>Okunamamış dosyayı yeniden dener; okunursa gerçek ayarlar alınır ve kaydetme açılır.</summary>
        public bool Retry()
        {
            if (Loaded != LoadResult.Unreadable) return true;
            Settings s = Load();
            if (s.Loaded == LoadResult.Unreadable) return false;
            CopyFrom(s);
            Loaded = s.Loaded;
            return true;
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

        /// <summary>Sahne değişiminin kipi (Rotations). Eski dosyalardaki Shuffle ve DayPlan alanları aynen kullanılır.</summary>
        [ScriptIgnore]
        public int Rotation
        {
            get
            {
                return UseRules ? Rotations.Rules : UseLists ? Rotations.Lists : DayPlan ? Rotations.Day : Shuffle > 0 ? Rotations.Shuffle
                    : Rotations.Off;
            }
            set
            {
                UseRules = value == Rotations.Rules;
                UseLists = value == Rotations.Lists;
                DayPlan = value == Rotations.Day;
                Shuffle = value != Rotations.Shuffle ? 0 : Shuffle > 0 ? Shuffle : 15;
            }
        }

        // Listeleri ve kuralları çizim iş parçacığı da okur; yerinde değiştirilmez, kopyası konur.
        public Playlist ListOf(string id)
        {
            return id == null ? null : Lists.Find(delegate(Playlist p) { return p.Id == id; });
        }

        public Playlist ListFor(string place)
        {
            string id;
            return ListOn.TryGetValue(place, out id) ? ListOf(id) : null;
        }

        /// <summary>list null ise ekranın listesi kalkar.</summary>
        public void PutListOn(string place, string list)
        {
            var n = new Dictionary<string, string>(ListOn);
            if (list == null) n.Remove(place);
            else n[place] = list;
            ListOn = n;
        }

        public void EditList(string id, Action<Playlist> change)
        {
            Lists = Lists.ConvertAll(delegate(Playlist p)
            {
                if (p.Id != id) return p;
                p = p.Copy();
                change(p);
                return p;
            });
        }

        public Playlist AddList(string name)
        {
            var p = new Playlist { Name = name };
            Lists = new List<Playlist>(Lists) { p };
            return p;
        }

        public void RemoveList(string id)
        {
            Lists = Lists.FindAll(delegate(Playlist p) { return p.Id != id; });
            var on = new Dictionary<string, string>();
            foreach (KeyValuePair<string, string> l in ListOn)
                if (l.Value != id) on[l.Key] = l.Value;
            ListOn = on;
            SceneRules = SceneRules.FindAll(delegate(SceneRule r) { return r.Pick != SceneRule.ListMark + id; });
        }

        void NormalizeLists()
        {
            Lists = Lists ?? new List<Playlist>();
            ListOn = ListOn ?? new Dictionary<string, string>();
            SceneRules = SceneRules ?? new List<SceneRule>();
            Before = Before ?? new Dictionary<string, string>();
            Fade = In(Fade, 0, Fades.Random, 0);
            FadeTime = Clamp(FadeTime, .3f, 6, 1.5f);
            var ids = new HashSet<string>();
            Lists.RemoveAll(delegate(Playlist p) { return p == null; });
            foreach (Playlist p in Lists)
            {
                if (string.IsNullOrEmpty(p.Id) || !ids.Add(p.Id))
                {
                    p.Id = WidgetCfg.NewId();
                    ids.Add(p.Id);
                }
                p.Name = p.Name ?? "";
                p.Minutes = In(p.Minutes, 1, 1440, 15);
                p.Fade = In(p.Fade, -1, Fades.Random, -1);
                p.Items = (p.Items ?? new List<string>()).FindAll(delegate(string i) { return !string.IsNullOrEmpty(i); });
                if (p.Items.Count > Playlist.MaxItems)
                    p.Items.RemoveRange(Playlist.MaxItems, p.Items.Count - Playlist.MaxItems);
            }
            SceneRules.RemoveAll(delegate(SceneRule r) { return r == null || !r.Fix(); });
        }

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
            Names = Names ?? new Dictionary<string, string>();
            UpdateSeen = UpdateSeen ?? "";
            UpdateTo = UpdateTo ?? "";
            UpdateBad = UpdateBad ?? "";
            if (!Ota.Sound(Pending)) Pending = null;
            Clean = Clean == null ? new Settings().Clean : Clean.Where(delegate(string k)
            {
                return Care.Kinds.Any(delegate(Care.Kind c) { return c.Id == k; });
            }).Distinct().ToList();
            RamAuto = RamAuto == 80 || RamAuto == 90 ? RamAuto : 0;
            Rules = Rules ?? new List<AppRule>();
            Rules.RemoveAll(delegate(AppRule r) { return r == null || AppRule.Plain(r.App) == ""; });
            foreach (AppRule r in Rules)
            {
                r.App = AppRule.Plain(r.App);
                r.Do = In(r.Do, 0, 2, 0);
                r.When = In(r.When, 0, 1, 0);
            }
            string[] days = new Defaults().Days;
            if (DayScenes == null || DayScenes.Length != 4) DayScenes = days;
            for (int i = 0; i < 4; i++) DayScenes[i] = DayScenes[i] ?? days[i];
            if (Widgets == null) Widgets = WpMotor.Widgets.Migrate(this);
            Shortcuts = Shortcuts ?? new Dictionary<string, string>();
            if (Hotkeys && Shortcuts.Count == 0)
                for (int i = 0; i < 3; i++) Shortcuts[Shortcut.Ids[i]] = "Ctrl+Alt+F" + (9 + i);
            Hotkeys = false;
            foreach (string id in Shortcuts.Keys.ToList())
            {
                uint mods, key;
                bool known = Array.IndexOf(Shortcut.Ids, id) >= 0;
                if (known && Shortcut.Parse(Shortcuts[id], out mods, out key) && !Shortcut.Types(Shortcuts[id])) continue;
                if (known && !string.IsNullOrEmpty(Shortcuts[id])) Dropped[id] = Shortcuts[id];
                Shortcuts.Remove(id);
            }
            if (Array.IndexOf(Engine.IdleTimes, IdleMin) < 0) IdleMin = 0;
            FixWidgets(Widgets);
            Layouts = Layouts ?? new List<WLayout>();
            Layouts.RemoveAll(delegate(WLayout l) { return l == null; });
            foreach (WLayout l in Layouts)
            {
                if (string.IsNullOrEmpty(l.Id)) l.Id = WidgetCfg.NewId();
                l.Name = l.Name ?? "";
                l.From = In(l.From, -1, 1439, -1);
                l.To = In(l.To, -1, 1439, -1);
                l.Widgets = l.Widgets ?? new List<WidgetCfg>();
                FixWidgets(l.Widgets);
            }
            NormalizeLists();
            foreach (string kind in OwnKinds) MoveToLibrary(kind);
            return this;
        }

        public WLayout LayoutOf(string id)
        {
            return id == null ? null : Layouts.Find(delegate(WLayout l) { return l.Id == id; });
        }

        /// <summary>Bilinmeyen türleri atar, eksik ve sınır dışı değerleri düzeltir.</summary>
        internal static void FixWidgets(List<WidgetCfg> all)
        {
            var ids = new HashSet<string>();
            all.RemoveAll(delegate(WidgetCfg c) { return c == null || !WKind.Known(c.Kind); });
            foreach (WidgetCfg c in all)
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
        }

        // ---- kitaplık ----
        /// <summary>Kendi dosyaları kitaplığa giren hazır sahneler.</summary>
        public static readonly string[] OwnKinds = { "foto", "video" };
        public static bool IsOwn(string scene) { return scene != null && scene.StartsWith("@"); }
        /// <summary>"@foto-3" için "foto".</summary>
        public static string KindOf(string own)
        {
            int cut = own.LastIndexOf('-');
            return cut < 1 ? "" : own.Substring(1, cut - 1);
        }

        string FreeOwn(string kind) { for (int i = 1; ; i++) if (!Files.ContainsKey("@" + kind + "-" + i)) return "@" + kind + "-" + i; }

        /// <summary>
        /// Eski sürümlerde tek fotoğraf ve tek video tutulurdu. O dosya ayarlarıyla birlikte kitaplığın ilk öğesi olur;
        /// onu gösteren ekranlar, favoriler ve gün planı da yeni öğeye bağlanır.
        /// </summary>
        void MoveToLibrary(string kind)
        {
            string file;
            if (!Files.TryGetValue(kind, out file)) return;
            Files.Remove(kind);
            if (string.IsNullOrEmpty(file)) return;
            string id = FreeOwn(kind);
            Files[id] = file;
            foreach (string p in new List<string>(Params.Keys))
                if (p.StartsWith(kind + "/"))
                {
                    Params[id + p.Substring(kind.Length)] = Params[p];
                    Params.Remove(p);
                }
            Rename(kind, id);
        }

        void Rename(string from, string to)
        {
            if (Default == from) Default = to;
            foreach (string m in new List<string>(Monitors.Keys))
                if (Monitors[m] == from) Monitors[m] = to;
            Favs = Favs.ConvertAll(delegate(string f) { return f == from ? to : f; });
            DayScenes = Array.ConvertAll(DayScenes, delegate(string d) { return d == from ? to : d; });
            Lists = Lists.ConvertAll(delegate(Playlist p)
            {
                p = p.Copy();
                p.Items = p.Items.ConvertAll(delegate(string i) { return i == from ? to : i; });
                return p;
            });
            SceneRules = SceneRules.ConvertAll(delegate(SceneRule r)
            {
                r = r.Copy();
                if (r.Pick == from) r.Pick = to;
                return r;
            });
        }

        /// <summary>Kitaplığın o anki hali: sahne adı ve dosya.</summary>
        public List<KeyValuePair<string, string>> Library()
        {
            var l = new List<KeyValuePair<string, string>>();
            lock (gate)
                foreach (KeyValuePair<string, string> f in Files)
                    if (IsOwn(f.Key)) l.Add(f);
            return l;
        }

        /// <summary>Dosyayı kitaplığa ekler; zaten oradaysa var olanın adını verir.</summary>
        public string AddOwn(string kind, string file)
        {
            lock (gate)
            {
                foreach (KeyValuePair<string, string> f in Files)
                    if (IsOwn(f.Key) && KindOf(f.Key) == kind && string.Equals(f.Value, file, StringComparison.OrdinalIgnoreCase))
                        return f.Key;
                string id = FreeOwn(kind);
                Files[id] = file;
                return id;
            }
        }

        /// <summary>Kullanıcının verdiği ad; vermediyse null.</summary>
        public string OwnName(string id)
        {
            string n;
            lock (gate) return Names.TryGetValue(id, out n) && !string.IsNullOrEmpty(n) ? n : null;
        }

        /// <summary>Boş ad, dosyanın adına döndürür.</summary>
        public void RenameOwn(string id, string name)
        {
            name = (name ?? "").Trim();
            lock (gate)
            {
                if (name == "" || !Files.ContainsKey(id)) Names.Remove(id);
                else Names[id] = name.Length > 80 ? name.Substring(0, 80) : name;
            }
        }

        /// <summary>Öğeyi ve ayarlarını kaldırır, dosyaya dokunmaz. Onu gösteren yerler varsayılan sahneye döner.</summary>
        public void RemoveOwn(string id)
        {
            var first = new Settings();
            lock (gate)
            {
                Files.Remove(id);
                Names.Remove(id);
                foreach (string p in new List<string>(Params.Keys))
                    if (p.StartsWith(id + "/")) Params.Remove(p);
                if (Default == id) Default = first.Default;
                foreach (string m in new List<string>(Monitors.Keys))
                    if (Monitors[m] == id) Monitors[m] = Default;
                Favs = Favs.FindAll(delegate(string f) { return f != id; });
                var days = (string[])DayScenes.Clone();
                for (int i = 0; i < days.Length; i++)
                    if (days[i] == id) days[i] = first.DayScenes[i];
                DayScenes = days;
                Lists = Lists.ConvertAll(delegate(Playlist p)
                {
                    p = p.Copy();
                    p.Items.RemoveAll(delegate(string i) { return i == id; });
                    return p;
                });
                SceneRules = SceneRules.FindAll(delegate(SceneRule r) { return r.Pick != id; });
                var before = new Dictionary<string, string>();
                foreach (KeyValuePair<string, string> b in Before) before[b.Key] = b.Value == id ? Default : b.Value;
                Before = before;
            }
        }

        class Defaults { public readonly string[] Days = { "kapadokya", "okyanus", "neon", "aurora" }; }

        static readonly string[] Look =
        {
            "Fps", "Quality", "Soft", "Battery", "CoverPause", "LiveThumbs", "Shuffle", "ShuffleFavs", "DayPlan", "DayScenes", "SameOnAll", "Off",
            "Span", "ShuffleOwn", "Default", "Monitors", "Params", "UseLists", "UseRules", "Before", "Fade", "FadeTime"
        };

        /// <summary>Yalnızca görüntü, sahne ve performans alanları ilk haline döner; geri kalan her şey (dil, rekorlar, notlar...) aynen kalır.</summary>
        public Settings LookReset()
        {
            var n = new Settings();
            Settings first = new Settings().Normalize();
            lock (gate) n.CopyFrom(this);
            foreach (string f in Look)
            {
                System.Reflection.FieldInfo i = typeof(Settings).GetField(f);
                i.SetValue(n, i.GetValue(first));
            }
            return n;
        }

        /// <summary>Başka bir ayar kümesini bütünüyle alır.</summary>
        public void CopyFrom(Settings o)
        {
            o.Normalize();
            lock (gate)
                foreach (System.Reflection.FieldInfo f in typeof(Settings).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
                    if (f.Name != "ReadOnly" && f.Name != "Loaded" && !f.IsLiteral) f.SetValue(this, f.GetValue(o));
        }

        [ScriptIgnore] public bool ReadOnly;
        /// <summary>Yalnızca IOException fırlatır.</summary>
        public void Save()
        {
            if (ReadOnly || Loaded == LoadResult.Unreadable) return;
            try
            {
                lock (gate)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(File_));
                    string tmp = File_ + ".tmp";
                    byte[] data = Encoding.UTF8.GetBytes(ToJson());
                    using (var f = new FileStream(tmp, FileMode.Create, FileAccess.Write))
                    {
                        f.Write(data, 0, data.Length);
                        f.Flush(true); // elektrik kesilirse yerine geçen dosya boş kalmasın
                    }
                    Rotate();
                    Swap(tmp, File_);
                }
            }
            catch (UnauthorizedAccessException e) { throw new IOException(e.Message, e); }
        }

        /// <summary>
        /// Yeni dosyayı eskisinin yerine koyar. Virüs tarayıcısı ya da arama dizini dosyayı bir anlığına tutabilir; en çok 0,3 saniye
        /// yeniden denenir. Sonunda da olmazsa eski dosya yerinde kalır ve hata çağırana gider.
        /// </summary>
        static void Swap(string tmp, string file)
        {
            for (int wait = 40; ; wait *= 2)
                try
                {
                    if (File.Exists(file)) File.Replace(tmp, file, null);
                    else File.Move(tmp, file);
                    return;
                }
            catch (Exception e)
            {
                if (wait > 160 || !(e is IOException || e is UnauthorizedAccessException)) throw;
                System.Threading.Thread.Sleep(wait);
            }
        }

        /// <summary>Son üç günün ayarları: en yeni yedek bir günden eskiyse sıra kayar. Bozuk dosya yedeklenmez.</summary>
        static void Rotate()
        {
            try
            {
                if (!File.Exists(File_) || File.Exists(Backup(1)) && DateTime.UtcNow - File.GetLastWriteTimeUtc(Backup(1)) < TimeSpan.FromDays(1))
                    return;
                if (Parse(File.ReadAllText(File_, Encoding.UTF8)) == null) return;
                string tmp = File_ + ".yedek"; // önce kopya: disk doluysa eski yedekler yerinde kalır
                File.Copy(File_, tmp, true);
                File.Delete(Backup(Backups));
                for (int i = Backups - 1; i > 0; i--)
                    if (File.Exists(Backup(i))) File.Move(Backup(i), Backup(i + 1));
                File.Move(tmp, Backup(1));
                File.SetLastWriteTimeUtc(Backup(1), DateTime.UtcNow);
            }
            catch (Exception e) { Log.Write("ayar yedeği", e); } // yedek alınamaması kaydı durdurmaz
        }

        /// <summary>
        /// Eski sürümlerin \\.\DISPLAY1 biçimindeki ekran adlarını kalıcı kimliklere çevirir. Yeni kimlikle kayıt varsa o kalır.
        /// Bir şey değiştiyse true.
        /// </summary>
        public bool MoveDisplays(IEnumerable<KeyValuePair<string, string>> renames)
        {
            bool any = false;
            lock (gate)
                foreach (KeyValuePair<string, string> r in renames)
                {
                    if (r.Key == r.Value) continue;
                    string scene;
                    if (Monitors.TryGetValue(r.Key, out scene))
                    {
                        Monitors.Remove(r.Key);
                        if (!Monitors.ContainsKey(r.Value)) Monitors[r.Value] = scene;
                        any = true;
                    }
                    if (ListOn.TryGetValue(r.Key, out scene))
                    {
                        PutListOn(r.Key, null);
                        if (!ListOn.ContainsKey(r.Value)) PutListOn(r.Value, scene);
                        any = true;
                    }
                    if (Before.TryGetValue(r.Key, out scene))
                    {
                        var before = new Dictionary<string, string>(Before);
                        before.Remove(r.Key);
                        if (!before.ContainsKey(r.Value)) before[r.Value] = scene;
                        Before = before;
                        any = true;
                    }
                    if (Off.Contains(r.Key))
                    {
                        Off = With(With(Off, r.Key, false), r.Value, true);
                        any = true;
                    }
                    if (WOff.Contains(r.Key))
                    {
                        WOff = With(With(WOff, r.Key, false), r.Value, true);
                        any = true;
                    }
                    foreach (WidgetCfg c in Widgets.Concat(Layouts.SelectMany(delegate(WLayout l) { return l.Widgets; })))
                        if (c.Mon == r.Key)
                        {
                            c.Mon = r.Value;
                            any = true;
                        }
                }
            return any;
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

        /// <summary>Kullanıcının seçimi. Kurallar sürüyorsa, onlar bitince de bu sahne kalır.</summary>
        public void SetScene(string mon, string s)
        {
            lock (gate)
            {
                Monitors[mon] = s;
                if (Before.Count == 0) return;
                var n = new Dictionary<string, string>(Before);
                n[mon] = s;
                Before = n;
            }
        }

        /// <summary>Kurallar devrede: o anki sahneler saklanır. Sonradan bağlanan ekranınki de eklenir, saklanmış olan değişmez.</summary>
        public void HoldScenes(IEnumerable<string> places)
        {
            lock (gate)
            {
                Dictionary<string, string> n = null;
                foreach (string p in places)
                {
                    if (Before.ContainsKey(p)) continue;
                    if (n == null) n = new Dictionary<string, string>(Before);
                    n[p] = SceneFor(p);
                }
                if (n != null) Before = n;
            }
        }

        /// <summary>Kurallar bıraktı: saklanan sahneler geri gelir.</summary>
        public void ReleaseScenes()
        {
            lock (gate)
            {
                foreach (KeyValuePair<string, string> b in Before) Monitors[b.Key] = b.Value;
                Before = new Dictionary<string, string>();
            }
        }

        /// <summary>Çalma listesinin ya da kuralın seçimi.</summary>
        public void AutoScene(string mon, string s) { lock (gate) Monitors[mon] = s; }
    }
}
