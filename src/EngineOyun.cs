using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Threading;

namespace WpMotor
{
    /// <summary>Duvar kağıdı oyunlarının başlatılması, düğmeleri ve çizimi. Kuralları Oyun.cs'tedir.</summary>
    public partial class Engine
    {
        class Play
        {
            public Game G;
            public string Mon;
            public volatile bool Paused;
            public int Best;
            public bool Record;
        }

        class GameButton
        {
            public string Act, Text;
            /// <summary>Ekranın sol üst köşesinden piksel olarak yeri.</summary>
            public RectangleF R;
        }

        volatile Play play;
        readonly ConcurrentDictionary<string, List<GameButton>> gameButtons = new ConcurrentDictionary<string, List<GameButton>>();
        /// <summary>İmlecin altındaki oyun düğmesi: "ekran|eylem".</summary>
        internal volatile string GameHot;

        Play PlayOn(string mon)
        {
            Play p = play;
            return p != null && p.Mon == mon ? p : null;
        }

        internal string GameHit(MonitorInfo m, float x, float y)
        {
            List<GameButton> l;
            if (!gameButtons.TryGetValue(m.Id, out l)) return null;
            GameButton b = l.FirstOrDefault(delegate(GameButton q) { return q.R.Contains(x, y); });
            if (b != null) return b.Act;
            Play p = PlayOn(m.Id);
            if (p == null || p.Paused || p.G.Over || !p.G.Mouse) return null;
            PointF at = Local(m, x, y);
            WidgetCfg c;
            Hit h;
            return p.G.Wants(at.X, at.Y) && !(set.WidgetsOn(m.Id) && !set.WHide && HitAt(m, x, y, out c, out h)) ? Board : null;
        }

        /// <summary>Düğme değil, oyun alanının kendisi.</summary>
        internal const string Board = "tahta";

        static PointF Local(MonitorInfo m, float x, float y) { return new PointF((x - m.R.W / 2f) / m.R.H, .5f - y / m.R.H); }

        /// <summary>Oyun alanına basıldı; kancayı bekletmez.</summary>
        internal void GameTouch(MonitorInfo m, float x, float y, bool right)
        {
            Play p = PlayOn(m.Id);
            if (p == null || p.Paused) return;
            PointF at = Local(m, x, y);
            p.G.Click(at.X, at.Y, right);
            Nudge();
        }

        internal bool HasGames { get { return !gameButtons.IsEmpty; } }

        internal bool GameOpen { get { return play != null; } }

        internal void GameClick(string act, MonitorInfo m)
        {
            Play p = play;
            if (act == "cik")
            {
                CloseGame();
                return;
            }
            if (act == "surdur" && p != null) p.Paused = false;
            else
            {
                SceneDef d = Find(set.SceneFor(set.SameOnAll ? "*" : m.Id));
                // "oyna:ad" düğmesi oyunu seçer; "oyna" süren oyunu baştan başlatır.
                string id = act.StartsWith("oyna:") ? act.Substring(5) : p != null ? p.G.Id : null;
                if (d == null || id == null || !d.Games.Contains(id)) return;
                Game g = Game.New(id, Environment.TickCount);
                g.Aspect = m.R.W / (float)m.R.H;
                int best;
                set.Scores.TryGetValue(g.Id, out best);
                play = new Play { G = g, Mon = m.Id, Best = best };
            }
            Nudge();
        }

        void CloseGame()
        {
            if (play == null) return;
            play = null;
            Nudge();
        }

        /// <summary>Öne başka bir pencere geçti.</summary>
        public void PauseGame()
        {
            Play p = play;
            if (p == null) return;
            p.G.Release();
            if (!p.G.Over) p.Paused = true;
        }

        /// <summary>Oyunun kullandığı tuşlar (Windows sanal tuş kodu); ötekilere hiç bakılmaz.</summary>
        internal static bool IsGameKey(int key) { return key < 256 && "WASDP\u0025\u0026\u0027\u0028\u0020\u000D\u001B".IndexOf((char)key) >= 0; }

        internal void GameKey(int key, bool down)
        {
            Play p = play;
            if (p == null) return;
            Game g = p.G;
            switch (key)
            {
                case 'A':
                case 0x25: g.Left = down; return;
                case 'W':
                case 0x26:
                    g.Up = down;
                    if (down && !p.Paused && !(g is Moles)) g.Tap();
                    return;
                case 'D':
                case 0x27: g.Right = down; return;
                case 'S':
                case 0x28: g.Down = down; return;
                case 0x20:
                    g.Fire = down;
                    if (down && !p.Paused) g.Tap();
                    break;
                case 0x0D:
                    if (down && !p.Paused) g.TapMark();
                    break;
            }
            if (!down) return;
            if (key == 0x1B) CloseGame();
            else if (g.Over)
            {
                if (g.OverAge < .8f) return; // çarpma anında basılan tuş oyunu hemen başlatmasın
                MonitorInfo m = MonitorInfo.All().FirstOrDefault(delegate(MonitorInfo q) { return q.Id == p.Mon; });
                if (m != null) GameClick("oyna", m);
            }
            else if (p.Paused) p.Paused = false;
            else if (key == 'P')
            {
                g.Release();
                p.Paused = true;
            }
        }

