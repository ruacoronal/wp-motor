using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Drawing = System.Drawing;
using WF = System.Windows.Forms;

namespace WpMotor
{
    /// <summary>Masaüstünde yazma kutusu, seçim listeleri ve widget'ların sağ tık menüsü.</summary>
    partial class Ui
    {
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, IntPtr pid);
        [DllImport("user32.dll")] static extern bool AttachThreadInput(uint a, uint b, bool on);
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();

        Action commit; // açık kutuyu kaydedip kapatır
        WF.ContextMenuStrip menu;

        void DesktopEvents()
        {
            eng.EditRequested += delegate(DesktopAction a)
            {
                UiRun(delegate { DesktopEdit(a); });
            };
            eng.MenuRequested += delegate(WidgetCfg c, Drawing.Point p)
            {
                UiRun(delegate { DesktopMenu(c, p); });
            };
            eng.DesktopTouched += delegate
            {
                UiRun(delegate
                {
                    if (commit != null) commit();
                    if (menu != null) menu.Close();
                });
            };
        }

        /// <summary>Tıklama masaüstünden kancayla alındığı için pencere öne kendiliğinden gelmez.</summary>
        static void BringForward(IntPtr h)
        {
            uint me = GetCurrentThreadId(), other = GetWindowThreadProcessId(GetForegroundWindow(), IntPtr.Zero);
            bool tied = other != 0 && other != me && AttachThreadInput(me, other, true);
            SetForegroundWindow(h);
            if (tied) AttachThreadInput(me, other, false);
        }

        // ---- yazma ----
        void DesktopEdit(DesktopAction a)
        {
            if (commit != null) commit();
            if (a.Verb == "bakim")
            {
                Show();
                F<RadioButton>("SekAyar").IsChecked = true;
                AyarSec("bakim");
                return;
            }
            if (a.Verb == "dosya")
            {
                PickPhoto(a.Cfg);
                return;
            }
            if (a.Verb == "uygulama")
            {
                PickApp(a.Cfg);
                return;
            }
            WOpt opt = WKind.Of(a.Cfg.Kind).Options.FirstOrDefault(delegate(WOpt o) { return o.Key == a.Key; });
            if (a.Verb == "klasor")
            {
                if (opt != null) PickFolder(a.Cfg, opt);
                return;
            }
            if (a.Verb == "sec")
            {
                if (opt != null) Choose(a, opt);
                return;
            }
            bool row = a.Key == "satir", lines = opt != null && opt.Kind == "lines", date = opt != null && opt.Kind == "date";
            bool habit = a.Key == "huy";
            List<Habit> habits = habit ? Habit.Read(a.Cfg.Get("kayit")) : null;
            string text = row ? RowText(a.Cfg, a.Index) : habit ? a.Index < habits.Count ? habits[a.Index].Name : "" : a.Cfg.Get(a.Key);
            string hint = row ? L.T("Yeni iş") : habit ? L.T("Yeni alışkanlık") : date ? L.T("gg.aa.yyyy") : a.Key.StartsWith("gun")
                ? L.T("Bu güne not") : opt != null ? L.T(opt.Label) : "";
            OpenBox(a, text, hint, lines, date, delegate(string s)
            {
                if (row)
                    eng.Todo(a.Cfg, a.Index, delegate(string old)
                    {
                        return s.Trim() == "" ? "" : (old.StartsWith("[x]") ? "[x] " : "") + s.Trim();
                    });
                else if (habit) eng.HabitName(a.Cfg, a.Index, s);
                else
                {
                    a.Cfg.Set(a.Key, lines ? s : s.Trim());
                    Feeds.Kick();
                    eng.RaiseChanged();
                }
                eng.Nudge();
            });
        }

        static string RowText(WidgetCfg c, int n)
        {
            List<string> l = Sheet.Lines(c.Get("satirlar"));
            if (n < 0 || n >= l.Count) return "";
            return l[n].StartsWith("[x]") ? l[n].Substring(3).Trim() : l[n].Trim();
        }

