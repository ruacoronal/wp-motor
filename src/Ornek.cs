using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace WpMotor
{
    /// <summary>Örnek verilerle sahne ve widget çizimi: ekran görüntüleri ve testler için.</summary>
    static partial class Ornek
    {
        static string Say(string tr, string en) { return L.English ? en : tr; }

        /// <summary>Deneme çizimleri için örnek widget dizilimleri: ornek=1..7 tema=0..3</summary>
        internal static void Demo(Settings st, Dictionary<string, float> o)
        {
            st.Widgets = new List<WidgetCfg>();
            if (!o.ContainsKey("ornek")) return;
            if (o.ContainsKey("tema")) st.WTheme = (int)o["tema"];
            if (o.ContainsKey("cam")) st.WOpacity = o["cam"];
            if (o.ContainsKey("yazi")) st.WText = o["yazi"];
            Weather.Sample(o.ContainsKey("hava") ? (int)o["hava"] : 1);
            Sys.Fake();
            Controls.Fake();
            Care.Fake();
            Care.FakeAsk(o.ContainsKey("sor") ? new[] { "gecici", "rapor", "kutu" } : new string[0]);
            if (!o.ContainsKey("bos"))
            {
                Music.Fake();
                Feeds.Fake();
                Batteries.Fake();
                Lyrics.Fake("ornek", Music.Now);
            }
            if (o.ContainsKey("video")) FakeVideo();
            string[][] sets =
            {
                new string[0],
                new[] { "saat M 0 0 stil=2", "hava M 0 168", "sistem M 0 354", "muzik M 0 540", "takvim M 372 0", "sayac M 372 186",
                    "dunya M 372 372", "gunes M 372 558", "analog S 744 0", "takvim S 930 0", "hava S 744 186", "gunes S 930 186", "sistem S 744 372",
                    "muzik S 930 372", "sayac S 744 558",
                    Say("liste S 930 558 satirlar=[x] Ekmek al\nFaturayı öde\nBerberi ara",
                    "liste S 930 558 satirlar=[x] Buy bread\nPay the bill\nCall the barber"),
                    Say("liste M 1116 0 satirlar=[x] Sunumu bitir\nFaturayı öde\nBerberi ara",
                    "liste M 1116 0 satirlar=[x] Finish the slides\nPay the bill\nCall the barber"),
                    Say("not M 1116 186 baslik=Fikir;metin=Hafta sonu için küçük bir kaçamak planla, hava güzelse sahile in.",
                    "not M 1116 186 baslik=Idea;metin=Plan a small weekend getaway, down to the coast if the weather is nice."),
                    "hava M 1116 372 icerik=1", "analog S 1116 558 koyu=1", "analog S 1302 558 kadran=1" },
                new[] { "hava L 0 0", "sistem L 372 0", "takvim L 744 0", "dunya L 1116 0",
                    Say("liste L 0 372 satirlar=[x] Sunumu bitir\nFaturayı öde\nBerberi ara\nSpor çantasını hazırla",
                    "liste L 0 372 satirlar=[x] Finish the slides\nPay the bill\nCall the barber\nPack the gym bag"), "analog L 372 372 kadran=2",
                    Say("not L 744 372 baslik=Alışveriş;metin=Süt, peynir, zeytin\nPil\nKedi maması",
                    "not L 744 372 baslik=Shopping;metin=Milk, cheese, olives\nBatteries\nCat food"), "saat M 1116 372 tarih=1;saniye=1",
                    "saat M 1116 540 stil=1;zemin=1", "saat M 1116 708 vurgu=1;font=2;tarih=2" },
                new[] { "saat M 0 0 stil=2", "hava M 0 168" },
                new[] { "saat M 1500 0", "hava M 1500 168", "sistem S 1500 354", "takvim S 1686 354", "muzik M 1500 540" },
                new[] { "kontrol M 0 0", "kontrol S 0 186", "odak S 186 186", "odak M 0 372", "ilerleme M 372 0", "ilerleme S 372 186",
                    "cerceve S 558 186", "cerceve M 372 372", "liste M 744 0", "not M 744 186", "liste S 744 372", "not S 930 372",
                    "sayac M 1116 0 tarih=01.01.2027", "sayac S 1116 186 tarih=",
                    Say("liste L 1116 372 satirlar=[x] Sunumu bitir\nFaturayı öde", "liste L 1116 372 satirlar=[x] Finish the slides\nPay the bill"),
                    "dunya M 0 558", "takvim M 372 558", "saat M 744 558 bicim=1" },
                new[] { "saat M 0 0 stil=2", "hava L 0 168", "muzik M 0 540", "kontrol M 0 726", "takvim M 1500 0", "sistem M 1500 186",
                    Say("liste M 1500 372 satirlar=[x] Sunumu bitir\nFaturayı öde\nBerberi ara",
                    "liste M 1500 372 satirlar=[x] Finish the slides\nPay the bill\nCall the barber"), "odak M 1500 558" },
                new[] { "muzik L 0 0", "muzik L 372 0 gorunum=1", "muzik L 744 0 gorunum=2", "muzik M 1116 0", "muzik M 1116 186 gorunum=1",
                    "muzik M 1116 372 gorunum=2", "muzik S 0 372", "muzik S 186 372 gorunum=1", "muzik S 372 372 gorunum=2",
                    "muzik M 558 372 renk=0;tayf=0", "muzik M 1500 0 video=0", "muzik S 1500 186 video=0" },
                new[] { Links_("M 0 0"), Links_("S 0 186"), Links_("L 0 372"), Habit_("M 372 0"), Habit_("L 372 186"), "pil M 744 0", "pil S 744 186",
                    "rss M 1116 0 adres=ornek.example", "rss L 1116 186 adres=ornek.example", "doviz M 744 372 kaynak=1", "doviz S 930 186 kaynak=1",
                    "soz M 1488 0 klasor=ornek", "soz L 1488 186 klasor=ornek" },
                new[] { "kisayol M 0 0", "kisayol S 0 186", "aliskanlik M 372 0", "pil M 744 0", "rss M 1116 0", "doviz M 744 372", "doviz S 930 186",
                    "soz M 1488 0", "cerceve M 372 186" },
                new[] { "bakim M 0 0", "bakim L 372 0", "bakim S 0 186", "bakim S 186 186 icerik=1", "sistem M 744 0", "sistem L 744 186" }
            };
            foreach (string w in sets[(int)o["ornek"]])
            {
                string[] p = w.Split(new[] { ' ' }, 5);
                var c = new WidgetCfg { Kind = p[0], Size = p[1] };
                if (p.Length > 4)
                    foreach (string q in p[4].Split(';'))
                    {
                        int e = q.IndexOf('=');
                        c.Opt[q.Substring(0, e)] = q.Substring(e + 1).Replace("\\n", "\n");
                    }
                Widgets.MoveTo(c, 32 + int.Parse(p[2]), 32 + int.Parse(p[3]), 1920, 1080);
                st.Widgets.Add(c);
            }
        }

        static string Links_(string at)
        {
            string w = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            return "kisayol " + at + " yollar="
                + string.Join("\\n", new[] { w + @"\explorer.exe", w + @"\System32\charmap.exe", w + @"\System32\cmd.exe", w + @"\System32\calc.exe",
                w + @"\regedit.exe", w + @"\Media" });
        }

        static string Habit_(string at)
        {
            Func<string, int, string> row = delegate(string name, int skip)
            {
                var h = new Habit { Name = name };
                for (int i = 0; i < 20; i++)
                    if (skip == 0 || i % skip != 1) h.Toggle(DateTime.Today.AddDays(-i));
                return Habit.Write(new[] { h }, DateTime.Today);
            };
            return "aliskanlik " + at + " kayit=" + row(Say("Kitap oku", "Read a book"), 0) + "\\n" + row(Say("Yürüyüş", "Go for a walk"), 5);
        }

        /// <summary>Gerçek video yerine basit bir manzara.</summary>
        static void FakeVideo()
        {
            const int W = 640, H = 360;
            var px = new byte[W * H * 4];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    double hill = 235 + 30 * Math.Sin(x * .012) + 12 * Math.Sin(x * .041),
                        sun = Math.Sqrt(Math.Pow(x - 440, 2) + Math.Pow(y - 130, 2));
                    double v = y / (double)H;
                    bool land = y > hill;
                    int k = (y * W + x) * 4;
                    px[k] = (byte)(land ? 60 - 40 * v : 190 - 80 * v);
                    px[k + 1] = (byte)(land ? 90 - 40 * v : sun < 42 ? 235 : 120 + 90 * v);
                    px[k + 2] = (byte)(land ? 30 : sun < 42 ? 255 : 90 + 190 * Math.Min(v, .85));
                    px[k + 3] = 255;
                }
            VideoGrab.Fake(px, W, H);
        }

        // --shot sahne cikti.png [w h t kare] [param=deger ...] [imlec=0.3] [dosya=yol]
        /// <summary>Oyunları kendi kendine oynar; testler oyunun oynanabilir olduğunu bununla doğrular.</summary>
        internal static void Pilot(Game game)
        {
            var d = game as Drive;
            if (d != null)
            {
                float best = -1, to = d.X;
                for (int i = 0; i < 4; i++)
                {
                    float x = Drive.LaneX(i), free = 14, path = 14;
                    foreach (Drive.Car c in d.Cars)
                    {
                        float z = c.Z - Drive.Z0;
                        if (z < -.6f) continue;
                        if (Math.Abs(c.To - x) < .4f || Math.Abs(c.X - x) < .4f) free = Math.Min(free, z);
                        // Yan şeride geçerken aradaki arabaya sürtmesin.
                        bool between = c.X > Math.Min(x, d.X) - .32f && c.X < Math.Max(x, d.X) + .32f;
                        if (between && Math.Abs(c.X - d.X) > .1f && Math.Abs(x - d.X) > .1f) path = Math.Min(path, z);
                    }
                    float v = Math.Min(free, 14) - Math.Abs(x - d.X) * 1.5f - (path < 1.1f ? 20 : 0);
                    if (v <= best) continue;
                    best = v;
                    to = x;
                }
                d.Left = to < d.X - .03f;
                d.Right = to > d.X + .03f;
                return;
            }
            var a = game as Asteroids;
            if (a != null)
            {
                Asteroids.Rock near = a.Rocks.Where(delegate(Asteroids.Rock r) { return r.Y > a.Y; }).OrderBy(delegate(Asteroids.Rock r)
                {
                    return r.Y;
                }) .FirstOrDefault();
                a.Fire = true;
                a.Left = near != null && near.X < a.X - .015f;
                a.Right = near != null && near.X > a.X + .015f;
                return;
            }
            var f = game as Flight;
            if (f != null)
            {
                // Sıradaki geçit: uçağın önündeki en yakın bulut sırasının boş kalan ortası.
                float to = f.Stars.Count > 0 ? f.Y : 0, near = 9;
                foreach (Flight.Star s in f.Stars)
                    if (s.X > f.X + .02f && s.X - f.X < near)
                    {
                        near = s.X - f.X;
                        to = s.Y;
                    }
                f.Up = to > f.Y + .012f;
                f.Down = to < f.Y - .012f;
                return;
            }
            if (game is Flap || game is Runner || game is Moles || game is Pinball)
            {
                PilotNew(game);
                return;
            }
            var l = (Lights)game;
            Lights.Orb o = l.Orbs.Where(delegate(Lights.Orb q) { return !q.Bad; }).OrderBy(delegate(Lights.Orb q)
            {
                return (q.X - l.X) * (q.X - l.X) + (q.Y - l.Y) * (q.Y - l.Y);
            }).FirstOrDefault();
            l.Left = o != null && o.X < l.X - .02f;
            l.Right = o != null && o.X > l.X + .02f;
            l.Down = o != null && o.Y < l.Y - .02f;
            l.Up = o != null && o.Y > l.Y + .02f;
        }

        internal static int Shot(string[] a)
        {
            var over = new Dictionary<string, float>();
            var pos = new List<double>();
            float cur = 0;
            string file = null;
            for (int i = 3; i < a.Length; i++)
            {
                int e = a[i].IndexOf('=');
                if (e < 0)
                {
                    pos.Add(double.Parse(a[i], CultureInfo.InvariantCulture));
                    continue;
                }
                string k = a[i].Substring(0, e), v = a[i].Substring(e + 1);
                if (k == "dosya") file = v;
                else if (k == "imlec") cur = float.Parse(v, CultureInfo.InvariantCulture);
                else over[k] = float.Parse(v, CultureInfo.InvariantCulture);
            }
            string r;
            var st = new Settings();
            if (over.ContainsKey("yumusak")) st.Soft = over["yumusak"];
            L.Init(over.ContainsKey("en") ? "en" : "");
            Demo(st, over);
            try
            {
                r = new Engine(st).Shot(a[1], a[2], pos.Count > 0 ? (int)pos[0] : 1280, pos.Count > 1 ? (int)pos[1] : 720,
                    pos.Count > 2 ? pos[2] : 20, pos.Count > 3 ? (int)pos[3] : 1, over, cur, file);
            }
            catch (Exception e) { r = e.ToString(); }
            if (Engine.SheetError != null) r += " CIZIM " + Engine.SheetError;
            Console.WriteLine(r);
            Console.Out.Flush();
            return r.StartsWith("tamam") ? 0 : 1;
        }
    }
}