        /// <summary>Oyunu bir kare ilerletir; ekran örtülür ya da kilitlenirse bekletir.</summary>
        void StepGame(Play p, bool hidden, double dt)
        {
            lively = now;
            if (hidden && !p.G.Over) p.Paused = true;
            if (p.Paused) return;
            bool was = p.G.Over;
            p.G.Step(dt);
            if (was || !p.G.Over) return;
            int score = (int)p.G.Score;
            p.Record = score > p.Best;
            if (!p.Record) return;
            p.Best = score;
            // Kaydeden iş parçacığı eskisini okuyor olabilir; sözlük yerinde değiştirilmez.
            var scores = new Dictionary<string, int>(set.Scores);
            scores[p.G.Id] = score;
            set.Scores = scores;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try { set.Save(); }
                catch (IOException) { }
            });
        }

        /// <summary>Yolun kaymasını ve akışını oyuna bağlar. Sahne, imlecin yana kaymasını .05 ile çarpar.</summary>
        Func<string, float[]> Steer(Game g, string scene, ref FrameInput f)
        {
            f.Cx = .5f + g.Sway / .05f;
            f.Presence = 1;
            return Even(scene);
        }

        /// <summary>Sahnenin hız ayarı oyun sürerken 1 sayılır; akışı oyunun hızı belirler.</summary>
        Func<string, float[]> Even(string scene)
        {
            return delegate(string n) { return n == "uHiz" ? new[] { 1f } : set.Get(scene, n); };
        }

        /// <summary>Deneme çizimi için oyun: oyun=1 yalnızca düğme, 2 oynarken, 3 bitmiş, 4 duraklatılmış; oyunsn kaç saniye oynandığı.</summary>
        static Play Demo(SceneDef d, Dictionary<string, float> over, float aspect)
        {
            float mode, sec, which;
            if (d.Games.Count == 0 || !over.TryGetValue("oyun", out mode) || mode < 2) return null;
            over.TryGetValue("oyunno", out which);
            Game g = Game.New(d.Games[Math.Min((int)which, d.Games.Count - 1)], 7);
            g.Aspect = aspect;
            if (!over.TryGetValue("oyunsn", out sec)) sec = 14;
            for (float t = 0; t < sec && !g.Over; t += 1 / 60f)
            {
                Ornek.Pilot(g);
                g.Step(1 / 60.0);
            }
            if (mode == 3)
                for (int k = 0; k < 60 * 200 && g.OverAge < 1; k++)
                {
                    g.Release();
                    g.Step(1 / 60.0);
                }
            return new Play { G = g, Mon = "", Paused = mode == 4, Best = 1840, Record = mode == 3 && g.Score > 1840 };
        }

        // ---- çizim ----
        class Plate
        {
            public uint Tex;
            public int W, H;
            public string Key;
            public double Made, Used;
        }

        readonly Dictionary<string, Plate> plates = new Dictionary<string, Plate>();
        readonly Dictionary<string, int> gameLocs = new Dictionary<string, int>();
        readonly List<Thing> things = new List<Thing>();
        uint gameProg;

        int GLoc(string n)
        {
            int l;
            if (!gameLocs.TryGetValue(n, out l)) gameLocs[n] = l = GL.glGetUniformLocation(gameProg, n);
            return l;
        }

        /// <summary>Yazılı bir parçayı yalnızca metni değişince yeniden çizer; gösterge saniyede en çok 11 kez yenilenir.</summary>
        Plate Written(string slot, string key, Func<Bitmap> make)
        {
            Plate p;
            if (!plates.TryGetValue(slot, out p)) plates[slot] = p = new Plate();
            p.Used = now;
            if (p.Key == key || p.Tex != 0 && slot.StartsWith("gosterge") && now - p.Made < .09) return p;
            using (Bitmap b = make())
            {
                GL.Del(ref p.Tex);
                p.Tex = Upload(b);
                p.W = b.Width;
                p.H = b.Height;
            }
            p.Key = key;
            p.Made = now;
            return p;
        }

        void PrunePlates()
        {
            foreach (string k in plates.Keys.Where(delegate(string q) { return now - plates[q].Used > 3; }).ToList())
            {
                GL.Del(ref plates[k].Tex);
                plates.Remove(k);
            }
        }

        // Türlere göre çizim kutusunun yarı eni, yarı boyu ve merkezinin yüksekliği (yerel birimle).
        static readonly float[][] Boxes =
        {
            new[] { 1.05f, .85f, .40f }, new[] { 1.05f, .85f, .40f }, new[] { 1.05f, 1.05f, .62f }, new[] { 2.2f, 2.4f, -.4f },
            new[] { 1.4f, 1.4f, 0 }, new[] { 1.6f, 2.6f, 0 }, new[] { 1.5f, 1.5f, 0 }, new[] { 4f, 4f, 0 }, new[] { 3.2f, 3.2f, 0 },
            new[] { 3f, 3f, 0 }, new[] { 1.9f, 1.2f, 0 }, new[] { 2.1f, 1.7f, -.1f }, new[] { 3f, 3f, 0 },
            new[] { 1f, 1f, 0 }, new[] { 1.7f, 1.6f, 0 }, new[] { 1f, 1f, 0 }, new[] { 3f, 3f, 0 }, new[] { 2.1f, 2.1f, 0 }, new[] { 2f, 2f, 0 }
        };
        const int Picture = 20;

        void Quad(int kind, float x, float y, float w, float h, int H, bool flip)
        {
            int px = (int)Math.Round(x), py = (int)Math.Round(y), pw = Math.Max(1, (int)Math.Round(w)), ph = Math.Max(1, (int)Math.Round(h));
            int vy = flip ? H - py - ph : py;
            GL.glViewport(px, vy, pw, ph);
            GL.glUniform4f(GLoc("uV"), px, vy, pw, ph);
            GL.glUniform1i(GLoc("uKind"), kind);
            GL.glDrawArrays(4, 0, 3);
        }

        void DrawThing(Thing t, int W, int H, bool flip)
        {
            if (t.W > 0)
            {
                DrawSized(t, W, H, flip);
                return;
            }
            float[] b = Boxes[t.Kind];
            float s = t.S * H, cx = W / 2f + t.X * H, cy = H / 2f + (t.Y + b[2] * t.S) * H;
            if (cx + b[0] * s < 0 || cx - b[0] * s > W || cy + b[1] * s < 0 || cy - b[1] * s > H) return;
            GL.glUniform4f(GLoc("uBox"), b[0], b[1], b[2], 1 / s);
            GL.glUniform4f(GLoc("uCol"), t.Tint.R / 255f, t.Tint.G / 255f, t.Tint.B / 255f, t.Alpha);
            GL.glUniform4f(GLoc("uEx"), t.A, t.E, t.Seed, (float)(now % 3600));
            Quad(t.Kind, cx - b[0] * s, cy - b[1] * s, 2 * b[0] * s, 2 * b[1] * s, H, flip);
        }

        /// <summary>Eni ve boyu oyundan gelen parça: bambu ya da piksel resim. Kenarları piksele oturur ki yan yana karolar arasında çizgi kalmasın.</summary>
        void DrawSized(Thing t, int W, int H, bool flip)
        {
            float x0 = (float)Math.Round(W / 2f + (t.X - t.W / 2) * H), x1 = (float)Math.Round(W / 2f + (t.X + t.W / 2) * H);
            float y0 = (float)Math.Round(H / 2f + (t.Y - t.H / 2) * H), y1 = (float)Math.Round(H / 2f + (t.Y + t.H / 2) * H);
            if (x1 <= 0 || x0 >= W || y1 <= 0 || y0 >= H || x1 <= x0 || y1 <= y0) return;
            GL.glUniform4f(GLoc("uBox"), t.W / t.H, 1, 0, 1 / (t.H * H));
            GL.glUniform4f(GLoc("uCol"), t.Tint.R / 255f, t.Tint.G / 255f, t.Tint.B / 255f, t.Alpha);
            GL.glUniform4f(GLoc("uEx"), t.A, t.E, t.Seed, (float)(now % 3600));
            if (t.Kind == Thing.Sprite)
            {
                Plate atlas = Written("resimler", "1", Pixels.Atlas);
                GL.Bind(0, atlas.Tex);
                // Geniş zeminlerde resim yan yana yinelenir.
                GL.glUniform4f(GLoc("uCell"), t.Cell % Pixels.Row, t.Cell / Pixels.Row, Repeat(t.W, t.S), Repeat(t.H, t.S));
            }
            Quad(t.Kind, x0, y0, x1 - x0, y1 - y0, H, flip);
        }

        static float Repeat(float size, float tile) { return size < tile * 1.5f ? 1 : (float)Math.Round(size / tile); }

        void DrawPlate(Plate p, float x, float top, float alpha, int H, bool flip)
        {
            GL.Bind(0, p.Tex);
            GL.glUniform4f(GLoc("uCol"), 1, 1, 1, alpha);
            Quad(Picture, x, H - top - p.H, p.W, p.H, H, flip);
        }

        /// <summary>Oyunu, göstergesini ve düğmelerini duvar kağıdının üstüne çizer. bottom: görev çubuğunun üst kenarı.</summary>
        void DrawGame(uint fbo, string mon, SceneDef d, Play p, float sway, int W, int H, int bottom, bool flip)
        {
            List<GameButton> old;
            if (d.Games.Count == 0 || !set.Games && p == null)
            {
                gameButtons.TryRemove(mon, out old);
                return;
            }
            if (gameProg == 0)
            {
                string err;
                gameProg = GL.Program(FullVs, GameFs, out err);
                if (gameProg == 0) throw new Exception(L.T("Oyun çizimi derlenemedi: ") + err);
            }
            float u = Widgets.Unit(W, H);
            GL.glBindFramebuffer(GL.FB, fbo);
            GL.glUseProgram(gameProg);
            GL.glEnable(0x0BE2);
            GL.glBlendFunc(1, 0x0303);
            GL.glUniform1i(GLoc("uTex"), 0);
            GL.glUniform1f(GLoc("uFlip"), flip ? 1 : 0);

            things.Clear();
            bool road = d.Games[0] == "surus";
            if (p != null) p.G.Draw(things);
            else if (road) things.Add(Drive.Idle(now, sway));
            if (p != null && p.G.BackKey != null)
            {
                Game g = p.G;
                RectangleF r = g.Back;
                Plate back = Written("tahta" + mon, H + g.BackKey, delegate
                {
                    var b = new Bitmap((int)Math.Ceiling(r.Width * H), (int)Math.Ceiling(r.Height * H), PixelFormat.Format32bppPArgb);
                    using (Graphics q = Canvas(b)) g.PaintBack(q, H);
                    return b;
                });
                DrawPlate(back, W / 2f + r.X * H, H / 2f - r.Y * H, 1, H, flip);
            }
            foreach (Thing t in things) DrawThing(t, W, H, flip);

            var l = new List<GameButton>();
            if (p == null)
            {
                foreach (string id in d.Games) l.Add(new GameButton { Act = "oyna:" + id, Text = "\uE7FC " + Game.Title(id) });
                PlaceButtons(l, mon, W, H, bottom, u);
            }
            else PlayScreen(l, mon, p, W, H, bottom, u, flip);

            string hot = GameHot;
            foreach (GameButton b in l)
            {
                bool on = hot == mon + "|" + b.Act;
                string text = b.Text;
                Plate q = Written("dugme" + mon + b.Act, u + text + on, delegate { return Button(text, on, u); });
                DrawPlate(q, b.R.X, b.R.Y, 1, H, flip);
            }
            if (p == null && road)
            {
                // Yolda giden arabanın kendisi de başlatır.
                Thing c = things[0];
                float s = c.S * H;
                l.Add(new GameButton { Act = "oyna:surus",
                    R = new RectangleF(W / 2f + c.X * H - s * .55f, H / 2f - c.Y * H - s * .75f, s * 1.1f, s * .85f) });
            }
            gameButtons[mon] = l;
            GL.glDisable(0x0BE2);
            GL.glViewport(0, 0, W, H);
            PrunePlates();
        }

        /// <summary>Oyun sürerken gösterge ve ipucu; dururken sonuç ve düğmeler.</summary>
        void PlayScreen(List<GameButton> l, string mon, Play p, int W, int H, int bottom, float u, bool flip)
        {
            Game g = p.G;
            bool stop = p.Paused || g.Over && g.OverAge > .8f;
            string side = g.SideValue, score = ((int)g.Score).ToString("N0", L.Culture),
                best = Math.Max(p.Best, (int)g.Score).ToString("N0", L.Culture);
            Plate hud = Written("gosterge" + mon, u + score + "|" + side + "|" + best, delegate
            {
                return Hud(new[] { g.Side, L.T("Puan"), L.T("Rekor") }, new[] { side, score, best }, u);
            });
            PointF at = FreeSpot(mon, hud.W, hud.H, W, H, H * .04f);
            DrawPlate(hud, at.X, at.Y, 1, H, flip);
            if (!stop)
            {
                if (g.ToastAge < 1.4f)
                {
                    Plate toast = Written("bonus" + mon, u + g.Toast, delegate { return Words(new[] { g.Toast }, 30, 0, u, false); });
                    float rise = (18 - 14 * Math.Min(1, g.ToastAge * 5)) * u;
                    DrawPlate(toast, at.X + (hud.W - toast.W) / 2f, at.Y + hud.H + rise, Math.Min(1, (1.4f - g.ToastAge) * 3), H, flip);
                }
                if (g.Age < 6)
                {
                    Plate hint = Written("ipucu" + mon, u + g.Id, delegate
                    {
                        return Words(Wrap(g.Hint, 16 * u, 360 * u).Concat(new[] { L.T("P duraklatır, Esc çıkar.") }).ToArray(), 16, 16, u, true);
                    });
                    // Tahtalı oyunda ipucu tahtayı örtmesin diye yanına yazılır.
                    float beside = W / 2f + g.Back.Right * H + 20 * u;
                    PointF h = g.Back.Width > 0 && beside + hint.W < W ? new PointF(beside, H * .30f)
                        : FreeSpot(mon, hint.W, hint.H, W, H, at.Y + hud.H + 60 * u);
                    DrawPlate(hint, h.X, h.Y, Math.Min(1, (6 - g.Age) * 2), H, flip);
                }
                return;
            }
            string head = p.Paused ? L.T("Duraklatıldı") : g.Id == "surus" ? L.T("Kaza!") : L.T("Oyun bitti");
            string line = p.Paused ? L.T("Boşluk: devam, Esc: çıkış") : p.Record ? L.F("Yeni rekor: {0}", score)
                : L.F("Puanın {0}, rekor {1}", score, best);
            Plate end = Written("sonuc" + mon, u + head + line, delegate { return Words(new[] { head, line }, 54, 20, u, true); });
            DrawPlate(end, (W - end.W) / 2f, H * .40f - end.H / 2f, 1, H, flip);
            l.Add(p.Paused ? new GameButton { Act = "surdur", Text = "\uE768 " + L.T("Devam et") }
                : new GameButton { Act = "oyna", Text = "\uE72C " + L.T("Yeniden oyna") });
            l.Add(new GameButton { Act = "cik", Text = "\uE711 " + L.T("Çık") });
            PlaceButtons(l, mon, W, H, bottom, u);
        }

        /// <summary>Ekrandaki widget'ların kapladığı yerler.</summary>
        List<RectangleF> Areas(string mon, int W, int H)
        {
            return Shown(mon).Select(delegate(WidgetCfg c) { return Widgets.Place(c, W, H); }).ToList();
        }

        /// <summary>Verilen yükseklikte, ortaya en yakın ve widget'lara binmeyen yer; yoksa orta.</summary>
        PointF FreeSpot(string mon, int w, int h, int W, int H, float top)
        {
            List<RectangleF> busy = Areas(mon, W, H);
            float mid = (W - w) / 2f;
            for (int k = 0; k <= 24; k++)
            {
                // 0, sağ, sol, daha sağ, daha sol...
                float x = mid + (k + 1) / 2 * (k % 2 == 1 ? 1 : -1) * W * .02f;
                var r = new RectangleF(x, top, w, h);
                if (!busy.Any(delegate(RectangleF q) { return q.IntersectsWith(r); })) return new PointF(x, top);
            }
            return new PointF(mid, top);
        }

        /// <summary>Düğmeleri alt ortaya dizer; orada widget varsa onun üstüne çıkar.</summary>
        void PlaceButtons(List<GameButton> l, string mon, int W, int H, int bottom, float u)
        {
            float gap = 12 * u, all = -gap, h = 0;
            foreach (GameButton b in l)
            {
                SizeF s = ButtonSize(b.Text, u);
                b.R = new RectangleF(0, 0, s.Width, s.Height);
                all += s.Width + gap;
                h = s.Height;
            }
            float x = (float)Math.Round((W - all) / 2), y = (float)Math.Round(bottom - h - 16 * u);
            foreach (RectangleF r in Areas(mon, W, H).OrderByDescending(delegate(RectangleF q) { return q.Bottom; }))
                if (r.Left < x + all && r.Right > x && r.Top < y + h && r.Bottom > y && r.Top - h - 12 * u > H * .5f)
                    y = (float)Math.Round(r.Top - h - 12 * u);
            foreach (GameButton b in l)
            {
                b.R = new RectangleF(x, y, b.R.Width, b.R.Height);
                x += b.R.Width + gap;
            }
        }

        // ---- yazılar ----
        static FontFamily gameText, gameIcon;
        static readonly Graphics gameMeter = Graphics.FromImage(new Bitmap(1, 1));

        static Font Face(float px, bool icon)
        {
            if (gameText == null)
            {
                gameIcon = Sheet.Fam("Segoe Fluent Icons", "Segoe MDL2 Assets");
                gameText = Sheet.Fam("Segoe UI Semibold", "Segoe UI");
            }
            return new Font(icon ? gameIcon : gameText, px, GraphicsUnit.Pixel);
        }

        static float Wide(string s, float px)
        {
            using (Font f = Face(px, false))
                return gameMeter.MeasureString(s, f, 9999, StringFormat.GenericTypographic).Width;
        }

        static Graphics Canvas(Bitmap b)
        {
            Graphics g = Graphics.FromImage(b);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
            return g;
        }

        static void Write(Graphics g, string s, float px, float x, float y, Color c, bool icon = false)
        {
            using (Font f = Face(px, icon))
                using (var b = new SolidBrush(c)) g.DrawString(s, f, b, x, y, StringFormat.GenericTypographic);
        }

        static void Pill(Graphics g, RectangleF r, float rad, Color fill, Color edge, float line)
        {
            using (GraphicsPath p = Sheet.Round(r.X, r.Y, r.Width, r.Height, rad))
                using (var b = new SolidBrush(fill))
                    using (var e = new Pen(edge, line))
                    {
                        g.FillPath(b, p);
                        g.DrawPath(e, p);
                    }
        }

        static SizeF ButtonSize(string text, float u)
        {
            return new SizeF((float)Math.Ceiling(74 * u + Wide(text.Substring(2), 16 * u)), (float)Math.Ceiling(44 * u));
        }

        /// <summary>text: simge, boşluk ve yazı.</summary>
        static Bitmap Button(string text, bool hot, float u)
        {
            SizeF s = ButtonSize(text, u);
            var b = new Bitmap((int)s.Width, (int)s.Height, PixelFormat.Format32bppPArgb);
            using (Graphics g = Canvas(b))
            {
                Color ink = hot ? Color.FromArgb(18, 18, 24) : Color.White;
                Color fill = hot ? Color.FromArgb(240, 255, 255, 255) : Color.FromArgb(165, 16, 14, 24);
                Pill(g, new RectangleF(u, u, b.Width - 2 * u, b.Height - 2 * u), b.Height / 2f - u, fill,
                    Color.FromArgb(hot ? 255 : 70, 255, 255, 255), 1.2f * u);
                Write(g, text.Substring(0, 1), 18 * u, 22 * u, 13 * u, ink, true);
                Write(g, text.Substring(2), 16 * u, 51 * u, 10.5f * u, ink);
            }
            return b;
        }

        static Bitmap Hud(string[] names, string[] values, float u)
        {
            float col = 128 * u;
            var b = new Bitmap((int)(col * 3), (int)(74 * u), PixelFormat.Format32bppPArgb);
            using (Graphics g = Canvas(b))
            {
                Pill(g, new RectangleF(u, u, b.Width - 2 * u, b.Height - 2 * u), 22 * u, Color.FromArgb(160, 14, 12, 22),
                    Color.FromArgb(46, 255, 255, 255), u);
                for (int i = 0; i < 3; i++)
                {
                    float px = (i == 1 ? 32 : 22) * u, mid = col * (i + .5f);
                    Write(g, names[i], 12.5f * u, mid - Wide(names[i], 12.5f * u) / 2, 9 * u, Color.FromArgb(170, 255, 255, 255));
                    Write(g, values[i], px, mid - Wide(values[i], px) / 2, (i == 1 ? 23 : 30) * u, Color.White);
                }
            }
            return b;
        }

        /// <summary>Metni verilen genişliğe sığan satırlara böler.</summary>
        static List<string> Wrap(string s, float px, float width)
        {
            var l = new List<string>();
            string row = "";
            foreach (string word in s.Split(' '))
            {
                string next = row == "" ? word : row + " " + word;
                if (row != "" && Wide(next, px) > width)
                {
                    l.Add(row);
                    next = word;
                }
                row = next;
            }
            l.Add(row);
            return l;
        }

        /// <summary>Ortalanmış, gölgeli yazı; ilk satır büyük. panel: koyu zemin.</summary>
        static Bitmap Words(string[] lines, float first, float rest, float u, bool panel)
        {
            float pad = (panel ? 18 : 4) * u, w = 0, h = 2 * pad + 4 * u;
            for (int i = 0; i < lines.Length; i++)
            {
                float px = (i == 0 ? first : rest) * u;
                w = Math.Max(w, Wide(lines[i], px));
                h += px * 1.4f;
            }
            var b = new Bitmap((int)(w + 2 * pad + 32 * u), (int)h, PixelFormat.Format32bppPArgb);
            using (Graphics g = Canvas(b))
            {
                float y = pad;
                if (panel)
                    Pill(g, new RectangleF(u, u, b.Width - 2 * u, b.Height - 2 * u), 22 * u, Color.FromArgb(178, 14, 12, 22),
                        Color.FromArgb(46, 255, 255, 255), u);
                for (int i = 0; i < lines.Length; i++)
                {
                    float px = (i == 0 ? first : rest) * u, x = (b.Width - Wide(lines[i], px)) / 2;
                    for (int k = 1; k <= 3; k++)
                        Write(g, lines[i], px, x, y + k * .8f * u, Color.FromArgb(70, 0, 0, 0));
                    Write(g, lines[i], px, x, y, Color.FromArgb(i == 0 ? 255 : 215, 255, 255, 255));
                    y += px * 1.4f;
                }
            }
            return b;
        }

        // uV: çizim kutusu (piksel)  uBox: yarı en, yarı boy, merkez yüksekliği, bir pikselin yerel boyu
        // uCol: renk ve saydamlık    uEx: açı, türe özel değer, tohum, saat
        const string GameFs = @"#version 330 core
