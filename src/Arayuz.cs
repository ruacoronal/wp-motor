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
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using WF = System.Windows.Forms;

namespace WpMotor
{
    partial class Ui
    {
        Settings set;
        Engine eng;
        Window w;
        WF.NotifyIcon tray;
        Application app;
        bool quitting, filling;
        string monitor, sceneId;
        readonly Dictionary<string, Border> cards = new Dictionary<string, Border>();
        readonly Dictionary<string, TextBlock> badges = new Dictionary<string, TextBlock>();
        readonly Dictionary<string, string> errors = new Dictionary<string, string>(), mediaErrors = new Dictionary<string, string>();
        DispatcherTimer save, compile, tick;
        DateTime complained;
        System.Drawing.Icon icon;
        readonly Dictionary<string, Button> stars = new Dictionary<string, Button>(), cardButtons = new Dictionary<string, Button>();

        T F<T>(string n) where T : class { return w == null ? null : w.FindName(n) as T; }
        Brush Br(string k) { return (Brush)w.FindResource(k); }

        public static int Run(EventWaitHandle ev, bool hidden, string file, bool safe, bool paused)
        {
            bool failed = !safe && StartGuard.Enter();
            var u = new Ui { app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown } };
            u.app.DispatcherUnhandledException += delegate(object s, DispatcherUnhandledExceptionEventArgs e)
            {
                e.Handled = true;
                Log.Write("arayüz", e.Exception);
                if (DateTime.UtcNow - u.complained < TimeSpan.FromMinutes(1)) return; // yinelenen hata pencere yağdırmasın
                u.complained = DateTime.UtcNow;
                MessageBox.Show(e.Exception.Message, "WP MOTOR");
            };
            u.app.SessionEnding += delegate
            {
                if (!u.safe) StartGuard.Passed(); // bilgisayar kapanıyor; yarım kalmış açılış sayılmaz
                u.TrySave();
            };
            u.set = Settings.Load();
            L.Init(u.set.Lang);
            u.eng = new Engine(u.set) { Paused = paused };
            u.eng.Settled += StartGuard.Passed;
            u.eng.Stuck += delegate { u.UiRun(u.StartOver); };
            u.eng.GaveUp += delegate { u.UiRun(u.Halt); };
            u.Shell();
            u.SettingsNote();
            u.UpdateResult();
            u.Begin(safe, failed);
            Handoff.Take(); // yarım kalmış bir istek sonradan açılmasın
            Listen(ev, delegate { u.app.Dispatcher.BeginInvoke(new Action(u.Called)); });
            using (var quit = new EventWaitHandle(false, EventResetMode.AutoReset, Handoff.QuitEvent)) // kurulum dosyaları değiştirecek
                {
                    Listen(quit, delegate { u.app.Dispatcher.BeginInvoke(new Action(u.Quit)); });
                    if (file != null) u.app.Dispatcher.BeginInvoke(new Action(delegate { u.Wallpaper(file); }));
                    if (!hidden || u.reopen) u.Show();
                    return u.app.Run();
                }
        }

        static void Listen(EventWaitHandle e, Action act)
        {
            new Thread(delegate()
            {
                try
                {
                    while (true)
                    {
                        e.WaitOne();
                        act();
                    }
                }
                catch (ObjectDisposedException) { } // program kapanıyor
            }) { IsBackground = true }.Start();
        }

        /// <summary>Program ikinci kez açıldı: dosyayla geldiyse onu duvar kağıdı yapar, yoksa pencereyi gösterir.</summary>
        void Called()
        {
            string f = Handoff.Take();
            if (f == null) Show();
            else Wallpaper(f);
        }

        /// <summary>Gezginden gelen fotoğrafı ya da videoyu pencereyi açmadan bütün ekranlara koyar.</summary>
        void Wallpaper(string file)
        {
            if (ScenePack.Is(file) && File.Exists(file))
            {
                Show();
                ImportScene(file); // yabancı kod: önce denenir, sonra sorulur
                return;
            }
            string id = File.Exists(file) ? AddToLibrary(new[] { file }) : null;
            if (id == null)
            {
                tray.ShowBalloonTip(5000, "WP MOTOR", L.F("Bu dosya duvar kağıdı yapılamıyor: {0}", Path.GetFileName(file)), WF.ToolTipIcon.None);
                return;
            }
            foreach (string m in MonitorInfo.All().Select(delegate(MonitorInfo q) { return q.Id; }).Concat(new[] { "*" }))
                set.SetScene(m, id);
            sceneId = id;
            eng.Nudge();
            Later();
            InWindow(delegate
            {
                Changed();
                Inspector();
            });
        }

        readonly HashSet<string> told = new HashSet<string>();
        /// <summary>Açılamayan dosya bir kez bildirilir: video yeniden denendikçe hata düzelip yineleyebilir.</summary>
        bool FirstTime(string id)
        {
            string f;
            set.Files.TryGetValue(id, out f);
            return told.Add(id + "|" + f);
        }

        string Name(string scene)
        {
            SceneDef d = eng.Find(scene);
            return d != null ? d.Title : scene;
        }

        /// <summary>asked: kullanıcı --guvenli ile açtı, failed: önceki açılışlar çizime varamadı.</summary>
        void Begin(bool asked, bool failed)
        {
            if (start == null) start = StartAll;
            safe = asked || failed;
            if (safe) SafeMode(failed, start);
            else start();
        }
        Action start, leave; // testler gerçek motoru başlatmaz, uygulamayı kapatmaz

