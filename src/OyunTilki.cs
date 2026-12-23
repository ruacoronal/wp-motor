using System;
using System.Collections.Generic;
using System.Drawing;

namespace WpMotor
{
    /// <summary>
    /// Yandan kayan platform oyunu: tilki koşar, zıplar, palamut toplar, böceklerin üstüne basar, kasalara alttan vurur.
    /// Uzunluk birimi bir karodur; satır 0 ekranın altındadır. Yol ilerledikçe üretilir.
    /// </summary>
    sealed class Runner : Game
    {
        // sahneler/piksel.glsl en öndeki katmanı uHiz 1 iken saniyede bu kadar kaydırır (ekran yüksekliği).
        const float SceneSpeed = .12f;
        public const float Tile = .062f;
        const float Pull = 48, Leap = 17.2f, Speed = 7.6f, Half = .30f, Tall = .90f;
        public const int Plain = 0, Full = 1, Used = 2, Ledge = 3, Section = 70;

        public class Foe
        {
            public float X, Y, V, Dead = -1;
            public bool Spiky;
        }

        public class Prize
        {
            public float X, Y, Pop = -1;
            public bool Heart;
        }

        public readonly List<int> Ground = new List<int>(); // sütunların yüksekliği, 0 çukur
        public readonly Dictionary<int, int> Crates = new Dictionary<int, int>(); // sütun * 64 + satır
        public readonly List<Foe> Foes = new List<Foe>();
        public readonly List<Prize> Prizes = new List<Prize>();
        readonly Dictionary<int, float> bumped = new Dictionary<int, float>();
        public float X = 5, Y = 3, Vx, Vy, Cam, Time = 90;
        public int Hearts = 3, Passed;
        public bool Grounded = true;
        float camV, safe, safeX = 5, coyote, wish = 9, stride;
        bool left;
        int combo;

        public Runner(int seed) : base(seed)
        {
            Flat(16);
            Grow(80);
        }

        public override string Id { get { return "tilki"; } }
        public override string Hint
        {
            get { return L.T("A ve D ile koş, W ya da boşlukla zıpla. Böceklerin üstüne bas, kirpilere değme, kasalara alttan vur."); }
        }

        public override string Side { get { return L.T("Can / Süre"); } }
        public override string SideValue { get { return Hearts + " / " + Math.Ceiling(Math.Max(0, Time)); } }
        public override float Flow { get { return .4f + camV * Tile / SceneSpeed; } }

        // ---- yol ----
        static int Key(int c, int r) { return c * 64 + r; }

        int Last { get { return Ground[Ground.Count - 1]; } }

        void Flat(int n)
        {
            int h = Ground.Count == 0 ? 3 : Last;
            for (int i = 0; i < n; i++) Ground.Add(h);
        }

        void Nut(float c, float y, bool heart = false) { Prizes.Add(new Prize { X = c + .5f, Y = y, Heart = heart }); }

        void Grow(int until)
        {
            while (Ground.Count < until)
            {
                int at = Ground.Count, h = Last, level = at / Section, kind = Rnd.Next(6);
                if (kind == 0)
                {
                    Flat(7);
                    for (int i = 1; i < 6; i++) Nut(at + i, h + .5f);
                }
                else if (kind == 1)
                {
                    int w = 2 + Rnd.Next(level > 0 ? 3 : 2);
                    for (int i = 0; i < w; i++)
                    {
                        Ground.Add(0);
                        Nut(at + i, h + 1.6f + 1.4f * (float)Math.Sin((i + .5f) / w * Math.PI));
                    }
                    for (int i = 0; i < 4; i++) Ground.Add(h);
                }
                else if (kind == 2)
                {
                    int to = h >= 5 ? h - 2 : h + 1 + Rnd.Next(2), n = 6 + Rnd.Next(4);
                    for (int i = 0; i < n; i++) Ground.Add(to);
                    if (Rnd.Next(2) == 0) Enemy(at + n - 2, to, level);
                    else
                        for (int i = 2; i < 5; i++) Nut(at + i, to + .5f);
                }
                else if (kind == 3)
                {
                    int n = 2 + Rnd.Next(3);
                    Flat(n + 5);
                    for (int i = 0; i < n; i++) Crates[Key(at + 2 + i, h + 3)] = Rnd.Next(5) < 3 ? Full : Plain;
                    if (level > 0 || Rnd.Next(2) == 0) Enemy(at + n + 3, h, level);
                }
                else if (kind == 4)
                {
                    Flat(9);
                    Enemy(at + 5, h, level);
                    if (Rnd.Next(3) < level) Enemy(at + 8, h, level);
                }
                else
                {
                    // Geniş çukurun ortasında kalas: iki kısa sıçrayış.
                    for (int i = 0; i < 7; i++) Ground.Add(0);
                    for (int i = 0; i < 2 + Rnd.Next(2); i++)
                    {
                        Crates[Key(at + 2 + i, h)] = Ledge;
                        Nut(at + 2 + i, h + 1.5f);
                    }
                    for (int i = 0; i < 4; i++) Ground.Add(h);
                }
                if (Ground.Count / Section > at / Section) Flat(5); // fenerin önü düz
                Flat(2);
            }
        }