uniform sampler2D uTex; uniform vec4 uV,uBox,uCol,uEx,uCell; uniform int uKind; uniform float uFlip; out vec4 o;
vec4 C=vec4(0.); void over(vec3 c,float a){ C=vec4(C.rgb*(1.-a)+c*a,C.a*(1.-a)+a); }
void glow(vec3 c){ C.rgb+=c; }
float E(float d){ return smoothstep(.8,-.8,d/uBox.w); }
float rb(vec2 p,vec2 h,float r){ vec2 q=abs(p)-h+r; return length(max(q,0.))+min(max(q.x,q.y),0.)-r; }
float h1(float n){ return fract(sin(n*91.345)*47453.5453); }
mat2 rot(float a){ return mat2(cos(a),sin(a),-sin(a),cos(a)); }
float trap(vec2 p,float y0,float y1,float a,float b){ return max(abs(p.x)-mix(a,b,clamp((p.y-y0)/(y1-y0),0.,1.)),max(y0-p.y,p.y-y1)); }
void tail(float d,float lit){ over(vec3(1.,.20,.16),E(d)); glow(vec3(1.,.05,.08)*exp(-max(d,0.)*13.)*lit); }
void blink(vec2 m,float y){ if(uEx.y<.5||fract(uEx.w*1.8)>.55) return; float d=rb(m-vec2(.47,y),vec2(.026,.03),.012); over(vec3(1.,.66,.10),E(d)); glow(vec3(1.,.45,.05)*exp(-max(d,0.)*15.)*.6); }
void under(vec2 p,vec3 k){ vec2 e=p/vec2(.62,.085); float g=exp(-dot(e,e)); over(vec3(0.),.78*g); glow(k*g*.5); }
void car(vec2 p,bool mine){
  vec3 k=uCol.rgb; under(p,k); p-=vec2(0.,.2); p=rot(uEx.x)*p; p+=vec2(0.,.2); vec2 m=vec2(abs(p.x),p.y);
  over(vec3(.012,.010,.018),E(rb(m-vec2(.36,.09),vec2(.09,.10),.03)));
  float d1=rb(p-vec2(0.,.255),vec2(.5,.135),.075), d2=trap(p,.34,.63,.43,.28)-.012;
  over(k*.26+.015,E(d2)); over(mix(vec3(.02,.015,.05),mix(k,vec3(1.,.55,.35),.4)*.62,smoothstep(.38,.64,p.y+.10*p.x)),E(max(d2+.040,.395-p.y)));
  over(mix(k*.07,k*.42,smoothstep(.12,.40,p.y))+k*.75*exp(-pow((p.y-.372)/.013,2.)),E(d1));
  over(vec3(.02,.015,.03),E(rb(p-vec2(0.,.158),vec2(.40,.026),.02))); over(vec3(.62,.62,.68),E(rb(p-vec2(0.,.205),vec2(.085,.024),.008)));
  if(mine){ over(k*.55+.03,E(min(rb(m-vec2(.33,.44),vec2(.014,.045),.004),rb(p-vec2(0.,.485),vec2(.47,.017),.015))));
    tail(rb(p-vec2(0.,.30),vec2(.43,.014),.014),.30+.45*uEx.y); over(vec3(.35,.33,.4),E(abs(length(m-vec2(.2,.150))-.020)-.007)); }
  else { tail(rb(m-vec2(.37,.295),vec2(.085,.026),.018),.24); blink(m,.295); }
  float d=min(d1,d2); glow(k*(exp(-abs(d)*62.)*.50+exp(-max(d,0.)*8.)*.10)); }
