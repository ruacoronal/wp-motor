using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using WF = System.Windows.Forms;

namespace WpMotor
{
    /// <summary>Ayarlar, Sahneler: çalma listeleri, sahne kuralları ve geçiş.</summary>
    partial class Ui
    {
        static readonly string[] TimeNames =
        {
            "Dakikada bir", "5 dakikada bir", "10 dakikada bir", "15 dakikada bir", "30 dakikada bir", "Saatte bir", "2 saatte bir", "4 saatte bir",
            "Günde bir"
        };
        string openList; // düzenlenen liste
        TextBlock smartNote;

        /// <summary>Kuralı ya da listeyi değiştirdikten sonra sayfa yeniden kurulur; klavye odağı aynı düğmede kalır.</summary>
        void Redraw(string focus)
        {
            double at = F<ScrollViewer>("AyarKaydir").VerticalOffset;
            AyarYenile();
            F<ScrollViewer>("AyarKaydir").ScrollToVerticalOffset(at);
            if (focus == null) return;
            app.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(delegate
            {
                Control c = w == null ? null : Tagged(page, focus);
                if (c != null) c.Focus();
            }));
        }

        static Control Tagged(DependencyObject at, string tag)
        {
            foreach (object o in LogicalTreeHelper.GetChildren(at))
            {
                var c = o as Control;
                if (c != null && tag.Equals(c.Tag) && c.IsEnabled) return c;
                var d = o as DependencyObject;
                c = d == null ? null : Tagged(d, tag);
                if (c != null) return c;
            }
            return null;
        }

        Button Small(string text, string name, string tag, Action go)
        {
            var b = new Button { Style = (Style)w.FindResource("Metin"), Content = text, Margin = new Thickness(6, 0, 0, 0), Tag = tag };
            AutomationProperties.SetName(b, name);
            b.Click += delegate { go(); };
            return b;
        }

        static StackPanel Line(params UIElement[] all)
        {
            var p = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (UIElement e in all) p.Children.Add(e);
            return p;
        }

        TextBlock Blurb(string text)
        {
            return new TextBlock
            {
                Text = text, Foreground = Br("Soluk"), FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(18, 0, 18, 14)
            };
        }

        string PickTitle(string pick)
        {
            if (!pick.StartsWith(SceneRule.ListMark))
            {
                SceneDef d = eng.Find(pick);
                return d == null ? L.T("Sahne yok") : d.Title;
            }
            Playlist p = set.ListOf(pick.Substring(SceneRule.ListMark.Length));
            return p == null ? L.T("Liste yok") : ListTitle(p);
        }

        static string ListTitle(Playlist p) { return p.Name.Trim() == "" ? L.T("Adsız liste") : p.Name; }

        // ---- geçiş ----
        void FadeRows()
        {
            Group(Item(L.T("Geçiş"), L.T("Bir sahneden ötekine nasıl geçileceği."), Combo(Fades.Names, set.Fade, delegate(int i)
            {
                set.Fade = i;
                Later();
            })), Item(L.T("Geçiş süresi"), null, Slide(.3, 6, set.FadeTime, delegate(double v) { return L.F("{0:0.0} sn", v); }, delegate(double v)
            {
                set.FadeTime = (float)v;
                Later();
            })));
        }

        // ---- çalma listeleri ----
        /// <summary>Hangi ekranda hangi listenin çaldığı.</summary>
        void ListPlaces(StackPanel to)
        {
            if (set.Lists.Count == 0)
            {
                to.Children.Add(Blurb(L.T("Önce aşağıdan bir liste oluştur. Galerideki sahneleri de listeye ekleyebilirsin.")));
                return;
            }
            string[] names = new[] { L.T("Liste yok") }.Concat(set.Lists.Select(ListTitle)).ToArray();
            var places = new List<KeyValuePair<string, string>>();
            if (set.SameOnAll) places.Add(new KeyValuePair<string, string>("*", L.T("Tüm ekranlar")));
            else
                foreach (MonitorInfo m in MonitorInfo.All())
                    places.Add(new KeyValuePair<string, string>(m.Id, m.Label));
            foreach (KeyValuePair<string, string> p in places)
            {
                string k = p.Key;
                Playlist now = set.ListFor(k);
                Under(to, Item(p.Value, null, Combo(names, now == null ? 0 : set.Lists.IndexOf(now) + 1, delegate(int i)
                {
                    set.PutListOn(k, i < 1 ? null : set.Lists[i - 1].Id);
                    Later();
                })));
            }
        }