        void Enemy(int c, int h, int level)
        {
            Foes.Add(new Foe { X = c + .5f, Y = h, V = -(1.2f + .15f * Math.Min(6, level)), Spiky = level > 0 && Rnd.Next(3) == 0 });
        }

        public int HeightAt(int c) { return c < 0 ? 64 : c < Ground.Count ? Ground[c] : 0; }

        public bool Solid(int c, int r) { return r >= 0 && r < HeightAt(c) || Crates.ContainsKey(Key(c, r)); }

        static int Fl(float v) { return (int)Math.Floor(v); }

        // ---- hareket ----
        protected override void Move(float dt)
        {
            int taps = Taken();
            foreach (Foe f in Foes)
                if (f.Dead >= 0) f.Dead += dt;
            foreach (Prize p in Prizes)
                if (p.Pop >= 0) p.Pop += dt;
            foreach (int k in new List<int>(bumped.Keys))
                if ((bumped[k] += dt) > .2f) bumped.Remove(k);
            Foes.RemoveAll(delegate(Foe f) { return f.Dead > .5f || f.X < Cam - 3 || f.Y < -2; });
            Prizes.RemoveAll(delegate(Prize p) { return p.Pop > .5f || p.X < Cam - 3; });
            if (Over)
            {
                camV = Ease(camV, 0, dt, 5);
                Vy -= Pull * .7f * dt;
                Y = Math.Max(-9, Y + Vy * dt);
                return;
            }
            Time -= dt;
            safe -= dt;
            if (Time <= 0)
            {
                Lose();
                return;
            }
            wish = taps > 0 ? 0 : wish + dt;
            coyote = Grounded ? 0 : coyote + dt;
            if (AxisX != 0) left = AxisX < 0;
            Vx = Ease(Vx, AxisX * Speed, dt, AxisX == 0 ? 11 : 7);
            if (wish < .12f && coyote < .08f)
            {
                Vy = Leap;
                wish = coyote = 9;
                Grounded = false;
            }
            Vy = Math.Max(-22, Vy - Pull * (Vy > 0 && !Up && !Fire ? 2.4f : 1) * dt); // tuş erken bırakılırsa kısa sıçrar
            Sideways(dt);
            Vertical(dt);
            stride += Math.Abs(Vx) * dt;
            if (Y < -1.5f)
            {
                Hurt();
                if (Over) return;
                X = safeX;
                Y = HeightAt(Fl(X)) + 2.5f;
                Vx = Vy = 0;
            }
            float cam = Math.Max(Cam, X - Aspect / 2 / Tile * .84f);
            camV = Ease(camV, (cam - Cam) / dt, dt, 8);
            Cam = cam;
            Grow(Fl(Cam) + 70);
            Meet(dt);
            int at = Fl(X) / Section;
            if (at > Passed)
            {
                Passed = at;
                Time = Math.Min(120, Time + 30);
                Score += 100;
                Say(L.F("{0}. bölüm  +30 sn", at + 1));
            }
        }

        void Sideways(float dt)
        {
            float to = Math.Max(Cam + .6f, X + Vx * dt);
            int side = to > X ? 1 : -1, c = Fl(to + side * Half);
            for (int r = Fl(Y + .06f); r <= Fl(Y + Tall - .05f); r++)
                if (Solid(c, r))
                {
                    to = side > 0 ? c - Half - .001f : c + 1 + Half + .001f;
                    Vx = 0;
                    break;
                }
            X = Math.Max(Cam + .6f, to);
        }