void truck(vec2 p){
  vec3 k=uCol.rgb; under(p,k); vec2 m=vec2(abs(p.x),p.y);
  over(vec3(.012,.010,.018),E(rb(m-vec2(.36,.09),vec2(.10,.10),.03))); over(vec3(.03,.025,.045),E(rb(p-vec2(0.,.19),vec2(.48,.06),.02)));
  float d=rb(p-vec2(0.,.74),vec2(.5,.50),.03); over(mix(k*.09,k*.27,smoothstep(.25,1.2,p.y))*(.85+.15*step(.5,fract(p.y*9.))),E(d));
  over(k*.03,E(abs(p.x)-.006)*step(.27,p.y)*step(p.y,1.2)); over(vec3(.5),E(rb(m-vec2(.06,.62),vec2(.010,.12),.008)));
  tail(rb(m-vec2(.40,.19),vec2(.06,.025),.015),.24); blink(m,.19);
  for(int i=-2;i<3;i++){ float e=length(p-vec2(float(i)*.18,1.175))-.013; over(vec3(1.,.72,.30),E(e)); glow(vec3(1.,.5,.1)*exp(-max(e,0.)*40.)*.4); }
  glow(k*(exp(-abs(d)*62.)*.42+exp(-max(d,0.)*8.)*.08)); }
