using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;

namespace WpMotor
{
    /// <summary>Widget düzenleri ve yeni widget'ların seçenek kutuları.</summary>
    partial class Ui
    {
        string openLayout, autoLayout; // düzenlenen satır; saate göre en son açılan
        DispatcherTimer layoutTick;

        // ---- düzenler ----
        /// <summary>Kullanılan düzenin masaüstündeki son halini saklar. Düzeni olmayan widget'lar kaybolmasın diye adlı bir kopya olur.</summary>
        void StoreLayout()
        {
            WLayout now = set.LayoutOf(set.LayoutOn);
            if (now == null)
            {
                if (set.Widgets.Count == 0 || set.Layouts.Count == 0) return;
                now = new WLayout { Name = L.T("Önceki düzen") };
                set.Layouts = new List<WLayout>(set.Layouts) { now };
            }
            now.Widgets = Layouts.Clone(set.Widgets);
        }

        void SwitchLayout(string id)
        {
            WLayout to = set.LayoutOf(id);
            if (to == null || id == set.LayoutOn) return;
            StoreLayout();
            set.Widgets = Layouts.Clone(to.Widgets);
            set.LayoutOn = id;
            undo.Clear(); // geri alma başka düzenin widget'larını buna karıştırmasın
            redo.Clear();
            undoNow = LayoutState();
            WChanged();
            Weather.Kick();
            Feeds.Kick();
            eng.Nudge();
            if (w == null) return;
            WFrames();
            WSelect(null);
        }

        /// <summary>Saate göre geçiş yalnızca aralık değişince olur; arada elle seçilen düzene dokunulmaz.</summary>
        internal void LayoutByTime(DateTime now)
        {
            if (!set.LayoutAuto) return;
            WLayout l = set.Layouts.FirstOrDefault(delegate(WLayout q) { return q.Covers(now.Hour * 60 + now.Minute); });
            string id = l == null ? "" : l.Id;
            if (id == autoLayout) return;
            autoLayout = id;
            if (l != null) SwitchLayout(id);
        }

        void LayoutClock()
        {
            if (layoutTick == null) layoutTick = Timer(10000, delegate { LayoutByTime(DateTime.Now); });
            layoutTick.IsEnabled = set.LayoutAuto;
            autoLayout = null;
            LayoutByTime(DateTime.Now);
        }

        void SaveLayout()
        {
            string name;
            int n = set.Layouts.Count + 1;
            do name = L.F("Düzen {0}", n++);
            while (set.Layouts.Any(delegate(WLayout q) { return q.Name == name; }));
            WLayout old = set.LayoutOf(set.LayoutOn);
            if (old != null) StoreLayout();
            var l = new WLayout { Name = name, Widgets = Layouts.Clone(set.Widgets) };
            set.Layouts = new List<WLayout>(set.Layouts) { l };
            set.LayoutOn = openLayout = l.Id;
            Later();
            WInspect();
            FocusIn(F<StackPanel>("WAyar"), "duzenAd");
        }

        void FocusIn(DependencyObject root, string tag)
        {
            app.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(delegate
            {
                Control c = w == null ? null : Tagged(root, tag);
                if (c == null) return;
                c.Focus();
                if (c is TextBox) ((TextBox)c).SelectAll();
            }));
        }

        static string LayoutTitle(WLayout l) { return l.Name.Trim() == "" ? L.T("Adsız düzen") : l.Name; }
        static string Clock(int minute) { return DateTime.Today.AddMinutes(minute).ToString("t", L.Culture); }

