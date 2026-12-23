using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using WF = System.Windows.Forms;

namespace WpMotor
{
    /// <summary>Widget'lar sekmesi: soldan ekle, ortadaki canlı ekranda sürükle, sağdan ayarla.</summary>
    partial class Ui
    {
        string wMon, wSel;
        WriteableBitmap pvBmp;
        readonly Dictionary<string, Grid> frames = new Dictionary<string, Grid>();
        TextBlock wHava;
        static readonly string[] Accents =
        {
            "#FF9F0A", "#FF453A", "#FF375F", "#BF5AF2", "#5E5CE6", "#0A84FF", "#64D2FF", "#30D158", "#FFD60A", "#FFFFFF"
        };
        MonitorInfo WMonitor()
        {
            var ms = MonitorInfo.All();
            return ms.FirstOrDefault(delegate(MonitorInfo m) { return m.Id == wMon; }) ?? MonitorInfo.Main(ms);
        }

        WidgetCfg Sel()
        {
            return wSel == null || set.Widgets == null ? null : set.Widgets.FirstOrDefault(delegate(WidgetCfg c) { return c.Id == wSel; });
        }

        void WidgetPage()
        {
            wMon = WMonitor().Id;
            var pal = F<StackPanel>("WPalet");
            foreach (WKind k in WKind.All)
            {
                WKind kind = k;
                var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                text.Children.Add(new TextBlock { Text = L.T(k.Name), FontWeight = FontWeights.SemiBold });
                text.Children.Add(new TextBlock { Text = L.T(k.Desc), Foreground = Br("Soluk"), FontSize = 11.5,
                    TextTrimming = TextTrimming.CharacterEllipsis });
                var row = new DockPanel();
                var tile = new Border
                {
                    Width = 34, Height = 34, CornerRadius = new CornerRadius(8), Background = Br("Ust"), Margin = new Thickness(0, 0, 11, 0),
                    Child = Icon(k.Icon, 16)
                };
                DockPanel.SetDock(tile, Dock.Left);
                row.Children.Add(tile);
                row.Children.Add(text);
                var b = new Button { Style = (Style)w.FindResource("Satir"), Content = row, ToolTip = L.T("Ekrana ekle") };
                AutomationProperties.SetName(b, L.F("{0} ekle", L.T(k.Name)));
                b.Click += delegate { AddWidget(kind); };
                pal.Children.Add(b);
            }
            F<Grid>("WAlan").SizeChanged += delegate { WLayout(); };
            F<Canvas>("WTuval").MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.OriginalSource == F<Canvas>("WTuval")) WSelect(null);
            };
            F<Grid>("SayfaWidget").PreviewKeyDown += delegate(object q, KeyEventArgs e)
            {
                if ((Keyboard.Modifiers & ModifierKeys.Control) == 0 || e.Key != Key.Z && e.Key != Key.Y) return;
                e.Handled = true;
                if (e.Key == Key.Z) Undo(undo, redo);
                else Undo(redo, undo);
            };
            WMonitors();
            WFrames();
            WInspect();
        }

        static readonly FontFamily IconFont = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
        TextBlock Icon(string g, double size)
        {
            return new TextBlock
            {
                Text = g, FontFamily = IconFont, FontSize = size, HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center, TextAlignment = TextAlignment.Center
            };
        }

        void OnPreview(PixelFrame f)
        {
            app.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(delegate
            {
                try
                {
                    if (w == null) return;
                    if (pvBmp == null || pvBmp.PixelWidth != f.W || pvBmp.PixelHeight != f.H)
                    {
                        pvBmp = new WriteableBitmap(f.W, f.H, 96, 96, PixelFormats.Bgr32, null);
                        F<Border>("WEkran").Background = new ImageBrush(pvBmp) { Stretch = Stretch.Fill };
                    }
                    pvBmp.WritePixels(new Int32Rect(0, 0, f.W, f.H), f.Px, f.W * 4, 0);
                }
                finally { f.Release(); }
            }));
        }

        void WMonitors()
        {
            var ms = MonitorInfo.All();
            var p = F<StackPanel>("WEkranlar");
            p.Children.Clear();
            if (ms.Count < 2) return;
            p.Children.Add(Seg(ms.Select(delegate(MonitorInfo m) { return m.Label; }).ToArray(), Math.Max(0, ms.FindIndex(delegate(MonitorInfo m)
            {
                return m.Id == wMon;
            })), delegate(int i)
            {
                wMon = ms[i].Id;
                WPreview();
                WSelect(null);
                WLayout();
            }));
        }

        void WPreview() { eng.Preview = F<RadioButton>("SekWidget").IsChecked == true ? wMon : null; }

        // ---- ekle, seç, kaldır ----
        void AddWidget(WKind k) { AddWidget(k, WMonitor()); }
        void AddWidget(WKind k, MonitorInfo m)
        {
            var c = k.New();
            if (MonitorInfo.All().Count > 1 && !set.SameOnAll) c.Mon = m.Id;
            PlaceFree(c, m, 0, 0);
            set.Widgets = new List<WidgetCfg>(set.Widgets) { c };
            WChanged();
            Weather.Kick();
            if (w == null) return;
            WFrames();
            WSelect(c.Id);
        }

        /// <summary>İstenen köşeye en yakın boş yere koyar; yer kalmadıysa ortaya.</summary>
        void PlaceFree(WidgetCfg c, MonitorInfo m, float x, float y)
        {
            int W = m.R.W, H = m.R.H;
            if (Align.Nearest(Align.Others(Widgets.For(set, m.Id), c, W, H), Widgets.Place(c, W, H).Size, W, H, ref x, ref y))
                Widgets.MoveTo(c, x, y, W, H);
            else c.X = c.Y = .5f;
        }

        void WChanged()
        {
            Widgets.Touch();
            Controls.Kick();
            Later();
        }

        void WRemove(WidgetCfg c)
        {
            WDrop(c);
            WChanged();
            WFrames();
            WSelect(null);
        }

        void WSelect(string id)
        {
            bool same = wSel == id;
            wSel = id;
            foreach (var f in frames) Paint(f.Value, f.Key == id);
            if (!same || id == null) WInspect();
        }

        // ---- canlı ekran ----
        /// <summary>Widget'ın çerçevesi. Izgaranın kendisi ekran okuyucuya görünmez; bu, adıyla ve yeriyle görünür.</summary>
        class Frame_ : Grid
        {
            class Peer : System.Windows.Automation.Peers.FrameworkElementAutomationPeer
            {
                public Peer(Frame_ f) : base(f) { }
                protected override System.Windows.Automation.Peers.AutomationControlType GetAutomationControlTypeCore()
                {
                    return System.Windows.Automation.Peers.AutomationControlType.Custom;
                }
                protected override string GetLocalizedControlTypeCore() { return "widget"; }
                protected override bool IsControlElementCore() { return true; }
            }

            protected override System.Windows.Automation.Peers.AutomationPeer OnCreateAutomationPeer() { return new Peer(this); }
        }

        void WFrames()
        {
            string focused = frames.Where(delegate(KeyValuePair<string, Grid> f) { return f.Value.IsKeyboardFocusWithin;
                }) .Select(delegate(KeyValuePair<string, Grid> f)
            {
                return f.Key;
            }).FirstOrDefault();
            var cv = F<Canvas>("WTuval");
            cv.Children.Clear();
            frames.Clear();
            var list = Widgets.For(set, WMonitor().Id);
            foreach (WidgetCfg q in list)
            {
                WidgetCfg c = q;
                var g = new Frame_ { Background = Brushes.Transparent, Cursor = Cursors.SizeAll, Focusable = true, FocusVisualStyle = null };
                AutomationProperties.SetHelpText(g, L.T("Ok tuşları taşır, artı ve eksi boyutlandırır, Delete kaldırır, Esc seçimi bırakır."));
                AutomationProperties.SetName(g, L.T(WKind.Of(c.Kind).Name));
                g.Children.Add(new Rectangle { RadiusX = 9, RadiusY = 9, Margin = new Thickness(-4), StrokeThickness = 1.5,
                    IsHitTestVisible = false });
                var del = new Button
                {
                    Style = (Style)w.FindResource("Yuvarlak"), Content = Icon("\uE738", 9), HorizontalAlignment = HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(-13, -13, 0, 0), ToolTip = L.T("Kaldır")
                };
                AutomationProperties.SetName(del, L.T("Kaldır"));
                del.Click += delegate { WRemove(c); };
                g.Children.Add(del);
                var grip = new Border
                {
                    Width = 14, Height = 14, CornerRadius = new CornerRadius(7), Background = Brushes.White, BorderBrush = Br("Vurgu"),
                    BorderThickness = new Thickness(3), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom,
                    Margin = new Thickness(0, 0, -10, -10), Cursor = Cursors.SizeNWSE, ToolTip = L.T("Ölçekle")
                };
                g.Children.Add(grip);
                Drag(g, c);
                Resize_(grip, c);
                g.MouseEnter += delegate
                {
                    if (c.Id != wSel)
                        ((Rectangle)g.Children[0]).Stroke = new SolidColorBrush(Color.FromArgb(150, 255, 255, 255));
                };
                g.MouseLeave += delegate { Paint(g, c.Id == wSel); };
                g.KeyDown += delegate(object s, KeyEventArgs e) { WKey(c, e); };
                g.GotKeyboardFocus += delegate { if (wSel != c.Id) WSelect(c.Id); };
                cv.Children.Add(g);
                frames[c.Id] = g;
                Paint(g, c.Id == wSel);
            }
            Banner(list.Count);
            WLayout();
            Grid again;
            if (focused != null && (frames.TryGetValue(focused, out again) || (again = frames.Values.FirstOrDefault()) != null))
                again.Focus();
        }

        /// <summary>Canlı ekranın ortasındaki yazı: ekran kapalı, widget'lar gizli ya da hiç widget yok.</summary>
        void Banner(int count)
        {
            string t = !set.RunsOn(wMon) ? L.T("Duvar kağıdı bu ekranda kapalı.") : !set.WidgetsOn(wMon) ? L.T("Widget'lar bu ekranda gizli.")
                : count == 0 ? L.T("Bu ekranda widget yok.\nSoldan birini seçerek başla.") : null;
            F<Border>("WBos").Visibility = t == null ? Visibility.Collapsed : Visibility.Visible;
            F<TextBlock>("WBosYazi").Text = t ?? "";
        }

        void Paint(Grid g, bool on)
        {
            ((Rectangle)g.Children[0]).Stroke = on ? Br("Vurgu") : Brushes.Transparent;
            g.Children[1].Visibility = g.Children[2].Visibility = on ? Visibility.Visible : Visibility.Hidden;
            Panel.SetZIndex(g, on ? 5 : 0);
        }
        double wk = 1; // önizleme pikseli / ekran pikseli
        void WLayout()
        {
            var a = F<Grid>("WAlan");
            var m = WMonitor();
            if (a.ActualWidth < 60 || a.ActualHeight < 60) return;
            double r = m.R.W / (double)m.R.H, ww = Math.Min(a.ActualWidth, a.ActualHeight * r);
            var s = F<Border>("WEkran");
            s.Width = Math.Floor(ww);
            s.Height = Math.Floor(ww / r);
            wk = s.Width / m.R.W;
            eng.PreviewHeight = (int)(s.Height * VisualTreeHelper.GetDpi(w).DpiScaleY);
            var l = Widgets.For(set, m.Id);
            if (l.Count != frames.Count || l.Any(delegate(WidgetCfg c) { return !frames.ContainsKey(c.Id); }))
            {
                WFrames();
                return;
            }
            foreach (WidgetCfg c in l) Put(c, m);
        }

        void Put(WidgetCfg c, MonitorInfo m)
        {
            Grid g;
            if (!frames.TryGetValue(c.Id, out g)) return;
            var p = Widgets.Place(c, m.R.W, m.R.H);
            g.Width = p.Width * wk;
            g.Height = p.Height * wk;
            Canvas.SetLeft(g, p.X * wk);
            Canvas.SetTop(g, p.Y * wk);
            AutomationProperties.SetItemStatus(g,
                L.F("soldan {0}, üstten {1}, boyut {2}", Math.Round(p.X), Math.Round(p.Y), L.Percent(Math.Round(c.Scale * 100))));
            eng.Nudge();
        }

        void Drag(Grid g, WidgetCfg c)
        {
            Point at = new Point();
            System.Drawing.RectangleF from = new System.Drawing.RectangleF();
            bool on = false, moved = false;
            var cv = F<Canvas>("WTuval");
            g.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                WSelect(c.Id);
                g.Focus();
                var m = WMonitor();
                at = e.GetPosition(cv);
                from = Widgets.Place(c, m.R.W, m.R.H);
                on = g.CaptureMouse();
                moved = false;
                e.Handled = true;
            };
            g.MouseMove += delegate(object s, MouseEventArgs e)
            {
                if (!on || !g.IsMouseCaptured) return;
                Point p = e.GetPosition(cv);
                if (!moved && Math.Abs(p.X - at.X) + Math.Abs(p.Y - at.Y) < 4) return;
                moved = true;
                var m = WMonitor();
                float x = from.X + (float)((p.X - at.X) / wk), y = from.Y + (float)((p.Y - at.Y) / wk);
                if ((Keyboard.Modifiers & ModifierKeys.Alt) == 0) Snap(c, m, ref x, ref y, from.Width, from.Height);
                else Guides(null, null);
                Widgets.MoveTo(c, x, y, m.R.W, m.R.H);
                Put(c, m);
            };
            g.MouseLeftButtonUp += delegate
            {
                if (!on) return;
                on = false;
                g.ReleaseMouseCapture();
                Guides(null, null);
                if (moved) Drop(c);
            };
            g.LostMouseCapture += delegate
            {
                if (on)
                {
                    on = false;
                    Guides(null, null);
                    Later();
                }
            };
        }

        void Snap(WidgetCfg c, MonitorInfo m, ref float x, ref float y, float ww, float hh)
        {
            float? gx, gy;
            Align.Snap(Align.Others(Widgets.For(set, m.Id), c, m.R.W, m.R.H), new System.Drawing.SizeF(ww, hh), m.R.W, m.R.H, (float)(7 / wk), ref x,
                ref y, out gx, out gy);
            Guides(gx * wk, gy * wk);
        }

        /// <summary>Otomatik hizalama açıksa bırakılan widget'ı oturtur. Alt tuşu basılıyken bırakılan yerde kalır.</summary>
        void Drop(WidgetCfg c)
        {
            MonitorInfo m = WMonitor();
            if (set.WAlign && (Keyboard.Modifiers & ModifierKeys.Alt) == 0)
                Align.Settle(Widgets.For(set, m.Id), c, m.R.W, m.R.H);
            Put(c, m);
            Later();
        }

        void Guides(double? x, double? y)
        {
            Line v = F<Line>("WDikey"), h = F<Line>("WYatay");
            var s = F<Border>("WEkran");
            v.Visibility = x == null ? Visibility.Hidden : Visibility.Visible;
            h.Visibility = y == null ? Visibility.Hidden : Visibility.Visible;
            if (x != null)
            {
                v.X1 = v.X2 = Math.Round(x.Value) + .5;
                v.Y2 = s.Height;
            }
            if (y != null)
            {
                h.Y1 = h.Y2 = Math.Round(y.Value) + .5;
                h.X2 = s.Width;
            }
        }

        void Resize_(Border grip, WidgetCfg c)
        {
            bool on = false;
            var cv = F<Canvas>("WTuval");
            grip.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                on = grip.CaptureMouse();
                e.Handled = true;
            };
            grip.MouseMove += delegate(object s, MouseEventArgs e)
            {
                if (!on) return;
                var m = WMonitor();
                var r = Widgets.Place(c, m.R.W, m.R.H);
                Point p = e.GetPosition(cv);
                float u = Widgets.Unit(m.R.W, m.R.H),
                    k = (float)Math.Max((p.X / wk - r.X) / (c.Units.Width * u), (p.Y / wk - r.Y) / (c.Units.Height * u));
                if (Math.Abs(k - 1) < .04) k = 1;
                WScale(c, k);
                e.Handled = true;
            };
            grip.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                if (!on) return;
                on = false;
                grip.ReleaseMouseCapture();
                Drop(c);
                WInspect();
                e.Handled = true;
            };
        }

        void WScale(WidgetCfg c, float k)
        {
            var m = WMonitor();
            var r = Widgets.Place(c, m.R.W, m.R.H);
            c.Scale = (float)Math.Round(Math.Max(.5, Math.Min(2.5, k)), 2);
            Widgets.MoveTo(c, r.X, r.Y, m.R.W, m.R.H);
            Put(c, m);
        }

        void WKey(WidgetCfg c, KeyEventArgs e)
        {
            var m = WMonitor();
            var r = Widgets.Place(c, m.R.W, m.R.H);
            float d = (Keyboard.Modifiers & ModifierKeys.Shift) != 0 ? 1 : 10;
            float x = r.X, y = r.Y;
            if (e.Key == Key.Delete || e.Key == Key.Back)
            {
                WRemove(c);
                e.Handled = true;
                return;
            }
            if (e.Key == Key.Escape)
            {
                WSelect(null);
                e.Handled = true;
                return;
            }
            float grow = e.Key == Key.Add || e.Key == Key.OemPlus ? .05f : e.Key == Key.Subtract || e.Key == Key.OemMinus ? -.05f : 0;
            if (grow != 0)
            {
                WScale(c, c.Scale + grow);
                Later();
                WInspect();
                e.Handled = true;
                return;
            }
            if (e.Key == Key.Left) x -= d;
            else if (e.Key == Key.Right) x += d;
            else if (e.Key == Key.Up) y -= d;
            else if (e.Key == Key.Down) y += d;
            else return;
            Widgets.MoveTo(c, x, y, m.R.W, m.R.H);
            Put(c, m);
            Later();
            e.Handled = true;
        }

        // ---- sağ panel ----
        void WTitle(StackPanel p, string icon, string t, string d)
        {
            var row = new DockPanel { Margin = new Thickness(0, 0, 0, 20) };
            var tile = new Border
            {
                Width = 40, Height = 40, CornerRadius = new CornerRadius(10), Background = Br("Ust"), Margin = new Thickness(0, 0, 12, 0),
                Child = Icon(icon, 19)
            };
            DockPanel.SetDock(tile, Dock.Left);
            row.Children.Add(tile);
            var s = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            s.Children.Add(new TextBlock { Text = t, FontSize = 17, FontWeight = FontWeights.SemiBold });
            s.Children.Add(new TextBlock { Text = d, Foreground = Br("Soluk"), TextWrapping = TextWrapping.Wrap });
            row.Children.Add(s);
            p.Children.Add(row);
        }

        void WRow(StackPanel p, string t, FrameworkElement e)
        {
            p.Children.Add(new TextBlock { Text = t, Foreground = Br("Soluk"), Margin = new Thickness(0, 0, 0, 7) });
            e.Margin = new Thickness(0, 0, 0, 18);
            p.Children.Add(e);
        }

        void WSlide(StackPanel p, string t, double min, double max, double v, Func<double, string> show, Action<double> f)
        {
            var head = new DockPanel();
            var val = new TextBlock { Text = show(v), Foreground = Br("Yazi") };
            DockPanel.SetDock(val, Dock.Right);
            head.Children.Add(val);
            head.Children.Add(new TextBlock { Text = t, Foreground = Br("Soluk") });
            p.Children.Add(head);
            var s = new Slider
            {
                Minimum = min, Maximum = max, Value = v, SmallChange = (max - min) / 50, LargeChange = (max - min) / 10,
                Margin = new Thickness(0, 3, 0, 14)
            };
            AutomationProperties.SetName(s, t);
            s.ValueChanged += delegate
            {
                val.Text = show(s.Value);
                f(s.Value);
            };
            p.Children.Add(s);
        }

        void TextSlide(StackPanel p, float v, Action<float> f)
        {
            WSlide(p, L.T("Yazı boyutu"), Sheet.MinText, Sheet.MaxText, v, delegate(double q) { return L.Percent(q * 100); }, delegate(double q)
            {
                f((float)Math.Round(q, 2));
                WChanged();
            });
        }

        void WInspect()
        {
            var p = F<StackPanel>("WAyar");
            p.Children.Clear();
            wHava = null;
            WidgetCfg c = Sel();
            if (c == null)
            {
                WLook(p);
                return;
            }
            WKind k = WKind.Of(c.Kind);
            WTitle(p, k.Icon, L.T(k.Name), L.T(k.Desc));
            if (k.Sizes.Length > 1)
            {
                var names = k.Sizes.Select(SizeName).ToArray();
                WRow(p, L.T("Boyut"), Seg(names, k.Sizes.IndexOf(c.Size), delegate(int i)
                {
                    Resize(c, k.Sizes.Substring(i, 1), WMonitor());
                }));
            }
            WSlide(p, L.T("Ölçek"), .5, 2.5, c.Scale, delegate(double v) { return L.Percent(v * 100); }, delegate(double v)
            {
                WScale(c, (float)v);
                Later();
            });
            if (c.Kind != "cerceve") TextSlide(p, c.Text, delegate(float v) { c.Text = v; });
            var ms = MonitorInfo.All();
            if (ms.Count > 1)
            {
                var ids = new List<string> { "*" };
                ids.AddRange(ms.Select(delegate(MonitorInfo m) { return m.Id; }));
                var lab = new List<string> { L.T("Hepsi") };
                lab.AddRange(ms.Select(delegate(MonitorInfo m, int i) { return L.T("Ekran ") + (i + 1); }));
                WRow(p, L.T("Göründüğü ekran"), Seg(lab.ToArray(), Math.Max(0, ids.IndexOf(c.Mon)), delegate(int i)
                {
                    c.Mon = ids[i];
                    WChanged();
                    if (c.Mon != "*" && c.Mon != wMon)
                    {
                        wMon = c.Mon;
                        WMonitors();
                        WPreview();
                    }
                    WFrames();
                }));
            }
            if (k.Options.Any(delegate(WOpt o) { return o.Kind == "text" || o.Kind == "lines" || o.Kind == "date"; }))
                WHint(p);
            foreach (WOpt o in k.Options) WOption(p, c, o);
            if (c.Kind == "hava" || c.Kind == "gunes")
            {
                wHava = new TextBlock { Foreground = Br("Soluk"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10) };
                p.Children.Add(wHava);
                var b = new Button
                {
                    Content = L.T("Konumu değiştir"), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 18)
                };
                b.Click += delegate
                {
                    F<RadioButton>("SekAyar").IsChecked = true;
                    AyarSec("konum");
                };
                p.Children.Add(b);
                HavaDurum();
            }
            var acts = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
            var copy = new Button { Content = L.T("Çoğalt"), Margin = new Thickness(0, 0, 8, 0) };
            copy.Click += delegate
            {
                var n = c.Copy();
                {
                    var m = WMonitor();
                    var r = Widgets.Place(c, m.R.W, m.R.H);
                    PlaceFree(n, m, r.X, r.Bottom);
                }
                set.Widgets = new List<WidgetCfg>(set.Widgets) { n };
                WChanged();
                WFrames();
                WSelect(n.Id);
            };
            acts.Children.Add(copy);
            var del = new Button { Content = L.T("Kaldır"), Foreground = Br("Hata") };
            del.Click += delegate { WRemove(c); };
            acts.Children.Add(del);
            p.Children.Add(acts);
        }

        void WOption(StackPanel p, WidgetCfg c, WOpt o)
        {
            if (o.Kind == "text" || o.Kind == "lines" || o.Kind == "date") return; // masaüstünde, widget'ın üstünde yazılır
            if (WMore(p, c, o)) return;
            Action<string> put = delegate(string v)
            {
                c.Set(o.Key, v);
                Later();
                Feeds.Kick();
                if (c.Kind == "saat" && o.Key == "tarih") Put(c, WMonitor());
            };
            if (o.Kind == "toggle")
            {
                var t = new CheckBox { Content = L.T(o.Label), IsChecked = c.On(o.Key), Margin = new Thickness(0, 0, 0, 14) };
                t.Click += delegate { put(t.IsChecked == true ? "1" : "0"); };
                p.Children.Add(t);
                return;
            }
            if (o.Kind == "select")
            {
                WRow(p, L.T(o.Label), Seg(o.Items, c.Int(o.Key), delegate(int i) { put(i.ToString()); }));
                return;
            }
            if (o.Kind == "combo")
            {
                WRow(p, L.T(o.Label), Combo(o.Items, c.Int(o.Key), delegate(int i) { put(i.ToString()); }));
                return;
            }
            if (o.Kind == "file")
            {
                var pick = new Button { Content = L.T("Fotoğraf seç"), HorizontalAlignment = HorizontalAlignment.Left };
                pick.Click += delegate { PickPhoto(c); };
                WRow(p, c.Get(o.Key) == "" ? L.T("Henüz seçilmedi") : System.IO.Path.GetFileName(c.Get(o.Key)), pick);
            }
        }

        /// <summary>Yazı içeren widget'lar masaüstünde düzenlenir; burada yalnızca yolu gösterilir.</summary>
        void WHint(StackPanel p)
        {
            var s = new StackPanel();
            s.Children.Add(new TextBlock { Text = set.WClicks ? L.T("Yazmak için masaüstünde widget'ın üstüne tıkla.")
                : L.T("Yazmak için önce masaüstünde tıklamayı aç."), TextWrapping = TextWrapping.Wrap });
            var b = new Button
            {
                Content = set.WClicks ? L.T("Masaüstünü göster") : L.T("Tıklamayı aç"),
                HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 10, 0, 0)
            };
            b.Click += delegate
            {
                if (!set.WClicks)
                {
                    set.WClicks = true;
                    Later();
                    WInspect();
                    return;
                }
                dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
                shell.MinimizeAll();
            };
            s.Children.Add(b);
            p.Children.Add(new Border { Background = Br("Yuzey"), CornerRadius = new CornerRadius(9), Padding = new Thickness(14, 12, 14, 14),
                Margin = new Thickness(0, 0, 0, 18), Child = s });
        }

        /// <summary>Hiçbir widget seçili değilken: bütün widget'ların ortak görünümü.</summary>
        void WLook(StackPanel p)
        {
            WTitle(p, "\uE790", L.T("Görünüm"), L.T("Bütün widget'lara uygulanır"));
            string[] n = { L.T("Koyu cam"), L.T("Açık cam"), L.T("Düz koyu"), L.T("Saydam") };
            var g = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2, Margin = new Thickness(-4, 0, -4, 0) };
            string grp_ = "tema" + grp++;
            for (int i = 0; i < 4; i++)
            {
                int k = i;
                var art = new Grid { Height = 62 };
                art.Children.Add(new Border { CornerRadius = new CornerRadius(7),
                    Background = new LinearGradientBrush(Color.FromRgb(74, 108, 214), Color.FromRgb(232, 142, 120), 30) });
                var pane = new Border
                {
                    Width = 62, Height = 38, CornerRadius = new CornerRadius(8),
                    Background = new SolidColorBrush(i == 0 ? Color.FromArgb(150, 18, 18, 26) : i == 1 ? Color.FromArgb(205, 250, 250, 253) : i == 2
                        ? Color.FromRgb(24, 24, 28) : Colors.Transparent)
                };
                var ink = i == 1 ? new SolidColorBrush(Color.FromRgb(28, 28, 32)) : Brushes.White;
                pane.Child = new TextBlock
                {
                    Text = "09:41", FontWeight = FontWeights.SemiBold, FontSize = 14, Foreground = ink,
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
                };
                art.Children.Add(pane);
                var s = new StackPanel();
                s.Children.Add(art);
                s.Children.Add(new TextBlock { Text = n[i], HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 7, 0, 1) });
                var r = new RadioButton { Style = (Style)w.FindResource("Kutu"), Content = s, GroupName = grp_, IsChecked = set.WTheme == i };
                AutomationProperties.SetName(r, n[i]);
                r.Checked += delegate
                {
                    set.WTheme = k;
                    WChanged();
                };
                g.Children.Add(r);
            }
            WRow(p, L.T("Tema"), g);
            g.Margin = new Thickness(-4, 0, -4, 14);
            WSlide(p, L.T("Cam yoğunluğu"), 0, 1, set.WOpacity, delegate(double v) { return L.Percent(v * 100); }, delegate(double v)
            {
                set.WOpacity = (float)v;
                Later();
            });
            TextSlide(p, set.WText, delegate(float v) { set.WText = v; });
            WSlide(p, L.T("Köşe yuvarlaklığı"), 0, 60, set.WRadius, delegate(double v) { return Math.Round(v).ToString(); }, delegate(double v)
            {
                set.WRadius = (float)v;
                Later();
            });
            var sw = new WrapPanel { Margin = new Thickness(0, 0, -6, 0) };
            string g2 = "renk" + grp++;
            foreach (string a in Accents)
            {
                string hex = a;
                var r = new RadioButton
                {
                    Style = (Style)w.FindResource("Renk"),
                    Background = (Brush)new BrushConverter().ConvertFromString(a),
                    GroupName = g2, IsChecked = string.Equals(set.WAccent, a, StringComparison.OrdinalIgnoreCase)
                };
                AutomationProperties.SetName(r, a);
                r.Checked += delegate
                {
                    set.WAccent = hex;
                    WChanged();
                };
                sw.Children.Add(r);
            }
            var own = new Button
            {
                Style = (Style)w.FindResource("Simge"), Content = Icon("\uE710", 12), ToolTip = L.T("Başka renk seç"), Foreground = Br("Soluk")
            };
            AutomationProperties.SetName(own, L.T("Başka renk seç"));
            own.Click += delegate
            {
                var cur = Sheet.Accent(set);
                using (var dlg = new WF.ColorDialog { FullOpen = true, Color = cur })
                    if (dlg.ShowDialog(new Owner(w)) == WF.DialogResult.OK)
                    {
                        set.WAccent = "#" + dlg.Color.R.ToString("X2") + dlg.Color.G.ToString("X2") + dlg.Color.B.ToString("X2");
                        WChanged();
                        WInspect();
                    }
            };
            sw.Children.Add(own);
            WRow(p, L.T("Vurgu rengi"), sw);
            sw.IsEnabled = !set.AccentScene;
            sw.Opacity = set.AccentScene ? .4 : 1;
            var tint = new CheckBox { Content = L.T("Rengi sahneden al"), IsChecked = set.AccentScene, Margin = new Thickness(0, -6, 0, 18) };
            AutomationProperties.SetHelpText(tint, L.T("Kapatınca seçtiğin renk geri gelir."));
            tint.Click += delegate
            {
                set.AccentScene = tint.IsChecked == true;
                sw.IsEnabled = !set.AccentScene;
                sw.Opacity = set.AccentScene ? .4 : 1;
                WChanged();
                eng.Nudge();
            };
            p.Children.Add(tint);
            var cl = new CheckBox { Content = L.T("Masaüstünde tıklanabilir"), IsChecked = set.WClicks };
            cl.Click += delegate
            {
                set.WClicks = cl.IsChecked == true;
                Later();
            };
            p.Children.Add(cl);
            p.Children.Add(new TextBlock { Text = L.T("Üstüne tıklayıp yaz, düğmeleri kullan, sürükleyip taşı. Sağ tık menüyü açar."),
                Foreground = Br("Soluk"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 50, 18) });
            WLayoutTools(p);
        }

        // ---- yerleşim araçları ----
        void WLayoutTools(StackPanel p)
        {
            Func<string, string, bool, Action<bool>, CheckBox> toggle = delegate(string t, string d, bool on, Action<bool> f)
            {
                var c = new CheckBox { Content = t, IsChecked = on };
                c.Click += delegate { f(c.IsChecked == true); };
                p.Children.Add(c);
                p.Children.Add(new TextBlock { Text = d, Foreground = Br("Soluk"), TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 4, 50, 16) });
                return c;
            };
            toggle(L.T("Otomatik hizalama"), L.T("Bıraktığın widget en yakın boş ve hizalı yere oturur."), set.WAlign, delegate(bool v)
            {
                SetAlign(v);
                WLayout();
            });
            toggle(L.T("Masaüstünde yerinde kilitle"), L.T("Yanlışlıkla sürüklenmesini önler; tıklama çalışmaya devam eder."), set.WLock,
                delegate(bool v)
            {
                set.WLock = v;
                Later();
            });
            string here = wMon;
            toggle(MonitorInfo.All().Count > 1 ? L.T("Bu ekranda göster") : L.T("Widget'ları göster"),
                L.T("Kapatınca hepsi saklanır, yerleri ve ayarları kalır."), set.WidgetsOn(here), delegate(bool v)
            {
                ShowWidgetsOn(here, v);
            });

            var acts = new WrapPanel { Margin = new Thickness(0, 0, 0, 18) };
            Action<string, bool, Action> act = delegate(string t, bool on, Action f)
            {
                var b = new Button { Content = t, IsEnabled = on, Opacity = on ? 1 : .45, Margin = new Thickness(0, 0, 8, 8) };
                b.Click += delegate { f(); };
                acts.Children.Add(b);
            };
            act(L.T("Şimdi hizala"), true, delegate
            {
                Tidy();
                Later();
                WLayout();
            });
            act(L.T("Geri al"), undo.Count > 0, delegate { Undo(undo, redo); });
            act(L.T("Yinele"), redo.Count > 0, delegate { Undo(redo, undo); });
            p.Children.Add(acts);

            var presets = new WrapPanel();
            for (int i = 0; i < Presets.Length; i++)
            {
                int k = i;
                var b = new Button { Content = L.T(Presets[i][0]), Margin = new Thickness(0, 0, 8, 8) };
                b.Click += delegate { Preset(Presets[k]); };
                presets.Children.Add(b);
            }
            WRow(p, L.T("Hazır düzenler"), presets);
            LayoutRows(p);
        }

        /// <summary>Ad ve ardından "tür:boy" sırası. Sağ üstten başlayarak dizilir.</summary>
        static readonly string[][] Presets =
        {
            new[] { "Sade", "saat:M", "hava:M" },
            new[] { "Çalışma", "saat:M", "takvim:M", "liste:M", "odak:M" },
            new[] { "Kontrol paneli", "saat:M", "hava:M", "kontrol:M", "sistem:M", "muzik:M" }
        };

        /// <summary>Ekranı hazır düzene çevirir. Var olan widget'ların ayarları ve içi dolu notlar korunur.</summary>
        void Preset(string[] plan)
        {
            Track();
            MonitorInfo m = WMonitor();
            List<WidgetCfg> here = Widgets.For(set, m.Id), next = new List<WidgetCfg>();
            foreach (string item in plan.Skip(1))
            {
                string kind = item.Split(':')[0], size = item.Split(':')[1];
                WidgetCfg c = here.FirstOrDefault(delegate(WidgetCfg q) { return q.Kind == kind; });
                here.Remove(c);
                c = c ?? WKind.Of(kind).New();
                c.Size = size;
                if (MonitorInfo.All().Count > 1 && !set.SameOnAll) c.Mon = m.Id;
                next.Add(c);
            }
            next.AddRange(here.Where(delegate(WidgetCfg c)
            {
                return c.Get("satirlar").Trim() != "" || c.Get("metin").Trim() != "" || c.Get("dosya") != "" || c.Get("klasor") != ""
                    || c.Get("yollar") != "" || c.Get("kayit") != "" || c.Get("adres") != "";
            }));
            List<WidgetCfg> others = set.Widgets.Except(Widgets.For(set, m.Id)).ToList();
            var placed = new List<WidgetCfg>();
            foreach (WidgetCfg c in next)
            {
                System.Drawing.RectangleF r = Widgets.Place(c, m.R.W, m.R.H);
                float x = m.R.W, y = 0;
                if (Align.Nearest(Align.Others(placed, c, m.R.W, m.R.H), r.Size, m.R.W, m.R.H, ref x, ref y))
                    Widgets.MoveTo(c, x, y, m.R.W, m.R.H);
                placed.Add(c);
            }
            set.Widgets = others.Concat(next).ToList();
            Weather.Kick();
            WChanged();
            WFrames();
            WInspect();
        }

        // ---- geri al, yinele ----
        readonly List<string> undo = new List<string>(), redo = new List<string>();
        string undoNow;

        string LayoutState() { return new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(set.Widgets); }

        /// <summary>Widget'lar değiştiyse önceki hali geri alma listesine koyar.</summary>
        void Track()
        {
            string now = LayoutState();
            if (now == undoNow) return;
            undo.Add(undoNow);
            if (undo.Count > 50) undo.RemoveAt(0);
            redo.Clear();
            undoNow = now;
            if (w != null && Sel() == null && undo.Count == 1) WInspect(); // "Geri al" düğmesi açılsın
        }

        void Undo(List<string> from, List<string> to)
        {
            Track();
            if (from.Count == 0) return;
            to.Add(undoNow);
            undoNow = from[from.Count - 1];
            from.RemoveAt(from.Count - 1);
            set.Widgets = new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<List<WidgetCfg>>(undoNow);
            WChanged();
            WFrames();
            WSelect(null);
        }
    }
}
