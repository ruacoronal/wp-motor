using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.Linq;

namespace WpMotor
{
    struct Dial
    {
        public float X, Y, R;
        public int Dark;
        public bool Sec;
        public double Shift;
    }

    struct Hit
    {
        public RectangleF R, Edit;
        public string Act;
    }

    /// <summary>Bir widget'ın belli bir ekran ölçeği için çizilmiş hali. Panel, cam rakamlar ve ibreler ekran kartında eklenir.</summary>
    partial class Sheet
    {
        public const float P = 30; // gölge payı
        public int W, H, Glyph;
        public bool Panel, HasMask;
        public float U;
        public Bitmap Color, Mask;
        public List<Dial> Dials = new List<Dial>();
        public List<Hit> Hits = new List<Hit>();

        static readonly object gate = new object();
        static CultureInfo Tr { get { return L.Culture; } }
        static FontFamily ui, semi, light, glyph;
        static Graphics meter;
        static readonly Color Red = Rgb(255, 69, 58), Blue = Rgb(100, 210, 255), Yellow = Rgb(255, 210, 40), Green = Rgb(48, 209, 88),
            Purple = Rgb(191, 90, 242);
        static readonly StringFormat Typo = new StringFormat(StringFormat.GenericTypographic)
        {
            FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.NoClip | StringFormatFlags.MeasureTrailingSpaces
        };
        static Color Rgb(int r, int g, int b) { return System.Drawing.Color.FromArgb(r, g, b); }
        static Color A(int a, Color c) { return System.Drawing.Color.FromArgb(a, c); }
        internal static FontFamily Fam(params string[] n)
        {
            foreach (string s in n)
                try { return new FontFamily(s); }
            catch (ArgumentException) { }
            return FontFamily.GenericSansSerif;
        }

        Graphics g, m;
        Color ink, dim, faint, line, acc;
        bool lightTheme;
        WidgetCfg c;
        DateTime now;
        float w, h, radius;

        public static Color Accent(Settings s)
        {
            try { return ColorTranslator.FromHtml(s.AccentScene ? Engine.SceneAccent ?? s.WAccent : s.WAccent); }
            catch (Exception) { return Rgb(255, 159, 10); }
        }

        /// <summary>İçerik değişmedikçe yeniden çizilmez: anahtar yalnızca o widget'ı değiştiren verileri içerir.</summary>
        public static string KeyOf(WidgetCfg c, DateTime n)
        {
            string k = c.Kind, t = "";
            int off;
            if (k == "saat") t = n.ToString(c.On("saniye") ? "ddHHmmss" : "ddHHmm");
            else if (k == "takvim")
                t = n.ToString("yyyyMMdd") + (Widgets.MonthOffset.TryGetValue(c.Id, out off) ? off : 0);
            else if (k == "hava") t = Weather.Version + n.ToString("ddHH");
            else if (k == "sistem") t = Sys.Version + Care.Key;
            else if (k == "bakim") t = Care.Key;
            else if (k == "muzik")
            {
                var i = Music.Now;
                t = Music.Version + "|" + VideoGrab.Live + (i != null && c.Size != "S" ? (int)i.Now.TotalSeconds : 0);
            }
            else if (k == "sayac" || k == "dunya") t = n.ToString("ddHHmm");
            else if (k == "gunes") t = n.ToString("ddHH") + n.Minute / 5 + "|" + Weather.Version;
            else if (k == "odak")
            {
                FocusTimer.Prepare(c);
                FocusTimer.State f = FocusTimer.Of(c);
                t = f.Version + "|" + (int)Math.Ceiling(f.Left.TotalSeconds) + f.Running;
            }
            else if (k == "kontrol") t = Controls.Version.ToString();
            else if (k == "ilerleme") t = n.ToString("ddHH") + n.Minute / 10;
            else if (k == "cerceve") t = c.Get("klasor") == "" ? "" : Slides.Step(c, n).ToString();
            else if (k == "aliskanlik") t = n.ToString("yyyyMMdd");
            else if (k == "pil") t = Batteries.Version.ToString();
            else if (k == "rss") t = Feeds.Version + n.ToString("ddHH") + n.Minute / 5;
            else if (k == "doviz") t = Feeds.Version.ToString();
            else if (k == "soz") t = LyricKey(c);
            return Widgets.Rev + "|" + t;
        }

        public static Sheet Draw(WidgetCfg c, Settings set, DateTime now, float u)
        {
            lock (gate)
            {
                if (ui == null)
                {
                    ui = Fam("Segoe UI");
                    semi = Fam("Segoe UI Semibold", "Segoe UI");
                    light = Fam("Segoe UI Light", "Segoe UI");
                    glyph = Fam("Segoe Fluent Icons", "Segoe MDL2 Assets");
                    meter = Graphics.FromImage(new Bitmap(1, 1));
                    meter.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
                }
                return new Sheet().Make(c, set, now, u);
            }
        }

        Sheet Make(WidgetCfg cfg, Settings set, DateTime n, float u)
        {
            c = cfg;
            now = n;
            U = u;
            radius = set.WRadius / Math.Max(.1f, cfg.Scale) * cfg.Scale;
            SizeF s = c.Units;
            w = s.Width;
            h = s.Height;
            W = (int)Math.Ceiling((w + 2 * P) * u);
            H = (int)Math.Ceiling((h + 2 * P) * u);
            Panel = (c.Kind != "saat" || c.On("zemin")) && set.WTheme != 3;
            lightTheme = Panel && set.WTheme == 1;
            ink = lightTheme ? Rgb(24, 24, 28) : System.Drawing.Color.White;
            dim = A(lightTheme ? 165 : 172, ink);
            faint = A(lightTheme ? 105 : 110, ink);
            line = A(lightTheme ? 30 : 42, ink);
            acc = Accent(set);
            text = TextScale(c, set);
            clean = set.Clean;
            direct = c.Kind == "liste" || c.Kind == "not";
            Color = new Bitmap(W, H, PixelFormat.Format32bppPArgb);
            HasMask = c.Kind == "saat";
            if (HasMask)
            {
                Mask = new Bitmap(W, H, PixelFormat.Format32bppRgb);
                m = Graphics.FromImage(Mask);
                Setup(m);
            }
            using (g = Graphics.FromImage(Color))
            {
                Setup(g);
                switch (c.Kind)
                {
                    case "saat": Clock(); break;
                    case "analog": Analog(); break;
                    case "takvim": Calendar_(); break;
                    case "hava": Air(); break;
                    case "gunes": SunMoon(); break;
                    case "sistem": System_(); break;
                    case "muzik": NowPlaying(); break;
                    case "liste": Todo(); break;
                    case "not": Note(); break;
                    case "sayac": Countdown(); break;
                    case "dunya": World(); break;
                    case "odak": Focus(); break;
                    case "cerceve": Photo(); break;
                    case "ilerleme": Progress(); break;
                    case "kontrol": Panel_(); break;
                    case "kisayol": Shortcuts(); break;
                    case "aliskanlik": Habits(); break;
                    case "pil": Power(); break;
                    case "bakim": Upkeep(); break;
                    case "rss": Headlines(); break;
                    case "doviz": Currency(); break;
                    case "soz": LyricLines(); break;
                }
                Labels();
                g.Flush();
            }
            if (m != null)
            {
                m.Flush();
                m.Dispose();
            }
            string all = Whole();
            if (all != null) Click(all, 0, 0, w, h); // özel düğmesi olmayan yerler
            return this;
        }

        /// <summary>Widget'ın özel düğmesi olmayan yerlerine tıklanınca yapılan iş.</summary>
        string Whole()
        {
            switch (c.Kind)
            {
                case "saat":
                case "analog": return "git:alarm";
                case "takvim": return "git:takvim"; // günler not kutusunu, başlık içinde bulunulan ayı açar
                case "hava": return Weather.Now == null ? "yenile:0" : "git:hava";
                case "gunes": return "yenile:0";
                case "sistem": return "ac:taskmgr.exe";
                case "ilerleme": return "cevir:kalan";
                case "cerceve": return c.Get("klasor") != "" ? "slayt:ileri" : "dosya:dosya";
                case "pil": return "ac:ms-settings:bluetooth";
                case "bakim": return "bakim:ayar";
                default: return null;
            }
        }

        void Setup(Graphics x)
        {
            x.SmoothingMode = SmoothingMode.AntiAlias;
            x.PixelOffsetMode = PixelOffsetMode.HighQuality;
            x.InterpolationMode = InterpolationMode.HighQualityBicubic;
            x.ScaleTransform(U, U);
            x.TranslateTransform(P, P);
        }