void ship(vec2 p){
  vec3 k=uCol.rgb; p=rot(uEx.x)*p; vec2 m=vec2(abs(p.x),p.y); float fl=(.75+.25*sin(uEx.w*47.)+.15*sin(uEx.w*83.))*max(uEx.y,.2), y=-p.y-.62;
  if(y>0.){ float w=.17*exp(-y*1.1/fl); glow(mix(vec3(1.,.95,.8),vec3(1.,.35,.12),clamp(y*1.1/fl,0.,1.))*exp(-pow(p.x/w,2.))*exp(-y*1.6/fl)*1.3); } glow(k*exp(-length(p)*2.2)*.16);
  float w=trap(p,-.66,.22,.98,.14), b=max(abs(p.x)-.25*sqrt(clamp((1.05-p.y)/1.5,0.,1.)),-.72-p.y);
  over(mix(k*.16,k*.46,smoothstep(-.7,.2,p.y)),E(w)); glow(k*exp(-abs(w)*22.)*.55); over(k*.9,E(rb(m-vec2(.88,-.42),vec2(.035,.24),.03)));
  over(mix(vec3(.38,.42,.52),vec3(.93,.95,1.),smoothstep(-.22,.20,.05-p.x)),E(b)); vec2 c=(p-vec2(0.,.28))/vec2(.115,.27);
  over(mix(vec3(.03,.10,.22),vec3(.45,.95,1.),smoothstep(-.8,1.,c.y-c.x*.4)),smoothstep(1.06,.94,length(c))); }