        void Vertical(float dt)
        {
            float to = Y + Vy * dt;
            int a = Fl(X - Half + .04f), b = Fl(X + Half - .04f);
            Grounded = false;
            if (Vy <= 0)
            {
                int r = Fl(to);
                if ((Solid(a, r) || Solid(b, r)) && Y >= r + 1 - .02f)
                {
                    to = r + 1;
                    Vy = 0;
                    Grounded = true;
                    combo = 0;
                    if (a == b && r < HeightAt(a) && HeightAt(a + 1) > 0 && HeightAt(a - 1) > 0) safeX = X;
                }
            }
            else
            {
                int r = Fl(to + Tall);
                if (Solid(a, r) || Solid(b, r))
                {
                    to = r - Tall - .001f;
                    Vy = -1;
                    int c = Fl(X);
                    Bump(Solid(c, r) ? c : Solid(a, r) ? a : b, r);
                }
            }
            Y = to;
        }

        void Bump(int c, int r)
        {
            int k = Key(c, r), v;
            if (!Crates.TryGetValue(k, out v) || v == Ledge) return;
            bumped[k] = 0;
            foreach (Foe f in Foes)
                if (f.Dead < 0 && Fl(f.X) == c && Fl(f.Y + .1f) == r + 1) f.Dead = 0; // kasanın üstündeki böcek
            if (v != Full) return;
            Crates[k] = Used;
            if (Hearts < 3 && Rnd.Next(4) == 0)
            {
                Nut(c, r + 1.5f, true);
                return;
            }
            Prizes.Add(new Prize { X = c + .5f, Y = r + 1.5f, Pop = 0 });
            Score += 20;
        }

        void Meet(float dt)
        {
            foreach (Prize p in Prizes)
            {
                if (p.Pop >= 0 || Math.Abs(p.X - X) > .72f || Math.Abs(p.Y - Y - .5f) > .85f) continue;
                p.Pop = 0;
                if (p.Heart)
                {
                    Hearts = Math.Min(3, Hearts + 1);
                    Say(L.T("+1 can"));
                }
                else Score += 10;
            }
            foreach (Foe f in Foes)
            {
                if (f.Dead >= 0 || f.X > Cam + Aspect / Tile + 2) continue;
                float to = f.X + f.V * dt;
                int ahead = Fl(to + Math.Sign(f.V) * .4f), r = Fl(f.Y + .1f);
                if (Solid(ahead, r) || !Solid(ahead, r - 1)) f.V = -f.V;
                else f.X = to;
                if (Math.Abs(f.X - X) > .68f || Y > f.Y + .75f || Y + Tall < f.Y) continue;
                if (!f.Spiky && Vy < 0 && Y > f.Y + .25f)
                {
                    f.Dead = 0;
                    Vy = Up || Fire ? Leap * .95f : Leap * .62f;
                    combo++;
                    Score += 20 * combo;
                    Say("+" + 20 * combo + (combo > 1 ? "  ×" + combo : ""));
                }
                else if (safe <= 0)
                {
                    Vy = 9;
                    Vx = -Math.Sign(f.X - X + .001f) * 6;
                    Hurt();
                    if (Over) return;
                }
            }
        }

        void Hurt()
        {
            safe = 2;
            if (--Hearts <= 0) Lose();
        }

        void Lose()
        {
            Vy = 13;
            End();
        }

        // ---- çizim ----
        float Sx(float x) { return (x - Cam) * Tile - Aspect / 2; }

        static float Sy(float y) { return y * Tile - .5f; }

        Thing Sprite(int cell, float x, float y, float size = 1)
        {
            return new Thing { Kind = Thing.Sprite, Cell = cell, X = Sx(x), Y = Sy(y), W = size * Tile, H = size * Tile, Alpha = 1, S = Tile };
        }