        void StartAll()
        {
            eng.Start();
            Weather.Start(set);
            Sys.Start(set);
            Music.Start(set);
            Controls.Start(set);
            Care.Hold = delegate { return eng.Locked || eng.GameOpen; };
            Feeds.Start(set);
            LayoutClock();
        }

        /// <summary>Pencere kapalıyken de yaşayan parça: bildirim simgesi, zamanlayıcılar ve motor olayları.</summary>
        void Shell()
        {
            ThreadName.Set("arayuz");
            icon = System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location);
            save = Timer(400, delegate
            {
                save.Stop();
                Remember();
                TrySave();
            });
            compile = Timer(350, delegate
            {
                compile.Stop();
                if (w != null) eng.SetDraft(editId ?? "taslak", F<TextBox>("Kod").Text);
            });
            tick = Timer(500, delegate { Status(); });
            StableDisplays();
            wMon = WMonitor().Id;
            undoNow = LayoutState();

            eng.Thumb += OnThumb;
            eng.PreviewFrame += OnPreview;
            eng.ScenesChanged += delegate
            {
                InWindow(delegate
                {
                    errors.Clear();
                    Cards();
                    Inspector();
                });
            };
            eng.SceneError += delegate(string id, string e)
            {
                UiRun(delegate
                {
                    errors[id] = e;
                    if (w != null && id == sceneId) Inspector();
                });
            };
            eng.MediaError += delegate(string id, string e)
            {
                UiRun(delegate
                {
                    mediaErrors[id] = e;
                    if (w != null && id == sceneId) Inspector();
                    else if (w == null && e != null && FirstTime(id))
                        Balloon(L.F("{0} gösterilemiyor: {1}", Name(id), e), Show);
                });
            };
            eng.DraftResult += delegate(string e)
            {
                InWindow(delegate { DraftResult(e); });
            };
            eng.WidgetChanged += delegate
            {
                UiRun(delegate
                {
                    Later();
                    if (w == null) return;
                    WFrames();
                    WInspect();
                });
            };
            eng.Hotkey += delegate(int id)
            {
                UiRun(delegate
                {
                    if (id == 4) Show();
                    else if (id == 1) TogglePause();
                    else if (id == 2)
                    {
                        eng.Next();
                        Follow();
                    }
                    else ToggleWidgets();
                });
            };
            FocusTimer.Finished += delegate(string id, bool rest)
            {
                UiRun(delegate { FocusDone(id, rest); });
            };
            DesktopEvents();
            UpdateTimer();

            eng.Locked = DesktopHost.SessionLocked(); // kilitliyken başlatılmış olabilir
            Microsoft.Win32.SystemEvents.SessionSwitch += delegate(object s, Microsoft.Win32.SessionSwitchEventArgs e)
            {
                if (e.Reason == Microsoft.Win32.SessionSwitchReason.SessionLock) eng.Locked = true;
                else if (e.Reason == Microsoft.Win32.SessionSwitchReason.SessionUnlock) eng.Locked = false;
            };
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged += delegate
            {
                MonitorInfo.Forget();
                UiRun(ScreensChanged);
            };

            Microsoft.Win32.SystemEvents.UserPreferenceChanged += delegate(object s, Microsoft.Win32.UserPreferenceChangedEventArgs e)
            {
                if (e.Category == Microsoft.Win32.UserPreferenceCategory.General && set.Theme == "" || Theme.SystemContrast() != Theme.Contrast
                    || Theme.Contrast && e.Category == Microsoft.Win32.UserPreferenceCategory.Color)
                    UiRun(FollowTheme);
            };

            MonitorInfo.Identified += delegate { UiRun(ScreensChanged); };
            Theme.Init(set.Theme);
            monitor = MonitorInfo.Main(MonitorInfo.All()).Id;
            sceneId = Current();