void rock(vec2 p){
  float s=uEx.z; vec2 q=rot(uEx.x)*p; float a=atan(q.y,q.x), r=.86+.085*sin(a*3.+s)+.055*sin(a*5.+s*2.3)+.03*sin(a*9.+s*4.1), l=length(p), d=l-r; vec2 n=p/r; float z=sqrt(max(0.,1.-dot(n,n)*.96)), sh=0.;
  for(int i=0;i<6;i++){ float f=float(i)+floor(s*7.); vec2 c=(vec2(h1(f),h1(f+9.))-.5)*1.25; float e=length(q-c)/(.10+.16*h1(f+4.)); sh+=(smoothstep(1.15,.95,e)*-.42+exp(-pow((e-1.08)/.14,2.))*.20)*(.5+.5*z); }
  float li=clamp(dot(normalize(vec3(n,z)),normalize(vec3(-.55,.65,.52))),0.,1.); over(uCol.rgb*(.10+.95*li)*(1.+sh)+vec3(.12,.16,.30)*pow(1.-z,3.)*step(0.,.2-n.y),E(d)); }
float tri(vec2 p,vec2 a,vec2 b,vec2 c){ vec2 e0=b-a,e1=c-b,e2=a-c,v0=p-a,v1=p-b,v2=p-c; vec2 q0=v0-e0*clamp(dot(v0,e0)/dot(e0,e0),0.,1.),q1=v1-e1*clamp(dot(v1,e1)/dot(e1,e1),0.,1.),q2=v2-e2*clamp(dot(v2,e2)/dot(e2,e2),0.,1.);
  float s=sign(e0.x*e2.y-e0.y*e2.x); vec2 d=min(min(vec2(dot(q0,q0),s*(v0.x*e0.y-v0.y*e0.x)),vec2(dot(q1,q1),s*(v1.x*e1.y-v1.y*e1.x))),vec2(dot(q2,q2),s*(v2.x*e2.y-v2.y*e2.x))); return -sqrt(d.x)*sign(d.y); }
