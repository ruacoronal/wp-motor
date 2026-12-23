using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using WF = System.Windows.Forms;

namespace WpMotor
{
    /// <summary>Kişisel kitaplık: her fotoğraf ve video galeride kendi kartı, küçük resmi ve ayarları olan bir sahnedir.</summary>
    partial class Ui
    {
        const int FolderLimit = 500;

        /// <summary>Dosyanın kitaplıktaki türü: "foto", "video" ya da null.</summary>
        internal static string KindOf(string file)
        {
            string x = Path.GetExtension(file).ToLowerInvariant();
            return Registration.Videos.Contains(x) ? "video" : Registration.Photos.Contains(x) ? "foto" : null;
        }

        /// <summary>Klasörlerin içindeki fotoğraf ve videolarla birlikte bütün dosyalar. Alt klasörlere girilmez.</summary>
        internal static List<string> Expand(IEnumerable<string> paths)
        {
            var l = new List<string>();
            foreach (string p in paths)
                if (Directory.Exists(p))
                {
                    try
                    {
                        l.AddRange(Directory.GetFiles(p).Where(delegate(string f) { return KindOf(f) != null; }) .OrderBy(delegate(string f)
                        {
                            return f;
                        }, StringComparer.CurrentCultureIgnoreCase).Take(FolderLimit));
                    }
                    catch (UnauthorizedAccessException e) { Log.Write("klasör", e); }
                    catch (IOException e) { Log.Write("klasör", e); }
                }
            else if (KindOf(p) != null) l.Add(p);
            return l;
        }

        /// <summary>Dosyaları kitaplığa ekler; ilkinin sahne adını verir. Hiçbiri uygun değilse null.</summary>
        string AddToLibrary(IEnumerable<string> paths)
        {
            string first = null;
            foreach (string f in Expand(paths))
            {
                string id = set.AddOwn(KindOf(f), f);
                first = first ?? id;
            }
            if (first == null) return null;
            eng.Reload();
            Later();
            InWindow(Cards);
            return first;
        }

        static string FilterOf(string kind)
        {
            Func<string[], string> list = delegate(string[] ext)
            {
                return string.Join(";", ext.Select(delegate(string e) { return "*" + e; }).ToArray());
            };
            string v = L.T("Videolar|") + list(Registration.Videos), p = L.T("Fotoğraflar|") + list(Registration.Photos);
            return kind == "video" ? v : kind == "foto" ? p
                : L.T("Fotoğraf ve videolar|") + list(Registration.Photos.Concat(Registration.Videos).ToArray()) + "|" + p + "|" + v + "|"
                + L.T("WP MOTOR sahnesi|*.wpsahne");
        }

        /// <summary>Birden çok dosya seçtirip kitaplığa ekler ve ilkini ekrana koyar.</summary>
        void PickNew(string kind)
        {
            var dlg = new Microsoft.Win32.OpenFileDialog { Filter = FilterOf(kind), Multiselect = true };
            if (dlg.ShowDialog(w) != true) return;
            foreach (string f in dlg.FileNames.Where(ScenePack.Is)) ImportScene(f);
            string id = AddToLibrary(dlg.FileNames);
            if (id != null) Apply(id);
        }

        /// <summary>Seçili sahnenin dosyası: hazır fotoğraf ve video kartları kitaplığa ekler, ötekiler kendi dosyasını değiştirir.</summary>
        void Pick()
        {
            SceneDef d = eng.Find(sceneId);
            if (d == null || d.FileKind == null) return;
            if (Settings.OwnKinds.Contains(d.Id))
            {
                PickNew(d.Id);
                return;
            }
            var dlg = new Microsoft.Win32.OpenFileDialog { Filter = FilterOf(d.FileKind == "video" ? "video" : "foto") };
            if (dlg.ShowDialog(w) != true) return;
            set.SetFile(d.Id, dlg.FileName);
            if (d.Id == "yagmur") set.Set(d.Id, "uArka", new[] { 1f });
            if (d.Owned != null)
            {
                eng.Reload();
                Cards();
            }
            Inspector();
            Later();
        }

        readonly Dictionary<string, TextBlock> titles = new Dictionary<string, TextBlock>();