        void ListRows()
        {
            Head(L.T("Çalma listeleri"));
            var rows = new List<FrameworkElement>();
            foreach (Playlist p in set.Lists)
            {
                string id = p.Id;
                bool open = openList == id;
                string about = L.F("{0} sahne", p.Items.Count) + ", " + L.T(TimeNames[TimeOf(p.Minutes)]).ToLower(L.Culture) + ", "
                    + L.T(p.Random ? "Karışık" : "Sırayla").ToLower(L.Culture);
                var box = new StackPanel();
                box.Children.Add(Item(ListTitle(p), about,
                    Line( Small(open ? L.T("Kapat") : L.T("Düzenle"), (open ? L.T("Kapat") : L.T("Düzenle")) + ", " + ListTitle(p), "ac" + id,
                    delegate
                {
                    openList = open ? null : id;
                    Redraw("ac" + id);
                }), Small(L.T("Sil"), L.F("{0} listesini sil", ListTitle(p)), "sil" + id, delegate
                {
                    if (set.Lists.First(delegate(Playlist q) { return q.Id == id; }).Items.Count > 0
                        && MessageBox.Show(w, L.F("“{0}” listesi silinsin mi? Sahnelerin kendisi silinmez.", ListTitle(p)), "WP MOTOR",
                        MessageBoxButton.YesNo) != MessageBoxResult.Yes)
                        return;
                    set.RemoveList(id);
                    Later();
                    Redraw("yeniListe");
                }))));
                if (open) ListEditor(box, p);
                rows.Add(box);
            }
            var add = new Button { Content = L.T("Yeni liste"), Tag = "yeniListe" };
            add.Click += delegate
            {
                openList = NewList(null);
                Redraw("ad" + openList);
            };
            rows.Add(Item(L.T("Yeni liste"), L.T("Seçtiğin sahneler sırayla ya da karışık gösterilir."), add));
            Group(rows.ToArray());
        }

        /// <summary>Boş adlı liste açar. İlk liste, hiçbir yerde liste çalmıyorsa hemen takılır.</summary>
        string NewList(string scene)
        {
            int n = set.Lists.Count + 1;
            string name;
            do name = L.F("Liste {0}", n++);
            while (set.Lists.Any(delegate(Playlist q) { return q.Name == name; }));
            Playlist p = set.AddList(name);
            if (scene != null) set.EditList(p.Id, delegate(Playlist q) { q.Items.Add(scene); });
            if (set.ListOn.Count == 0)
                foreach (string k in set.SameOnAll ? new[] { "*" } : MonitorInfo.All().Select(delegate(MonitorInfo m) { return m.Id; }).ToArray())
                    set.PutListOn(k, p.Id);
            Later();
            return p.Id;
        }

        static int TimeOf(int minutes)
        {
            int best = 0;
            for (int i = 0; i < Playlist.Times.Length; i++)
                if (Playlist.Times[i] <= minutes) best = i;
            return best;
        }