        public override void Draw(List<Thing> to)
        {
            int first = Math.Max(0, Fl(Cam)), end = Math.Min(Ground.Count, Fl(Cam + Aspect / Tile) + 2);
            for (int c = first; c < end;)
            {
                int n = c, h = Ground[c];
                while (n < end && Ground[n] == h) n++;
                if (h > 0)
                {
                    Thing top = Sprite(Pixels.Grass, (c + n) / 2f, h - .5f), dirt = Sprite(Pixels.Dirt, (c + n) / 2f, (h - 1) / 2f);
                    top.W = dirt.W = (n - c) * Tile;
                    dirt.H = (h - 1) * Tile;
                    to.Add(dirt);
                    to.Add(top);
                }
                c = n;
            }
            for (int f = Math.Max(1, first / Section); f * Section < end; f++)
            {
                Thing pole = Sprite(Pixels.Pole, f * Section + .5f, HeightAt(f * Section) + 1.5f);
                pole.H = 3 * Tile;
                to.Add(pole);
                to.Add(Sprite(Age % .6f < .3f ? Pixels.Lantern : Pixels.Lantern + 1, f * Section + 1.06f, HeightAt(f * Section) + 2.5f));
            }
            foreach (KeyValuePair<int, int> k in Crates)
            {
                int c = k.Key / 64, r = k.Key % 64;
                if (c < first - 1 || c > end) continue;
                float up;
                bumped.TryGetValue(k.Key, out up);
                to.Add(Sprite(Pixels.Crate + k.Value, c + .5f, r + .5f + (up > 0 ? .3f * (float)Math.Sin(up / .2f * Math.PI) : 0)));
            }
            foreach (Prize p in Prizes)
            {
                Thing t = Sprite(p.Heart ? Pixels.Heart : Pixels.Nut, p.X, p.Y + (p.Pop >= 0 ? p.Pop * 3 : .07f * (float)Math.Sin(Age * 4 + p.X)), .8f);
                t.Alpha = p.Pop >= 0 ? 1 - p.Pop * 2 : 1;
                to.Add(t);
            }
            foreach (Foe f in Foes)
            {
                Thing t = Sprite((f.Spiky ? Pixels.Hog : Pixels.Bug) + (Age % .3f < .15f ? 0 : 1), f.X, f.Y + .5f);
                t.A = f.V > 0 ? 1 : -1;
                if (f.Dead >= 0)
                {
                    t.H *= .35f; // ezildi
                    t.Y = Sy(f.Y + .18f);
                    t.Alpha = 1 - f.Dead * 2;
                }
                to.Add(t);
            }
            if (!Over && safe > 0 && Age % .2f < .08f) return;
            Thing me = Sprite(!Grounded ? Pixels.Fox + 3 : Math.Abs(Vx) < .6f ? Pixels.Fox : Pixels.Fox + 1 + (int)(stride * 1.6f) % 2, X, Y + .575f, 1.15f);
            me.A = left ? -1 : 1;
            to.Add(me);
        }
    }

    /// <summary>Platform oyununun 16x16 piksel resimleri. Her harf bir renktir, nokta saydamdır; hepsi tek dokuda yan yana durur.</summary>
    static class Pixels
    {
        public const int Size = 16, Row = 8;
        public const int Fox = 0, Bug = 4, Hog = 6, Nut = 8, Heart = 9, Crate = 10, Grass = 14, Dirt = 15, Pole = 16, Lantern = 17;

        static readonly Dictionary<char, Color> Ink = new Dictionary<char, Color>
        {
            { 'k', Color.FromArgb(48, 26, 44) }, { 'o', Color.FromArgb(240, 128, 44) }, { 'r', Color.FromArgb(200, 84, 34) },
            { 'w', Color.FromArgb(255, 240, 214) }, { 'b', Color.FromArgb(96, 52, 48) }, { 'p', Color.FromArgb(126, 76, 176) },
            { 'q', Color.FromArgb(176, 124, 220) }, { 'y', Color.FromArgb(255, 212, 92) }, { 'm', Color.FromArgb(206, 146, 72) },
            { 'n', Color.FromArgb(150, 92, 50) }, { 'd', Color.FromArgb(122, 76, 58) }, { 'e', Color.FromArgb(98, 58, 50) },
            { 'g', Color.FromArgb(112, 192, 72) }, { 'h', Color.FromArgb(168, 224, 96) }, { 'j', Color.FromArgb(62, 138, 66) },
            { 's', Color.FromArgb(150, 150, 170) }, { 't', Color.FromArgb(104, 100, 128) }, { 'x', Color.FromArgb(226, 62, 86) },
            { 'z', Color.FromArgb(255, 150, 160) }
        };

        const string FoxTop =
            "..........k..k.." + ".........kokkok." + ".........koooook" + ".........kowokwk" + "..kk.....kowwwwk" + ".kook....kkwwwk." +
            ".kwook..koowwk.." + "..kwookkooowk..." + "...kooooooowok.." + "...koooooowwrk.." + "....kroooowwk..." + "....krooooowk...";