        /// <summary>Kitaplık öğesinin ad kutusu ve sahneyi resim olarak kaydeden düğme.</summary>
        void LibraryBox()
        {
            var box = F<TextBox>("AdGir");
            box.LostKeyboardFocus += delegate { Rename(box); };
            box.KeyDown += delegate(object s, System.Windows.Input.KeyEventArgs e)
            {
                if (e.Key == System.Windows.Input.Key.Escape)
                {
                    SceneDef d = eng.Find((string)box.Tag);
                    if (d != null) box.Text = d.Title;
                }
                else if (e.Key != System.Windows.Input.Key.Enter) return;
                e.Handled = true;
                Rename(box);
                box.SelectAll();
            };
            var b = F<Button>("ResimKaydet");
            b.Click += delegate { AskPicture(b); };
            var add = F<Button>("ListeyeEkle");
            add.Click += delegate { AddToListMenu(add, sceneId); };
            var share = F<Button>("Paylas");
            share.Click += delegate { AskPack(share); };
        }

        void Rename(TextBox box)
        {
            var id = box.Tag as string;
            SceneDef d = id == null ? null : eng.Find(id);
            if (d == null || d.Owned == null || box.Text.Trim() == d.Title) return;
            string typed = box.Text.Trim();
            set.RenameOwn(id, typed == Path.GetFileNameWithoutExtension(d.Owned) ? "" : typed);
            eng.Reload();
            Later();
            // Kartlar yeniden kurulmaz: kutudan çıkaran tıklama bir kartın üstünde olabilir.
            if (titles.ContainsKey(id)) titles[id].Text = d.Title;
            if ((string)box.Tag == id) box.Text = d.Title;
            Badges();
        }

        /// <summary>Adı dosya adı olarak kullanılabilecek hale getirir.</summary>
        internal static string FileNameOf(string title)
        {
            string n = string.Join("-", title.Split(Path.GetInvalidFileNameChars())).Trim(' ', '.', '-');
            return n == "" ? "WP MOTOR" : n;
        }

        void AskPicture(Button b)
        {
            SceneDef d = eng.Find(sceneId);
            if (d == null) return;
            var dlg = new Microsoft.Win32.SaveFileDialog
            {
                Filter = L.T("PNG resmi|*.png") + "|" + L.T("JPEG resmi|*.jpg"),
                FileName = FileNameOf(d.Title), InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)
            };
            if (dlg.ShowDialog(w) != true) return;
            SavePicture(d.Id, dlg.FileName, b);
        }