        void LayoutRows(StackPanel p)
        {
            var all = new StackPanel();
            foreach (WLayout q in set.Layouts)
            {
                WLayout l = q;
                bool on = set.LayoutOn == l.Id, open = openLayout == l.Id;
                var text = new StackPanel();
                text.Children.Add(new TextBlock { Text = LayoutTitle(l), FontWeight = FontWeights.SemiBold,
                    TextTrimming = TextTrimming.CharacterEllipsis, Foreground = Br(on ? "Vurgu" : "Yazi") });
                string sub = (on ? L.T("Kullanılıyor") : L.F("{0} widget", l.Widgets.Count))
                    + (l.Timed ? ", " + Clock(l.From) + " - " + Clock(l.To) : "");
                text.Children.Add(new TextBlock { Text = sub, Foreground = Br("Soluk"), FontSize = 11.5 });
                var row = new DockPanel();
                Button edit = Small(open ? L.T("Kapat") : L.T("Düzenle"), LayoutTitle(l) + ", " + (open ? L.T("Kapat") : L.T("Düzenle")),
                    "duzen" + l.Id, delegate
                {
                    openLayout = open ? null : l.Id;
                    WInspect();
                    FocusIn(F<StackPanel>("WAyar"), "duzen" + l.Id);
                });
                DockPanel.SetDock(edit, Dock.Right);
                row.Children.Add(edit);
                var go = new Button { Style = (Style)w.FindResource("Satir"), Content = text };
                AutomationProperties.SetName(go, L.F("{0} düzenine geç", LayoutTitle(l)) + ", " + sub);
                go.Click += delegate { SwitchLayout(l.Id); };
                row.Children.Add(go);
                all.Children.Add(row);
                if (open) LayoutEditor(all, l);
            }
            if (set.Layouts.Count > 0)
            {
                var auto = new CheckBox { Content = L.T("Saate göre geç"), IsChecked = set.LayoutAuto, Margin = new Thickness(0, 10, 0, 0) };
                AutomationProperties.SetHelpText(auto, L.T("Saat aralığı olan düzen, aralığı başlayınca açılır."));
                auto.Click += delegate
                {
                    set.LayoutAuto = auto.IsChecked == true;
                    LayoutClock();
                    Later();
                    WInspect();
                };
                all.Children.Add(auto);
            }
            var acts = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) };
            var save_ = new Button
            {
                Content = L.T("Şu ankini kaydet"), Margin = new Thickness(0, 0, 8, 8), IsEnabled = set.Layouts.Count < Layouts.MaxLayouts
            };
            save_.Click += delegate { SaveLayout(); };
            var import = new Button { Content = L.T("İçe aktar"), IsEnabled = save_.IsEnabled, Margin = new Thickness(0, 0, 8, 8) };
            import.Click += delegate
            {
                var d = new Microsoft.Win32.OpenFileDialog { Filter = L.T("WP MOTOR widget düzeni|*.json") };
                if (d.ShowDialog(w) == true) ImportLayout(d.FileName);
            };
            acts.Children.Add(save_);
            acts.Children.Add(import);
            all.Children.Add(acts);
            WRow(p, L.T("Düzenlerim"), all);
        }

        void LayoutEditor(StackPanel to, WLayout l)
        {
            var box = new StackPanel { Margin = new Thickness(10, 8, 0, 12) };
            var name = new TextBox { Style = (Style)w.FindResource("Girdi"), Text = l.Name, MaxLength = 60, Tag = "duzenAd" };
            name.TextChanged += delegate
            {
                l.Name = name.Text;
                Later();
            };
            AutomationProperties.SetName(name, L.T("Düzenin adı"));
            box.Children.Add(name);
            var times = new[] { L.T("Saat yok") }.Concat(Enumerable.Range(0, 48).Select(delegate(int i) { return Clock(i * 30); })).ToArray();
            Func<int, string, Action<int>, ComboBox> time = delegate(int now, string label, Action<int> put)
            {
                ComboBox c = Combo(times, now < 0 ? 0 : now / 30 + 1, delegate(int i)
                {
                    put(i < 1 ? -1 : (i - 1) * 30);
                    autoLayout = null;
                    LayoutByTime(DateTime.Now);
                    Later();
                });
                c.MinWidth = 0;
                c.Width = 112;
                AutomationProperties.SetName(c, label);
                return c;
            };
            ComboBox from = time(l.From, L.T("Başlangıç saati"), delegate(int v) { l.From = v; }),
                until = time(l.To, L.T("Bitiş saati"), delegate(int v)
            {
                l.To = v;
            });
            StackPanel line = Line(from, new TextBlock { Text = "-", Margin = new Thickness(8, 0, 8, 0),
                VerticalAlignment = VerticalAlignment.Center }, until);
            line.Margin = new Thickness(0, 8, 0, 8);
            box.Children.Add(line);
            var export = new Button
            {
                Content = L.T("Dışa aktar"), Margin = new Thickness(0, 0, 8, 0),
                ToolTip = L.T("Notların, işlerin, adreslerin ve dosya yolların dosyaya girmez.")
            };
            export.Click += delegate
            {
                var d = new Microsoft.Win32.SaveFileDialog
                {
                    Filter = L.T("WP MOTOR widget düzeni|*.json"), FileName = FileNameOf(LayoutTitle(l)) + ".json"
                };
                if (d.ShowDialog(w) != true) return;
                if (set.LayoutOn == l.Id) StoreLayout();
                Write(d.FileName, Layouts.Export(l));
            };
            var del = new Button { Content = L.T("Sil"), Foreground = Br("Hata") };
            AutomationProperties.SetName(del, L.F("{0} düzenini sil", LayoutTitle(l)));
            del.Click += delegate
            {
                if (MessageBox.Show(w, L.F("“{0}” düzeni silinsin mi? Masaüstündeki widget'lar yerinde kalır.", LayoutTitle(l)), "WP MOTOR",
                    MessageBoxButton.YesNo) == MessageBoxResult.Yes)
                    DropLayout(l.Id);
            };
            box.Children.Add(Line(export, del));
            to.Children.Add(box);
        }

        void DropLayout(string id)
        {
            set.Layouts = set.Layouts.Where(delegate(WLayout q) { return q.Id != id; }).ToList();
            if (set.LayoutOn == id) set.LayoutOn = null;
            if (set.Layouts.Count == 0) set.LayoutAuto = false;
            Later();
            WInspect();
        }

        void ImportLayout(string file)
        {
            WLayout l = null;
            try { l = Layouts.Read(file); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            if (l == null)
            {
                MessageBox.Show(w, L.T("Bu dosya WP MOTOR widget düzeni değil."), "WP MOTOR");
                return;
            }
            AddLayout(l);
        }

        /// <summary>İçe aktarılan düzen listeye girer ama masaüstüne kendiliğinden konmaz.</summary>
        void AddLayout(WLayout l)
        {
            if (l.Name == "") l.Name = L.T("Adsız düzen");
            set.Layouts = new List<WLayout>(set.Layouts) { l };
            openLayout = null;
            Later();
            WInspect();
        }

        void Write(string file, string text)
        {
            try { File.WriteAllText(file, text, new UTF8Encoding(false)); }
            catch (Exception e)
            {
                if (!(e is IOException) && !(e is UnauthorizedAccessException)) throw;
                MessageBox.Show(w, L.F("Dosya kaydedilemedi: {0}", e.Message), "WP MOTOR");
            }
        }

        // ---- yeni seçenek türleri ----
        void Applied(WidgetCfg c, string key, string v)
        {
            c.Set(key, v);
            Feeds.Kick();
            eng.Nudge();
            eng.RaiseChanged();
        }

        /// <summary>Masaüstünde fareyle yapılan işlerin penceredeki karşılığı; klavye ve ekran okuyucuyla kullanılabilir.</summary>
        bool WMore(StackPanel p, WidgetCfg c, WOpt o)
        {
            if (o.Kind == "link")
            {
                var t = new TextBox { Style = (Style)w.FindResource("Girdi"), Text = c.Get(o.Key), Tag = "https://", MaxLength = 1000 };
                t.LostKeyboardFocus += delegate { if (t.Text.Trim() != c.Get(o.Key)) Applied(c, o.Key, t.Text.Trim()); };
                t.KeyDown += delegate(object s, System.Windows.Input.KeyEventArgs e)
                {
                    if (e.Key == System.Windows.Input.Key.Enter && t.Text.Trim() != c.Get(o.Key))
                        Applied(c, o.Key, t.Text.Trim());
                };
                AutomationProperties.SetName(t, L.T(o.Label));
                WRow(p, L.T(o.Label), t);
                p.Children.Add(new TextBlock { Text = L.T("Yalnızca yazdığın adrese bağlanır, yarım saatte bir yeniler."), Foreground = Br("Soluk"),
                    TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, -8, 0, 18) });
                return true;
            }
            if (o.Kind == "folder")
            {
                string now = c.Get(o.Key);
                var line = Line(PlainButton(L.T("Klasör seç"), delegate { PickFolder(c, o); }));
                if (now != "")
                    line.Children.Add(Small(L.T("Kaldır"), L.T(o.Label) + ", " + L.T("Kaldır"), null, delegate { Applied(c, o.Key, ""); }));
                WRow(p, L.T(o.Label) + ": " + (now == "" ? L.T("seçilmedi") : Path.GetFileName(now.TrimEnd('\\'))), line);
                return true;
            }
            if (o.Kind == "apps")
            {
                var all = new StackPanel();
                List<string> l = Sheet.Lines(c.Get(o.Key));
                for (int i = 0; i < l.Count; i++)
                {
                    int k = i;
                    all.Children.Add(Row(Icons.NameOf(l[i]), Small(L.T("Kaldır"), L.F("{0}, kaldır", Icons.NameOf(l[i])), null, delegate
                    {
                        DropApp(c, k);
                    })));
                }
                Button add = PlainButton(L.T("Kısayol ekle"), delegate { PickApp(c); });
                add.IsEnabled = l.Count < 16;
                all.Children.Add(add);
                WRow(p, L.T(o.Label), all);
                return true;
            }
            if (o.Kind != "habits") return false;
            var box = new StackPanel();
            List<Habit> habits = Habit.Read(c.Get(o.Key));
            for (int i = 0; i < habits.Count; i++)
            {
                int k = i;
                var done = new CheckBox
                {
                    Content = habits[i].Name, IsChecked = habits[i].Done(DateTime.Today), VerticalAlignment = VerticalAlignment.Center
                };
                AutomationProperties.SetName(done, L.F("{0}, bugün yapıldı", habits[i].Name));
                done.Click += delegate { eng.HabitDay(c, k, 0); };
                box.Children.Add(Row(done, Small(L.T("Kaldır"), L.F("{0}, kaldır", habits[i].Name), null, delegate
                {
                    eng.HabitName(c, k, "");
                })));
            }
            var name = new TextBox { Style = (Style)w.FindResource("Girdi"), Tag = L.T("Yeni alışkanlık"), Width = 170, MaxLength = 60 };
            AutomationProperties.SetName(name, L.T("Yeni alışkanlık"));
            Action put = delegate { if (name.Text.Trim() != "") eng.HabitName(c, habits.Count, name.Text); };
            name.KeyDown += delegate(object s, System.Windows.Input.KeyEventArgs e) { if (e.Key == System.Windows.Input.Key.Enter) put(); };
            Button plus = PlainButton(L.T("Ekle"), put);
            plus.Margin = new Thickness(8, 0, 0, 0);
            StackPanel last = Line(name, plus);
            last.Margin = new Thickness(0, 6, 0, 0);
            box.Children.Add(last);
            WRow(p, L.T("Bugün"), box);
            return true;
        }

        static Button PlainButton(string text, Action go)
        {
            var b = new Button { Content = text, HorizontalAlignment = HorizontalAlignment.Left };
            b.Click += delegate { go(); };
            return b;
        }

        FrameworkElement Row(object left, Button right)
        {
            var d = new DockPanel { MinHeight = 32 };
            DockPanel.SetDock(right, Dock.Right);
            d.Children.Add(right);
            var e = left as UIElement;
            d.Children.Add(e ?? new TextBlock { Text = (string)left, VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis });
            return d;
        }

        void PickFolder(WidgetCfg c, WOpt o)
        {
            using (var d = new System.Windows.Forms.FolderBrowserDialog { Description = L.T(o.Label), SelectedPath = c.Get(o.Key),
                ShowNewFolderButton = false })
                if (d.ShowDialog() == System.Windows.Forms.DialogResult.OK) Applied(c, o.Key, d.SelectedPath);
        }

        /// <summary>Kısayolun kendisi eklenir, gösterdiği program değil; böylece simgesi ve açılış ayarları korunur.</summary>
        void PickApp(WidgetCfg c)
        {
            using (var d = new System.Windows.Forms.OpenFileDialog { Filter = L.T("Programlar|*.exe;*.lnk;*.url") + "|" + L.T("Bütün dosyalar|*.*"),
                DereferenceLinks = false, Multiselect = true,
                InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms) })
                if (d.ShowDialog() == System.Windows.Forms.DialogResult.OK) AddApps(c, d.FileNames);
        }

        void AddApps(WidgetCfg c, IEnumerable<string> files)
        {
            Applied(c, "yollar", string.Join("\n",
                Sheet.Lines(c.Get("yollar")).Concat(files).Distinct(StringComparer.OrdinalIgnoreCase).Take(16) .ToArray()));
        }

        void DropApp(WidgetCfg c, int n)
        {
            List<string> l = Sheet.Lines(c.Get("yollar"));
            if (n < l.Count) l.RemoveAt(n);
            Applied(c, "yollar", string.Join("\n", l.ToArray()));
        }
    }
}