void plane(vec2 p){
  vec3 k=uCol.rgb; vec2 w=p; p=rot(uEx.x)*p; p.y-=.03*sin(uEx.w*7.); vec2 N=vec2(1.05,.02), T=vec2(-.95,.50), M=vec2(-.62,.03), B=vec2(-.80,-.34), F=vec2(-1.05,.20);
  vec2 s=p+vec2(.10,.16); float sh=min(tri(s,N,T,M),tri(s,N,M,B)); over(vec3(.10,.05,.16),.30*smoothstep(.16,-.10,sh));
  over(k*vec3(.70,.70,.80),E(tri(p,N,F,M))); over(k*vec3(.60,.58,.70),E(tri(p,N,M,B))); over(mix(k*.90,k,smoothstep(-.9,.9,p.x)),E(tri(p,N,T,M))); float f=abs(tri(p,N,T,M)); glow(vec3(.10)*exp(-f*40.));
  if(uEx.y>0.&&p.x<-.7){ float y=min(abs(p.y-.42-.05*sin(p.x*5.+uEx.w*9.)),abs(p.y+.22-.05*sin(p.x*5.+uEx.w*8.+2.))); over(vec3(1.),E(y-.012)*smoothstep(-1.85,-1.,p.x)*.55*uEx.y); } }
float five(vec2 p,float r){ float a=atan(p.x,p.y), s=1.256637; a=abs(mod(a+s*.5,s)-s*.5); vec2 q=length(p)*vec2(sin(a),cos(a))-vec2(0.,r); vec2 e=vec2(sin(s*.5),cos(s*.5))*r*.50-vec2(0.,r); return length(q-e*clamp(dot(q,e)/dot(e,e),0.,1.))*sign(q.x*e.y-q.y*e.x)*-1.; }
void star(vec2 p){
  vec3 k=uCol.rgb; float e=uEx.y;
  if(e<=0.){ mat2 m=rot(.30*sin(uEx.w*1.6+uEx.z)); float r=1.05+.05*sin(uEx.w*3.+uEx.z); over(vec3(.12,.05,.14),.32*smoothstep(.30,-.10,five(m*(p-vec2(.16,-.24)),r)-.14)); float d=five(m*p,r)-.14; over(k*1.04,E(d)); vec2 q=m*p; float a=atan(q.x,q.y)/1.256637; over(k*vec3(.90,.72,.42),E(d)*step(.5,fract(a))*.55); return; }
  for(int i=0;i<7;i++){ float a=float(i)*.8976+.4, r=.5+2.0*sqrt(e); vec2 c=vec2(cos(a),sin(a))*r; float d=five(rot(a+e*4.)*(p-c),.42*(1.-e))-.05; over(mix(k,vec3(1.),float(i%2)*.6),E(d)*(1.-e*e)); } }
void storm(vec2 p){
  vec3 k=uCol.rgb; float s=uEx.z; p.y*=1.25; vec2 o_=vec2(.10,-.16); for(int i=0;i<2;i++){ vec2 q=i==0?p-o_:p; float d=length(q-vec2(0.,.12))-.80; d=min(d,length(q-vec2(.86,-.18+.08*sin(s)))-.52); d=min(d,length(q+vec2(.84,.16+.08*cos(s)))-.55); d=min(d,length(q-vec2(.42,.40))-.46); d=max(d,-q.y-.58);
    if(i==0) over(vec3(.06,.03,.12),.34*smoothstep(.22,-.08,d)); else { over(mix(k*.62,k*1.25,smoothstep(-.6,.9,q.y)),E(d)); over(k*1.65,E(abs(d+.045)-.018)*step(-.40,q.y)*.55); } }
  float fl=step(.90,fract(uEx.w*.55+s)); vec2 b=p-vec2(.05,-.92); float zx=b.y>.08?-.10-(b.y-.40)*.75:b.y>-.08?.14-(.08-b.y)*2.2:.0+(b.y+.42)*-.62-.0; float z=max(abs(b.x-zx*.8)-.085*smoothstep(-.48,.05,b.y)-.012,abs(b.y)-.42); over(vec3(1.,.88,.42),E(z)*(.55+.45*fl)); glow(vec3(1.,.8,.4)*exp(-max(z,0.)*9.)*.35*fl); }
void bamboo(vec2 p){ // uBox.x yarı en, boy 1; uEx.y 1 ise yukarıdan sarkar
  float w=uBox.x*.5264, e=uEx.y>.5?p.y+1.:1.-p.y, x=p.x/w, s=uEx.z; vec3 k=uCol.rgb;
  float seg=w*3.1, f=fract((e+w*.2)/seg), id=floor((e+w*.2)/seg), node=min(f,1.-f)*seg; float ww=w*(.90+.10*smoothstep(.16*w,.02*w,node));
  float d=abs(p.x)-ww; float li=.62+.42*sqrt(max(0.,1.-x*x*.96))-.20*smoothstep(-.1,1.,x); vec3 c=k*li*(.90+.16*h1(id+s)); c+=vec3(.30,.32,.18)*exp(-pow((x+.42)/.13,2.));
  c*=1.-.42*smoothstep(.10*w,.02*w,node); c*=1.-.10*step(.5,fract(x*4.+h1(id)));
  over(c,E(max(d,.0-e))); float cut=e-w*.16; over(mix(vec3(.93,.88,.62),vec3(.62,.66,.34),smoothstep(.5,.9,abs(x))),E(max(d,max(-e,cut))));
  for(int i=0;i<2;i++){ float g=float(i), y=e-seg*(1.+floor(h1(s+g*7.)*2.)+g*2.)+w*.2, sd=i==0?1.:-1.; vec2 q=vec2(p.x*sd-w*.95,(uEx.y>.5?-y:y)*-1.); q=rot(-.55)*q; float l=w*.95; float lf=max(abs(q.y)-w*.17*sin(clamp(q.x/l,0.,1.)*3.1416),max(-q.x,q.x-l)); over(vec3(.36,.60,.24)*(.8+.4*step(0.,q.y)),E(lf)); } }
