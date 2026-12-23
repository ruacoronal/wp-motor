using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;

namespace WpMotor
{
    /// <summary>Kuş, tilki, köstebek ve tilt oyunlarının kuralları; hepsi penceresiz yürür.</summary>
    static partial class Testler
    {
        static void PikselResimleriTamTest() { True(Pixels.Whole(), "16x16 olmayan ya da rengi bilinmeyen resim"); }

        static void KusBosluklariYetisirTest()
        {
            for (int seed = 1; seed <= 20; seed++)
            {
                Game g;
                Autoplay("kus", seed, 120, out g);
                var k = (Flap)g;
                for (int i = 1; i < k.Poles.Count; i++)
                    True(Math.Abs(k.Poles[i].Mid - k.Poles[i - 1].Mid) <= .201f, "boşluk çok uzağa kaydı, tohum " + seed);
                foreach (Flap.Pole p in k.Poles) True(p.Mid + p.Gap / 2 < .47f && p.Mid - p.Gap / 2 > -.40f, "boşluk ekran dışında");
            }
        }

        static void KusBasisiKacmazTest()
        {
            var k = new Flap(1);
            k.Step(1 / 60.0);
            k.Click(0, 0, false); // iki kare arasında basılıp bırakıldı
            k.Step(1 / 60.0);
            True(k.Vy > .4f, "çırpış kaçtı");
        }

        static void TilkiYoluGecilirTest()
        {
            for (int seed = 1; seed <= 30; seed++)
            {
                var t = new Runner(seed);
                Game g = t;
                for (int k = 0; k < 60 * 60 && !g.Over; k++)
                {
                    Ornek.Pilot(g);
                    g.Step(1 / 60.0);
                }
                for (int c = 1, gap = 0; c < t.Ground.Count; c++)
                {
                    bool plank = t.Crates.Any(delegate(KeyValuePair<int, int> q) { return q.Key / 64 == c && q.Value == Runner.Ledge; });
                    gap = t.Ground[c] == 0 && !plank ? gap + 1 : 0;
                    True(gap <= 4, "atlanamayacak çukur, tohum " + seed);
                    if (t.Ground[c] > 0 && t.Ground[c - 1] > 0) True(t.Ground[c] - t.Ground[c - 1] <= 2, "çıkılamayacak basamak");
                }
            }
        }

        static void KostebekIlkKaziBosTest()
        {
            for (int seed = 1; seed <= 40; seed++)
            {
                var m = new Moles(seed);
                int at = seed % m.Open.Length;
                m.Do(at, false);
                Same(3, m.Carrots, "ilk kazıda köstebek");
                Same(0, m.Near(at), "ilk kazının çevresi");
                Same(m.Count, m.Mole.Count(delegate(bool b) { return b; }), "köstebek sayısı");
                int shut = Array.FindIndex(m.Mole, delegate(bool b) { return b; });
                m.Do(shut, true);
                m.Do(shut, false);
                Same(3, m.Carrots, "işaretli yer kazılmaz");
                m.Do(shut, true);
                m.Do(shut, false);
                Same(2, m.Carrots, "köstebek havuç götürür");
            }
        }

        static void KostebekTiklamaTest()
        {
            var m = new Moles(4);
            RectangleF r = m.Back;
            True(m.Wants(0, r.Y - r.Height / 2), "ortası oyunun");
            True(!m.Wants(r.X - .05f, 0) && !m.Wants(0, r.Y + .02f), "tahtanın dışı masaüstünün");
            m.Click(0, r.Y - r.Height / 2, true);
            m.Step(1 / 60.0);
            Same(1, m.Mark.Count(delegate(bool b) { return b; }), "sağ tık işaretler");
            m.Click(0, r.Y - r.Height / 2, true);
            m.Click(0, r.Y - r.Height / 2, false);
            m.Step(1 / 60.0);
            True(m.Open.Any(delegate(bool b) { return b; }), "sol tık kazar");
        }