        static Brush Ink(byte r, byte g, byte b)
        {
            var x = new SolidColorBrush(Color.FromRgb(r, g, b));
            x.Freeze();
            return x;
        }

        void OpenBox(DesktopAction a, string text, string hint, bool lines, bool date, Action<string> store)
        {
            bool light = set.WTheme == 1;
            Drawing.Color ac = Sheet.Accent(set);
            Brush ink = light ? Ink(24, 24, 28) : Ink(255, 255, 255), edge = Ink(ac.R, ac.G, ac.B);
            VerticalAlignment va = lines ? VerticalAlignment.Top : VerticalAlignment.Center;
            var box = new TextBox
            {
                Text = text, AcceptsReturn = lines,
                TextWrapping = lines ? TextWrapping.Wrap : TextWrapping.NoWrap,
                Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = ink, CaretBrush = ink, SelectionBrush = edge,
                FontFamily = new FontFamily("Segoe UI"), VerticalContentAlignment = va, Padding = new Thickness(6, lines ? 6 : 0, 6, 0)
            };
            var ghost = new TextBlock
            {
                Text = hint, Foreground = ink, Opacity = .45, IsHitTestVisible = false, FontFamily = box.FontFamily, VerticalAlignment = va,
                Margin = new Thickness(8, lines ? 6 : 0, 0, 0)
            };
            var grid = new Grid();
            grid.Children.Add(ghost);
            grid.Children.Add(box);
            var frame = new Border
            {
                Background = light ? Ink(250, 250, 252) : Ink(30, 30, 36),
                BorderBrush = edge, BorderThickness = new Thickness(1.5), CornerRadius = new CornerRadius(8), Child = grid
            };
            var win = new Window
            {
                WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent, ShowInTaskbar = false, Topmost = true,
                ResizeMode = ResizeMode.NoResize, Content = frame, Title = "WP MOTOR", Width = 10, Height = 10, Left = a.Area.X, Top = a.Area.Y
            };
            Action refresh = delegate
            {
                ghost.Visibility = box.Text == "" ? Visibility.Visible : Visibility.Hidden;
                frame.BorderBrush = edge;
            };
            refresh();

            bool done = false;
            Action<bool> close = delegate(bool keep)
            {
                if (done) return;
                if (keep && date && !Sheet.ParseDate(box.Text).HasValue)
                {
                    frame.BorderBrush = Ink(255, 69, 58);
                    return;
                }
                done = true;
                commit = null;
                if (keep && box.Text != text) store(box.Text);
                win.Close();
            };
            // Geçersiz tarih yalnızca Enter'da uyarır; başka yere tıklanınca eski değerle kapanır.
            commit = delegate
            {
                close(true);
                close(false);
            };
            box.TextChanged += delegate { refresh(); };
            box.PreviewKeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Escape)
                {
                    e.Handled = true;
                    close(false);
                    return;
                }
                if (e.Key != Key.Enter || lines && (Keyboard.Modifiers & ModifierKeys.Control) == 0) return;
                e.Handled = true;
                bool again = a.Key == "satir" && box.Text.Trim() != "" && a.Index >= Sheet.Lines(a.Cfg.Get("satirlar")).Count;
                close(true);
                if (again) NextRow(a); // art arda yazmak için yeni satır açılır
            };
            // Windows arka plandaki bir programın öne geçmesini geciktirebilir; o sırada gelen odak kaybı vazgeçme sayılmaz.
            var opened = System.Diagnostics.Stopwatch.StartNew();
            Action front = delegate
            {
                BringForward(new WindowInteropHelper(win).Handle);
                win.Activate();
                box.Focus();
            };
            var retry = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(70) };
            retry.Tick += delegate
            {
                if (done || box.IsKeyboardFocused || opened.ElapsedMilliseconds > 600) retry.Stop();
                else front();
            };
            win.Deactivated += delegate { if (!done && opened.ElapsedMilliseconds > 600) commit(); };
            win.Closed += delegate { retry.Stop(); };
            win.SourceInitialized += delegate
            {
                double dpi = PresentationSource.FromVisual(win).CompositionTarget.TransformToDevice.M11;
                int h = (int)Math.Max(a.Area.Height, 26 * a.Unit);
                double k = a.Cfg.Kind == "liste" || a.Cfg.Kind == "not" ? Sheet.TextScale(a.Cfg, set) : 1;
                box.FontSize = ghost.FontSize = Math.Max(11, (a.Key == "baslik" ? 15 : 13.5 * k) * a.Unit / dpi);
                win.Width = a.Area.Width / dpi;
                win.Height = h / dpi;
                Win.SetWindowPos(new WindowInteropHelper(win).Handle, IntPtr.Zero, a.Area.X, a.Area.Y, a.Area.Width, h, 0x14);
            };
            win.Show();
            front();
            retry.Start();
            if (lines) box.CaretIndex = box.Text.Length;
            else box.SelectAll();
        }

        /// <summary>Eklenen işin altındaki satırda yeni kutu açar; widget dolduysa durur.</summary>
        void NextRow(DesktopAction a)
        {
            float top, height;
            int rows = Sheet.TodoRows(a.Cfg, Sheet.TextScale(a.Cfg, set), out top, out height);
            int n = Sheet.Lines(a.Cfg.Get("satirlar")).Count;
            if (n >= rows) return;
            Drawing.Rectangle r = a.Area;
            r.Y += (int)Math.Round(height * a.Unit);
            DesktopEdit(new DesktopAction { Cfg = a.Cfg, Verb = "yaz", Key = "satir", Index = n, Area = r, Unit = a.Unit });
        }

        void PickPhoto(WidgetCfg c)
        {
            using (var d = new WF.OpenFileDialog
            {
                Filter = L.T("Fotoğraflar|") + string.Join(";", Registration.Photos.Select(delegate(string e)
                {
                    return "*" + e;
                }).ToArray())
            })
            {
                if (d.ShowDialog() != WF.DialogResult.OK) return;
                c.Set("dosya", d.FileName);
                eng.RaiseChanged();
                eng.Nudge();
            }
        }

        // ---- menüler ----
        class MenuColors : WF.ProfessionalColorTable
        {
            public override Drawing.Color ToolStripDropDownBackground { get { return Theme.MenuBack; } }
            public override Drawing.Color ImageMarginGradientBegin { get { return Theme.MenuBack; } }
            public override Drawing.Color ImageMarginGradientMiddle { get { return Theme.MenuBack; } }
            public override Drawing.Color ImageMarginGradientEnd { get { return Theme.MenuBack; } }
            public override Drawing.Color MenuItemSelected { get { return Theme.MenuHover; } }
            public override Drawing.Color MenuItemBorder { get { return Theme.MenuHover; } }
            public override Drawing.Color MenuBorder { get { return Theme.MenuEdge; } }
            public override Drawing.Color SeparatorDark { get { return Theme.MenuEdge; } }
        }

        class MenuRenderer : WF.ToolStripProfessionalRenderer
        {
            public MenuRenderer() : base(new MenuColors()) { }
            protected override void OnRenderItemText(WF.ToolStripItemTextRenderEventArgs e)
            {
                e.TextColor = e.Item.Enabled ? Theme.MenuInk : Theme.MenuDim;
                base.OnRenderItemText(e);
            }
            protected override void OnRenderArrow(WF.ToolStripArrowRenderEventArgs e)
            {
                e.ArrowColor = Theme.MenuInk;
                base.OnRenderArrow(e);
            }
            protected override void OnRenderItemCheck(WF.ToolStripItemImageRenderEventArgs e)
            {
                Drawing.Rectangle r = e.ImageRectangle;
                using (var p = new Drawing.Pen(Theme.MenuMark, 2f))
                {
                    e.Graphics.SmoothingMode = Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    e.Graphics.DrawLines(p, new[] { new Drawing.PointF(r.X + 3, r.Y + r.Height * .55f),
                        new Drawing.PointF(r.X + r.Width * .42f, r.Bottom - 4), new Drawing.PointF(r.Right - 2, r.Y + 4) });
                }
            }
        }

        static WF.ContextMenuStrip NewMenu()
        {
            return new WF.ContextMenuStrip { Renderer = new MenuRenderer(), Font = new Drawing.Font("Segoe UI", 9.5f) };
        }

        static WF.ToolStripMenuItem Item(string text, bool on, Action a)
        {
            var i = new WF.ToolStripMenuItem(text) { Checked = on, Padding = new WF.Padding(0, 3, 0, 3) };
            if (a != null) i.Click += delegate { a(); };
            return i;
        }

        void ShowMenu(WF.ContextMenuStrip m, Drawing.Point p)
        {
            if (menu != null) menu.Dispose();
            menu = m;
            m.Show(p);
            BringForward(m.Handle);
        }

        void SetOption(WidgetCfg c, string key, string value)
        {
            c.Set(key, value);
            Feeds.Kick();
            eng.RaiseChanged();
            eng.Nudge();
        }

        void Choose(DesktopAction a, WOpt o)
        {
            WF.ContextMenuStrip m = NewMenu();
            AddChoices(m.Items, a.Cfg, o);
            ShowMenu(m, new Drawing.Point(a.Area.X, a.Area.Bottom));
        }

        void AddChoices(WF.ToolStripItemCollection to, WidgetCfg c, WOpt o)
        {
            for (int i = 0; i < o.Items.Length; i++)
            {
                string k = i.ToString();
                to.Add(Item(L.T(o.Items[i]), c.Int(o.Key) == i, delegate { SetOption(c, o.Key, k); }));
            }
        }

        /// <summary>Tek widget'ın yazısını bir adım büyütür ya da küçültür.</summary>
        void StepText(WidgetCfg c, float d)
        {
            c.Text = (float)Math.Round(Math.Max(Sheet.MinText, Math.Min(Sheet.MaxText, c.Text + d)), 2);
            Widgets.Touch();
            eng.RaiseChanged();
            eng.Nudge();
        }

        void DesktopMenu(WidgetCfg c, Drawing.Point p)
        {
            MonitorInfo mon = MonitorInfo.All().FirstOrDefault(delegate(MonitorInfo q)
            {
                return p.X >= q.R.L && p.X < q.R.R && p.Y >= q.R.T && p.Y < q.R.B;
            });
            if (mon == null) return;
            if (commit != null) commit();
            WKind kind = WKind.Of(c.Kind);
            WF.ContextMenuStrip m = NewMenu();
            if (kind.Sizes.Length > 1)
            {
                foreach (char s in kind.Sizes)
                {
                    string size = s.ToString();
                    m.Items.Add(Item(SizeName(s), c.Size == size, delegate { Resize(c, size, mon); }));
                }
                m.Items.Add(new WF.ToolStripSeparator());
            }
            if (c.Kind != "cerceve")
            {
                WF.ToolStripMenuItem up = Item(L.T("Yazıyı büyüt"), false, delegate { StepText(c, .15f); }),
                    down = Item(L.T("Yazıyı küçült"), false, delegate
                {
                    StepText(c, -.15f);
                });
                up.Enabled = c.Text < Sheet.MaxText;
                down.Enabled = c.Text > Sheet.MinText;
                m.Items.Add(up);
                m.Items.Add(down);
                m.Items.Add(new WF.ToolStripSeparator());
            }
            foreach (WOpt opt in kind.Options)
            {
                WOpt o = opt;
                if (o.Kind == "toggle")
                    m.Items.Add(Item(L.T(o.Label), c.On(o.Key), delegate { SetOption(c, o.Key, c.On(o.Key) ? "0" : "1"); }));
                else if (o.Kind == "select" || o.Kind == "combo")
                {
                    WF.ToolStripMenuItem sub = Item(L.T(o.Label), false, null);
                    sub.DropDown.Renderer = m.Renderer;
                    AddChoices(sub.DropDownItems, c, o);
                    m.Items.Add(sub);
                }
            }
            foreach (WOpt opt in kind.Options)
            {
                WOpt o = opt;
                if (o.Kind == "folder")
                {
                    m.Items.Add(Item(L.T(o.Label) + "…", false, delegate { PickFolder(c, o); }));
                    if (c.Get(o.Key) != "")
                        m.Items.Add(Item(L.T("Klasörü kaldır"), false, delegate { Applied(c, o.Key, ""); }));
                }
                if (o.Kind != "apps") continue;
                m.Items.Add(Item(L.T("Kısayol ekle") + "…", false, delegate { PickApp(c); }));
                WF.ToolStripMenuItem drop = Item(L.T("Kısayolu kaldır"), false, null);
                drop.DropDown.Renderer = m.Renderer;
                List<string> apps = Sheet.Lines(c.Get(o.Key));
                for (int i = 0; i < apps.Count; i++)
                {
                    int k = i;
                    drop.DropDownItems.Add(Item(Icons.NameOf(apps[i]), false, delegate { DropApp(c, k); }));
                }
                drop.Enabled = apps.Count > 0;
                m.Items.Add(drop);
            }
            m.Items.Add(new WF.ToolStripSeparator());
            m.Items.Add(Item(L.T("Otomatik hizala"), set.WAlign, delegate
            {
                SetAlign(!set.WAlign);
                eng.RaiseChanged();
            }));
            m.Items.Add(Item(L.T("Yerinde kilitle"), set.WLock, delegate
            {
                set.WLock = !set.WLock;
                eng.RaiseChanged();
            }));
            m.Items.Add(Item(L.T("Düzenle…"), false, delegate
            {
                Show();
                F<RadioButton>("SekWidget").IsChecked = true;
                if (c.Mon != "*") wMon = c.Mon;
                WMonitors();
                WPreview();
                WFrames();
                WSelect(c.Id);
            }));
            m.Items.Add(new WF.ToolStripSeparator());
            m.Items.Add(Item(L.T("Bu ekranda widget'ları gizle"), false, delegate { ShowWidgetsOn(mon.Id, false); }));
            m.Items.Add(Item(L.T("Kaldır"), false, delegate
            {
                WDrop(c);
                eng.RaiseChanged();
            }));
            ShowMenu(m, p);
        }

        // ---- yerleşim ----
        static string SizeName(char s) { return L.T(s == 'S' ? "Küçük" : s == 'M' ? "Orta" : "Büyük"); }

        void Resize(WidgetCfg c, string size, MonitorInfo m)
        {
            Drawing.RectangleF r = Widgets.Place(c, m.R.W, m.R.H);
            c.Size = size;
            Widgets.MoveTo(c, r.X, r.Y, m.R.W, m.R.H);
            if (set.WAlign) Align.Settle(Widgets.For(set, m.Id), c, m.R.W, m.R.H);
            Widgets.Touch();
            eng.RaiseChanged();
        }

        void WDrop(WidgetCfg c)
        {
            set.Widgets = set.Widgets.Where(delegate(WidgetCfg o) { return o != c; }).ToList();
            Widgets.Touch();
        }

        /// <summary>Otomatik hizalama açılınca var olan düzen de hemen toparlanır.</summary>
        void SetAlign(bool on)
        {
            set.WAlign = on;
            if (on) Tidy();
            Later();
        }

        /// <summary>Her ekranın kendine ait widget'larını, ortak olanları ise ana ekrana göre hizalar.</summary>
        void Tidy()
        {
            var done = new HashSet<string>();
            foreach (MonitorInfo m in MonitorInfo.All().OrderByDescending(delegate(MonitorInfo q) { return q.Primary; }))
            {
                List<WidgetCfg> here = Widgets.For(set, m.Id);
                if (here.All(delegate(WidgetCfg c) { return done.Contains(c.Id); })) continue;
                Align.Tidy(here, m.R.W, m.R.H);
                foreach (WidgetCfg c in here) done.Add(c.Id);
            }
            Widgets.Touch();
            eng.Nudge();
        }
    }
}