        static readonly string[] Cells =
        {
            FoxTop + "....krkkkkrk...." + "....kok..kok...." + "....kbk..kbk...." + "....kkk..kkk....",
            FoxTop + "...krkkkkkrkk..." + "..kok.....kok..." + ".kbk.......kbk.." + ".kk.........kk..",
            FoxTop + "....kkrkrkk....." + ".....kokok......" + ".....kbkbk......" + ".....kkkkk......",
            FoxTop + "..krokkkkkrok..." + ".kbk.......kbk.." + ".kk.........kk.." + "................",
            // böcek
            "................" + "................" + "................" + "................" + "...k........k..." + "....k......k...." +
            "....kkkkkkkk...." + "...kqqppppppk..." + "..kqqppkkppppk.." + "..kqpppkkppppk.." + ".kpppppppppkkpk." + ".kpppkkppppkkpk." +
            ".kpppkkpppppppk." + ".kkkkkkkkkkkkkk." + "..kk..kk..kk...." + ".kk..kk..kk.....",
            "................" + "................" + "................" + "................" + "....k......k...." + "....k......k...." +
            "....kkkkkkkk...." + "...kqqppppppk..." + "..kqqppkkppppk.." + "..kqpppkkppppk.." + ".kpppppppppkkpk." + ".kpppkkppppkkpk." +
            ".kpppkkpppppppk." + ".kkkkkkkkkkkkkk." + "...kk..kk..kk..." + "....kk..kk..kk..",
            // kirpi: sağa bakar
            "................" + "................" + "....k..k..k....." + "..k.ktkktktk...." + "..ktktstktstk..." + ".kktststststkk.." +
            ".ktststststststk" + "kktstststststmk." + ".ktsttsttsttmmk." + "kktstststsmmkmmk" + ".kttsttstmmmmmkk" + ".kktststtmmmmmk." +
            "..kttttttmmmkk.." + "..kkkkkkkkkkk..." + "...kbk...kbk...." + "...kkk...kkk....",
            "................" + "................" + "....k..k..k....." + "..k.ktkktktk...." + "..ktktstktstk..." + ".kktststststkk.." +
            ".ktststststststk" + "kktstststststmk." + ".ktsttsttsttmmk." + "kktstststsmmkmmk" + ".kttsttstmmmmmkk" + ".kktststtmmmmmk." +
            "..kttttttmmmkk.." + "..kkkkkkkkkkk..." + "....kbk.kbk....." + "....kkk.kkk.....",
            // palamut
            "................" + ".......kk......." + "......kbk......." + "....kkkkkkkk...." + "...knmnmnmnnk..." + "..knmnmnmnmnnk.." +
            "..kkkkkkkkkkkk.." + "..kyyymmmmmmnk.." + "..kyymmmmmmnnk.." + "..kyymmmmmmnnk.." + "..kymmmmmmmnnk.." + "...kmmmmmmnnk..." +
            "...kmmmmmnnnk..." + "....kmmmnnnk...." + ".....kknnkk....." + ".......kk.......",
            // kalp
            "................" + "................" + "..kkkk....kkkk.." + ".kxxxxk..kxxxxk." + "kxzzxxxkkxxxxxxk" + "kxzzxxxxxxxxxxxk" +
            "kxzxxxxxxxxxxxxk" + "kxxxxxxxxxxxxxxk" + ".kxxxxxxxxxxxxk." + "..kxxxxxxxxxxk.." + "...kxxxxxxxxk..." + "....kxxxxxxk...." +
            ".....kxxxxk....." + "......kxxk......" + ".......kk......." + "................",
            // kasa
            "kkkkkkkkkkkkkkkk" + "kmmmmmmmmmmmmmnk" + "kmnnnnnnnnnnnnnk" + "kmnmmnnnnnnmmnnk" + "kmnmmmnnnnmmmnnk" + "kmnnmmmnnmmmnnnk" +
            "kmnnnmmmmmmnnnnk" + "kmnnnnmmmmnnnnnk" + "kmnnnnmmmmnnnnnk" + "kmnnnmmmmmmnnnnk" + "kmnnmmmnnmmmnnnk" + "kmnmmmnnnnmmmnnk" +
            "kmnmmnnnnnnmmnnk" + "kmnnnnnnnnnnnnnk" + "knnnnnnnnnnnnnnk" + "kkkkkkkkkkkkkkkk",
            // dolu kasa: palamut işaretli
            "kkkkkkkkkkkkkkkk" + "knmmmmmmmmmmmmnk" + "kmmmmmmmmmmmmmnk" + "kmmkmmmkkmmmkmnk" + "kmmmmkkkkkkmmmnk" + "kmmmkbbbbbbkmmnk" +
            "kmmmkkkkkkkkmmnk" + "kmmmkooooookmmnk" + "kmmmkooooookmmnk" + "kmmmkooooorkmmnk" + "kmmmmkooorkmmmnk" + "kmmmmmkorkmmmmnk" +
            "kmmkmmmkkmmmkmnk" + "kmmmmmmmmmmmmmnk" + "kmmmmmmmmmmmmmnk" + "kkkkkkkkkkkkkkkk",
            // boş kasa
            "kkkkkkkkkkkkkkkk" + "keeeeeeeeeeeeeek" + "keddddddddddddek" + "kedkddddddddkdek" + "keddddddddddddek" + "keddddddddddddek" +
            "keddddddddddddek" + "keddddddddddddek" + "keddddddddddddek" + "keddddddddddddek" + "keddddddddddddek" + "keddddddddddddek" +
            "kedkddddddddkdek" + "keddddddddddddek" + "keeeeeeeeeeeeeek" + "kkkkkkkkkkkkkkkk",
            // kalas
            "kkkkkkkkkkkkkkkk" + "mmmmmmmmmmmmmmmm" + "mnnmmmnnnnmmmnnm" + "nnnnnnnkknnnnnnn" + "nnmmnnnkknnmmmnn" + "nnnnnnnkknnnnnnn" +
            "eeeeeeekkeeeeeee" + "kkkkkkkkkkkkkkkk" + "..ke........ek.." + "...ke......ek..." + "....ke....ek...." + ".....kkkkkk....." +
            "................" + "................" + "................" + "................",
            // çimen
            "hhghhhghhhhghhhg" + "ghhhghhhghhhhghh" + "gggggggggggggggg" + "gjggggjggggjgggg" + "jjgggjjjggjjjggj" + "ejjgjjejjgjejjgj" +
            "eejjjeeejjjeejje" + "deejeeddejeedeed" + "ddeedddddeeddddd" + "dddddddddddddddd" + "ddddddmmdddddddd" + "ddddddmddddddedd" +
            "dedddddddddddeed" + "ddddddddddddeddd" + "dddddeeddddddddd" + "dddddddddddddddd",
            // toprak
            "dddddddddddddddd" + "ddmmdddddddddddd" + "ddmdddddddeedddd" + "ddddddddddeddddd" + "dddddddddddddddd" + "ddddeddddddddddd" +
            "dddeedddddddmmdd" + "ddddddddddddmddd" + "dddddddddddddddd" + "dddddddddddddddd" + "dmmddddddedddddd" + "dmddddddeedddddd" +
            "dddddddddddddddd" + "dddddddddddddmdd" + "ddddeedddddddddd" + "dddddddddddddddd",
            // direk
            ".......ksk......" + ".......ksk......" + ".......ksk......" + ".......ksk......" + ".......ktk......" + ".......ktk......" +
            ".......ksk......" + ".......ksk......" + ".......ksk......" + ".......ksk......" + ".......ksk......" + ".......ksk......" +
            ".......ktk......" + ".......ktk......" + ".......ksk......" + ".......ksk......",
            // fener: iki parlaklık
            "kkkkkkkkkkk....." + "nnnnnnnnnnk....." + "kkkkkkkkkkk....." + ".......kk......." + "......kkkk......" + ".....ktsstk....." +
            "....kkkkkkkk...." + "....kooooook...." + "....koyyyyok...." + "....koywwyok...." + "....koywwyok...." + "....koyyyyok...." +
            "....kooooook...." + "....kkkkkkkk...." + ".....ktttk......" + ".....kkkkk......",
            "kkkkkkkkkkk....." + "nnnnnnnnnnk....." + "kkkkkkkkkkk....." + ".......kk......." + "......kkkk......" + ".....ktsstk....." +
            "....kkkkkkkk...." + "....krrrrrrk...." + "....kroooork...." + "....krowwork...." + "....krowwork...." + "....kroooork...." +
            "....krrrrrrk...." + "....kkkkkkkk...." + ".....ktttk......" + ".....kkkkk......"
        };

        public static Bitmap Atlas()
        {
            var b = new Bitmap(Size * Row, Size * ((Cells.Length + Row - 1) / Row), System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            for (int i = 0; i < Cells.Length; i++)
                for (int k = 0; k < Size * Size; k++)
                    if (Cells[i][k] != '.') b.SetPixel(i % Row * Size + k % Size, i / Row * Size + k / Size, Ink[Cells[i][k]]);
            return b;
        }

        internal static bool Whole()
        {
            return Array.TrueForAll(Cells, delegate(string s)
            {
                foreach (char c in s)
                    if (c != '.' && !Ink.ContainsKey(c)) return false;
                return s.Length == Size * Size;
            });
        }
    }
}