        void ListEditor(StackPanel to, Playlist p)
        {
            string id = p.Id;
            var name = new TextBox { Style = (Style)w.FindResource("Girdi"), Text = p.Name, Width = 240, MaxLength = 60, Tag = "ad" + id };
            name.TextChanged += delegate
            {
                set.EditList(id, delegate(Playlist q) { q.Name = name.Text; });
                Later();
            };
            Under(to, Item(L.T("Adı"), null, name));
            Under(to, Item(L.T("Ne sıklıkta"), null, Combo(TimeNames, TimeOf(p.Minutes), delegate(int i)
            {
                set.EditList(id, delegate(Playlist q) { q.Minutes = Playlist.Times[i]; });
                Later();
            })));
            Under(to, Item(L.T("Sıra"), L.T("Karışıkta liste bitmeden hiçbir sahne yinelenmez."),
                Combo(new[] { "Sırayla", "Karışık" }, p.Random ? 1 : 0, delegate(int i)
            {
                set.EditList(id, delegate(Playlist q) { q.Random = i == 1; });
                Later();
            })));
            Under(to, Item(L.T("Geçiş"), null, Combo(new[] { "Genel ayardaki gibi" }.Concat(Fades.Names).ToArray(), p.Fade + 1, delegate(int i)
            {
                set.EditList(id, delegate(Playlist q) { q.Fade = i - 1; });
                Later();
            })));
            for (int i = 0; i < p.Items.Count; i++)
            {
                int k = i;
                SceneDef d = eng.Find(p.Items[i]);
                string title = d == null ? L.T("Sahne yok") : d.Title;
                Button up = Small("\uE70E", L.F("{0}, yukarı al", title), "yukari" + id + k, delegate { MoveItem(id, k, -1); }),
                    down = Small("\uE70D", L.F("{0}, aşağı al", title), "asagi" + id + k, delegate
                {
                    MoveItem(id, k, 1);
                });
                up.FontFamily = down.FontFamily = IconFont;
                up.IsEnabled = k > 0;
                down.IsEnabled = k < p.Items.Count - 1;
                Under(to, Item((k + 1) + ".  " + title, null,
                    Line(up, down, Small(L.T("Çıkar"), L.F("{0}, listeden çıkar", title), "cikar" + id + k, delegate
                {
                    set.EditList(id, delegate(Playlist q) { q.Items.RemoveAt(k); });
                    Later();
                    Redraw(p.Items.Count > 1 ? "cikar" + id + Math.Min(k, p.Items.Count - 2) : "ekle" + id);
                }))));
            }
            var add = new Button { Content = L.T("Sahne ekle"), Tag = "ekle" + id };
            add.Click += delegate
            {
                SceneMenu(add, delegate(string scene)
                {
                    set.EditList(id, delegate(Playlist q) { q.Items.Add(scene); });
                    Later();
                    Redraw("ekle" + id);
                }, set.ListOf(id).Items, set.ListOf(id).Items.Count >= Playlist.MaxItems);
            };
            Under(to, Item(L.T("Sahne ekle"), p.Items.Count < 2 ? L.T("Değişmesi için listede en az iki sahne olmalı.") : null, add));
        }

        void MoveItem(string list, int at, int by)
        {
            set.EditList(list, delegate(Playlist q)
            {
                string s = q.Items[at];
                q.Items.RemoveAt(at);
                q.Items.Insert(at + by, s);
            });
            Later();
            int to = at + by, last = set.ListOf(list).Items.Count - 1;
            Redraw((by < 0 && to > 0 || to == last ? "yukari" : "asagi") + list + to);
        }

        /// <summary>Gösterilebilen sahnelerin menüsü. Listede olanlar işaretli görünür ama yine eklenebilir.</summary>
        void SceneMenu(FrameworkElement from, Action<string> pick, ICollection<string> marked, bool full)
        {
            var m = new WF.ContextMenuStrip { Renderer = tray.ContextMenuStrip.Renderer };
            foreach (SceneDef d in eng.Scenes.Where(eng.Showable))
            {
                string id = d.Id;
                WF.ToolStripMenuItem i = Item(d.Title, marked.Contains(id), delegate { pick(id); });
                i.Enabled = !full;
                m.Items.Add(i);
            }
            Below(m, from);
        }

        static void Below(WF.ContextMenuStrip m, FrameworkElement from)
        {
            m.Closed += delegate { m.BeginInvoke(new Action(m.Dispose)); };
            Point p = from.PointToScreen(new Point(0, from.ActualHeight));
            m.Show((int)p.X, (int)p.Y);
        }