        /// <summary>Top hızlı giderken duvardan ya da koldan geçip masanın dışına çıkmamalı.</summary>
        static void TiltTopuMasadaKalirTest()
        {
            for (int seed = 1; seed <= 25; seed++)
            {
                var p = new Pinball(seed);
                for (int k = 0; k < 60 * 180 && !p.Over; k++)
                {
                    Ornek.Pilot(p);
                    if (k % 7 == seed % 7) p.Left = p.Right = true; // rastgele kol darbeleri
                    p.Step(1 / 60.0);
                    True(p.X > -.05f && p.X < Pinball.W + .05f && p.Y < Pinball.H + .05f, "top masadan çıktı, tohum " + seed + " (" + p.X + ", " + p.Y + ")");
                    True(!float.IsNaN(p.X + p.Y + p.Vx + p.Vy), "geçersiz konum");
                }
            }
        }

        /// <summary>Kancadan gelen olay oyuna ulaşmalı; tahtanın dışındaki sağ tık masaüstünde kalmalı.</summary>
        static void TahtaTiklamasiOyunaGiderTest()
        {
            Fresh(delegate
            {
                Directory.CreateDirectory(Engine.BuiltinDir);
                File.Copy(Path.Combine(root, "sahneler", "yayla.glsl"), Path.Combine(Engine.BuiltinDir, "yayla.glsl"));
                var set = new Settings().Normalize();
                set.Widgets.Clear();
                set.SameOnAll = false;
                set.SetScene("e", "yayla");
                var eng = new Engine(set);
                var m = new MonitorInfo { Id = "e", Dev = "e", Label = "", Hz = 60, Bottom = 1040, R = new RECT { R = 1920, B = 1080 } };
                BindingFlags any = BindingFlags.Instance | BindingFlags.NonPublic;
                eng.GameClick("oyna:olmayan", m);
                True(!eng.GameOpen, "bilinmeyen oyun açıldı");
                eng.GameClick("oyna:kostebek", m);
                True(eng.GameOpen, "oyun açılmadı");
                object buttons = typeof(Engine).GetField("gameButtons", any).GetValue(eng), play = typeof(Engine).GetField("play", any).GetValue(eng);
                Type list = buttons.GetType().GetGenericArguments()[1];
                buttons.GetType().GetProperty("Item").SetValue(buttons, Activator.CreateInstance(list), new object[] { "e" });
                var g = (Moles)play.GetType().GetField("G").GetValue(play);
                Same(Engine.Board, eng.GameHit(m, 960, 540), "tahtanın ortası");
                Same(null, eng.GameHit(m, 40, 540), "tahtanın dışı");
                var input = new DesktopInput(eng, set) { IsDesktop = delegate { return true; } };
                typeof(DesktopInput).GetField("mon", any).SetValue(input, m);
                typeof(DesktopInput).GetField("game", any).SetValue(input, Engine.Board);
                Func<int, int, bool> send = delegate(int msg, int x)
                {
                    return (bool)typeof(DesktopInput).GetMethod("Handle", any).Invoke(input, new object[] { msg, new POINT { X = x, Y = 540 } });
                };
                True(send(0x204, 960) && send(0x205, 960), "tahtada sağ tık masaüstü menüsünü açıyor");
                g.Step(1 / 60.0);
                Same(1, g.Mark.Count(delegate(bool b) { return b; }), "sağ tık ulaşmadı");
                True(!send(0x204, 40), "tahtanın dışındaki sağ tık yutuldu");
                send(0x204, 960);
                send(0x205, 960);
                True(!send(0x201, 960) && !send(0x202, 960), "sol tık yutulursa masaüstü öne gelmez");
                g.Step(1 / 60.0);
                True(g.Open.Any(delegate(bool b) { return b; }), "sol tık ulaşmadı");
                eng.GameKey('P', true);
                Same(null, eng.GameHit(m, 960, 540), "duraklatılmış oyun tıklama almaz");
                eng.GameKey(0x1B, true);
                True(!eng.GameOpen, "Esc kapatmadı");
            });
        }

        static void OyunDugmeleriTest()
        {
            SceneDef d = Scenes().First(delegate(SceneDef q) { return q.Id == "yayla"; });
            Same("kostebek tilt", string.Join(" ", d.Games));
            foreach (string id in Game.Ids)
            {
                Game g = Game.New(id, 1);
                Same(id, g.Id);
                True(g.Hint.Length > 10 && g.Side.Length > 0 && Game.Title(id).Length > 0, id + " yazıları");
                True(Scenes().Any(delegate(SceneDef q) { return q.Games.Contains(id); }), id + " hiçbir sahnede yok");
                Same(g.BackKey != null, g.Back.Width > 0, id + " tahtası");
            }
        }
    }
}