        void SavePicture(string id, string file, Button b)
        {
            b.IsEnabled = false;
            eng.SavePicture(id, file, delegate(string bad)
            {
                InWindow(delegate
                {
                    b.IsEnabled = true;
                    if (bad != null)
                    {
                        MessageBox.Show(w, L.F("Resim kaydedilemedi: {0}", bad), "WP MOTOR");
                        return;
                    }
                    b.Content = L.T("Kaydedildi");
                    var back = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(2.5) };
                    back.Tick += delegate
                    {
                        back.Stop();
                        b.Content = L.T("Resim olarak kaydet");
                    };
                    back.Start();
                });
            });
        }

        void DropOwn()
        {
            SceneDef d = eng.Find(sceneId);
            if (d == null || d.Owned == null) return;
            if (MessageBox.Show(w, L.F("“{0}” kitaplıktan kaldırılsın mı? Dosyanın kendisi silinmez.", d.Title), "WP MOTOR",
                MessageBoxButton.YesNo) != MessageBoxResult.Yes)
                return;
            RemoveOwn(d.Id);
        }

        void RemoveOwn(string id)
        {
            set.RemoveOwn(id);
            eng.Reload();
            eng.Nudge();
            Later();
            sceneId = Current();
            Cards();
            Inspector();
        }

        static string[] DropList(DragEventArgs e)
        {
            var f = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (f == null) return new string[0];
            return f.Where(delegate(string p)
            {
                return Directory.Exists(p) || KindOf(p) != null || Path.GetExtension(p).ToLowerInvariant() == ".glsl" || ScenePack.Is(p);
            }).ToArray();
        }

        /// <summary>Pencereye bırakılanlar: sahne dosyaları kendi sahnelere, fotoğraf, video ve klasörler kitaplığa girer.</summary>
        void UseFiles(string[] files)
        {
            bool scenes = false;
            foreach (string f in files)
                if (File.Exists(f) && Path.GetExtension(f).ToLowerInvariant() == ".glsl")
                {
                    Directory.CreateDirectory(Engine.UserDir);
                    File.Copy(f, Free(Path.GetFileNameWithoutExtension(f)));
                    scenes = true;
                }
            if (scenes) eng.Refresh();
            foreach (string f in files.Where(ScenePack.Is)) ImportScene(f);
            // Yağmurlu cam sahnesi açıkken bırakılan tek fotoğraf camın arkasına konur.
            if (sceneId == "yagmur" && files.Length == 1 && KindOf(files[0]) == "foto")
            {
                set.SetFile("yagmur", files[0]);
                set.Set("yagmur", "uArka", new[] { 1f });
                Inspector();
                Later();
                return;
            }
            string id = AddToLibrary(files);
            if (id == null) return;
            F<RadioButton>("SekGaleri").IsChecked = true;
            Apply(id);
        }

        // ---- uygulama kuralları ----
        static readonly string[] RuleDo = { "Duraklat", "Durdur, belleği boşalt", "Video sesini kıs" }, RuleWhen = { "Açıkken", "Öndeyken" };

        void ChangeRules(Action<List<AppRule>> edit)
        {
            var l = set.Rules.Select(delegate(AppRule r) { return new AppRule { App = r.App, Do = r.Do, When = r.When }; }).ToList();
            edit(l); // motor eski listeyi okuyor olabilir; yerinde değiştirilmez
            set.Rules = l;
            Later();
            eng.Nudge();
        }

        void RuleRows()
        {
            Head(L.T("Uygulama kuralları"));
            var rows = new List<FrameworkElement>();
            for (int i = 0; i < set.Rules.Count; i++)
            {
                int k = i;
                AppRule r = set.Rules[i];
                var line = new StackPanel { Orientation = Orientation.Horizontal };
                ComboBox act = Combo(RuleDo, r.Do, delegate(int v)
                {
                    ChangeRules(delegate(List<AppRule> l) { l[k].Do = v; });
                }), when = Combo(RuleWhen, r.When, delegate(int v)
                {
                    ChangeRules(delegate(List<AppRule> l) { l[k].When = v; });
                });
                when.Margin = new Thickness(0, 0, 8, 0);
                AutomationProperties.SetName(when, r.App + ", " + L.T("ne zaman"));
                AutomationProperties.SetName(act, r.App + ", " + L.T("ne yapsın"));
                var del = new Button { Style = (Style)w.FindResource("Metin"), Content = L.T("Kaldır"), Margin = new Thickness(10, 0, 0, 0) };
                AutomationProperties.SetName(del, L.F("{0} kuralını kaldır", r.App));
                del.Click += delegate
                {
                    ChangeRules(delegate(List<AppRule> l) { l.RemoveAt(k); });
                    AyarYenile();
                };
                line.Children.Add(when);
                line.Children.Add(act);
                line.Children.Add(del);
                rows.Add(Item(r.App, null, line));
            }
            var add = new Button { Content = L.T("Uygulama ekle") };
            add.Click += delegate { RuleMenu(add); };
            rows.Add(Item(L.T("Yeni kural"), L.T("Seçtiğin uygulama açıkken duvar kağıdı durur ya da videonun sesi kısılır."), add));
            Group(rows.ToArray());
        }

        void RuleMenu(Button from)
        {
            var m = new WF.ContextMenuStrip { Renderer = tray.ContextMenuStrip.Renderer };
            foreach (string app in OpenApps.List().Where(delegate(string a)
            {
                return set.Rules.All(delegate(AppRule r) { return r.App != a; });
            }))
            {
                string name = app;
                m.Items.Add(Item(name, false, delegate { AddRule(name); }));
            }
            if (m.Items.Count > 0) m.Items.Add(new WF.ToolStripSeparator());
            m.Items.Add(Item(L.T("Dosyadan seç…"), false, delegate
            {
                var d = new Microsoft.Win32.OpenFileDialog { Filter = L.T("Uygulamalar|*.exe") };
                if (d.ShowDialog(w) == true) AddRule(d.FileName);
            }));
            Point p = from.PointToScreen(new Point(0, from.ActualHeight));
            m.Show((int)p.X, (int)p.Y);
        }

        void AddRule(string app)
        {
            string name = AppRule.Plain(app);
            if (name == "" || set.Rules.Any(delegate(AppRule r) { return r.App == name; })) return;
            ChangeRules(delegate(List<AppRule> l) { l.Add(new AppRule { App = name }); });
            if (w != null) AyarYenile();
        }
    }
}