        /// <summary>Galerideki "Listeye ekle" düğmesi.</summary>
        void AddToListMenu(FrameworkElement from, string scene)
        {
            var m = new WF.ContextMenuStrip { Renderer = tray.ContextMenuStrip.Renderer };
            foreach (Playlist p in set.Lists)
            {
                string id = p.Id;
                bool has = p.Items.Contains(scene);
                WF.ToolStripMenuItem i = Item(ListTitle(p), has, delegate
                {
                    set.EditList(id, delegate(Playlist q)
                    {
                        if (has) q.Items.RemoveAll(delegate(string s) { return s == scene; });
                        else q.Items.Add(scene);
                    });
                    Later();
                });
                i.Enabled = has || p.Items.Count < Playlist.MaxItems;
                m.Items.Add(i);
            }
            if (m.Items.Count > 0) m.Items.Add(new WF.ToolStripSeparator());
            m.Items.Add(Item(L.T("Yeni liste"), false, delegate
            {
                openList = NewList(scene);
                F<RadioButton>("SekAyar").IsChecked = true;
                navs["sahne"].IsChecked = false;
                AyarSec("sahne");
            }));
            Below(m, from);
        }

        // ---- kurallar ----
        void ChangeSceneRules(string focus, Action<List<SceneRule>> edit)
        {
            List<SceneRule> l = set.SceneRules.ConvertAll(delegate(SceneRule r) { return r.Copy(); });
            edit(l);
            set.SceneRules = l;
            Later();
            Weather.Kick();
            if (focus != null) Redraw(focus);
        }

        void SceneRuleRows(StackPanel to)
        {
            to.Children.Add(Blurb(L.T("Kurallara yukarıdan aşağı bakılır, tutan ilk kural sahneyi seçer. Hiçbiri tutmazsa kendi seçtiğin sahne kalır.")));
            smartNote = Blurb("");
            smartNote.Foreground = Br("Yazi");
            smartNote.FontSize = 13;
            to.Children.Add(smartNote);
            SmartText();
            List<SceneDef> scenes = eng.Scenes.Where(eng.Showable).ToList();
            for (int i = 0; i < set.SceneRules.Count; i++)
            {
                int k = i;
                SceneRule r = set.SceneRules[i];
                string[] values = SceneRule.Values(r.Kind);
                string kind = L.T(SceneRule.KindNames[Array.IndexOf(SceneRule.Kinds, r.Kind)]),
                    title = r.Kind == "uygulama" ? L.F("{0} açık", r.Value) : kind;
                var line = Line();
                if (values != null)
                {
                    ComboBox v = Combo(values, r.Index, delegate(int n)
                    {
                        ChangeSceneRules(null, delegate(List<SceneRule> l) { l[k].Value = n.ToString(); });
                    });
                    v.Margin = new Thickness(0, 0, 8, 0);
                    AutomationProperties.SetName(v, kind);
                    line.Children.Add(v);
                }
                var ids = scenes.Select(delegate(SceneDef d) { return d.Id; }).ToList();
                List<string> names = scenes.Select(delegate(SceneDef d) { return d.Title; }).ToList();
                foreach (Playlist p in set.Lists)
                {
                    ids.Add(SceneRule.ListMark + p.Id);
                    names.Add(L.F("Liste: {0}", ListTitle(p)));
                }
                if (!ids.Contains(r.Pick))
                {
                    ids.Insert(0, r.Pick);
                    names.Insert(0, PickTitle(r.Pick));
                }
                ComboBox pick = Combo(names.ToArray(), ids.IndexOf(r.Pick), delegate(int n)
                {
                    ChangeSceneRules(null, delegate(List<SceneRule> l) { l[k].Pick = ids[n]; });
                });
                pick.MaxWidth = 190;
                AutomationProperties.SetName(pick, title + ", " + L.T("gösterilecek sahne"));
                line.Children.Add(pick);
                Button up = Small("\uE70E", L.F("{0}, yukarı al", title), "kural" + k, delegate
                {
                    ChangeSceneRules("kural" + (k - 1), delegate(List<SceneRule> l) { l.Reverse(k - 1, 2); });
                });
                up.FontFamily = IconFont;
                up.IsEnabled = k > 0;
                up.ToolTip = L.T("Yukarı al");
                line.Children.Add(up);
                line.Children.Add(Small(L.T("Kaldır"), L.F("{0} kuralını kaldır", title), "kuralSil" + k, delegate
                {
                    ChangeSceneRules(set.SceneRules.Count > 1 ? "kuralSil" + Math.Min(k, set.SceneRules.Count - 2) : "kuralYeni",
                        delegate(List<SceneRule> l)
                    {
                        l.RemoveAt(k);
                    });
                }));
                Under(to, Item(title, null, line));
                AutomationProperties.SetName(line, title);
            }
            var add = new Button { Content = L.T("Kural ekle"), Tag = "kuralYeni" };
            add.Click += delegate { SceneRuleMenu(add); };
            Under(to, Item(L.T("Yeni kural"), L.T("Hava durumu kuralı eklersen tahmin Open-Meteo.com'dan alınır."), add));
        }

