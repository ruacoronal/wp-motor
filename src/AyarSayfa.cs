using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace WpMotor
{
    /// <summary>Ayarlar sekmesi: solda bölümler, sağda gruplanmış satırlar.</summary>
    partial class Ui
    {
        readonly Dictionary<string, RadioButton> navs = new Dictionary<string, RadioButton>();
        TextBlock havaDurum;
        Button konumAc;
        StackPanel page;
        void AyarSec(string id) { navs[id].IsChecked = true; }

        void SettingsPage()
        {
            page = F<StackPanel>("Ayarlar");
            var nav = F<StackPanel>("AyarBolum");
            Action<string, string, string, Action> add = delegate(string id, string icon, string name, Action build)
            {
                var row = new StackPanel { Orientation = Orientation.Horizontal };
                var ic = Icon(icon, 15);
                ic.Width = 20;
                ic.Margin = new Thickness(0, 0, 11, 0);
                row.Children.Add(ic);
                row.Children.Add(new TextBlock { Text = name, VerticalAlignment = VerticalAlignment.Center });
                var r = new RadioButton { Style = (Style)w.FindResource("Gezin"), Content = row, GroupName = "ayar" };
                AutomationProperties.SetName(r, name);
                r.Checked += delegate
                {
                    section = build;
                    AyarYenile();
                    F<ScrollViewer>("AyarKaydir").ScrollToTop();
                };
                navs[id] = r;
                nav.Children.Add(r);
            };
            add("ekran", "\uE7F4", L.T("Ekranlar"), Ekranlar);
            add("goruntu", "\uE790", L.T("Görüntü"), Goruntu);
            add("sahne", "\uE8B9", L.T("Sahneler"), Sahneler);
            add("konum", "\uE81D", L.T("Konum ve hava"), Konum);
            add("guc", "\uE945", L.T("Performans"), Guc);
            add("bakim", "\uEA99", L.T("Bakım"), Bakim);
            add("genel", "\uE713", L.T("Genel"), Genel);
            add("hakkinda", "\uE946", L.T("Hakkında"), Hakkinda);
            AyarSec("ekran");
        }

        // ---- yapı taşları ----
        void Title(string t, string d)
        {
            page.Children.Add(new TextBlock { Text = t, FontSize = 24, FontWeight = FontWeights.SemiBold });
            page.Children.Add(new TextBlock { Text = d, Foreground = Br("Soluk"), Margin = new Thickness(0, 4, 0, 22),
                TextWrapping = TextWrapping.Wrap });
        }

        void Group(params FrameworkElement[] rows)
        {
            var s = new StackPanel();
            for (int i = 0; i < rows.Length; i++)
            {
                if (i > 0)
                    s.Children.Add(new Border { Height = 1, Background = Br("Cizgi"), Margin = new Thickness(18, 0, 0, 0) });
                s.Children.Add(rows[i]);
            }
            page.Children.Add(new Border { Background = Br("Yuzey"), CornerRadius = new CornerRadius(10), Child = s,
                Margin = new Thickness(0, 0, 0, 18) });
        }

        FrameworkElement Item(string t, string d, FrameworkElement c)
        {
            var p = new DockPanel { Margin = new Thickness(18, 13, 18, 13), MinHeight = 32 };
            if (c != null)
            {
                c.VerticalAlignment = VerticalAlignment.Center;
                c.Margin = new Thickness(24, 0, 0, 0);
                DockPanel.SetDock(c, Dock.Right);
                p.Children.Add(c);
                AutomationProperties.SetName(c, t);
                // Kaydırıcı, yanındaki değerle birlikte bir panelin içindedir; ekran okuyucu panele değil ona gider.
                var box = c as Panel;
                foreach (Slider inner in box == null ? new Slider[0] : box.Children.OfType<Slider>())
                {
                    AutomationProperties.SetName(inner, t);
                    if (d != null) AutomationProperties.SetHelpText(inner, d);
                }
                if (d != null) AutomationProperties.SetHelpText(c, d);
            }
            var s = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            s.Children.Add(new TextBlock { Text = t, FontSize = 13.5, TextWrapping = TextWrapping.Wrap });
            if (d != null)
                s.Children.Add(new TextBlock { Text = d, Foreground = Br("Soluk"), FontSize = 12, TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 3, 0, 0) });
            p.Children.Add(s);
            return p;
        }

        FrameworkElement Switch(string t, string d, bool on, Action<bool> f)
        {
            var c = new CheckBox { IsChecked = on };
            c.Click += delegate { f(c.IsChecked == true); };
            return Item(t, d, c);
        }

        FrameworkElement Slide(double min, double max, double v, Func<double, string> show, Action<double> f)
        {
            var p = new StackPanel { Orientation = Orientation.Horizontal };
            var s = new Slider
            {
                Minimum = min, Maximum = max, Value = v, Width = 200, SmallChange = (max - min) / 50, LargeChange = (max - min) / 10
            };
            var t = new TextBlock
            {
                Text = show(v), Width = 46, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center,
                Foreground = Br("Soluk")
            };
            s.ValueChanged += delegate
            {
                t.Text = show(s.Value);
                f(s.Value);
            };
            p.Children.Add(s);
            p.Children.Add(t);
            return p;
        }

        Border Seg(string[] o, int sel, Action<int> f)
        {
            var p = new WrapPanel();
            string g = "s" + grp++;
            for (int i = 0; i < o.Length; i++)
            {
                int k = i;
                var r = new RadioButton { Style = (Style)w.FindResource("Bolme"), Content = L.T(o[i]), GroupName = g, IsChecked = i == sel };
                r.Checked += delegate { f(k); };
                p.Children.Add(r);
            }
            return new Border
            {
                Background = Br("Oyuk"), CornerRadius = new CornerRadius(8), Padding = new Thickness(2), Child = p,
                HorizontalAlignment = HorizontalAlignment.Left
            };
        }

        ComboBox Combo(string[] o, int sel, Action<int> f)
        {
            var c = new ComboBox
            {
                Style = (Style)w.FindResource("Acilir"), ItemsSource = L.All(o), SelectedIndex = Math.Max(0, Math.Min(o.Length - 1, sel))
            };
            c.SelectionChanged += delegate { f(c.SelectedIndex); };
            return c;
        }

        // ---- bölümler ----
        /// <summary>Açık bölümü güncel değerlerle yeniden çizer.</summary>
        void AyarYenile()
        {
            page.Children.Clear();
            usage = null;
            StopCare();
            havaDurum = null;
            konumAc = null;
            smartNote = null;
            section();
        }

        Action section;

        void Ekranlar()
        {
            Title(L.T("Ekranlar"), L.T("Duvar kağıdının ve widget'ların hangi ekranda çalışacağı."));
            foreach (MonitorInfo m in MonitorInfo.All())
            {
                string id = m.Id;
                bool runs = set.RunsOn(id);
                var head = new DockPanel { Margin = new Thickness(18, 0, 18, 8) };
                var size = new TextBlock
                {
                    Text = m.R.W + " × " + m.R.H + ", " + m.Hz + " Hz", Foreground = Br("Soluk"), VerticalAlignment = VerticalAlignment.Bottom
                };
                DockPanel.SetDock(size, Dock.Right);
                head.Children.Add(size);
                head.Children.Add(new TextBlock { Text = m.Label, FontSize = 14.5, FontWeight = FontWeights.SemiBold });
                page.Children.Add(head);
                FrameworkElement wid = Switch(L.T("Widget'ları göster"), null, runs && set.WidgetsOn(id), delegate(bool v)
                {
                    ShowWidgetsOn(id, v);
                });
                wid.IsEnabled = runs;
                wid.Opacity = runs ? 1 : .45;
                Group(Switch(L.T("Bu ekranda çalıştır"), L.T("Kapalıyken Windows'un kendi duvar kağıdı görünür."), runs, delegate(bool v)
                {
                    RunOn(id, v);
                }), wid);
            }
            page.Children.Add(new TextBlock { Text = L.T("Yeni bir ekran takınca burada kendiliğinden görünür."), Foreground = Br("Soluk"),
                FontSize = 12, Margin = new Thickness(18, -6, 0, 0) });
        }

        void Goruntu()
        {
            int[] fps = { -1, 30, 60, 0 };
            Title(L.T("Görüntü"), L.T("Bütün sahnelerin ekranda nasıl göründüğü."));
            Group( Item(L.T("Yumuşaklık"), L.T("Sola çektikçe keskinleşir, sağa çektikçe yumuşar."), Slide(0, 1, set.Soft, delegate(double v)
            {
                return L.Percent(v * 100);
            }, delegate(double v)
            {
                set.Soft = (float)v;
                Later();
            })), Item(L.T("Çözünürlük"), L.T("Hep tam dışındakilerde çözünürlük, ekran kartını yormayacak düzeyde tutulur."),
                Combo(new[] { "Tasarruf", "Dengeli", "Yüksek", "Hep tam" }, set.Quality, delegate(int i)
            {
                set.Quality = i;
                Later();
            })), Item(L.T("Kare hızı"), L.T("Akıllı, fareyi masaüstünde gezdirirken, oyunda ve videoda 60, geri kalan zamanda 30 kare dolayında çalışır; en az gücü bu harcar."),
                Combo(new[] { "Akıllı", "30", "60", "Ekranın hızı" }, Math.Max(0, Array.IndexOf(fps, set.Fps)), delegate(int i)
            {
                set.Fps = fps[i];
                Later();
            })));
        }

        void Sahneler()
        {
            int[] mins = { 5, 15, 30, 60, 240 };
            Title(L.T("Sahneler"), L.T("Duvar kağıdının kendiliğinden değişmesi ve kendi sahnelerin."));
            var more = new StackPanel();
            Action fill = null;
            ComboBox mode = Combo(Rotations.Names, set.Rotation, delegate(int i)
            {
                set.Rotation = i;
                eng.RestartDayPlan();
                fill();
                Later();
                Weather.Kick();
            });
            fill = delegate
            {
                more.Children.Clear();
                smartNote = null;
                if (set.Rotation == Rotations.Lists) ListPlaces(more);
                if (set.Rotation == Rotations.Rules) SceneRuleRows(more);
                if (set.Rotation == Rotations.Shuffle)
                {
                    Under(more, Item(L.T("Ne sıklıkta"), null,
                        Combo(new[] { "5 dakikada bir", "15 dakikada bir", "30 dakikada bir", "Saatte bir", "4 saatte bir" },
                        Array.IndexOf(mins, set.Shuffle), delegate(int i)
                    {
                        set.Shuffle = mins[i];
                        Later();
                    })));
                    Under(more, Item(L.T("Hangileri"), null,
                        Combo(new[] { "Bütün sahneler", "Favoriler", "Kendi dosyalarım" }, set.ShuffleOwn ? 2 : set.ShuffleFavs ? 1 : 0,
                        delegate(int i)
                    {
                        set.ShuffleOwn = i == 2;
                        set.ShuffleFavs = i == 1;
                        Later();
                    })));
                }
                if (set.Rotation != Rotations.Day) return;
                string[] parts = { L.T("Sabah"), L.T("Gündüz"), L.T("Akşam"), L.T("Gece") };
                List<SceneDef> all = eng.Scenes.ToList();
                string[] names = all.Select(delegate(SceneDef d) { return d.Title; }).ToArray();
                for (int i = 0; i < 4; i++)
                {
                    int k = i;
                    Under(more, Item(parts[i], null,
                        Combo(names, all.FindIndex(delegate(SceneDef d) { return d.Id == set.DayScenes[k]; }), delegate(int n)
                    {
                        var next = (string[])set.DayScenes.Clone();
                        next[k] = all[n].Id;
                        set.DayScenes = next;
                        eng.RestartDayPlan();
                        Later();
                    })));
                }
            };
            var one = new StackPanel();
            one.Children.Add(Item(L.T("Sahne değişimi"),
                L.T("Duvar kağıdının kendiliğinden nasıl değişeceği. Hiçbirini seçmezsen sahne sabit kalır."), mode));
            one.Children.Add(more);
            fill();
            Group(one);
            var look = new Button { Content = L.T("Şimdi göster") };
            look.Click += delegate { eng.TryIdle(); };
            Group(Item(L.T("Boştayken göster"),
                L.T("Bilgisayara dokunmadığında sahne pencerelerin üstünü örter; fareye ya da tuşa dokununca kalkar. Widget'lar görünmez. Oturumu kilitlemez, Windows'un ekran koruyucu ve kilit ayarlarını değiştirmez."),
                Combo(new[] { "Kapalı", "2 dakika sonra", "5 dakika sonra", "10 dakika sonra", "15 dakika sonra", "30 dakika sonra", "1 saat sonra" },
                Array.IndexOf(Engine.IdleTimes, set.IdleMin), delegate(int i)
            {
                set.IdleMin = Engine.IdleTimes[i];
                Later();
            })), Item(L.T("Nasıl göründüğüne bak"), L.T("Kapatmak için fareyi oynat."), look));
            FadeRows();
            ListRows();

            var folder = new Button { Content = L.T("Klasörü aç") };
            folder.Click += delegate
            {
                Directory.CreateDirectory(Engine.UserDir);
                Process.Start("explorer.exe", "\"" + Engine.UserDir + "\"");
            };
            var edit = new Button { Content = L.T("Düzenleyiciyi aç") };
            edit.Click += delegate { F<RadioButton>("SekKod").IsChecked = true; };
            var ai = new Button { Content = L.T("Adımları aç") };
            ai.Click += delegate { F<RadioButton>("SekYz").IsChecked = true; };
            Group(Item(L.T("Kendi sahnelerin"), L.T("Bu klasöre koyduğun .glsl dosyaları galeride görünür."), folder),
                Item(L.T("Yapay zekâya yaptır"), L.T("Ne istediğini yaz, hazır komutu bir sohbete ver, cevabı geri getir."), ai),
                Item(L.T("Yeni sahne yaz"), L.T("Shadertoy'a benzeyen GLSL ile, önizlemeli düzenleyicide."), edit));
        }

        void Under(StackPanel p, FrameworkElement row)
        {
            p.Children.Add(new Border { Height = 1, Background = Br("Cizgi"), Margin = new Thickness(18, 0, 0, 0) });
            p.Children.Add(row);
        }

        void Guc()
        {
            Title(L.T("Performans"), L.T("Ne zaman durup ne zaman tasarruf edeceği."));
            usage = new TextBlock { Foreground = Br("Yazi"), Text = L.T("Ölçülüyor…") };
            usedAt = DateTime.MinValue;
            Group(Item(L.T("Şu anki kullanım"), L.T("Bu pencere kapanınca ikisi de düşer."), usage));
            Group( Item(L.T("Pildeyken"), L.T("Fiş takılınca normale döner."),
                Combo(new[] { "Aynı devam et", "Tasarruf (24 kare)", "Duraklat" }, set.Battery, delegate(int i)
            {
                set.Battery = i;
                Later();
            })), Switch(L.T("Kaplanan ekranı duraklat"),
                L.T("Oyun ya da tam ekran pencere bir ekranı örtünce yalnızca o ekran durur. Kapalıyken arkada 15 kareyle sürer."), set.CoverPause,
                delegate(bool v)
            {
                set.CoverPause = v;
                Later();
            }), Switch(L.T("Tam ekran oyunda duraklat"),
                L.T("Ekran kartını bütünüyle kullanan bir oyun açılınca bütün ekranlar durur. Pencere gibi açılan oyunlar için kural ekle."),
                set.GamePause, delegate(bool v)
            {
                set.GamePause = v;
                Later();
            }), Switch(L.T("Galeride bütün sahneler oynasın"), L.T("Kapalıyken yalnızca üstüne geldiğin sahne oynar."), set.LiveThumbs,
                delegate(bool v)
            {
                set.LiveThumbs = v;
                Later();
            }));
            RuleRows();
        }

        TextBlock usage;
        DateTime usedAt;
        double usedCpu;
        /// <summary>Programın kendi yükü; Görev Yöneticisi gibi bütün işlemciye oranlanır.</summary>
        void Usage()
        {
            double dt = (DateTime.UtcNow - usedAt).TotalSeconds;
            if (dt < 1.5) return;
            using (Process p = Process.GetCurrentProcess())
            {
                double cpu = p.TotalProcessorTime.TotalSeconds;
                if (dt < 60)
                    usage.Text = L.F("İşlemci {0}   Bellek {1} MB", L.Percent((cpu - usedCpu) / dt / Environment.ProcessorCount * 100, "0.0"),
                        p.WorkingSet64 / 1048576);
                usedCpu = cpu;
                usedAt = DateTime.UtcNow;
            }
        }

        void Genel()
        {
            Title(L.T("Genel"), L.T("Dil, tema, başlangıç, kısayollar ve yedekleme."));
            string[] langs = { "", "tr", "en" }, themes = { "", "light", "dark" };
            var auto = new CheckBox { IsChecked = Auto(null) };
            auto.Click += delegate { auto.IsChecked = Auto(auto.IsChecked == true); };
            Group( Item(L.T("Dil"), L.T("Otomatik, Windows'un dilini kullanır."),
                Seg(new[] { "Otomatik", "Türkçe", "English" }, Math.Max(0, Array.IndexOf(langs, set.Lang)), delegate(int i)
            {
                SetLang(langs[i]);
            })), Item(L.T("Tema"), L.T("Pencerenin ve menülerin görünümü. Otomatik, Windows'u izler."),
                Seg(new[] { "Otomatik", "Açık", "Koyu" }, Math.Max(0, Array.IndexOf(themes, set.Theme)), delegate(int i)
            {
                SetTheme(themes[i]);
            })), Item(L.T("Windows açılınca başlat"), L.T("Pencere açılmadan bildirim alanında başlar."), auto),
                Switch(L.T("Görev çubuğunda göster"), L.T("Kapalıyken pencere yalnızca saatin yanındaki simgeden açılır."), set.Taskbar,
                delegate(bool v)
            {
                set.Taskbar = v;
                w.ShowInTaskbar = v;
                Later();
            }), Item(L.T("Tarihe tıklayınca"), L.T("Masaüstündeki saatin tarihi ve takvim bunu açar. Otomatik, kurulu takvimi seçer."),
                Combo(new[] { "Otomatik", "Windows takvimi", "Outlook", "Google Takvim" }, Math.Max(0, Math.Min(3, set.CalendarApp)), delegate(int i)
            {
                set.CalendarApp = i;
                Later();
            })), Switch(L.T("Duvar kağıdı oyunları"), L.T("Oyunu olan sahnelerde ekranın alt ortasında oyna düğmesi durur."), set.Games,
                delegate(bool v)
            {
                set.Games = v;
                eng.Nudge();
                Later();
            }));
            ShortcutRows();
            var def = new Button { Content = L.T("Windows'ta seç") };
            def.Click += delegate { DefaultApp(); };
            Group(Switch(L.T("Sağ tıkta \"Duvar kağıdı yap\""),
                L.T("Fotoğraf ve videoların sağ tık menüsüne eklenir. Windows 11'de \"Diğer seçenekleri göster\" altında durur."),
                Registration.HasFiles(Exe), delegate(bool v)
            {
                if (v) Registration.AddFiles(Exe);
                else Registration.RemoveFiles();
            }), Item(L.T("Varsayılan uygulama"), L.T("Seçersen çift tıkladığın fotoğraf ya da video doğrudan duvar kağıdı olur."), def));
            var export = new Button { Content = L.T("Kaydet") };
            export.Click += delegate
            {
                var d = new Microsoft.Win32.SaveFileDialog { Filter = L.T("WP MOTOR ayarları|*.json"), FileName = "wp-motor-ayarlari.json" };
                if (d.ShowDialog(w) == true) File.WriteAllText(d.FileName, set.ToJson(), System.Text.Encoding.UTF8);
            };
            var import = new Button { Content = L.T("Dosya seç") };
            import.Click += delegate
            {
                var d = new Microsoft.Win32.OpenFileDialog { Filter = L.T("WP MOTOR ayarları|*.json") };
                if (d.ShowDialog(w) != true) return;
                Settings s = Settings.Parse(File.ReadAllText(d.FileName));
                if (s == null)
                {
                    MessageBox.Show(w, L.T("Bu dosya WP MOTOR ayar dosyası değil."), "WP MOTOR");
                    return;
                }
                Replace(s);
            };
            var reset = new Button { Content = L.T("Sıfırla"), Foreground = Br("Hata") };
            reset.Click += delegate
            {
                if (MessageBox.Show(w, L.T("Görüntü, sahne ve performans ayarları ilk haline dönsün mü? Widget'ların, dosyaların, dil, tema, konum ve öteki ayarların kalır."),
                    "WP MOTOR", MessageBoxButton.YesNo) != MessageBoxResult.Yes)
                    return;
                Replace(set.LookReset());
            };
            Group( Item(L.T("Ayarları yedekle"), L.T("Widget'ların ve notların da dosyaya girer."), export),
                Item(L.T("Yedekten yükle"), L.T("Şu anki ayarların yerine geçer."), import), Item(L.T("Ayarları sıfırla"), null, reset));
        }

        /// <summary>Bütün ayarları değiştirir ve pencereyi yeni değerlerle yeniden kurar.</summary>
        void Replace(Settings s)
        {
            if (dirty && !Discard()) return;
            set.CopyFrom(s);
            TrySave();
            Adopt();
        }

        /// <summary>Ayarlar bütünüyle değişti: motor, widget'lar, dil ve pencere yeni değerlere geçer.</summary>
        void Adopt()
        {
            L.Init(set.Lang);
            Relabel();
            Theme.Init(set.Theme);
            StableDisplays();
            Widgets.Touch();
            eng.RestartDayPlan();
            Weather.Kick();
            Feeds.Kick();
            LayoutClock();
            Reopen();
        }

        /// <summary>Gezgin'in sağ tık menüsündeki yazı kayıt sırasında yazılır; dil değişince yenilenir.</summary>
        static void Relabel() { if (Registration.HasFiles(Exe)) Registration.AddFiles(Exe); }

        void SetLang(string lang)
        {
            if (dirty && !Discard()) return;
            set.Lang = lang;
            L.Init(lang);
            Relabel();
            MonitorInfo.Forget();
            Widgets.Touch();
            Weather.Refresh();
            Later();
            Reopen();
        }

        void SetTheme(string theme)
        {
            if (dirty && !Discard()) return;
            set.Theme = theme;
            Later();
            Theme.Init(theme);
            Reopen();
        }

        /// <summary>Tema otomatikken Windows'un teması değişince pencere de değişir.</summary>
        void FollowTheme()
        {
            if (!Theme.Init(set.Theme)) return;
            if (w != null && w.IsVisible && !dirty) Reopen();
        }

        /// <summary>Metinler ve renkler pencere kurulurken yazıldığı için pencere yeniden kurulur; aynı sayfa açılır.</summary>
        void Reopen()
        {
            dirty = false;
            if (w == null) return;
            string tab = new[] { "SekGaleri", "SekWidget", "SekYz", "SekKod", "SekAyar" }.First(delegate(string n)
            {
                return F<RadioButton>(n).IsChecked == true;
            });
            string section = navs.First(delegate(KeyValuePair<string, RadioButton> n) { return n.Value.IsChecked == true; }).Key;
            app.Dispatcher.BeginInvoke(new Action(delegate
            {
                bool seen = w != null && w.IsVisible;
                if (w != null) w.Close();
                if (!seen) return; // tepsideyken kendiliğinden açılmasın
                Show();
                F<RadioButton>(tab).IsChecked = true;
                AyarSec(section);
            }));
        }

        // ---- hakkında ----
        /// <summary>Program simgesinin istenen boyu. 64'ün altındaki boylarda adın tamamı değil, yalnızca WP yazar.</summary>
        static ImageSource Logo(int size)
        {
            using (Stream f = Assembly.GetExecutingAssembly().GetManifestResourceStream("wpmotor.ico"))
                return BitmapDecoder.Create(f, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames.First(delegate(BitmapFrame b)
                {
                    return b.PixelWidth == size;
                });
        }

        static string WindowsName()
        {
            const string Key = @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion";
            int build;
            int.TryParse(Convert.ToString(Microsoft.Win32.Registry.GetValue(Key, "CurrentBuildNumber", "")), out build);
            return "Windows " + (build >= 22000 ? "11" : "10") + " " + Microsoft.Win32.Registry.GetValue(Key, "DisplayVersion", "") + " (" + build
                + ")";
        }

        static string VersionText()
        {
            Version v = Assembly.GetExecutingAssembly().GetName().Version;
            return v.Major + "." + v.Minor + "." + v.Build;
        }

        /// <summary>Hata bildirirken eklenecek bilgiler. Konum, not ya da dosya yolu içermez.</summary>
        string Diagnostics()
        {
            return "WP MOTOR " + VersionText() + "\r\n" + WindowsName() + "\r\n.NET Framework " + Environment.Version + "\r\n" + eng.Gpu + "\r\n"
                + string.Join("\r\n", MonitorInfo.All().Select(delegate(MonitorInfo m)
            {
                return m.Label + ": " + m.R.W + " × " + m.R.H + ", " + m.Hz + " Hz" + (set.RunsOn(m.Id) ? "" : L.T(": kapalı"));
            }).ToArray());
        }

        void Head(string t)
        {
            page.Children.Add(new TextBlock { Text = t, FontSize = 14.5, FontWeight = FontWeights.SemiBold, Margin = new Thickness(18, 0, 18, 8) });
        }

        void Hakkinda()
        {
            var top = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 14) };
            top.Children.Add(new Image { Source = Logo(256), Width = 52, Height = 52, Margin = new Thickness(0, 0, 16, 0) });
            var name = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var word = new Image
            {
                Source = (ImageSource)w.FindResource("YaziLogo"), Height = 22, HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, 0, 0, 5)
            };
            AutomationProperties.SetName(word, "WP MOTOR");
            name.Children.Add(word);
            name.Children.Add(new TextBlock { Text = L.T("Sürüm ") + VersionText(), Foreground = Br("Soluk") });
            top.Children.Add(name);
            page.Children.Add(top);
            page.Children.Add(new TextBlock { Text = L.T("Masaüstü simgelerinin arkasında çalışan canlı duvar kağıdı ve widget programı. Sahneler video değildir; ekran kartında o anda çizilir, bu yüzden fareye, müziğe ve gerçek saate tepki verebilir."),
                Foreground = Br("Soluk"), TextWrapping = TextWrapping.Wrap, LineHeight = 20, Margin = new Thickness(0, 0, 0, 22) });

            UpdateRows();

            Head(L.T("İçindekiler"));
            int user = eng.Scenes.Count(delegate(SceneDef d) { return d.User; }), own = eng.Scenes.Count(delegate(SceneDef d)
            {
                return d.Owned != null;
            });
            Group(Item(L.T("Sahneler"), L.F("{0} hazır sahne, {1} senin sahnen, {2} fotoğraf ve video", eng.Scenes.Count - user - own, user, own),
                null), Item(L.T("Widget'lar"), L.F("{0} tür, masaüstünde {1} tane", WKind.All.Length, set.Widgets.Count), null));

            Head(L.T("Bu bilgisayar"));
            var copy = new Button { Content = L.T("Kopyala") };
            copy.Click += delegate
            {
                try
                {
                    Clipboard.SetText(Diagnostics());
                    copy.Content = L.T("Kopyalandı");
                }
                catch (System.Runtime.InteropServices.ExternalException) { } // panoyu o anda başka bir program tutuyor
            };
            Group(Item(L.T("Ekran kartı"), eng.Gpu, null), Item("Windows", WindowsName(), null),
                Item(L.T("Sistem bilgisi"), L.T("Hata bildirirken ekleyebilirsin. Konumun ve notların içinde yoktur."), copy));

            Head(L.T("Gizlilik ve veriler"));
            var folder = new Button { Content = L.T("Klasörü aç") };
            folder.Click += delegate
            {
                string f = Path.Combine(Settings.Root, "veri");
                Directory.CreateDirectory(f);
                Process.Start("explorer.exe", "\"" + f + "\"");
            };
            Group(Item(L.T("Ayarların"), L.T("Yalnızca bu bilgisayarda, programın yanındaki veri klasöründe durur. Kullanım bilgisi toplanmaz."),
                folder), Item(L.T("Hava tahmini ve şehir arama"), L.T("Open-Meteo.com, CC BY 4.0. Yaklaşık 1 km'ye yuvarlanmış konum gönderilir."),
                null), Item(L.T("İnternet adresinden konum"), L.T("ipwho.is. Yalnızca Konum bölümünde seçersen kullanılır."), null),
                Item(L.T("Ses ve video"), L.T("\"Şu an çalan\" widget'ı çalan sesi ve videonun penceresini yalnızca bellekte okur; kaydetmez, göndermez."),
                null));

            Head(L.T("Lisans"));
            Group(Item("WP MOTOR", L.T("MIT lisansı. Kullanabilir, değiştirebilir ve paylaşabilirsin."), null),
                Item("Hash without Sine", L.T("Dave Hoskins, MIT lisansı. Sahnelerdeki rastgele desenler için."), null));
        }

        void Konum()
        {
            Title(L.T("Konum ve hava"), L.T("Hava durumu, güneş saatleri ve gerçek saate bağlı sahneler bu konumu kullanır."));
            var city = new StackPanel { Margin = new Thickness(18, 0, 18, 14) };
            city.Visibility = set.LocMode == 2 ? Visibility.Visible : Visibility.Collapsed;
            var t = new TextBox { Style = (Style)w.FindResource("Girdi"), Tag = L.T("Şehir ya da ilçe"), Text = set.City ?? "", Width = 280 };
            AutomationProperties.SetName(t, L.T("Şehir ya da ilçe"));
            var ara = new Button { Content = L.T("Ara"), Margin = new Thickness(8, 0, 0, 0) };
            var line = new StackPanel { Orientation = Orientation.Horizontal };
            line.Children.Add(t);
            line.Children.Add(ara);
            city.Children.Add(line);
            var hits = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
            city.Children.Add(hits);
            ara.Click += delegate { FindCity(t, hits); };
            t.KeyDown += delegate(object s, System.Windows.Input.KeyEventArgs e) { if (e.Key == System.Windows.Input.Key.Enter) FindCity(t, hits); };
            var src = Item(L.T("Konum kaynağı"), null, Seg(new[] { "Windows", "İnternet adresi", "Şehir" }, set.LocMode, delegate(int i)
            {
                set.LocMode = i;
                city.Visibility = i == 2 ? Visibility.Visible : Visibility.Collapsed;
                Later();
                Weather.Kick();
                HavaDurum();
            }));
            var one = new StackPanel();
            one.Children.Add(src);
            one.Children.Add(city);
            havaDurum = new TextBlock { Foreground = Br("Soluk"), TextWrapping = TextWrapping.Wrap };
            konumAc = new Button
            {
                Content = L.T("Windows konum ayarını aç"), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 10, 0, 0)
            };
            konumAc.Click += delegate { Process.Start("ms-settings:privacy-location"); };
            var st = new StackPanel { Margin = new Thickness(18, 14, 18, 14) };
            st.Children.Add(havaDurum);
            st.Children.Add(konumAc);
            Group(one, st);
            HavaDurum();
        }

        int aramaNo;
        void FindCity(TextBox t, StackPanel hits)
        {
            string q = t.Text.Trim();
            if (q.Length < 2) return;
            int no = ++aramaNo;
            hits.Children.Clear();
            hits.Children.Add(new TextBlock { Text = L.T("Aranıyor…"), Foreground = Br("Soluk") });
            ThreadPool.QueueUserWorkItem(delegate
            {
                List<Place> l = null;
                try { l = Weather.Search(q, 6); }
                catch (Exception) { }
                UiRun(delegate
                {
                    if (no != aramaNo) return;
                    hits.Children.Clear();
                    if (l == null || l.Count == 0)
                    {
                        hits.Children.Add(new TextBlock { Text = l == null ? L.T("Arama yapılamadı. İnternet bağlantını kontrol et.")
                            : L.F("“{0}” bulunamadı.", q), Foreground = Br("Soluk") });
                        return;
                    }
                    foreach (Place x in l)
                    {
                        Place c = x;
                        var row = new StackPanel { Orientation = Orientation.Horizontal };
                        row.Children.Add(new TextBlock { Text = c.Name, FontWeight = FontWeights.SemiBold });
                        row.Children.Add(new TextBlock { Text = c.Detail, Foreground = Br("Soluk"), Margin = new Thickness(8, 0, 0, 0) });
                        var b = new Button { Style = (Style)w.FindResource("Satir"), Content = row };
                        AutomationProperties.SetName(b, c.Name + ", " + c.Detail);
                        b.Click += delegate
                        {
                            set.City = c.Name;
                            set.CityLat = c.Lat;
                            set.CityLon = c.Lon;
                            t.Text = c.Name;
                            hits.Children.Clear();
                            Later();
                            Weather.Kick();
                            HavaDurum();
                        };
                        hits.Children.Add(b);
                    }
                });
            });
        }

        void HavaDurum()
        {
            string e = Weather.Error;
            Forecast f = Weather.Now;
            bool used = Widgets.Uses(set, "hava", "gunes") || Weather.RulesNeed(set);
            Place at = Weather.At;
            string s = !used ? (at != null ? L.F("Güneş hesabında kullanılan yer: {0}. ", at.Name ?? L.T("Windows konumu")) : e != null
                ? L.T(e) + ". " : "") + L.T("Hava durumu ya da Güneş ve ay widget'ını ekleyince tahmin alınır.") : f != null
                ? f.Place + ": " + Math.Round(f.Temp) + "°, " + Weather.Text(f.Code).ToLower(L.Culture) + "." : e != null ? L.T(e) + "."
                : L.T("Alınıyor…");
            if (wHava != null) wHava.Text = s;
            if (havaDurum == null) return;
            havaDurum.Text = s + (set.LocMode == 1 ? L.T(" Yaklaşık şehir, internet adresinden ipwho.is ile bulunur.") : "");
            konumAc.Visibility = set.LocMode == 0 && e == "Windows konumu kapalı" ? Visibility.Visible : Visibility.Collapsed;
        }

        static string Exe { get { return Assembly.GetExecutingAssembly().Location; } }

        static bool Auto(bool? on)
        {
            try
            {
                if (on != null) Registration.StartWithWindows(Exe, on == true);
                return Registration.StartsWithWindows(Exe);
            }
            catch (Exception) { return false; }
        }

        /// <summary>Windows 11 doğrudan programın sayfasını açar, Windows 10 listenin tamamını.</summary>
        void DefaultApp()
        {
            Registration.AddFiles(Exe);
            AyarYenile();
            Links.Start("ms-settings:defaultapps?registeredAppUser=WP%20MOTOR");
        }
    }
}