        // ---- yardımcılar ----
        static float Width(string s, FontFamily f, FontStyle st, float em)
        {
            using (var n = new Font(f, 200, st, GraphicsUnit.Pixel))
                return meter.MeasureString(s, n, PointF.Empty, Typo).Width * em / 200;
        }

        static string Fit(string s, FontFamily f, float em, float max)
        {
            if (s == null) return "";
            if (Width(s, f, 0, em) <= max) return s;
            while (s.Length > 1 && Width(s + "…", f, 0, em) > max) s = s.Substring(0, s.Length - 1);
            return s.TrimEnd() + "…";
        }

        void Fill(Color k, float x, float y, float r)
        {
            Blocks(x - r, y - r, 2 * r, 2 * r, r - 1);
            using (var b = new SolidBrush(k)) g.FillEllipse(b, x - r, y - r, 2 * r, 2 * r);
        }

        void Line(Color k, float x1, float y1, float x2, float y2, float t)
        {
            Blocks(Math.Min(x1, x2), Math.Min(y1, y2), Math.Abs(x1 - x2) + t, Math.Abs(y1 - y2) + t);
            using (var p = Pen_(k, t)) g.DrawLine(p, x1, y1, x2, y2);
        }

        static Pen Pen_(Color k, float t) { return new Pen(k, t) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round }; }
        internal static GraphicsPath Round(float x, float y, float ww, float hh, float r)
        {
            r = Math.Min(r, Math.Min(ww, hh) / 2);
            var p = new GraphicsPath();
            float d = 2 * r;
            if (d < .1f)
            {
                p.AddRectangle(new RectangleF(x, y, ww, hh));
                return p;
            }
            p.AddArc(x, y, d, d, 180, 90);
            p.AddArc(x + ww - d, y, d, d, 270, 90);
            p.AddArc(x + ww - d, y + hh - d, d, d, 0, 90);
            p.AddArc(x, y + hh - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        void Box(Color k, float x, float y, float ww, float hh, float r)
        {
            if (ww <= 0 || hh <= 0) return;
            Blocks(x, y, ww, hh);
            using (var p = Round(x, y, ww, hh, r)) using (var b = new SolidBrush(k)) g.FillPath(b, p);
        }

        void Click(string act, float x, float y, float ww, float hh, RectangleF edit)
        {
            Hits.Add(new Hit { R = new RectangleF(x, y, ww, hh), Act = act, Edit = edit });
        }

        void Click(string act, float x, float y, float ww, float hh) { Hits.Add(new Hit { R = new RectangleF(x, y, ww, hh), Act = act }); }
        void Bar(float x, float y, float ww, float hh, float v, Color k)
        {
            Box(line, x, y, ww, hh, hh / 2);
            if (v > 0) Box(k, x, y, Math.Max(hh, ww * Math.Min(1, v)), hh, hh / 2);
        }

        void Ring(float cx, float cy, float r, float t, float v, Color k)
        {
            Blocks(cx - r - t / 2, cy - r - t / 2, 2 * r + t, 2 * r + t, r - t / 2 - 3);
            using (var p = new Pen(line, t)) g.DrawEllipse(p, cx - r, cy - r, 2 * r, 2 * r);
            if (v > .004f)
                using (var p = Pen_(k, t)) g.DrawArc(p, cx - r, cy - r, 2 * r, 2 * r, -90, Math.Min(359.9f, 360 * v));
        }

        void Empty(string icon, string a, string b)
        {
            T(icon, glyph, 26, w / 2, h / 2 - 8, 0, dim);
            T(Fit(a, semi, 13, w - 24), semi, 13, w / 2, h / 2 + 18, 0, ink);
            int y = 0;
            foreach (string s in Wrap(b, ui, 11.5f, w - 28, 2)) T(s, ui, 11.5f, w / 2, h / 2 + 35 + 14 * y++, 0, dim);
        }

        static List<string> Wrap(string s, FontFamily f, float em, float max, int rows)
        {
            var l = new List<string>();
            foreach (string para in (s ?? "").Replace("\r", "").Split('\n'))
            {
                string cur = "";
                foreach (string word in para.Split(' '))
                {
                    string t = cur == "" ? word : cur + " " + word;
                    if (cur == "" || Width(t, f, 0, em) <= max) cur = t;
                    else
                    {
                        l.Add(Fit(cur, f, em, max));
                        cur = word;
                    }
                }
                l.Add(Fit(cur, f, em, max));
            }
            if (l.Count > rows)
            {
                l = l.Take(rows).ToList();
                l[rows - 1] = Fit(l[rows - 1] + " …", f, em, max);
            }
            return l;
        }

        // ---- dijital saat ----
        void Clock()
        {
            int stil = c.Int("stil"), tarih = c.Int("tarih");
            string[] fonts = { "Segoe UI", "Bahnschrift", "Cambria", "Century Gothic", "Consolas" };
            int fi = Math.Max(0, Math.Min(4, c.Int("font")));
            bool accent = c.On("vurgu");
            Glyph = accent ? 3 : stil == 2 ? 2 : stil == 0 && !lightTheme ? 1 : 0;
            string t = now.ToString((c.Int("bicim") == 1 ? "h:mm" : "HH:mm") + (c.On("saniye") ? ":ss" : ""), CultureInfo.InvariantCulture),
                d = now.ToString(L.T("d MMMM dddd"), Tr) + (c.Int("bicim") == 1 ? now.Hour < 12 ? L.T(" · ÖÖ") : L.T(" · ÖS") : "");
            FontFamily own = fi == 0 ? null : Fam(fonts[fi], "Segoe UI"), f = own ?? (stil == 1 ? light : stil == 0 ? semi : ui);
            FontStyle st = stil != 1 && fi != 0 || stil == 2 ? FontStyle.Bold : 0;
            if (!f.IsStyleAvailable(st)) st = 0;
            float pad = c.On("zemin") ? 12 : 0, top = (tarih == 0 ? 44 : 8) + pad;
            if (tarih == 0)
                T(d, stil == 1 ? ui : semi, 25, w / 2, 25 + pad, 0, Panel ? ink : System.Drawing.Color.White);
            else if (tarih == 1)
                T(d, stil == 1 ? ui : semi, 25, w / 2, h - 8 - pad, 0, Panel ? ink : System.Drawing.Color.White);
            if (tarih != 2) Click("git:takvim", 0, tarih == 0 ? 0 : h - 40 - pad, w, 40 + pad);
            float cap = Math.Min(112, 100 * text);
            Digits(t, f, st, cap, top + (100 - cap) / 2);
            Blocks(4, top - 4, w - 8, 108);
            if (own != null) own.Dispose();
        }

        /// <summary>İki nokta Mac'teki gibi rakamların ortasında durur; saniye eklenince blok genişliğe sığar.</summary>
        void Digits(string t, FontFamily f, FontStyle st, float cap, float y)
        {
            using (var z = new GraphicsPath())
                using (var p = new GraphicsPath { FillMode = FillMode.Winding })
                {
                    z.AddString("0", f, (int)st, 200, PointF.Empty, Typo);
                    RectangleF b = z.GetBounds();
                    float em = 200 * cap / b.Height, dw = Width("0", f, st, em), cw = Width(":", f, st, em) * 1.05f, tot = t.Sum(delegate(char q)
                    {
                        return q == ':' ? cw : dw;
                    }), k = Math.Min(1, (w - (Panel ? 44 : 14)) / tot);
                    em *= k;
                    dw *= k;
                    cw *= k;
                    y += cap * (1 - k) / 2;
                    cap *= k;
                    float top = b.Y * em / 200, x = (w - tot * k) / 2;
                    foreach (char q in t)
                    {
                        if (q != ':')
                        {
                            string s = q.ToString();
                            p.AddString(s, f, (int)st, em, new PointF(x + (dw - Width(s, f, st, em)) / 2, y - top), Typo);
                            x += dw;
                            continue;
                        }
                        using (var e = new GraphicsPath())
                        {
                            e.AddString(":", f, (int)st, em, PointF.Empty, Typo);
                            RectangleF r = e.GetBounds();
                            using (var mx = new Matrix(1, 0, 0, 1, x + cw / 2 - r.X - r.Width / 2, y + cap / 2 - r.Y - r.Height / 2))
                                e.Transform(mx);
                            p.AddPath(e, false);
                        }
                        x += cw;
                    }
                    m.FillPath(Brushes.White, p);
                }
        }

        // ---- analog ----
        void Analog() { Face(w / 2, h / 2, w / 2 - (Panel ? 14 : 4), c.Int("kadran"), c.On("koyu"), c.On("saniye"), 0); }
        void Face(float cx, float cy, float r, int style, bool dark, bool sec, double shift)
        {
            Dials.Add(new Dial { X = (cx + P) * U, Y = H - (cy + P) * U, R = r * U, Dark = dark ? 1 : 0, Sec = sec, Shift = shift });
            Color i = dark ? Rgb(245, 245, 248) : Rgb(28, 28, 32);
            Fill(dark ? A(236, Rgb(20, 20, 24)) : A(248, Rgb(249, 249, 251)), cx, cy, r);
            if (dark) using (var p = new Pen(A(40, i), r * .012f)) g.DrawEllipse(p, cx - r, cy - r, 2 * r, 2 * r);
            float k = r / 71;
            bool small = r < 40;
            for (int n = 0; n < 60; n++)
            {
                double a = n * Math.PI / 30;
                float sn = (float)Math.Sin(a), cs = (float)-Math.Cos(a);
                bool hour = n % 5 == 0;
                if (style == 2 && n % 15 != 0 || small && !hour) continue;
                float len = style == 1 && hour ? 13 : style == 2 ? 9 : 4;
                Line(A(hour ? 215 : 95, i), cx + sn * (r - 3.4f * k), cy + cs * (r - 3.4f * k), cx + sn * (r - (3.4f + len) * k),
                    cy + cs * (r - (3.4f + len) * k), (style > 0 && hour ? 3 : hour ? 1.6f : 1) * k * (small ? 1.7f : 1));
                if (hour && style == 0 && !small)
                    T((n == 0 ? 12 : n / 5).ToString(), semi, 14.5f * k, cx + sn * (r - 17 * k), cy + cs * (r - 17 * k) + 5.2f * k, 0, i);
            }
        }

        // ---- takvim ----
        void Calendar_()
        {
            int off;
            Widgets.MonthOffset.TryGetValue(c.Id, out off);
            var f = new DateTime(now.Year, now.Month, 1).AddMonths(off);
            bool nav = c.Size != "S";
            float gx = 15, gy = 26, gw = w - 30, em = 11.5f;
            if (c.Size == "M")
            {
                T(now.ToString("dddd", Tr).ToUpper(Tr), semi, 12.5f, 18, 32, -1, Red);
                T(now.Day.ToString(), light, 66, 14, 92, -1, ink);
                T(now.ToString("MMMM yyyy", Tr), ui, 13, 18, 113, -1, dim);
                Next(18, 138, 142);
                gx = 176;
                gw = 165;
            }
            float cell = gw / 7;
            if (c.Size == "L")
            {
                float he = 24 * Math.Min(text, 1.25f);
                direct = true;
                T(f.ToString("MMMM", Tr), semi, he, 22, 42, -1, ink);
                T(f.Year.ToString(), light, he, 22 + Width(f.ToString("MMMM", Tr) + " ", semi, 0, he), 42, -1, dim);
                direct = false;
                gx = 16;
                gw = w - 32;
                cell = gw / 7;
                gy = 74;
                em = 15;
            }
            else
                T((f.ToString("MMMM", Tr) + (off != 0 ? " " + f.Year : "")).ToUpper(Tr), semi, 12, gx + 3, gy, -1, c.Size == "M" ? ink : Red);
            if (nav)
            {
                float ay = c.Size == "L" ? 33 : 21, ax = gx + gw - 8;
                T("\uE76C", glyph, 11, ax, ay + 5, 0, dim);
                T("\uE76B", glyph, 11, ax - 27, ay + 5, 0, dim);
                Click("ay:1", ax - 13, ay - 13, 27, 27);
                Click("ay:-1", ax - 40, ay - 13, 27, 27);
                Click("ay:0", gx, ay - 14, gw - 60, 28);
            }
            // Gün sayıları kutusuna sığdığı kadar büyür; bugünün dairesi de onlarla büyür.
            float big = Math.Min(text, c.Size == "L" ? 1.6f : c.Size == "M" ? 1.35f : 1.2f);
            direct = true;
            em *= big;
            bool sun = c.On("pazar"), hol = c.On("tatil");
            string[] names = L.T("P S Ç P C C P").Split(' ');
            int start = sun ? 6 : 0;
            float hy = c.Size == "L" ? gy : gy + 20;
            for (int i = 0; i < 7; i++)
            {
                int q = (i + start) % 7;
                T(names[q], semi, em - 1, gx + cell * (i + .5f), hy, 0, q > 4 ? faint : dim);
            }
            int lead = ((int)f.DayOfWeek + (sun ? 0 : 6)) % 7, days = DateTime.DaysInMonth(f.Year, f.Month), rows = (lead + days + 6) / 7;
            float rh = c.Size == "L" ? (rows > 5 ? 35 : 41) : rows > 5 ? 18.6f : 21.5f, y0 = hy + (c.Size == "L" ? 30 : 20),
                rr = Math.Min((c.Size == "L" ? 14.5f : 9.4f) * big, rh * .56f);
            var marks = new List<string>();
            for (int d = 1; d <= days; d++)
            {
                var day = new DateTime(f.Year, f.Month, d);
                int k = lead + d - 1, wd = ((int)day.DayOfWeek + 6) % 7;
                float cx = gx + cell * (k % 7 + .5f), by = y0 + rh * (k / 7);
                bool today = day == now.Date;
                string hd = hol ? Widgets.Holiday(day) : null;
                if (hd != null) marks.Add(d + " " + f.ToString("MMMM", Tr) + "  " + hd);
                if (today) Fill(Red, cx, by - em * .35f, rr);
                T(d.ToString(), semi, em, cx, by, 0, today ? System.Drawing.Color.White : hd != null ? Red : wd > 4 ? dim : ink);
                if (hd != null && !today) Fill(Red, cx, by + em * .42f, 1.4f);
                string key = "gun" + day.ToString("yyyyMMdd");
                bool note = c.Get(key) != "";
                if (note)
                {
                    if (today)
                        using (var p = new Pen(acc, 1.6f))
                            g.DrawEllipse(p, cx - rr - 2.4f, by - em * .35f - rr - 2.4f, 2 * rr + 4.8f, 2 * rr + 4.8f);
                    else Fill(acc, cx + em * .72f, by - em * .72f, 2.2f);
                }
                Click("yaz:" + key, cx - cell / 2, by - em * .35f - rh / 2, cell, rh, new RectangleF(10, h - 44, w - 20, 34));
            }
            direct = false;
            if (c.Size == "L")
            {
                if (marks.Count > 0)
                    T(Fit(string.Join("   ·   ", marks.ToArray()), ui, 12, w - 40), ui, 12, 22, h - 15, -1, dim);
                else Next(22, h - 15, w - 40);
            }
        }

        void Next(float x, float y, float max)
        {
            string mine = c.Get("gun" + now.ToString("yyyyMMdd"));
            if (mine != "")
            {
                if (c.Size == "L") T(Fit(L.T("Bugün: ") + mine, ui, 12, max), ui, 12, x, y, -1, ink);
                else
                {
                    int k = 0;
                    foreach (string s in Wrap(mine, semi, 12, max, 2)) T(s, semi, 12, x, y + 16 * k++, -1, ink);
                }
                return;
            }
            if (!c.On("tatil")) return;
            for (int i = 1; i < 366; i++)
            {
                string s = Widgets.Holiday(now.Date.AddDays(i));
                if (s == null) continue;
                if (c.Size == "L")
                {
                    T(Fit(s + ", " + L.F("{0} gün sonra", i), ui, 12, max), ui, 12, x, y, -1, dim);
                    return;
                }
                T(Fit(s, semi, 12, max), semi, 12, x, y, -1, ink);
                T(i == 1 ? L.T("yarın") : L.F("{0} gün sonra", i), ui, 12, x, y + 16, -1, dim);
                return;
            }
        }

        // ---- hava ----
        string Deg(double v)
        {
            if (c.Int("birim") == 1) v = v * 1.8 + 32;
            string s = Math.Round(v, MidpointRounding.AwayFromZero).ToString("0", Tr);
            return (s == "-0" ? "0" : s) + "°";
        }

        void Air()
        {
            Forecast f = Weather.Now;
            string e = Weather.Error;
            if (f == null)
            {
                if (e == null) Empty("\uE753", L.T("Hava durumu alınıyor"), "");
                else Empty("\uE707", e, L.T("Uygulamada Ayarlar, Konum ve hava bölümünden seçebilirsin"));
                return;
            }
            DateTime at = DateTime.UtcNow.AddSeconds(f.Offset);
            var l = f.Days.Where(delegate(Day q) { return q.Date >= at.Date; }).ToList();
            if (l.Count == 0) l = f.Days;
            string hl = L.T("Y:") + Deg(l[0].Hi) + L.T("  D:") + Deg(l[0].Lo), txt = Weather.Text(f.Code);
            if (c.Size == "S")
            {
                T(Fit(f.Place, semi, 15, 118), semi, 15, 16, 31, -1, ink);
                T(Deg(f.Temp), light, 50, 13, 82, -1, ink);
                Icon(f.Code, f.IsDay, w - 30, 28, 25);
                T(Fit(txt, semi, 13, 138), semi, 13, 16, 116, -1, ink);
                T(L.T("Hissedilen ") + Deg(f.Feels), ui, 12, 16, 133, -1, dim);
                T(hl, semi, 12, 16, 151, -1, dim);
                return;
            }
            T(Deg(f.Temp), light, c.Size == "L" ? 50 : 40, 14, c.Size == "L" ? 62 : 48, -1, ink);
            float tx = 20 + Width(Deg(f.Temp), light, 0, c.Size == "L" ? 50 : 40);
            T(Fit(f.Place, semi, 15, 330 - tx - 90), semi, 15, tx + 2, c.Size == "L" ? 37 : 29, -1, ink);
            T(Fit(txt, ui, 12.5f, 330 - tx - 90), ui, 12.5f, tx + 2, c.Size == "L" ? 56 : 46, -1, dim);
            Icon(f.Code, f.IsDay, w - 32, c.Size == "L" ? 32 : 25, 27);
            T(hl, semi, 12, w - 17, c.Size == "L" ? 62 : 52, 1, dim);
            if (c.Size == "M")
            {
                Line(line, 17, 61, w - 17, 61, 1);
                if (c.Int("icerik") == 1) Hours(f, at, 81, 7);
                else Week(l, at);
                return;
            }
            T(L.T("Hissedilen ") + Deg(f.Feels) + L.T("     Nem ") + L.Percent(f.Hum) + L.T("     Rüzgâr ") + Math.Round(f.Wind)
                + L.T(" km/sa     UV ") + Math.Round(f.Uv), ui, 11.5f, 17, 84, -1, dim);
            Line(line, 17, 95, w - 17, 95, 1);
            Hours(f, at, 114, 7);
            Line(line, 17, 180, w - 17, 180, 1);
            double lo = l.Min(delegate(Day q) { return q.Lo; }), hi = l.Max(delegate(Day q) { return q.Hi; }), span = Math.Max(1, hi - lo);
            float rh = (h - 190) / 7;
            for (int i = 0; i < Math.Min(7, l.Count); i++)
            {
                Day d = l[i];
                float y = 182 + rh * (i + .5f), b = y + 4.6f, bx = 186, bw = 112;
                T(d.Date == at.Date ? L.T("Bugün") : d.Date.ToString("dddd", Tr), semi, 12.5f, 17, b, -1, ink);
                Icon(d.Code, true, 110, y, 20);
                if (d.Rain >= 20) T(L.Percent(d.Rain), semi, 10.5f, 142, b, 0, lightTheme ? Rgb(0, 110, 190) : Blue);
                T(Deg(d.Lo), semi, 12.5f, bx - 7, b, 1, dim);
                T(Deg(d.Hi), semi, 12.5f, w - 17, b, 1, ink);
                float x1 = bx + bw * (float)((d.Lo - lo) / span), x2 = bx + bw * (float)((d.Hi - lo) / span);
                Box(line, bx, y - 2, bw, 4, 2);
                using (var p = Round(x1, y - 2, Math.Max(4, x2 - x1), 4, 2))
                    using (var br = new LinearGradientBrush(new RectangleF(bx - 1, y - 3, bw + 2, 6), Rgb(90, 200, 245), Rgb(255, 176, 64), 0f))
                        g.FillPath(br, p);
            }
        }

        void Week(List<Day> l, DateTime at)
        {
            float cw = (w - 20) / 7;
            for (int i = 0; i < Math.Min(7, l.Count); i++)
            {
                float cx = 10 + cw * (i + .5f);
                Day d = l[i];
                Col(cx, d.Date == at.Date ? L.T("Bugün") : d.Date.ToString("ddd", Tr), i == 0, d.Code, true, d.Rain, 78);
                T(Deg(d.Hi), semi, 13.5f, cx + 1.5f, 141, 0, ink);
                T(Deg(d.Lo), semi, 13, cx + 1.5f, 157, 0, dim);
            }
        }

        void Hours(Forecast f, DateTime at, float y, int n)
        {
            var l = f.Hours.Where(delegate(Hour q) { return q.Time > at.AddHours(-1); }).Take(n).ToList();
            float cw = (w - 20) / n;
            for (int i = 0; i < l.Count; i++)
            {
                float cx = 10 + cw * (i + .5f);
                Col(cx, i == 0 ? L.T("Şimdi") : l[i].Time.ToString("HH:mm"), i == 0, i == 0 ? f.Code : l[i].Code, i == 0 ? f.IsDay : l[i].IsDay,
                    l[i].Rain, y - 3);
                T(Deg(i == 0 ? f.Temp : l[i].Temp), semi, 13.5f, cx + 1.5f, y + (c.Size == "L" ? 57 : 64), 0, ink);
            }
        }

        void Col(float cx, string t, bool on, int code, bool day, int rain, float y)
        {
            T(t, semi, 11.5f, cx, y, 0, on ? ink : dim);
            Icon(code, day, cx, y + 18, 23);
            if (rain >= 20) T(L.Percent(rain), semi, 10, cx, y + 41, 0, lightTheme ? Rgb(0, 110, 190) : Blue);
        }

        void Icon(int k, bool day, float cx, float cy, float s)
        {
            Blocks(cx - s / 2, cy - s / 2, s, s);
            mute = true;
            GraphicsState st = g.Save();
            g.TranslateTransform(cx, cy);
            g.ScaleTransform(s / 24, s / 24);
            Color cloud = lightTheme ? Rgb(128, 140, 158) : Rgb(244, 246, 250);
            bool fog = k == 45 || k == 48, snow = k >= 71 && k <= 77 || k == 85 || k == 86, storm = k >= 95,
                rain = k >= 51 && k <= 67 || k >= 80 && k <= 82 || storm, wet = fog || snow || rain;
            if (k == 0)
            {
                if (day) SunAt(0, 0, 5.2f);
                else MoonAt(0, 0, 8);
            }
            else
            {
                if (k <= 2)
                {
                    if (day) SunAt(4.4f, -4.2f, 4);
                    else MoonAt(5, -4.5f, 5.4f);
                }
                float y = wet ? -3.4f : k <= 2 ? 2.4f : 0, q = k <= 2 ? .88f : 1;
                using (var p = new GraphicsPath { FillMode = FillMode.Winding })
                {
                    Action<float, float, float> e = delegate(float a, float b, float r)
                    {
                        p.AddEllipse((a - r) * q, (b - r) * q + y, 2 * r * q, 2 * r * q);
                    };
                    e(-5.6f, 2, 4);
                    e(-.8f, -2, 5.8f);
                    e(5.8f, 1.4f, 4.6f);
                    p.AddRectangle(new RectangleF(-5.6f * q, y, 11.4f * q, 6 * q));
                    using (var b = new SolidBrush(cloud)) g.FillPath(b, p);
                }
                if (fog)
                {
                    Line(dim, -8, 6.5f, 8, 6.5f, 1.6f);
                    Line(dim, -5, 10, 5, 10, 1.6f);
                }
                if (snow)
                    foreach (var q2 in new[] { new PointF(-5, 6.6f), new PointF(0, 6.6f), new PointF(5, 6.6f), new PointF(-2.5f, 10.4f),
                        new PointF(2.5f, 10.4f) })
                        Fill(lightTheme ? Rgb(90, 150, 210) : ink, q2.X, q2.Y, 1.25f);
                if (rain && !snow)
                    for (int i = -1; i <= 1; i++)
                        if (!storm || i != 0)
                            Line(lightTheme ? Rgb(20, 130, 215) : Blue, i * 4.8f + 1, 5.6f, i * 4.8f - 1, 10.4f, 1.7f);
                if (storm)
                    using (var b = new SolidBrush(SunC))
                        g.FillPolygon(b, new[] { new PointF(1.6f, 1.2f), new PointF(-3.2f, 7.2f), new PointF(-.3f, 7.2f), new PointF(-1.6f, 12),
                            new PointF(3.4f, 5.4f), new PointF(.5f, 5.4f) });
            }
            g.Restore(st);
            mute = false;
        }
        Color SunC { get { return lightTheme ? Rgb(245, 166, 10) : Yellow; } }
        void SunAt(float x, float y, float r)
        {
            Fill(SunC, x, y, r);
            for (int i = 0; i < 8; i++)
            {
                float a = i * (float)Math.PI / 4, cs = (float)Math.Cos(a), s = (float)Math.Sin(a);
                Line(SunC, x + cs * r * 1.5f, y + s * r * 1.5f, x + cs * r * 1.95f, y + s * r * 1.95f, r * .32f);
            }
        }

        void MoonAt(float x, float y, float r)
        {
            var o = new List<PointF>();
            float dx = .48f, dy = -.36f, q = .86f;
            double mid = Math.Atan2(-dy, -dx);
            for (int i = -90; i <= 90; i++)
            {
                double a = mid + i * Math.PI / 90;
                float px = (float)Math.Cos(a), py = (float)Math.Sin(a);
                if ((px - dx) * (px - dx) + (py - dy) * (py - dy) > q * q) o.Add(new PointF(x + px * r, y + py * r));
            }
            for (int i = 90; i >= -90; i--)
            {
                double a = mid + i * Math.PI / 90;
                float px = (float)Math.Cos(a) * q + dx, py = (float)Math.Sin(a) * q + dy;
                if (px * px + py * py < 1) o.Add(new PointF(x + px * r, y + py * r));
            }
            using (var b = new SolidBrush(lightTheme ? Rgb(110, 100, 170) : Rgb(255, 236, 190)))
                g.FillPolygon(b, o.ToArray());
        }

        // ---- güneş ve ay ----
        void SunMoon()
        {
            DateTime d0 = now.Date, rise = DateTime.MinValue, set_ = DateTime.MinValue;
            float prev = Engine.Sun(d0)[0];
            for (int i = 2; i <= 1440; i += 2)
            {
                float a = Engine.Sun(d0.AddMinutes(i))[0];
                if (prev < -.833f && a >= -.833f) rise = d0.AddMinutes(i - 1);
                if (prev >= -.833f && a < -.833f) set_ = d0.AddMinutes(i - 1);
                prev = a;
            }
            float ph = Engine.Sun(now)[2];
            int lit = (int)Math.Round(50 * (1 - Math.Cos(ph * 2 * Math.PI)));
            string name = ph < .03f || ph > .97f ? L.T("Yeni ay") : ph < .22f ? L.T("Hilal") : ph < .28f ? L.T("İlk dördün") : ph < .47f
                ? L.T("Şişkin ay") : ph < .53f ? L.T("Dolunay") : ph < .72f ? L.T("Şişkin ay") : ph < .78f ? L.T("Son dördün") : L.T("Hilal");
            if (c.Size == "S")
            {
                Phase(w / 2, 66, 42, ph);
                T(name, semi, 14.5f, w / 2, 134, 0, ink);
                T(L.Percent(lit) + L.T(" aydınlık"), ui, 12, w / 2, 152, 0, dim);
                return;
            }
            bool both = rise != DateTime.MinValue && set_ != DateTime.MinValue;
            float x0 = 22, x1 = 236, by = 104, ht = 66;
            Func<float, PointF> arc = delegate(float t) { return new PointF(x0 + (x1 - x0) * t, by - ht * (float)Math.Sin(Math.PI * t)); };
            if (both)
            {
                float v = (float)((now - rise).TotalMinutes / (set_ - rise).TotalMinutes);
                var all = Enumerable.Range(0, 41).Select(delegate(int i) { return arc(i / 40f); }).ToArray();
                using (var p = Pen_(line, 2.4f)) g.DrawLines(p, all);
                float vv = Math.Max(0, Math.Min(1, v));
                if (vv > .02f)
                    using (var p = Pen_(SunC, 2.8f))
                        g.DrawLines(p, Enumerable.Range(0, 41).Select(delegate(int i) { return arc(vv * i / 40f); }).ToArray());
                Line(line, x0 - 6, by, x1 + 6, by, 1);
                if (v > 0 && v < 1)
                {
                    PointF s = arc(v);
                    Fill(A(60, SunC), s.X, s.Y, 13);
                    Fill(SunC, s.X, s.Y, 7.5f);
                }
                TimeSpan len = set_ - rise;
                T(rise.ToString("HH:mm"), semi, 15, x0 - 4, 128, -1, ink);
                T(L.T("Gün doğumu"), ui, 11.5f, x0 - 4, 145, -1, dim);
                T(set_.ToString("HH:mm"), semi, 15, x1 + 4, 128, 1, ink);
                T(L.T("Gün batımı"), ui, 11.5f, x1 + 4, 145, 1, dim);
                T((int)len.TotalHours + L.T(" sa ") + len.Minutes + L.T(" dk"), semi, 13, (x0 + x1) / 2, by - 14, 0, dim);
            }
            Line(line, 256, 22, 256, h - 22, 1);
            Phase(306, 66, 27, ph);
            T(name, semi, 13, 306, 122, 0, ink);
            T(L.Percent(lit), ui, 12, 306, 139, 0, dim);
        }

        void Phase(float cx, float cy, float r, float ph)
        {
            Fill(A(lightTheme ? 60 : 46, ink), cx, cy, r);
            var o = new List<PointF>();
            bool wax = ph < .5f;
            float k = (float)Math.Cos(ph * 2 * Math.PI); // aydınlık yüz: büyürken sağda
            for (int i = -30; i <= 30; i++)
            {
                double a = i * Math.PI / 60;
                o.Add(new PointF(cx + (wax ? 1 : -1) * r * (float)Math.Cos(a), cy + r * (float)Math.Sin(a)));
            }
            for (int i = 30; i >= -30; i--)
            {
                double a = i * Math.PI / 60;
                o.Add(new PointF(cx + (wax ? 1 : -1) * r * k * (float)Math.Cos(a), cy + r * (float)Math.Sin(a)));
            }
            using (var p = new GraphicsPath())
            {
                p.AddPolygon(o.ToArray());
                using (var b = new SolidBrush(lightTheme ? Rgb(255, 250, 232) : Rgb(248, 242, 224))) g.FillPath(b, p);
                GraphicsState s = g.Save();
                g.SetClip(p);
                foreach (var q in new[] { new[] { -.3f, -.25f, .24f }, new[] { .28f, .1f, .17f }, new[] { -.1f, .42f, .2f },
                    new[] { .3f, -.5f, .12f } })
                    Fill(A(34, Rgb(90, 80, 70)), cx + q[0] * r, cy + q[1] * r, q[2] * r);
                g.Restore(s);
            }
        }

        // ---- sistem ----
        static string Pct(float v) { return L.Percent(Math.Round(v)); }
        void System_()
        {
            Sys.Info i = Sys.Now;
            if (c.Size == "S")
            {
                Ring(w / 2, 62, 40, 9, i.Cpu / 100, acc);
                Ring(w / 2, 62, 27, 9, i.Ram / 100, Green);
                int n = 0;
                foreach (var q in new[] { new object[] { L.T("İşlemci"), i.Cpu, acc }, new object[] { L.T("Bellek"), i.Ram, Green } })
                {
                    float y = 132 + 18 * n++;
                    Fill((Color)q[2], 22, y - 4.4f, 4);
                    T((string)q[0], ui, 12.5f, 32, y, -1, dim);
                    float heat = n == 1 ? i.CpuHeat : 0;
                    T(Pct((float)q[1]), semi, 13, w - 17, y, 1, ink);
                    if (heat > 0) T(Deg(heat), semi, 13, w / 2, 67, 0, Hot(heat, ink));
                }
                return;
            }
            if (c.Size == "M")
            {
                bool bat = i.Battery >= 0;
                var v = new[]
                {
                    new object[] { L.T("İşlemci"), i.Cpu, acc, Pct(i.Cpu), i.CpuHeat },
                    new object[] { L.T("Ekran kartı"), i.Gpu, Purple, Pct(i.Gpu), i.GpuHeat },
                    new object[] { L.T("Bellek"), i.Ram, Green, Pct(i.Ram) },
                    bat ? new object[] { i.Charging ? L.T("Şarj oluyor") : L.T("Pil"), (float)i.Battery, i.Battery < 20 && !i.Charging ? Red : Blue,
                        L.Percent(i.Battery) } : new object[] { "Disk", i.Disk, Blue, Pct(i.Disk) }
                };
                for (int k = 0; k < 4; k++)
                {
                    float cx = 8 + 85 * (k + .5f);
                    Ring(cx, 58, 29, 7, (float)v[k][1] / 100, (Color)v[k][2]);
                    float heat = v[k].Length > 4 ? (float)v[k][4] : 0;
                    T((string)v[k][3], semi, 15, cx, heat > 0 ? 58 : 63.5f, 0, ink);
                    if (heat > 0) T(Deg(heat), semi, 11.5f, cx, 73, 0, Hot(heat, dim));
                    if (k == 2) FreeButton(cx, 112);
                    else T((string)v[k][0], ui, 12, cx, 112, 0, dim);
                }
                Line(line, 17, 126, w - 17, 126, 1);
                T("\uE896", glyph, 11, 18, 151, -1, dim);
                T(Sys.Rate(i.Down), semi, 12.5f, 35, 150, -1, ink);
                T("\uE898", glyph, 11, 128, 151, -1, dim);
                T(Sys.Rate(i.Up), semi, 12.5f, 145, 150, -1, ink);
                T(Math.Round(i.DiskFree) + L.T(" GB boş"), ui, 12.5f, w - 17, 150, 1, dim);
                return;
            }
            Graph(16, L.T("İşlemci"), Pct(i.Cpu), i.CpuH, acc, i.CpuHeat);
            Graph(94, L.T("Ekran kartı"), Pct(i.Gpu), i.GpuH, Purple, i.GpuHeat);
            Graph(172, L.T("Bellek"), i.RamUsed.ToString("0.0", Tr) + " / " + Math.Round(i.RamTotal) + " GB", i.RamH, Green);
            FreeButton(w / 2, 185);
            Line(line, 17, 256, w - 17, 256, 1);
            T("Disk", semi, 12.5f, 17, 278, -1, ink);
            T(Math.Round(i.DiskFree) + L.T(" GB boş"), ui, 12.5f, w - 17, 278, 1, dim);
            Bar(17, 286, w - 34, 6, i.Disk / 100, i.Disk > 92 ? Red : Blue);
            T("\uE896", glyph, 11, 18, 318, -1, dim);
            T(Sys.Rate(i.Down), semi, 12.5f, 35, 317, -1, ink);
            T("\uE898", glyph, 11, 138, 318, -1, dim);
            T(Sys.Rate(i.Up), semi, 12.5f, 155, 317, -1, ink);
            if (i.Battery >= 0)
                T((i.Charging ? L.T("Şarjda ") : L.T("Pil ")) + L.Percent(i.Battery), semi, 12.5f, w - 17, 317, 1,
                    i.Battery < 20 && !i.Charging ? Red : ink);
            T(L.T("Açık kalma: ") + (i.Uptime.Days > 0 ? i.Uptime.Days + L.T(" gün ") : "") + i.Uptime.Hours + L.T(" sa ") + i.Uptime.Minutes
                + L.T(" dk"), ui, 12, 17, 339, -1, dim);
        }

        static string Deg(float c) { return Math.Round(c) + "°"; }
        static Color Hot(float c, Color cool) { return c >= 88 ? Red : cool; }

        void Graph(float y, string n, string v, float[] d, Color k, float heat = 0)
        {
            if (heat > 0) T(Math.Round(heat) + " °C", semi, 12.5f, w - 62, y + 13, 1, Hot(heat, dim));
            T(n, semi, 12.5f, 17, y + 13, -1, ink);
            T(v, semi, 12.5f, w - 17, y + 13, 1, ink);
            float x0 = 17, gw = w - 34, top = y + 22, gh = 44;
            Box(A(lightTheme ? 14 : 20, ink), x0, top, gw, gh, 7);
            var p = new PointF[62];
            for (int i = 0; i < 60; i++)
                p[i] = new PointF(x0 + gw * i / 59f, top + gh - 2 - (gh - 5) * Math.Max(0, Math.Min(100, d[i])) / 100);
            p[60] = new PointF(x0 + gw, top + gh);
            p[61] = new PointF(x0, top + gh);
            GraphicsState s = g.Save();
            using (var clip = Round(x0, top, gw, gh, 7)) g.SetClip(clip);
            using (var b = new LinearGradientBrush(new RectangleF(x0, top - 1, gw, gh + 2), A(120, k), A(16, k), 90f))
                g.FillPolygon(b, p);
            using (var q = Pen_(k, 1.8f)) g.DrawLines(q, p.Take(60).ToArray());
            g.Restore(s);
        }

        // ---- müzik ----
        void NowPlaying()
        {
            var i = Music.Now;
            if (i == null)
            {
                Empty("\uE8D6", L.T("Şu an çalan yok"), c.Size == "S" ? "" : L.T("Bir müzik ya da video başlatınca burada görünür"));
                return;
            }
            int style;
            int.TryParse(c.Get("gorunum"), out style);
            Song = new SongBox { Style = style, Tint = c.On("renk"), Wave = c.On("tayf"), Video = c.On("video") };
            bool note = i.Art == null && !(Song.Video && VideoGrab.Live);
            if (c.Size == "S")
            {
                Frame(14, 14, 92, 92, note);
                PlayButton(w - 35, 60, 17, i.Playing);
                Click("muzik:oynat", 14, 14, w - 24, 92);
                T(Fit(i.Title, semi, 14, w - 30), semi, 14, 15, 130, -1, ink);
                T(Fit(i.Artist, ui, 12.5f, w - 30), ui, 12.5f, 15, 149, -1, dim);
                return;
            }
            bool big = c.Size == "L";
            float x = big ? 18 : 172, r = w - 18, mx = (x + r) / 2, bar = big ? 274 : 81, mid = big ? 320 : 135;
            if (big) Frame(16, 16, w - 32, 184, note); // 16:9: video kırpılmadan sığar
            else Frame(16, 16, 138, 138, note);
            Click("muzik:goster", Song.Art.X, Song.Art.Y, Song.Art.Width, Song.Art.Height); // videonun sekmesini öne alır
            float em = big ? 19 : 16;
            T(Fit(i.Title, semi, em, r - x), semi, em, x, big ? 230 : 38, -1, ink);
            T(Fit(i.Artist, ui, 13.5f, r - x), ui, 13.5f, x, big ? 251 : 58, -1, dim);
            if (i.Length.TotalSeconds > 1)
            {
                TimeSpan n = i.Now;
                Song.Bar = new RectangleF(x, bar, r - x, 0);
                Blocks(x, bar - 5, r - x, 10);
                T(Clock_(n), ui, 11, x, bar + 18, -1, dim);
                T("-" + Clock_(i.Length - n), ui, 11, r, bar + 18, 1, dim);
                Click("muzik:konum", x, bar - 10, r - x, 20);
            }
            float gap = big ? 66 : 50;
            T("\uE892", glyph, big ? 20 : 17, mx - gap, mid + 6, 0, ink);
            T("\uE893", glyph, big ? 20 : 17, mx + gap, mid + 6, 0, ink);
            PlayButton(mx, mid, big ? 24 : 20, i.Playing);
            Click("muzik:onceki", mx - gap - 21, mid - 21, 42, 42);
            Click("muzik:oynat", mx - 26, mid - 26, 52, 52);
            Click("muzik:sonraki", mx + gap - 21, mid - 21, 42, 42);
        }

        /// <summary>"Şu an çalan"ın hareketli kısmının yeri ve seçenekleri; çizimi EngineMuzik.cs'teki shader yapar.</summary>
        public class SongBox
        {
            public int Style;
            public bool Tint, Wave, Video;
            public RectangleF Art, Bar;
        }

        public SongBox Song;

        void Frame(float x, float y, float ww, float hh, bool note)
        {
            Song.Art = new RectangleF(x, y, ww, hh);
            Blocks(x, y, ww, hh);
            if (note) T("\uE8D6", glyph, hh * .3f, x + ww / 2, y + hh * .61f, 0, A(210, System.Drawing.Color.White));
        }

        void PlayButton(float x, float y, float r, bool playing)
        {
            Blocks(x - r, y - r, 2 * r, 2 * r);
            using (var b = new SolidBrush(ink)) g.FillEllipse(b, x - r, y - r, 2 * r, 2 * r);
            Color on = lightTheme ? System.Drawing.Color.White : Rgb(20, 20, 24);
            using (var b = new SolidBrush(on))
            {
                float s = r * .36f;
                if (playing)
                {
                    g.FillRectangle(b, x - s, y - s * 1.15f, s * .68f, s * 2.3f);
                    g.FillRectangle(b, x + s * .32f, y - s * 1.15f, s * .68f, s * 2.3f);
                }
                else
                    g.FillPolygon(b, new[] { new PointF(x - s * .75f, y - s * 1.25f), new PointF(x + s * 1.3f, y),
                        new PointF(x - s * .75f, y + s * 1.25f) });
            }
        }

        static string Clock_(TimeSpan t)
        {
            return t.TotalHours >= 1 ? (int)t.TotalHours + ":" + t.Minutes.ToString("00") + ":" + t.Seconds.ToString("00")
                : t.Minutes + ":" + t.Seconds.ToString("00");
        }

        // ---- yapılacaklar, not, geri sayım ----
        public static List<string> Lines(string s)
        {
            return (s ?? "").Replace("\r", "").Split('\n').Where(delegate(string q) { return q.Trim() != ""; }).ToList();
        }

        void Todo()
        {
            List<string> l = Lines(c.Get("satirlar"));
            bool roomy = c.Size != "S";
            float k = text, em = 15 * Math.Min(k, 1.5f);
            int left = l.Count(delegate(string s) { return !s.StartsWith("[x]"); });
            T(Fit(c.Get("baslik"), semi, em, w - 84), semi, em, 17, 32, -1, acc);
            Click("yaz:baslik", 0, 0, w - 66, 42, new RectangleF(8, 8, w - 60, 36));
            if (left > 0) T(left.ToString(), semi, em, w - 44, 32, 1, dim);
            T("\uE710", glyph, 14, w - 24, 32, 0, acc);

            float top, rh, x = 17 + 25 * k;
            int rows = TodoRows(c, k, out top, out rh), max = l.Count > rows ? rows - 1 : l.Count;
            var next = new RectangleF(x - 8, top + rh * Math.Min(max, rows - 1) - 21 * k, w - x, 32 * k);
            Click("yaz:satir:" + l.Count, w - 42, 8, 36, 34, next);
            for (int i = 0; i < max; i++) Task(l[i], i, top + rh * i, rh, roomy);
            if (l.Count > max) T("+" + (l.Count - max) + L.T(" iş daha"), ui, 12 * k, x, top + rh * max, -1, dim);
            else if (max < rows)
            {
                float y = top + rh * max;
                using (var p = new Pen(faint, 1.5f) { DashStyle = DashStyle.Dot })
                    g.DrawEllipse(p, 17.6f, y - 12 * k, 14.8f * k, 14.8f * k);
                T(Fit(l.Count == 0 ? L.T("Yazmak için tıkla") : L.T("Yeni iş"), ui, 13.5f * k, w - x - 12), ui, 13.5f * k, x, y, -1, faint);
                Click("yaz:satir:" + l.Count, 8, y - 18 * k, w - 16, rh, next);
            }
        }

        void Task(string raw, int i, float y, float rh, bool roomy)
        {
            bool done = raw.StartsWith("[x]");
            float k = text, x = 17 + 25 * k, em = 13.5f * k, mid = y - 4.6f * k, cx = 17 + 8 * k;
            string s = Fit(done ? raw.Substring(3).Trim() : raw.Trim(), ui, em, w - x - (roomy ? 42 : 14));
            if (done)
            {
                Fill(acc, cx, mid, 8 * k);
                using (Pen p = Pen_(System.Drawing.Color.White, 1.9f * k))
                    g.DrawLines(p, new[] { new PointF(cx - 3.6f * k, mid + .2f * k), new PointF(cx - k, mid + 3 * k),
                        new PointF(cx + 3.8f * k, mid - 2.8f * k) });
            }
            else using (var p = new Pen(dim, 1.5f)) g.DrawEllipse(p, 17.6f, y - 12 * k, 14.8f * k, 14.8f * k);
            T(s, ui, em, x, y, -1, done ? faint : ink);
            if (done) Line(faint, x, y - 4.4f * k, x + Width(s, ui, 0, em), y - 4.4f * k, 1);
            Click("is:" + i, 8, y - 18 * k, x - 12, rh);
            Click("yaz:satir:" + i, x - 4, y - 18 * k, w - x - (roomy ? 36 : 4), rh, new RectangleF(x - 8, y - 21 * k, w - x, 32 * k));
            if (!roomy) return;
            T("\uE711", glyph, 9, w - 24, mid + 3.6f, 0, faint);
            Click("sil:" + i, w - 40, y - 18 * k, 32, rh);
        }

        void Note()
        {
            string b = c.Get("baslik"), t = c.Get("metin");
            float head = 15 * Math.Min(text, 1.5f), grow = Math.Max(0, text - 1), y = 34 + 8 * grow;
            if (b != "")
            {
                T(Fit(b, semi, head, w - 34), semi, head, 17, 32, -1, acc);
                y = 58 + 14 * grow;
            }
            float bx = (c.Size == "L" ? 15 : 13.5f) * text;
            if (b == "" && t.Trim() != "") Click("yaz:metin", 0, 0, w, h, new RectangleF(8, 8, w - 16, h - 16));
            else
            {
                Click("yaz:baslik", 0, 0, w, 42, new RectangleF(8, 8, w - 16, 36));
                Click("yaz:metin", 0, 42, w, h - 42, new RectangleF(8, 44, w - 16, h - 52));
            }
            if (t.Trim() == "")
            {
                if (b == "") T(L.T("Başlık"), semi, head, 17, 32, -1, faint);
                T(L.T("Yazmak için tıkla"), ui, bx, 17, 62 + 14 * grow, -1, dim);
                return;
            }
            float em = bx, lh = em * 1.42f;
            foreach (string s in Wrap(t, ui, em, w - 34, (int)((h - 12 - y) / lh) + 1))
            {
                T(s, ui, em, 17, y, -1, ink);
                y += lh;
            }
        }

        public static DateTime? ParseDate(string s)
        {
            DateTime d;
            return DateTime.TryParseExact((s ?? "").Trim(), new[] { "d.M.yyyy", "d.M.yyyy HH:mm", "d/M/yyyy", "yyyy-M-d" },
                CultureInfo.InvariantCulture, DateTimeStyles.None, out d) ? d : (DateTime?)null;
        }

        void Countdown()
        {
            DateTime? date = ParseDate(c.Get("tarih"));
            bool ok = date.HasValue;
            DateTime d = date ?? DateTime.MinValue;
            string b = c.Get("baslik");
            if (!ok)
            {
                Empty("\uE916", b == "" ? L.T("Geri sayım") : b, L.T("Tarih için tıkla"));
                Click("yaz:tarih", 0, 0, w, h, new RectangleF(8, h / 2 - 18, w - 16, 36));
                return;
            }
            Click("yaz:baslik", 0, 0, w, 40, new RectangleF(8, 8, w - 16, 36));
            Click("yaz:tarih", 0, 40, w, h - 40, new RectangleF(8, 44, w - 16, 36));
            int days = (d.Date - now.Date).Days;
            TimeSpan t = d - now;
            string sub = d.ToString(L.T("d MMMM yyyy dddd"), Tr);
            if (c.Size == "S")
            {
                T(Fit(b, semi, 14.5f, w - 32), semi, 14.5f, 16, 31, -1, acc);
                string n = Math.Abs(days).ToString();
                float em = n.Length > 3 ? 50 : 66;
                T(days == 0 ? L.T("Bugün") : n, light, days == 0 ? 42 : em, 13, 100, -1, ink);
                T(days == 0 ? "" : L.N(days > 0 ? L.T("gün kaldı") : L.T("gün geçti"), Math.Abs(days)), semi, 13.5f, 16, 124, -1, ink);
                T(d.ToString("d MMM yyyy", Tr), ui, 12, 16, 150, -1, dim);
                return;
            }
            T(Fit(b, semi, 16, w - 34), semi, 16, 17, 33, -1, acc);
            T(sub, ui, 12.5f, 17, 53, -1, dim);
            if (t < TimeSpan.Zero)
            {
                T(days == 0 ? L.T("Bugün") : L.F("{0} gün geçti", -days), light, 48, 15, 122, -1, ink);
                return;
            }
            var v = new[] { t.Days, t.Hours, t.Minutes };
            var q = L.All(new[] { "gün", "saat", "dakika" });
            float bw = (w - 34 - 16) / 3;
            for (int i = 0; i < 3; i++)
            {
                float x = 17 + i * (bw + 8);
                Box(A(lightTheme ? 16 : 26, ink), x, 70, bw, 82, 12);
                T(v[i].ToString(), light, 42, x + bw / 2, 118, 0, ink);
                T(q[i], ui, 12, x + bw / 2, 140, 0, dim);
            }
        }

        // ---- dünya saati ----
        void World()
        {
            for (int i = 0; i < 4; i++)
            {
                int n = Math.Max(0, Math.Min(WKind.Cities.Length - 1, c.Int("s" + (i + 1))));
                string[] z = WKind.Cities[n].Split('|');
                z[0] = L.T(z[0]);
                DateTime t = now;
                try { t = TimeZoneInfo.ConvertTime(now, TimeZoneInfo.FindSystemTimeZoneById(z[1])); }
                catch (Exception) { }
                double diff = Math.Round((t - now).TotalHours * 4) / 4;
                string day = t.Date == now.Date ? L.T("Bugün") : t.Date > now.Date ? L.T("Yarın") : L.T("Dün"),
                    off = diff == 0 ? L.T("aynı saat") : (diff > 0 ? "+" : "") + diff.ToString("0.##", Tr) + L.T(" sa");
                bool night = t.Hour < 7 || t.Hour >= 19;
                if (c.Size == "M")
                {
                    float cx = 8 + 85 * (i + .5f);
                    Face(cx, 58, 33, 1, night, false, diff * 3600);
                    T(Fit(z[0], semi, 12.5f, 82), semi, 12.5f, cx, 116, 0, ink);
                    T(t.ToString("HH:mm"), semi, 12.5f, cx, 133, 0, dim);
                    T(diff == 0 ? day : off, ui, 11, cx, 149, 0, faint);
                    Click("sec:s" + (i + 1), cx - 42, 12, 84, h - 20);
                }
                else
                {
                    float y = 14 + 82 * i;
                    if (i > 0) Line(line, 80, y, w - 17, y, 1);
                    Face(44, y + 41, 27, 1, night, false, diff * 3600);
                    T(z[0], semi, 17, 84, y + 38, -1, ink);
                    T(day + ", " + off, ui, 12.5f, 84, y + 57, -1, dim);
                    T(t.ToString("HH:mm"), light, 36, w - 17, y + 53, 1, ink);
                    Click("sec:s" + (i + 1), 8, y + 4, w - 16, 74);
                }
            }
        }

        // ---- odak sayacı ----
        void Focus()
        {
            FocusTimer.State s = FocusTimer.Of(c);
            Color k = s.Break ? Green : acc;
            double all = FocusTimer.Length(c, s.Break).TotalSeconds, left = Math.Ceiling(s.Left.TotalSeconds);
            string time = (int)(left / 60) + ":" + ((int)left % 60).ToString("00"), what = s.Break ? L.T("Mola") : L.T("Odak");
            string done = s.Done == 0 ? L.T("Henüz tamamlanan yok") : L.F("{0} odak tamamlandı", s.Done);
            float part = (float)(all > 0 ? left / all : 0);
            if (c.Size == "S")
            {
                Ring(w / 2, h / 2 - 6, 58, 7, part, k);
                T(what, semi, 12, w / 2, h / 2 - 28, 0, k);
                T(time, light, 34, w / 2, h / 2 + 7, 0, ink);
                T(s.Running ? "\uE769" : "\uE768", glyph, 15, w / 2, h / 2 + 32, 0, ink);
                Click("odak:baslat", 0, 0, w, h);
                return;
            }
            Ring(85, h / 2, 60, 8, part, k);
            T(s.Running ? "\uE769" : "\uE768", glyph, 30, 85, h / 2 + 11, 0, ink);
            Click("odak:baslat", 20, 20, 130, 130);
            T(what, semi, 15, 170, 42, -1, k);
            T(time, light, 52, 168, 95, -1, ink);
            T(done, ui, 12, 170, 116, -1, dim);
            Button("odak:atla", s.Break ? L.T("Çalışmaya geç") : L.T("Molaya geç"), 168, 126, 96);
            Button("odak:sifirla", L.T("Sıfırla"), 270, 126, 70);
        }

        void Button(string act, string text, float x, float y, float ww)
        {
            Box(A(lightTheme ? 18 : 30, ink), x, y, ww, 28, 8);
            T(text, semi, 12, x + ww / 2, y + 18.5f, 0, ink);
            Click(act, x, y, ww, 28);
        }

        // ---- Windows kontrolleri ----
        void Panel_()
        {
            Controls.Info i = Controls.Now;
            var all = new List<object[]>
            {
                new object[] { "\uE701", "Wi-Fi", i.Wifi == 1, i.Wifi < 0 ? "ac:ms-settings:network-wifi" : "kontrol:wifi" }, new object[]
                {
                    "\uE702", "Bluetooth", i.Bluetooth == 1, i.Bluetooth < 0 ? "ac:ms-settings:bluetooth" : "kontrol:bluetooth"
                }, new object[] { "\uE793", L.T("Koyu tema"), i.Dark, "kontrol:tema" }, new object[]
                {
                    "\uE72E", L.T("Kilitle"), false, "kontrol:kilit"
                }, new object[] { "\uE7A8", L.T("Alıntı"), false, "ac:ms-screenclip:" }, new object[]
                {
                    "\uE713", L.T("Ayarlar"), false, "ac:ms-settings:"
                }
            };
            if (c.Size == "S")
            {
                for (int k = 0; k < 4; k++) Round_(all[k], 49 + 72 * (k % 2), 36 + 52 * (k / 2), 21, false);
                Slider("kaydir:ses", i.Muted ? "\uE74F" : "\uE767", "kontrol:sessiz", i.Muted ? 0 : i.Volume, 133);
                return;
            }
            for (int k = 0; k < 6; k++) Round_(all[k], 35 + 57.2f * k, 40, 22, true);
            Slider("kaydir:ses", i.Muted ? "\uE74F" : "\uE767", "kontrol:sessiz", i.Muted ? 0 : i.Volume, i.Light < 0 ? 122 : 106);
            if (i.Light >= 0) Slider("kaydir:isik", "\uE706", null, i.Light, 140);
        }

        void Round_(object[] q, float x, float y, float r, bool label)
        {
            bool on = (bool)q[2];
            Fill(on ? acc : A(lightTheme ? 20 : 34, ink), x, y, r);
            T((string)q[0], glyph, 17, x, y + 8.6f, 0, on ? System.Drawing.Color.White : ink);
            if (label) T((string)q[1], ui, 11, x, y + r + 15, 0, dim);
            Click((string)q[3], x - r - 5, y - r - 4, 2 * r + 10, 2 * r + (label ? 26 : 8));
        }

        void Slider(string act, string icon, string tap, float v, float y)
        {
            T(icon, glyph, 16, 28, y + 13.5f, 0, v < 0 ? faint : ink);
            if (tap != null) Click(tap, 12, y - 6, 32, 30);
            float x = 50, ww = w - x - 18;
            Bar(x, y + 3, ww, 10, Math.Max(0, v), ink);
            if (v >= 0) Click(act, x, y - 6, ww, 28);
        }

        // ---- fotoğraf çerçevesi ----
        void Photo()
        {
            string dir = c.Get("klasor"), f = dir != "" ? Slides.File_(c, now) ?? "" : c.Get("dosya");
            Bitmap b = null;
            try { if (f != "" && System.IO.File.Exists(f)) b = PhotoMedia.LoadUpright(f); }
            catch (Exception) { } // bozuk ya da desteklenmeyen dosya: aşağıdaki yönlendirme görünür
            if (b == null)
            {
                Empty("\uE91B", dir != "" && f == "" ? L.T("Klasörde fotoğraf yok") : f == "" ? L.T("Fotoğraf seç") : L.T("Fotoğraf açılamadı"),
                    c.Size == "S" || dir != "" ? "" : L.T("Seçmek için tıkla"));
                return;
            }
            using (b)
                using (GraphicsPath p = Round(0, 0, w, h, radius))
                    using (var t = new TextureBrush(b, WrapMode.TileFlipXY))
                    {
                        float k = Math.Max(w / b.Width, h / b.Height);
                        t.TranslateTransform((w - b.Width * k) / 2, (h - b.Height * k) / 2);
                        t.ScaleTransform(k, k);
                        g.FillPath(t, p);
                    }
        }

        // ---- yılın ilerleyişi ----
        void Progress()
        {
            bool rest = c.On("kalan");
            DateTime day = now.Date, week = day.AddDays(-(((int)day.DayOfWeek + 6) % 7)), month = new DateTime(day.Year, day.Month, 1),
                year = new DateTime(day.Year, 1, 1);
            var v = new[]
            {
                Tuple.Create(L.T("Gün"), Part(day, day.AddDays(1), rest), acc),
                Tuple.Create(L.T("Hafta"), Part(week, week.AddDays(7), rest), Blue),
                Tuple.Create(L.T("Ay"), Part(month, month.AddMonths(1), rest), Green),
                Tuple.Create(L.T("Yıl"), Part(year, year.AddYears(1), rest), Purple)
            };
            if (c.Size == "S")
            {
                int days = (year.AddYears(1) - day).Days;
                Ring(w / 2, 70, 44, 9, v[3].Item2, acc);
                T(Pct(v[3].Item2 * 100), semi, 21, w / 2, 77.5f, 0, ink);
                T(day.Year.ToString(), semi, 13.5f, w / 2, 138, 0, ink);
                T(L.F("{0} gün kaldı", days), ui, 12, w / 2, 155, 0, dim);
                return;
            }
            T(rest ? L.T("Kalan zaman") : L.T("Geçen zaman"), semi, 15, 17, 32, -1, acc);
            T(now.ToString("d MMMM", Tr), ui, 13, w - 17, 32, 1, dim);
            for (int i = 0; i < 4; i++)
            {
                float y = 62 + 27 * i;
                T(v[i].Item1, semi, 13, 17, y, -1, ink);
                Bar(70, y - 8, w - 140, 7, v[i].Item2, v[i].Item3);
                T(Pct(v[i].Item2 * 100), semi, 13, w - 17, y, 1, dim);
            }
        }
        float Part(DateTime a, DateTime b, bool rest)
        {
            double p = (now - a).TotalSeconds / (b - a).TotalSeconds;
            return (float)(rest ? 1 - p : p);
        }
    }
}