        void SceneRuleMenu(Button from)
        {
            var m = new WF.ContextMenuStrip { Renderer = tray.ContextMenuStrip.Renderer };
            for (int i = 0; i < SceneRule.Kinds.Length; i++)
            {
                string kind = SceneRule.Kinds[i];
                if (kind != "uygulama")
                {
                    string now = kind == "hava" ? "3" : kind == "gunes" ? "3" : Facts.SeasonOf(DateTime.Now, Weather.Lat).ToString();
                    m.Items.Add(Item(L.T(SceneRule.KindNames[i]), false, delegate { AddSceneRule(kind, now); }));
                    continue;
                }
                WF.ToolStripMenuItem apps = Item(L.T(SceneRule.KindNames[i]), false, null);
                apps.DropDown.Renderer = m.Renderer;
                foreach (string app in OpenApps.List())
                {
                    string name = app;
                    apps.DropDownItems.Add(Item(name, false, delegate { AddSceneRule(kind, name); }));
                }
                if (apps.DropDownItems.Count > 0) apps.DropDownItems.Add(new WF.ToolStripSeparator());
                apps.DropDownItems.Add(Item(L.T("Dosyadan seç…"), false, delegate
                {
                    var d = new Microsoft.Win32.OpenFileDialog { Filter = L.T("Uygulamalar|*.exe") };
                    if (d.ShowDialog(w) == true) AddSceneRule(kind, d.FileName);
                }));
                m.Items.Add(apps);
            }
            Below(m, from);
        }

        /// <summary>Yeni kural en üste gelir; sahnesi ilk anda şu anki sahnedir, satırdan değiştirilir.</summary>
        void AddSceneRule(string kind, string value)
        {
            var r = new SceneRule { Kind = kind, Value = value, Pick = Current() };
            if (!r.Fix()) return;
            ChangeSceneRules(w == null ? null : "kuralSil0", delegate(List<SceneRule> l) { l.Insert(0, r); });
        }

        /// <summary>Hangi kuralın neden seçtiği.</summary>
        void SmartText()
        {
            if (smartNote == null) return;
            List<SceneRule> all = set.SceneRules;
            SmartState s = eng.Smart;
            string t;
            if (all.Count == 0) t = L.T("Daha kural yok.");
            else if (s.Holds.Length != all.Count) t = L.T("Kurallara bakılıyor…");
            else if (s.Win < 0) t = L.T("Şu an hiçbir kural tutmuyor; kendi seçtiğin sahne gösteriliyor.");
            else
            {
                t = L.F("Şu an “{0}” gösteriliyor, çünkü {1}.", PickTitle(all[s.Win].Pick), Facts.Why(all[s.Win]));
                string[] below = all.Where(delegate(SceneRule r, int i) { return i != s.Win && s.Holds[i]; }).Select(Facts.Why).ToArray();
                if (below.Length > 0) t += " " + L.F("Tutan ama sırası geride kalan: {0}.", string.Join(", ", below));
            }
            if (s.NoSky) t += " " + L.T("Hava durumu bilinmediği için hava kuralları atlanıyor.");
            if (smartNote.Text != t) smartNote.Text = t;
        }
    }
}