            tray = new WF.NotifyIcon { Icon = SmallIcon(), Text = "WP MOTOR", Visible = true };
            TrayMenu();
            tray.MouseClick += delegate(object s, WF.MouseEventArgs e) { if (e.Button == WF.MouseButtons.Left) Show(); };
            tray.BalloonTipClicked += delegate
            {
                Action a = balloonAct;
                balloonAct = null;
                if (a != null) a();
            };
            tray.BalloonTipClosed += delegate { balloonAct = null; };
        }

        // ---- ekran başına açma kapama ----
        void RunOn(string mon, bool on)
        {
            set.RunOn(mon, on);
            ScreenSwitched();
        }

        void ShowWidgetsOn(string mon, bool on)
        {
            set.ShowWidgetsOn(mon, on);
            if (on && set.WHide) { set.WHide = false; } // genel gizleme açıkken tek ekran görünmez
            ScreenSwitched();
        }

        void ScreenSwitched()
        {
            Widgets.Touch();
            eng.Nudge();
            Later();
            if (w == null) return;
            mapKey = null;
            Badges();
            WFrames();
            WInspect();
            if (navs["ekran"].IsChecked == true) AyarYenile();
        }

        /// <summary>Eski ekran adlarıyla yazılmış ayarlar, ekran takılı olduğu ilk anda kalıcı kimliğine taşınır.</summary>
        void StableDisplays()
        {
            if (!set.MoveDisplays(MonitorInfo.All().Select(delegate(MonitorInfo m)
            {
                return new KeyValuePair<string, string>(m.Dev, m.Id);
            }))) return;
            Widgets.Touch();
            Later();
        }

        void ScreensChanged()
        {
            StableDisplays();
            List<MonitorInfo> l = MonitorInfo.All();
            if (l.Count == 0) return;
            if (l.All(delegate(MonitorInfo m) { return m.Id != monitor; })) monitor = l[0].Id;
            wMon = WMonitor().Id;
            if (w == null) return;
            WMonitors();
            WFrames();
            WPreview();
            Follow();
            if (navs["ekran"].IsChecked == true) AyarYenile();
        }

        void FocusDone(string id, bool rest)
        {
            WidgetCfg c = set.Widgets.FirstOrDefault(delegate(WidgetCfg q) { return q.Id == id; });
            if (c == null) return;
            FocusTimer.Prepare(c);
            Widgets.Touch();
            eng.Nudge();
            tray.ShowBalloonTip(8000, rest ? L.T("Mola bitti") : L.T("Odak süresi bitti"),
                rest ? L.T("Çalışmaya dönmek için sayaca tıkla.") : L.T("Mola için sayaca tıkla."), WF.ToolTipIcon.None);
        }

        /// <summary>Simge dosyasından ekranın tepsi boyuna en yakın kare; büyük kareyi küçültmekten net durur.</summary>
        static System.Drawing.Icon SmallIcon()
        {
            using (Stream f = Assembly.GetExecutingAssembly().GetManifestResourceStream("wpmotor.ico"))
                return new System.Drawing.Icon(f, WF.SystemInformation.SmallIconSize);
        }

        /// <summary>Pencereyi kurar. Kapanınca Release ile bütünüyle bırakılır; bellek geri döner.</summary>
        void Build()
        {
            Memory.Keep();
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("pencere.xaml"))
                using (var r = new StreamReader(s)) w = (Window)XamlReader.Parse(Theme.Xaml(L.Xaml(r.ReadToEnd())));
            Window own = w;
            w.ShowInTaskbar = set.Taskbar;
            F<Image>("Logo").Source = Logo(48);
            w.Icon = Imaging.CreateBitmapSourceFromHIcon(icon.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            w.SourceInitialized += delegate
            {
                IntPtr h = new WindowInteropHelper(own).Handle;
                int r = 2, d = Theme.Light ? 0 : 1;
                Win.DwmSetWindowAttribute(h, 33, ref r, 4);
                Win.DwmSetWindowAttribute(h, 20, ref d, 4);
            };
            w.Closing += delegate(object s, System.ComponentModel.CancelEventArgs e)
            {
                if (quitting) return;
                Remember();
                Later();
                if (dirty)
                {
                    e.Cancel = true;
                    own.Hide();
                } // kaydedilmemiş kod kaybolmasın
            };
            w.Closed += delegate { if (!quitting && w == own) Release(); };
            w.IsVisibleChanged += delegate { Visible(); };
            w.StateChanged += delegate
            {
                if (w != own) return;
                if (w.WindowState == WindowState.Minimized && !set.Taskbar)
                {
                    // Görev çubuğunda yeri olmayan pencere küçülünce tepsiye gider; açılınca kaldığı yerden sürer.
                    w.Hide();
                    return;
                }
                Frame();
                Visible();
            };
            if (set.WinW >= w.MinWidth && set.WinH >= w.MinHeight)
            {
                w.Width = Math.Min(set.WinW, SystemParameters.WorkArea.Width);
                w.Height = Math.Min(set.WinH, SystemParameters.WorkArea.Height);
            }
            if (set.WinMax)
            {
                w.WindowState = WindowState.Maximized;
                Frame();
            }
            F<Button>("Kucult").Click += delegate { w.WindowState = WindowState.Minimized; };
            F<Button>("Buyut").Click += delegate
            {
                w.WindowState = w.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
            };
            F<Button>("Kapat").Click += delegate { w.Close(); };
            F<Button>("Duraklat").Click += delegate { TogglePause(); };
            F<Button>("Duraklat").Content = eng.Paused ? L.T("Devam et") : L.T("Duraklat");
            foreach (string n in new[] { "SekGaleri", "SekWidget", "SekYz", "SekKod", "SekAyar" })
                F<RadioButton>(n).Checked += delegate { Page(); };
            F<ScrollViewer>("Kaydir").SizeChanged += delegate(object s, SizeChangedEventArgs e)
            {
                F<UniformGrid>("Kartlar").Columns = Math.Max(2, (int)((e.NewSize.Width - 26) / 262));
            };
            F<ScrollViewer>("Kaydir").ScrollChanged += delegate { if (w == own) See(); }; // boy ve kart sayısı değişince de gelir
            w.DragOver += delegate(object s, DragEventArgs e)
            {
                e.Effects = DropList(e).Length > 0 ? DragDropEffects.Copy : DragDropEffects.None;
                e.Handled = true;
            };
            w.Drop += delegate(object s, DragEventArgs e)
            {
                string[] f = DropList(e);
                if (f.Length > 0) UseFiles(f);
            };

            var same = F<CheckBox>("Ayni");
            same.IsChecked = set.SameOnAll;
            same.Click += delegate
            {
                set.SameOnAll = same.IsChecked == true;
                if (set.SameOnAll) set.SetScene("*", sceneId);
                else
                    foreach (MonitorInfo m in MonitorInfo.All()) set.SetScene(m.Id, sceneId);
                Changed();
            };
            var span = F<CheckBox>("Yay");
            span.Click += delegate
            {
                set.Span = span.IsChecked == true;
                eng.Nudge();
                Later();
            };
            F<Button>("DosyaEkle").Click += delegate { PickNew(null); };
            F<Button>("DosyaKaldir").Click += delegate { DropOwn(); };
            var run = F<CheckBox>("Calistir");
            run.Click += delegate { RunOn(monitor, run.IsChecked == true); };
            F<Button>("Sifirla").Click += delegate
            {
                SceneDef d = eng.Find(sceneId);
                if (d == null) return;
                foreach (Param p in d.Params) set.Set(d.Id, p.Name, null);
                Inspector();
                Later();
            };
            F<Button>("KodAc").Click += delegate { OpenEditor(eng.Find(sceneId)); };
            F<Button>("DosyaSec").Click += delegate { Pick(); };
            LibraryBox();
            BandButtons();
            OfferUpdates();
            sceneId = Current();
            Editor();
            GalleryBar();
            WidgetPage();
            SettingsPage();
            Cards();
            Inspector();
        }

        /// <summary>Büyütülmüş pencere ekranın kenarından taştığı için içerik biraz içeri alınır.</summary>
        void Frame()
        {
            bool m = w.WindowState == WindowState.Maximized;
            F<Grid>("Kok").Margin = new Thickness(m ? 7 : 0);
            F<Button>("Buyut").Content = m ? "\uE923" : "\uE922";
        }

        void Release()
        {
            eng.ThumbsOn = false;
            eng.Preview = null;
            eng.Focus = null;
            eng.SetDraft(null, null);
            tick.Stop();
            compile.Stop();
            w = null;
            showUpdate = null;
            page = null;
            havaDurum = null;
            smartNote = null;
            answer = null;
            keyNotes.Clear();
            wHava = null;
            konumAc = null;
            usage = null;
            StopCare();
            pvBmp = null;
            mapKey = null;
            editId = null;
            editPath = null;
            dirty = false;
            ForgetThumbs();
            cards.Clear();
            cardButtons.Clear();
            titles.Clear();
            badges.Clear();
            stars.Clear();
            frames.Clear();
            navs.Clear();
            // Kapanış olayları bittikten sonra: görsel ağaç ve bit eşlemleri sonlandırıcılarla birlikte gider.
            app.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(delegate
            {
                if (w != null) return;
                Memory.Rest();
                Memory.RestSoon(8); // galerinin tamponlarını motor az sonra bırakır
            }));
        }

        void Remember()
        {
            if (w == null) return;
            set.WinMax = w.WindowState == WindowState.Maximized;
            Rect r = w.RestoreBounds;
            if (!r.IsEmpty && r.Width > 0)
            {
                set.WinW = r.Width;
                set.WinH = r.Height;
            }
        }

        static DispatcherTimer Timer(int ms, EventHandler h)
        {
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
            t.Tick += h;
            return t;
        }

        void UiRun(Action a) { if (!quitting) app.Dispatcher.BeginInvoke(a); }
        void InWindow(Action a)
        {
            UiRun(delegate { if (w != null) a(); });
        }

        void Show()
        {
            if (w == null) Build();
            w.Show();
            if (w.WindowState == WindowState.Minimized) w.WindowState = WindowState.Normal;
            w.Activate();
            Follow();
        }

        void Visible()
        {
            if (w == null) return;
            bool seen = w.IsVisible && w.WindowState != WindowState.Minimized;
            eng.ThumbsOn = seen && F<RadioButton>("SekAyar").IsChecked != true && F<RadioButton>("SekYz").IsChecked != true; // canlı görüntü yok
            if (seen) tick.Start();
            else tick.Stop();
        }

        /// <summary>Doluysa program kapanınca bu seçeneklerle yenisi başlatılır (App.Main).</summary>
        internal static string Again;

        /// <summary>
        /// Sürücü güncellendikten sonra çizim bu süreçte geri gelmiyor. Pencere açıkken beklenir, yazılan bir şey yarım kalmasın;
        /// bir sonraki başarısız denemede yine sorulur. Kısa süre önce de yeniden başlatıldıysa işe yaramamıştır; durulur.
        /// </summary>
        void StartOver()
        {
            if (quitting || eng.Halted) return;
            if (!StartGuard.MayRelaunch(DateTime.UtcNow))
            {
                Halt();
                return;
            }
            if (w != null) return;
            if (!StartGuard.Relaunching(DateTime.UtcNow))
            {
                Halt();
                return;
            }
            Again = "--gizli" + (eng.Paused ? " --durakli" : "");
            (leave ?? Leave)();
        }

        void Leave()
        {
            quitting = true;
            tray.Visible = false;
            TrySave();
            eng.Stop();
            app.Shutdown();
        }

        void Quit()
        {
            if (dirty && MessageBox.Show(L.T("Düzenleyicide kaydedilmemiş değişiklik var. Yine de çıkılsın mı?"), "WP MOTOR",
                MessageBoxButton.YesNo) != MessageBoxResult.Yes)
                return;
            if (!safe) StartGuard.Passed(); // güvenli moddan çıkmak, sorunun geçtiğini göstermez
            Leave();
        }

        void TogglePause()
        {
            eng.Paused = !eng.Paused;
            string t = eng.Paused ? L.T("Devam et") : L.T("Duraklat");
            if (w != null) F<Button>("Duraklat").Content = t;
        }

        void ToggleWidgets()
        {
            set.WHide = !set.WHide;
            Widgets.Touch();
            eng.Nudge();
            Later();
            if (w == null) return;
            WFrames();
            WInspect();
            if (navs["ekran"].IsChecked == true) AyarYenile();
        }

        void TrySave()
        {
            Track();
            try { set.Save(); }
            catch (Exception e)
            {
                string why = e.Message;
                Log.Write("ayar kaydı", e);
                Tell("kayit", delegate { return L.T("Ayarlar kaydedilemedi: ") + why; }, delegate { return L.T("Yeniden dene"); }, TrySave, false);
                return;
            }
            Untell("kayit");
        }

        void Later()
        {
            save.Stop();
            save.Start();
        }

        void Changed()
        {
            Later();
            Badges();
        }
        string Slot { get { return set.SameOnAll ? "*" : monitor; } }
        string Current()
        {
            string s = set.SceneFor(Slot);
            return eng.Find(s) != null ? s : eng.Scenes.Select(delegate(SceneDef d) { return d.Id; }).FirstOrDefault();
        }

        void Follow()
        {
            string c = Current();
            bool other = c != sceneId;
            sceneId = c;
            if (w == null) return;
            if (other) Inspector();
            Badges();
        }

        void Page()
        {
            bool g = F<RadioButton>("SekGaleri").IsChecked == true, k = F<RadioButton>("SekKod").IsChecked == true,
                a = F<RadioButton>("SekWidget").IsChecked == true, y = F<RadioButton>("SekYz").IsChecked == true;
            F<Grid>("SayfaGaleri").Visibility = g ? Visibility.Visible : Visibility.Collapsed;
            F<Grid>("SayfaKod").Visibility = k ? Visibility.Visible : Visibility.Collapsed;
            F<Grid>("SayfaAyar").Visibility = !g && !k && !a && !y ? Visibility.Visible : Visibility.Collapsed;
            F<Grid>("SayfaWidget").Visibility = a ? Visibility.Visible : Visibility.Collapsed;
            F<Grid>("SayfaYz").Visibility = y ? Visibility.Visible : Visibility.Collapsed;
            WPreview();
            Visible();
            if (!k) eng.SetDraft(null, null);
            else if (F<TextBox>("Kod").Text == "") OpenEditor(eng.Find(sceneId));
            else eng.SetDraft(editId ?? "taslak", F<TextBox>("Kod").Text);
        }

        // ---- galeri ----
        void Cards()
        {
            var g = F<UniformGrid>("Kartlar");
            g.Children.Clear();
            cards.Clear();
            badges.Clear();
            stars.Clear();
            cardButtons.Clear();
            titles.Clear();
            faces.Clear();
            order.Clear();
            List<SceneDef> list = eng.Scenes.Where(Matches).ToList();
            F<TextBlock>("GaleriBos").Visibility = list.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            foreach (SceneDef d in list)
            {
                string id = d.Id;
                // Resim See'de gelir; zaten açık olan hemen konur ki galeri yenilenirken göz kırpmasın.
                var img = new Border { CornerRadius = new CornerRadius(7), Background = bmp.ContainsKey(id) ? Live(id) : null };
                faces[id] = img;
                order.Add(id);
                var ring = new Border
                {
                    CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(2), Padding = new Thickness(2), Child = img,
                    Margin = new Thickness(-4, -4, -4, 0)
                };
                ring.SizeChanged += delegate(object s, SizeChangedEventArgs e)
                {
                    if (e.WidthChanged) ring.Height = Math.Round(e.NewSize.Width * 9 / 16) + 3;
                };
                var line = new DockPanel { Margin = new Thickness(0, 7, 0, 0) };
                var badge = new TextBlock { Foreground = Br("Vurgu"), FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
                DockPanel.SetDock(badge, Dock.Right);
                line.Children.Add(badge);
                titles[id] = new TextBlock { Text = d.Title, FontSize = 14, TextTrimming = TextTrimming.CharacterEllipsis };
                line.Children.Add(titles[id]);
                var st = new StackPanel();
                st.Children.Add(ring);
                st.Children.Add(line);
                var b = new Button { Style = (Style)w.FindResource("Kart"), Content = st };
                cardButtons[id] = b;
                b.Click += delegate { Apply(id); };
                var star = new Button { Style = (Style)w.FindResource("Yildiz") };
                star.Click += delegate { Favorite(id); };
                star.GotKeyboardFocus += delegate { star.Opacity = 1; };
                stars[id] = star;
                Star(id);
                var cell = new Grid();
                cell.Children.Add(b);
                cell.Children.Add(star);
                cell.MouseEnter += delegate
                {
                    eng.Focus = id;
                    star.Opacity = 1;
                };
                cell.MouseLeave += delegate
                {
                    eng.Focus = sceneId;
                    star.Opacity = set.Favs.Contains(id) ? 1 : 0;
                };
                g.Children.Add(cell);
                cards[id] = ring;
                badges[id] = badge;
            }
            Badges();
            app.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(See)); // yerleşim bitince
        }

        // ---- galeri süzgeci ----
        string tag = "", query = "";
        static readonly string[] TagIds = { "", "favori", "doga", "sehir", "uzay", "soyut", "etkilesimli", "oyun", "muzik", "kendi" };
        static readonly string[] TagNames = { "Tümü", "Favoriler", "Doğa", "Şehir", "Uzay", "Soyut", "Etkileşimli", "Oyunlu", "Müzikli", "Benim" };

        void GalleryBar()
        {
            var box = F<TextBox>("Ara");
            box.Text = query;
            box.TextChanged += delegate
            {
                query = box.Text;
                Cards();
            };
            FilterChips();
        }

        /// <summary>Arama büyük küçük harfe ve Türkçe harflere takılmasın.</summary>
        internal static string Plain(string s)
        {
            const string from = "ığüşöçîâû", to = "igusociau";
            return new string(s.ToLower(CultureInfo.GetCultureInfo("tr-TR")).Select(delegate(char c)
            {
                int i = from.IndexOf(c);
                return i < 0 ? c : to[i];
            }).ToArray());
        }
        void FilterChips()
        {
            F<Border>("Suzgec").Child = Chips(TagNames, Array.IndexOf(TagIds, tag), delegate(int i)
            {
                tag = TagIds[i];
                Cards();
            });
        }

        /// <summary>Yeni eklenen sahne süzgeç yüzünden gizli kalmasın.</summary>
        void ClearFilter()
        {
            tag = "";
            F<TextBox>("Ara").Text = "";
            FilterChips();
        }

        bool Matches(SceneDef d)
        {
            bool fits = tag == "" || (tag == "favori" ? set.Favs.Contains(d.Id) : d.Tags.Contains(tag) || tag == "kendi" && d.User);
            string all = Plain(d.Title + " " + d.About);
            return fits && Plain(query).Split(' ').All(delegate(string q) { return all.Contains(q); });
        }

        void Favorite(string id)
        {
            bool on = set.Favs.Contains(id);
            set.Favs = on ? set.Favs.Where(delegate(string q) { return q != id; }).ToList() : new List<string>(set.Favs) { id };
            Later();
            if (tag == "favori") Cards();
            else
            {
                Star(id);
                stars[id].Opacity = 1;
            }
        }

        void Star(string id)
        {
            Button b = stars[id];
            bool on = set.Favs.Contains(id);
            string t = on ? L.T("Favorilerden çıkar") : L.T("Favorilere ekle");
            b.Content = on ? "\uE735" : "\uE734";
            b.Foreground = on ? new SolidColorBrush(Color.FromRgb(255, 160, 107)) : Brushes.White;
            b.Opacity = on ? 1 : 0;
            b.ToolTip = t;
            AutomationProperties.SetName(b, t);
        }

        void Badges()
        {
            if (w == null) return;
            var ms = MonitorInfo.All();
            foreach (var k in cards) k.Value.BorderBrush = k.Key == sceneId ? Br("Vurgu") : Brushes.Transparent;
            foreach (var k in badges)
            {
                var on = new List<string>();
                for (int i = 0; i < ms.Count; i++)
                    if (set.SceneFor(ms[i].Id) == k.Key) on.Add(L.T("Ekran ") + (i + 1));
                k.Value.Text = set.SameOnAll ? (set.SceneFor("*") == k.Key ? L.T("Tüm ekranlar") : "") : ms.Count == 1 ? ""
                    : string.Join(", ", on.ToArray());
                // Halka yalnızca gözle görülür; ekran okuyucu seçili olduğunu ve hangi ekranda durduğunu addan öğrenir.
                string name = Name(k.Key) + (k.Key == sceneId ? ", " + L.T("seçili") : "") + (k.Value.Text != "" ? ", " + k.Value.Text : "");
                AutomationProperties.SetName(cardButtons[k.Key], name);
            }
            Map(ms);
        }

        void Apply(string id)
        {
            SceneDef d = eng.Find(id);
            if (id == "video")
            {
                PickNew("video"); // kendi başına gösterecek bir şeyi yok; seçilen video kitaplığa girer
                return;
            }
            sceneId = id;
            set.SetScene(Slot, id);
            eng.Focus = id;
            Changed();
            Inspector();
            if (d != null && d.Owned == null && d.FileKind == "video" && Engine.FileFor(set, d) == null) Pick();
        }
        string mapKey;
        void Map(List<MonitorInfo> ms)
        {
            var c = F<Canvas>("Harita");
            if (ms.Count == 0) return;
            SpanBox(ms.Count);
            string key = monitor + set.SameOnAll + string.Join("|", ms.Select(delegate(MonitorInfo m)
            {
                return m.Id + m.R.L + "," + m.R.T + "," + m.R.W + "," + m.R.H + set.SceneFor(set.SameOnAll ? "*" : m.Id);
            }).ToArray());
            var run = F<CheckBox>("Calistir");
            run.IsChecked = set.RunsOn(monitor);
            run.Visibility = ms.Count > 1 && !set.SameOnAll ? Visibility.Visible : Visibility.Collapsed;
            if (key == mapKey) return;
            mapKey = key;
            onMap = new HashSet<string>(ms.Select(delegate(MonitorInfo m) { return set.SceneFor(set.SameOnAll ? "*" : m.Id); }));
            c.Children.Clear();
            double l = ms.Min(delegate(MonitorInfo m) { return m.R.L; }), t = ms.Min(delegate(MonitorInfo m) { return m.R.T; }),
                r = ms.Max(delegate(MonitorInfo m)
            {
                return m.R.R;
            }), bt = ms.Max(delegate(MonitorInfo m) { return m.R.B; });
            double k = Math.Min(304 / (r - l), 150 / (bt - t));
            foreach (MonitorInfo m in ms)
            {
                string id = m.Id;
                bool on = set.SameOnAll || id == monitor;
                var b = new Border
                {
                    CornerRadius = new CornerRadius(5), BorderThickness = new Thickness(2), BorderBrush = on ? Br("Vurgu") : Br("Cizgi"),
                    Background = Live(set.SceneFor(set.SameOnAll ? "*" : id)),
                    Width = m.R.W * k - 5, Height = m.R.H * k - 2
                };
                b.Child = new Border
                {
                    Background = new SolidColorBrush(Color.FromArgb(200, 19, 19, 22)),
                    CornerRadius = new CornerRadius(3), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom,
                    Margin = new Thickness(5), Padding = new Thickness(6, 1, 6, 2),
                    Child = new TextBlock { Text = set.RunsOn(id) ? m.Label : m.Label + L.T(": kapalı"), FontSize = 11, Foreground = Brushes.White }
                };
                var btn = new Button { Style = (Style)w.FindResource("Kart"), Margin = new Thickness(0), Content = b };
                b.Opacity = set.RunsOn(id) ? 1 : .45;
                AutomationProperties.SetName(btn, m.Label);
                btn.Click += delegate
                {
                    monitor = id;
                    sceneId = Current();
                    Inspector();
                    Badges();
                };
                Canvas.SetLeft(btn, (m.R.L - l) * k);
                Canvas.SetTop(btn, (m.R.T - t) * k);
                c.Children.Add(btn);
            }
            c.Height = (bt - t) * k;
            Watch();
            F<CheckBox>("Ayni").Visibility = ms.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
            SpanBox(ms.Count);
        }

        /// <summary>Yayma yalnızca birden çok ekran aynı sahneyi gösterirken anlamlıdır.</summary>
        void SpanBox(int screens)
        {
            var b = F<CheckBox>("Yay");
            SceneDef d = eng.Find(sceneId);
            bool can = d != null && Engine.CanSpan(d);
            b.Visibility = screens > 1 && set.SameOnAll ? Visibility.Visible : Visibility.Collapsed;
            b.IsChecked = set.Span && can;
            b.IsEnabled = can;
            b.ToolTip = can ? null : L.T("Bu sahne her ekranda ayrı hesaplandığı için yayılamaz.");
        }

        // ---- sağ panel ----
        void Inspector()
        {
            SceneDef d = eng.Find(sceneId);
            if (d == null) return;
            filling = true;
            eng.Focus = sceneId;
            Watch();
            F<TextBlock>("Ad").Text = d.Title;
            F<TextBlock>("Ad").Visibility = d.Owned != null ? Visibility.Collapsed : Visibility.Visible;
            var given = F<TextBox>("AdGir");
            given.Visibility = d.Owned != null ? Visibility.Visible : Visibility.Collapsed;
            if (!given.IsKeyboardFocused || (string)given.Tag != d.Id) given.Text = d.Title;
            given.Tag = d.Id;
            F<TextBlock>("Aciklama").Text = d.About;
            var et = F<TextBlock>("SahneHata");
            string bad = Trouble(d);
            et.Visibility = bad != null ? Visibility.Visible : Visibility.Collapsed;
            et.Text = bad ?? "";
            F<StackPanel>("DosyaKutu").Visibility = d.FileKind != null ? Visibility.Visible : Visibility.Collapsed;
            if (d.FileKind != null)
            {
                bool adds = Settings.OwnKinds.Contains(d.Id);
                F<Button>("DosyaSec").Content = d.Owned != null ? L.T("Dosyayı değiştir") : d.FileKind == "video" ? adds ? L.T("Video ekle")
                    : L.T("Video seç") : adds ? L.T("Fotoğraf ekle") : L.T("Fotoğraf seç");
                F<Button>("DosyaKaldir").Visibility = d.Owned != null ? Visibility.Visible : Visibility.Collapsed;
                string f = Engine.FileFor(set, d);
                F<TextBlock>("DosyaAd").Visibility = d.Owned != null ? Visibility.Collapsed : Visibility.Visible;
                F<TextBlock>("DosyaAd").Text = f == null ? L.T("Dosyayı pencereye sürükleyebilirsin de.") : Path.GetFileName(f);
            }
            var p = F<StackPanel>("Parametreler");
            p.Children.Clear();
            foreach (Param q in d.Params) p.Children.Add(Row(d, q));
            F<Button>("Paylas").Visibility = d.Owned != null ? Visibility.Collapsed : Visibility.Visible; // adı kişisel bir dosyanın adıdır
            F<Button>("Sifirla").Visibility = d.Params.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            filling = false;
        }

        /// <summary>Sahnenin neden beklendiği gibi görünmediği; sorun yoksa null.</summary>
        string Trouble(SceneDef d)
        {
            string e;
            if (errors.TryGetValue(d.Id, out e)) return L.T("Bu sahne derlenemedi: ") + e.Split('\n')[0];
            if (d.Owned != null && !File.Exists(d.Owned))
                return L.T("Dosya bulunamadı.") + " " + L.T("Taşındıysa yeni yerini seç.");
            if (mediaErrors.TryGetValue(d.Id, out e) && e != null) return e;
            return d.Warning;
        }

        static string Num(double v) { return v.ToString("0.##", L.Culture); }
        FrameworkElement Row(SceneDef d, Param q)
        {
            float[] v = set.Get(d.Id, q.Name) ?? q.Def;
            var box = new StackPanel { Margin = new Thickness(0, 0, 0, 14) };
            if (q.Kind == "toggle")
            {
                var c = new CheckBox { Content = L.T(q.Label), IsChecked = v[0] > .5 };
                c.Click += delegate
                {
                    set.Set(d.Id, q.Name, new[] { c.IsChecked == true ? 1f : 0f });
                    Later();
                };
                box.Children.Add(c);
                return box;
            }
            if (q.Kind == "select")
            {
                box.Children.Add(new TextBlock { Text = L.T(q.Label), Margin = new Thickness(0, 0, 0, 7) });
                box.Children.Add(Chips(q.Options, (int)v[0], delegate(int i)
                {
                    set.Set(d.Id, q.Name, new[] { (float)i });
                    Later();
                }));
                return box;
            }
            var head = new DockPanel();
            if (q.Kind == "color")
            {
                var sw = new Border
                {
                    Width = 46, Height = 24, CornerRadius = new CornerRadius(5), BorderBrush = Br("Cizgi"), BorderThickness = new Thickness(1),
                    Background = Rgb(v)
                };
                var b = new Button { Content = sw, Padding = new Thickness(0), Background = Brushes.Transparent };
                AutomationProperties.SetName(b, L.T(q.Label));
                DockPanel.SetDock(b, Dock.Right);
                head.Children.Add(b);
                head.Children.Add(new TextBlock { Text = L.T(q.Label), VerticalAlignment = VerticalAlignment.Center });
                b.Click += delegate
                {
                    float[] n = set.Get(d.Id, q.Name) ?? q.Def;
                    using (var dlg = new WF.ColorDialog { FullOpen = true,
                        Color = System.Drawing.Color.FromArgb((int)(n[0] * 255), (int)(n[1] * 255), (int)(n[2] * 255)) })
                        if (dlg.ShowDialog(new Owner(w)) == WF.DialogResult.OK)
                        {
                            n = new[] { dlg.Color.R / 255f, dlg.Color.G / 255f, dlg.Color.B / 255f };
                            set.Set(d.Id, q.Name, n);
                            sw.Background = Rgb(n);
                            Later();
                        }
                };
                box.Children.Add(head);
                return box;
            }
            var val = new TextBlock { Foreground = Br("Soluk"), Text = Num(v[0]) };
            DockPanel.SetDock(val, Dock.Right);
            head.Children.Add(val);
            head.Children.Add(new TextBlock { Text = L.T(q.Label) });
            var s = new Slider
            {
                Minimum = q.Min, Maximum = q.Max, Value = v[0], SmallChange = (q.Max - q.Min) / 50, LargeChange = (q.Max - q.Min) / 10,
                Margin = new Thickness(0, 3, 0, 0)
            };
            AutomationProperties.SetName(s, L.T(q.Label));
            s.ValueChanged += delegate
            {
                if (filling) return;
                val.Text = Num(s.Value);
                set.Set(d.Id, q.Name, new[] { (float)s.Value });
                Later();
            };
            box.Children.Add(head);
            box.Children.Add(s);
            return box;
        }

        class Owner : WF.IWin32Window
        {
            readonly IntPtr h;
            public Owner(Window w) { h = new WindowInteropHelper(w).Handle; }
            public IntPtr Handle { get { return h; } }
        }

        static Brush Rgb(float[] v) { return new SolidColorBrush(Color.FromRgb((byte)(v[0] * 255), (byte)(v[1] * 255), (byte)(v[2] * 255))); }
        int grp;
        WrapPanel Chips(string[] o, int sel, Action<int> f)
        {
            var p = new WrapPanel();
            string g = "g" + grp++;
            for (int i = 0; i < o.Length; i++)
            {
                int k = i;
                var r = new RadioButton { Style = (Style)w.FindResource("Cip"), Content = L.T(o[i]), GroupName = g, IsChecked = i == sel };
                r.Checked += delegate { f(k); };
                p.Children.Add(r);
            }
            return p;
        }

        void Status()
        {
            if (w == null || !w.IsVisible) return;
            if (usage != null) Usage();
            if (care != null) care();
            var t = F<TextBlock>("Durum");
            if (safe)
            {
                t.Text = L.T("Güvenli mod");
                return;
            }
            if (eng.Fatal != null)
            {
                t.Text = L.F("Çizim durdu, birazdan yeniden denenecek: {0}", eng.Fatal);
                return;
            }
            t.Text = string.Join("        ", eng.Stats.Select(delegate(ScreenStat s)
            {
                return s.Label + ": " + (s.State
                    ?? L.F("{0} kare/sn, GPU {1:0.0} ms, çözünürlük {2}", Math.Round(s.Fps), s.GpuMs, L.Percent(s.Scale * 100)));
            }) .Concat(MonitorInfo.All().Where(delegate(MonitorInfo m) { return !set.RunsOn(m.Id); }).Select(delegate(MonitorInfo m)
            {
                return m.Label + L.T(": kapalı");
            })).ToArray());
            if (havaDurum != null || wHava != null) HavaDurum();
            if (set.Rotation != Rotations.Off) Follow();
            SmartText();
        }
    }
}