void bird(vec2 p){
  vec3 k=uCol.rgb; p=rot(uEx.x)*p; float t=uEx.y;
  over(k*.62,E(tri(p,vec2(-.75,.10),vec2(-1.55,.42),vec2(-1.35,-.12)))); // kuyruk
  over(vec3(.98,.62,.20),E(tri(p,vec2(.72,.26),vec2(.72,-.10),vec2(1.38,.02))));
  float b=length((p-vec2(0.,0.))/vec2(1.,.84))-1.; b*=.84; over(mix(k,k*1.35,smoothstep(-.4,.8,p.y)),E(b));
  over(vec3(1.,.95,.84),E(max(b+.05,length((p-vec2(.28,-.52))/vec2(.86,.55))-1.)));
  over(vec3(.98,.50,.42),.75*smoothstep(.20,.10,length(p-vec2(.46,-.12))));
  float e=length(p-vec2(.48,.28)); over(vec3(1.),E(e-.24)); over(vec3(.07,.09,.16),E(length(p-vec2(.54,.28))-.14)); over(vec3(1.),E(length(p-vec2(.59,.34))-.05));
  for(int i=0;i<3;i++){ float g=float(i); vec2 q=rot(.5+g*.35)*(p-vec2(-.12,.80)); over(k*.55,E(length(q/vec2(.09,.30))*.09-.09)); } // tepelik
  float a=mix(1.05,-.85,smoothstep(0.,.35,t))+.65*smoothstep(.45,1.,t); vec2 q=rot(a)*(p-vec2(.05,.02)); float w=(length((q+vec2(.52,0.))/vec2(.62,.34))-1.)*.34; over(k*.48,E(w)); over(k*.78,E(w+.08)); }
void sprite(vec2 q){
  vec2 c=q*uCell.zw; if(uEx.x<0.) c.x=uCell.z-c.x; c=fract(c); vec2 a=(uCell.xy+vec2(clamp(c.x,.001,.999),clamp(1.-c.y,.001,.999)))*16.; vec4 v=texelFetch(uTex,ivec2(a),0); o=v*uCol.a; }
void main(){
  vec2 q=(gl_FragCoord.xy-uV.xy)/uV.zw; if(uFlip>.5) q.y=1.-q.y;
  if(uKind==20){ o=texture(uTex,vec2(q.x,1.-q.y))*uCol.a; return; }
  if(uKind==15){ sprite(q); return; }
  vec2 n=q*2.-1., p=n*uBox.xy+vec2(0.,uBox.z); float l=length(p), t=uEx.w, s=uEx.z; vec3 k=uCol.rgb;
  if(uKind<2) car(p,uKind==0); else if(uKind==2) truck(p); else if(uKind==3) ship(p); else if(uKind==4) rock(p);
  else if(uKind==5){ float d=length(vec2(p.x,max(abs(p.y)-1.,0.))); over(vec3(1.),E(d-.16)); glow(k*exp(-d*3.6)*.9); }
  else if(uKind==6){ float e=uEx.y, r=.15+.95*sqrt(e), f=1.-e; glow(k*exp(-pow((l-r)/(.05+.10*e),2.))*f*1.1); glow(mix(vec3(1.,.95,.85),k,e)*exp(-l*l*(5.+e*8.))*f*f*1.8);
    for(int i=0;i<9;i++){ float a=float(i)*.698+h1(float(i))*.5; vec2 c=vec2(cos(a),sin(a))*r*(.55+.65*h1(float(i)+3.)); glow(k*exp(-dot(p-c,p-c)*260.)*f*1.6); } }
  else if(uKind==7){ vec2 w=rot(uEx.x)*p; float b=max(-w.x,0.), tr=exp(-pow(w.y/(.55*exp(-b*.55)),2.))*exp(-b*.95/max(uEx.y,.05))*step(w.x,0.)*uEx.y; glow(k*tr*.75);
    over(mix(vec3(1.),k,smoothstep(.2,.8,l)),E(l-.72)); glow(k*exp(-max(l-.7,0.)*2.4)*.75*(1.+.12*sin(t*5.))); }
  else if(uKind==8){ float pu=1.+.12*sin(t*3.+s*3.); vec2 a=abs(rot(.785*sin(t*.4+s))*p); glow(k*exp(-min(a.x,a.y)*16.)*exp(-l*1.7)*.9); over(mix(vec3(1.,1.,.95),k,smoothstep(0.,.6,l)),E(l-.50*pu)); glow(k*exp(-max(l-.5,0.)*2.5)*.6*pu); }
  else if(uKind==10) plane(p); else if(uKind==11) storm(p); else if(uKind==12) star(p);
  else if(uKind==13){ bamboo(p); o=C*uCol.a; return; } else if(uKind==14) bird(p);
  else if(uKind==16){ over(mix(vec3(1.),k,smoothstep(.0,.9,l)),E(l-.9)); glow(k*exp(-max(l-.8,0.)*2.6)*.7); }
  else if(uKind==17){ vec2 w=rot(uEx.x)*p; float h=clamp(w.x/uEx.y,0.,1.), r=s*(1.15-.4*h), d=length(w-vec2(h*uEx.y,0.))-r; over(vec3(0.),.35*smoothstep(.22,-.05,length(rot(uEx.x)*(p-vec2(.08,-.12))-vec2(h*uEx.y,0.))-r)); over(vec3(1.,.97,.9),E(d)); over(k*(.82+.3*smoothstep(-.2,.2,p.y)),E(d+.055)); if(uEx.y>1.) over(vec3(.98),E(length(p)-.08)); }
  else if(uKind==18){ over(vec3(0.),.40*smoothstep(1.35,.6,length(p-vec2(.25,-.4)))); vec2 n2=p; over(mix(k*.34,k,smoothstep(-1.,.7,n2.y-n2.x*.5)),E(l-1.)); over(vec3(1.),smoothstep(.36,.08,length(p-vec2(-.34,.40)))); over(vec3(.45,.62,.80),.5*smoothstep(.10,.0,abs(l-.80))*step(p.y,-.1)); }
  else { float a=atan(p.y,p.x), r=.62+.32*abs(fract(a*1.2732+t*.35)-.5)+.04*sin(t*9.+s); over(vec3(.10,.0,.02),E(l-r)); glow(k*(exp(-abs(l-r)*11.)*1.1+exp(-max(l-r,0.)*2.2)*.42)); over(vec3(1.,.75,.70),E(l-.13-.03*sin(t*7.+s))); }
  o=C*smoothstep(0.,.14,min(1.-abs(n.x),1.-abs(n.y)))*uCol.a; }";
    }
}
