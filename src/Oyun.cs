using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;

namespace WpMotor
{
    /// <summary>
    /// Ekrana çizilecek tek bir oyun parçası. Koordinatlar ekran yüksekliğine göredir: orta (0, 0), yukarı artı,
    /// alt kenar y = -0.5. Şekilleri EngineOyun.cs'teki shader çizer.
    /// </summary>
    struct Thing
    {
        public const int Mine = 0, Car = 1, Truck = 2, Ship = 3, Rock = 4, Shot = 5, Blast = 6, Me = 7, Good = 8, Bad = 9, Plane = 10, Storm = 11,
            Star = 12, Bamboo = 13, Bird = 14, Sprite = 15, Lamp = 16, Flipper = 17, Ball = 18;
        public int Kind;
        /// <summary>S: bir yerel birimin ekran karşılığı. A: açı. E: türe göre fren, sinyal, alev ya da patlamanın yaşı.</summary>
        public float X, Y, S, A, E, Alpha, Seed;
        /// <summary>Kutusu türden değil oyundan gelen parçaların eni ve boyu; 0 ise türün kutusu geçer.</summary>
        public float W, H;
        /// <summary>Resimli parçanın Pixels dokusundaki sırası.</summary>
        public int Cell;
        public Color Tint;
    }

    /// <summary>
    /// Duvar kağıdı üzerinde oynanan oyunların ortak tabanı. GL ve pencere bilmez; testler doğrudan yürütür.
    /// Sahne dosyasındaki "// @oyun ad" satırı oyunu sahneye bağlar.
    /// </summary>
    abstract class Game
    {
        // Tuşlar arayüz iş parçacığından yazılır, çizim iş parçacığından okunur.
        public volatile bool Left, Right, Up, Down, Fire;
        public float Aspect = 16 / 9f;
        public double Score;
        public bool Over;
        /// <summary>Başlangıçtan ve oyunun bitişinden bu yana geçen saniye.</summary>
        public float Age, OverAge;
        /// <summary>Kısa süre görünen bonus yazısı.</summary>
        public string Toast = "";
        public float ToastAge = 9;
        protected readonly Random Rnd;

        protected Game(int seed) { Rnd = new Random(seed); }

        public abstract string Id { get; }
        public abstract string Hint { get; }
        /// <summary>Puanın yanındaki ikinci göstergenin adı ve değeri.</summary>
        public abstract string Side { get; }
        public abstract string SideValue { get; }
        /// <summary>Sahne zamanının hızı; yol, oyuncunun hızıyla aksın diye.</summary>
        public virtual float Flow { get { return 1; } }
        /// <summary>Kameranın yana kayması, ekran yüksekliği cinsinden.</summary>
        public virtual float Sway { get { return 0; } }
        /// <summary>Oyun masaüstündeki tıklamaları da kullanıyor mu?</summary>
        public virtual bool Mouse { get { return false; } }
        /// <summary>Verilen noktaya tıklamak oyuna mı ait? Koordinatlar Thing ile aynıdır.</summary>
        public virtual bool Wants(float x, float y) { return Mouse; }
        /// <summary>Arayüz iş parçacığından çağrılır.</summary>
        public virtual void Click(float x, float y, bool right) { if (!right) Tap(); }
        /// <summary>Parçaların altına bir kez çizilen, BackKey değişince yenilenen tahta: sol üst köşesi, eni ve boyu.</summary>
        public virtual RectangleF Back { get { return RectangleF.Empty; } }
        public virtual string BackKey { get { return null; } }
        /// <summary>Tahtayı sol üst köşesi (0, 0) olan yüzeye çizer. k: ekran yüksekliğinin piksel karşılığı.</summary>
        public virtual void PaintBack(Graphics g, float k) { }

        // Basış sayısı: kareler arasında basılıp bırakılan tuş da kaçmasın.
        int taps, marks;
        public void Tap() { Interlocked.Increment(ref taps); }
        public void TapMark() { Interlocked.Increment(ref marks); }
        protected int Taken() { return Interlocked.Exchange(ref taps, 0); }
        protected int TakenMarks() { return Interlocked.Exchange(ref marks, 0); }
        protected abstract void Move(float dt);
        /// <summary>Uzaktan yakına sıralı parçalar.</summary>
        public abstract void Draw(List<Thing> to);

        public static readonly string[] Ids = { "surus", "goktasi", "isik", "ucak", "kus", "tilki", "kostebek", "tilt" };

        public static Game New(string id, int seed)
        {
            switch (id)
            {
                case "surus": return new Drive(seed);
                case "goktasi": return new Asteroids(seed);
                case "isik": return new Lights(seed);
                case "ucak": return new Flight(seed);
                case "kus": return new Flap(seed);
                case "tilki": return new Runner(seed);
                case "kostebek": return new Moles(seed);
                case "tilt": return new Pinball(seed);
            }
            return null;
        }

        /// <summary>Başlatma düğmesindeki yazı.</summary>
        public static string Title(string id)
        {
            switch (id)
            {
                case "surus": return L.T("Trafikte sür");
                case "goktasi": return L.T("Göktaşlarını vur");
                case "ucak": return L.T("Uçağı uçur");
                case "kus": return L.T("Kanat çırp");
                case "tilki": return L.T("Tilkiyle koş");
                case "kostebek": return L.T("Köstebekleri bul");
                case "tilt": return L.T("Tilt oyna");
            }
            return L.T("Işık topla");
        }

        /// <summary>Kare hızı ne olursa olsun aynı sonucu vermesi için küçük adımlarla ilerler.</summary>
        public void Step(double dt)
        {
            float left = (float)Math.Min(dt, .1);
            while (left > 1e-5f)
            {
                float s = Math.Min(left, 1 / 120f);
                left -= s;
                Age += s;
                ToastAge += s;
                if (Over) OverAge += s;
                Move(s);
            }
        }

        public void Release() { Left = Right = Up = Down = Fire = false; }

        protected void Say(string s)
        {
            Toast = s;
            ToastAge = 0;
        }

        protected void End()
        {
            if (Over) return;
            Over = true;
            OverAge = 0;
        }

        protected float Next(float a, float b) { return a + (b - a) * (float)Rnd.NextDouble(); }
        protected static float Clamp(float v, float a, float b) { return Math.Max(a, Math.Min(b, v)); }
        protected static float Ease(float v, float to, float dt, float speed) { return v + (to - v) * (1 - (float)Math.Exp(-dt * speed)); }
        protected int AxisX { get { return (Right ? 1 : 0) - (Left ? 1 : 0); } }
        protected int AxisY { get { return (Up ? 1 : 0) - (Down ? 1 : 0); } }
    }

    /// <summary>Trafikte sürüş: şerit değiştirerek akan trafiğin arasından geçilir, yakın geçişler bonus verir.</summary>
    sealed class Drive : Game
    {
        // Yolun perspektifi sahneler/neon.glsl ile aynıdır: z = Depth / -y, yol genişliği q = x * z * Wide.
        const float Horizon = -.075f, Depth = .34f, Wide = 1.55f, SceneSpeed = 1.15f;
        public const float Lane = .48f, Z0 = 1.26f, Far = 26, HitX = .30f, HitZ = .42f;
        const float CarW = .34f, Traffic = 3.6f;

        public class Car
        {
            public float X, Z, To, Seed;
            public bool Truck, Passed, Turning;
            public Color Tint;
        }

        static readonly Color Pink = Color.FromArgb(255, 63, 180);
        static readonly Color[] Paints =
        {
            Color.FromArgb(63, 198, 255), Color.FromArgb(255, 179, 71), Color.FromArgb(140, 255, 190), Color.FromArgb(190, 130, 255),
            Color.FromArgb(255, 110, 110), Color.FromArgb(230, 235, 255)
        };

        public readonly List<Car> Cars = new List<Car>();
        public float X = Lane / 2, V = 5;
        float slide, brake, gap = 4;
        int combo;

        public Drive(int seed) : base(seed) { }
        public override string Id { get { return "surus"; } }
        public override string Hint { get { return L.T("A ve D ile direksiyon, W gaz, S fren. Arabaların dibinden geç, bonus kap."); } }
        public override string Side { get { return L.T("Hız"); } }
        public override string SideValue { get { return Math.Round(V * 21) + L.T(" km/sa"); } }
        public override float Flow { get { return V / SceneSpeed; } }
        public override float Sway { get { return X * .10f; } }

        public static float LaneX(int i) { return (i - 1.5f) * Lane; }

        protected override void Move(float dt)
        {
            if (Over)
            {
                V = Ease(V, 0, dt, 3.2f);
                slide = Ease(slide, 0, dt, 5);
            }
            else
            {
                float cruise = Math.Min(10.5f, 5.6f + Age * .045f), to = Down ? 4.3f : Up ? cruise + 3.2f : cruise;
                V = Ease(V, to, dt, Down ? 2.6f : 1.1f);
                slide = Ease(slide, AxisX * (1.25f + V * .07f), dt, 9);
                X = Clamp(X + slide * dt, -.80f, .80f);
                Score += V * dt * 4;
            }
            brake = Ease(brake, Down || Over ? 1 : 0, dt, 12);
            float rel = V - (Over ? 0 : Traffic);
            for (int i = Cars.Count - 1; i >= 0; i--)
            {
                Car c = Cars[i];
                c.Z -= rel * dt;
                c.X = Ease(c.X, c.To, dt, 2.4f);
                if (c.Z < .55f)
                {
                    Cars.RemoveAt(i);
                    continue;
                }
                if (Over) continue;
                float dx = Math.Abs(c.X - X);
                if (Math.Abs(c.Z - Z0) < HitZ && dx < HitX)
                {
                    End();
                    continue;
                }
                if (!c.Passed && c.Z < Z0 - HitZ)
                {
                    c.Passed = true;
                    if (dx < .56f) Close();
                }
                if (!c.Turning && Age > 25 && c.Z < 12 && c.Z > 7 && Rnd.NextDouble() < dt * .10) Turn(c);
            }
            if (Over) return;
            gap -= rel * dt;
            if (gap <= 0) Spawn(rel);
        }

        /// <summary>Yakın geçiş; art arda gelenler katlanır.</summary>
        void Close()
        {
            combo = ToastAge < 2.5f ? Math.Min(combo + 1, 9) : 1;
            int n = 25 * combo;
            Score += n;
            Say(L.F("Makas +{0}", n) + (combo > 1 ? "  ×" + combo : ""));
        }

        /// <summary>Araba, çevresi boşsa yan şeride geçer; yolun bütünüyle kapanmasına yol açmaz.</summary>
        void Turn(Car c)
        {
            c.Turning = true;
            float to = c.To + (Rnd.Next(2) == 0 ? -Lane : Lane);
            if (Math.Abs(to) > 1.6f * Lane) return;
            foreach (Car o in Cars)
                if (o != c && Math.Abs(o.Z - c.Z) < 4.5f) return;
            c.To = to;
        }

        void Spawn(float rel)
        {
            int n = Age > 12 && Rnd.NextDouble() < Math.Min(.55, .2 + Age * .004) ? 2 : 1, first = Rnd.Next(4), step = 1 + Rnd.Next(2);
            for (int i = 0; i < n; i++)
            {
                float x = LaneX((first + i * step) % 4);
                Cars.Add(new Car { X = x, To = x, Z = Far + i * .8f, Truck = Rnd.Next(5) == 0, Tint = Paints[Rnd.Next(Paints.Length)],
                    Seed = Next(0, 1) });
            }
            gap = (3.6f + rel * .62f) * Next(.85f, 1.3f);
        }

        /// <summary>Yoldaki noktanın ekrandaki yeri; unit, bir yol biriminin ekran karşılığıdır.</summary>
        internal static PointF Place(float x, float z, float sway, out float unit)
        {
            unit = 1 / (z * Wide);
            return new PointF(x * unit - sway, Horizon + .0012f - Depth / z);
        }

        public override void Draw(List<Thing> to)
        {
            var l = new List<Car>(Cars);
            l.Sort(delegate(Car a, Car b) { return b.Z.CompareTo(a.Z); });
            bool drawn = false;
            foreach (Car c in l)
            {
                if (!drawn && c.Z < Z0)
                {
                    to.Add(Player());
                    drawn = true;
                }
                float u, turn = c.To - c.X;
                PointF p = Place(c.X, c.Z, Sway, out u);
                to.Add(new Thing { Kind = c.Truck ? Thing.Truck : Thing.Car, X = p.X, Y = p.Y, S = u * CarW * (c.Truck ? 1.12f : 1), Tint = c.Tint,
                    Seed = c.Seed, A = -Clamp(turn * .12f, -.05f, .05f), Alpha = Clamp((Far - c.Z) / 6, 0, 1), E = Math.Abs(turn) > .03f ? 1 : 0 });
            }
            if (!drawn) to.Add(Player());
        }

        Thing Player()
        {
            float u, shake = Over ? (float)(Math.Sin(OverAge * 70) * .010 * Math.Exp(-OverAge * 5)) : 0;
            PointF p = Place(X, Z0, Sway, out u);
            return new Thing
            {
                Kind = Thing.Mine, X = p.X + shake, Y = p.Y, S = u * CarW, Tint = Pink, Alpha = 1, E = brake,
                A = -slide * .035f + (Over ? .10f * (1 - (float)Math.Exp(-OverAge * 6)) : 0)
            };
        }

        /// <summary>Oynanmazken yolda giden araba; üstüne tıklanınca oyun başlar.</summary>
        public static Thing Idle(double time, float sway)
        {
            float u;
            PointF p = Place(Lane / 2 + .05f * (float)Math.Sin(time * .35), Z0, sway, out u);
            return new Thing { Kind = Thing.Mine, X = p.X, Y = p.Y, S = u * CarW, Tint = Pink, Alpha = 1, A = -.012f * (float)Math.Cos(time * .35) };
        }
    }

    /// <summary>Uzay gemisiyle göktaşlarından kaçılır, boşlukla ateş edilir.</summary>
    sealed class Asteroids : Game
    {
        public class Rock { public float X, Y, Vx, Vy, R, Spin, A, Seed; }

        class Bit { public float X, Y, Age, Size; }

        public readonly List<Rock> Rocks = new List<Rock>();
        readonly List<Bit> blasts = new List<Bit>();
        readonly List<PointF> shots = new List<PointF>();
        public float X, Y = -.33f;
        public int Lives = 3;
        float vx, vy, reload, safe = 1.5f, wait = .8f;

        public Asteroids(int seed) : base(seed) { }
        public override string Id { get { return "goktasi"; } }
        public override string Hint { get { return L.T("WASD ile uç, boşluk tuşunu basılı tutup ateş et."); } }
        public override string Side { get { return L.T("Can"); } }
        public override string SideValue { get { return Lives.ToString(); } }

        protected override void Move(float dt)
        {
            for (int i = blasts.Count - 1; i >= 0; i--)
                if ((blasts[i].Age += dt) > .7f) blasts.RemoveAt(i);
            float edge = Aspect / 2 - .05f;
            if (!Over) Fly(dt, edge);
            for (int i = shots.Count - 1; i >= 0; i--)
            {
                shots[i] = new PointF(shots[i].X, shots[i].Y + 1.35f * dt);
                if (shots[i].Y > .56f) shots.RemoveAt(i);
            }
            for (int i = Rocks.Count - 1; i >= 0; i--)
            {
                Rock k = Rocks[i];
                k.X += k.Vx * dt;
                k.Y += k.Vy * dt;
                k.A += k.Spin * dt;
                if (k.Y < -.65f)
                {
                    Rocks.RemoveAt(i);
                    continue;
                }
                int s = shots.FindIndex(delegate(PointF p) { return Near(p.X - k.X, p.Y - k.Y, k.R + .010f); });
                if (s >= 0)
                {
                    shots.RemoveAt(s);
                    Break(i, true);
                }
                else if (!Over && safe <= 0 && Near(X - k.X, Y - k.Y, k.R * .88f + .022f))
                {
                    Break(i, false);
                    blasts.Add(new Bit { X = X, Y = Y, Size = .11f });
                    safe = 1.8f;
                    if (--Lives <= 0) End();
                }
            }
        }

        void Fly(float dt, float edge)
        {
            safe -= dt;
            vx = Ease(vx, AxisX * .85f, dt, 7);
            vy = Ease(vy, AxisY * .62f, dt, 7);
            X = Clamp(X + vx * dt, -edge, edge);
            Y = Clamp(Y + vy * dt, -.40f, .30f);
            Score += dt * 5;
            reload -= dt;
            if (Fire && reload <= 0)
            {
                reload = .17f;
                shots.Add(new PointF(X, Y + .05f));
            }
            wait -= dt;
            if (wait > 0) return;
            Rocks.Add(new Rock { X = Next(-edge, edge), Y = .6f, Vx = Next(-.07f, .07f), Vy = -Next(.13f, .24f) * (1 + Age * .012f),
                R = Next(.026f, .072f), Spin = Next(-1.4f, 1.4f), Seed = Next(0, 50) });
            wait = Math.Max(.24f, 1 - Age * .009f) * Next(.6f, 1.4f) * 1.78f / Math.Max(.6f, Aspect);
        }

        static bool Near(float dx, float dy, float r) { return dx * dx + dy * dy < r * r; }

        /// <summary>Büyük göktaşı vurulunca ikiye bölünür.</summary>
        void Break(int i, bool shot)
        {
            Rock k = Rocks[i];
            Rocks.RemoveAt(i);
            blasts.Add(new Bit { X = k.X, Y = k.Y, Size = k.R * 1.7f });
            if (!shot) return;
            bool big = k.R > .048f;
            Score += big ? 20 : 40;
            for (int d = -1; big && d <= 1; d += 2)
                Rocks.Add(new Rock { X = k.X + d * k.R * .4f, Y = k.Y, Vx = k.Vx + d * Next(.06f, .14f), Vy = k.Vy, R = k.R * .58f, Spin = -d * 1.8f,
                    Seed = Next(0, 50) });
        }

        public override void Draw(List<Thing> to)
        {
            foreach (Rock k in Rocks)
                to.Add(new Thing { Kind = Thing.Rock, X = k.X, Y = k.Y, S = k.R, A = k.A, Alpha = 1, Seed = k.Seed,
                    Tint = Color.FromArgb(176, 160, 190) });
            foreach (PointF p in shots)
                to.Add(new Thing { Kind = Thing.Shot, X = p.X, Y = p.Y, S = .02f, Alpha = 1, Tint = Color.FromArgb(120, 225, 255) });
            if (!Over && (safe <= 0 || Age % .24f < .15f)) // vurulduktan sonra kısa süre yanıp söner ve hasar almaz
                to.Add(new Thing { Kind = Thing.Ship, X = X, Y = Y, S = .042f, A = -vx * .32f, E = .65f + vy, Alpha = 1,
                    Tint = Color.FromArgb(120, 210, 255) });
            foreach (Bit b in blasts)
                to.Add(new Thing { Kind = Thing.Blast, X = b.X, Y = b.Y, S = b.Size, E = b.Age / .7f, Alpha = 1,
                    Tint = Color.FromArgb(255, 170, 90) });
        }
    }

    /// <summary>Süre bitmeden ışıklar toplanır; kırmızı olanlar kovalar ve zaman çalar.</summary>
    sealed class Lights : Game
    {
        public class Orb
        {
            public float X, Y, Vx, Vy, Age, Seed;
            public bool Bad;
        }

        class Pop
        {
            public float X, Y, Age;
            public bool Bad;
        }

        static readonly Color Gold = Color.FromArgb(255, 214, 110), Danger = Color.FromArgb(255, 60, 70);
        public readonly List<Orb> Orbs = new List<Orb>();
        readonly List<Pop> pops = new List<Pop>();
        public float X, Y = -.1f, Time = 20;
        float vx, vy;
        int combo;

        public Lights(int seed) : base(seed) { }
        public override string Id { get { return "isik"; } }
        public override string Hint { get { return L.T("WASD ile süzül, ışıkları topla. Kırmızılardan uzak dur, zamanını çalarlar."); } }
        public override string Side { get { return L.T("Süre"); } }
        public override string SideValue { get { return Math.Ceiling(Math.Max(0, Time)) + L.T(" sn"); } }

        protected override void Move(float dt)
        {
            float edge = Aspect / 2 - .05f;
            for (int i = pops.Count - 1; i >= 0; i--)
                if ((pops[i].Age += dt) > .7f) pops.RemoveAt(i);
            if (!Over)
            {
                Time -= dt;
                if (Time <= 0) End();
                vx = Ease(vx, AxisX * .80f, dt, 4.5f);
                vy = Ease(vy, AxisY * .70f, dt, 4.5f);
                X = Clamp(X + vx * dt, -edge, edge);
                Y = Clamp(Y + vy * dt, -.40f, .34f);
                int bad = Math.Min(9, 1 + (int)(Age / 9)), good = 5;
                foreach (Orb o in Orbs)
                    if (o.Bad) bad--;
                else good--;
                if (good > 0) Add(false, edge);
                if (bad > 0) Add(true, edge);
            }
            for (int i = Orbs.Count - 1; i >= 0; i--)
            {
                Orb o = Orbs[i];
                o.Age += dt;
                float dx = X - o.X, dy = Y - o.Y, d = (float)Math.Sqrt(dx * dx + dy * dy) + 1e-4f;
                float pull = o.Bad && !Over ? .055f + Math.Min(.13f, Age * .0016f) : 0, w = o.Seed + o.Age * .8f;
                o.Vx = Ease(o.Vx, dx / d * pull + .05f * (float)Math.Cos(w), dt, 1.6f);
                o.Vy = Ease(o.Vy, dy / d * pull + .05f * (float)Math.Sin(w * 1.3f), dt, 1.6f);
                o.X = Clamp(o.X + o.Vx * dt, -edge, edge);
                o.Y = Clamp(o.Y + o.Vy * dt, -.42f, .36f);
                if (Over || o.Age < .6f || d > (o.Bad ? .042f : .055f)) continue;
                Orbs.RemoveAt(i);
                pops.Add(new Pop { X = o.X, Y = o.Y, Bad = o.Bad });
                Touch(o.Bad);
            }
        }

        void Touch(bool bad)
        {
            if (bad)
            {
                combo = 0;
                Time -= 6;
                Say(L.F("-{0} saniye", 6));
                return;
            }
            combo = ToastAge < 1.6f ? Math.Min(combo + 1, 9) : 1;
            Score += 10 * combo;
            Time = Math.Min(30, Time + Math.Max(.7f, 1.7f - Age * .008f));
            Say("+" + 10 * combo + (combo > 1 ? "  ×" + combo : ""));
        }

        /// <summary>Yeni ışık, oyuncunun dibinde belirmez.</summary>
        void Add(bool bad, float edge)
        {
            for (int k = 0; k < 20; k++)
            {
                float x = Next(-edge, edge), y = Next(-.38f, .32f), dx = x - X, dy = y - Y;
                if (dx * dx + dy * dy < (bad ? .16f : .03f)) continue;
                Orbs.Add(new Orb { X = x, Y = y, Bad = bad, Seed = Next(0, 6.28f) });
                return;
            }
        }

        public override void Draw(List<Thing> to)
        {
            foreach (Orb o in Orbs)
                to.Add(new Thing { Kind = o.Bad ? Thing.Bad : Thing.Good, X = o.X, Y = o.Y, S = o.Bad ? .030f : .024f,
                    Alpha = Math.Min(1, o.Age / .6f), Seed = o.Seed, Tint = o.Bad ? Danger : Gold });
            foreach (Pop p in pops)
                to.Add(new Thing { Kind = Thing.Blast, X = p.X, Y = p.Y, S = .07f, E = p.Age / .7f, Alpha = 1, Tint = p.Bad ? Danger : Gold });
            to.Add(new Thing { Kind = Thing.Me, X = X, Y = Y, S = .030f, A = (float)Math.Atan2(vy, vx),
                E = Math.Min(1, (float)Math.Sqrt(vx * vx + vy * vy) * 1.4f), Alpha = Over ? .35f : 1, Tint = Color.FromArgb(120, 235, 255) });
        }
    }

    /// <summary>Kâğıt uçak fırtına bulutlarının arasından uçurulur; yıldızlar art arda toplandıkça daha çok puan verir.</summary>
    sealed class Flight : Game
    {
        // sahneler/ucak.glsl en öndeki bulutları uHiz 1 iken saniyede bu kadar kaydırır (ekran yüksekliği).
        const float SceneSpeed = .42f;
        /// <summary>İki fırtına arasında her zaman kalan boşluk.</summary>
        internal const float Gap = .36f;
        const float Top = .36f, Floor = -.40f;

        public class Cloud { public float X, Y, R, Seed; }

        public class Star { public float X, Y, Seed; }

        class Pop { public float X, Y, Age; }

        static readonly Color Gold = Color.FromArgb(255, 220, 120), Paper = Color.FromArgb(255, 250, 240), Dark = Color.FromArgb(74, 60, 104);
        public readonly List<Cloud> Clouds = new List<Cloud>();
        public readonly List<Star> Stars = new List<Star>();
        readonly List<Pop> pops = new List<Pop>();
        public float X, Y = .05f, V = .5f;
        public int Got;
        float vy, dx, wait = .9f, lane;
        int combo;

        public Flight(int seed) : base(seed) { }
        public override string Id { get { return "ucak"; } }
        public override string Hint
        {
            get { return L.T("W ve S ile yüksel ve alçal, D hızlandırır. Yıldızları topla, fırtına bulutlarına çarpma."); }
        }

        public override string Side { get { return L.T("Yıldız"); } }
        public override string SideValue { get { return Got.ToString(); } }
        public override float Flow { get { return V / SceneSpeed; } }

        protected override void Move(float dt)
        {
            float edge = Aspect / 2, home = -edge * .48f;
            if (Age <= dt * 1.5f) X = home;
            for (int i = pops.Count - 1; i >= 0; i--)
            {
                pops[i].X -= V * dt;
                if ((pops[i].Age += dt) > .7f) pops.RemoveAt(i);
            }
            if (Over)
            {
                V = Ease(V, .06f, dt, 2.5f);
                vy -= .9f * dt; // düşerken süzülür
                Y = Math.Max(Y + vy * dt, -.7f);
            }
            else
            {
                float cruise = Math.Min(.98f, .50f + Age * .0062f);
                V = Ease(V, cruise * (Right ? 1.28f : Left ? .82f : 1), dt, 2);
                vy = Ease(vy, AxisY == 0 ? -.045f : AxisY * (.52f + V * .22f), dt, 6.5f); // bırakılınca kâğıt uçak yavaşça alçalır
                Y = Clamp(Y + vy * dt, Floor, Top);
                dx = Ease(dx, AxisX * edge * .12f, dt, 2);
                X = home + dx;
                Score += V * dt * 12;
            }
            for (int i = Clouds.Count - 1; i >= 0; i--)
            {
                Cloud c = Clouds[i];
                c.X -= V * dt;
                if (c.X < -edge - .3f)
                {
                    Clouds.RemoveAt(i);
                    continue;
                }
                float a = c.X - X, b = c.Y + Sink(c) - Y, r = c.R * .80f + .016f;
                if (!Over && a * a * .52f + b * b * 1.7f < r * r)
                {
                    pops.Add(new Pop { X = X, Y = Y });
                    vy = .10f;
                    End();
                }
            }
            for (int i = Stars.Count - 1; i >= 0; i--)
            {
                Star s = Stars[i];
                s.X -= V * dt;
                float a = s.X - X, b = s.Y - Y;
                bool hit = !Over && a * a + b * b < .052f * .052f;
                if (!hit && s.X > -edge - .1f) continue;
                Stars.RemoveAt(i);
                if (!hit) continue;
                pops.Add(new Pop { X = s.X, Y = s.Y });
                Got++;
                combo = ToastAge < 1.6f ? Math.Min(combo + 1, 9) : 1;
                Score += 10 * combo;
                Say("+" + 10 * combo + (combo > 1 ? "  ×" + combo : ""));
            }
            if (Over) return;
            wait -= V * dt;
            if (wait <= 0) Spawn(edge + .2f);
        }

        float Sink(Cloud c) { return .012f * (float)Math.Sin(Age * 1.3f + c.Seed); }

        /// <summary>
        /// Sıradaki engel. Geçilecek boşluğun yeri bir öncekinden en çok uçağın yetişebileceği kadar uzaklaşır; yıldızlar yolu gösterir.
        /// </summary>
        void Spawn(float x)
        {
            float step = Math.Max(.52f, .92f - Age * .005f), was = lane;
            lane = Clamp(lane + Next(-1, 1) * step * .42f, -.20f, .17f);
            float r = Next(.070f, .105f);
            int kind = Age < 4 ? 0 : Rnd.Next(3);
            if (kind != 1) Clouds.Add(new Cloud { X = x, Y = lane + Gap / 2 + r * .66f, R = r, Seed = Next(0, 50) });
            if (kind != 0)
                Clouds.Add(new Cloud { X = x + Next(-.06f, .06f), Y = lane - Gap / 2 - r * .66f, R = Next(.070f, .105f), Seed = Next(0, 50) });
            int n = Rnd.Next(3, 6);
            for (int i = 0; i < n; i++)
            {
                float k = (i + 1f) / (n + 1), e = k * k * (3 - 2 * k);
                Stars.Add(new Star { X = x - step * (1 - k), Y = was + (lane - was) * e, Seed = Next(0, 6) });
            }
            wait = step;
        }

        public override void Draw(List<Thing> to)
        {
            foreach (Star s in Stars)
                to.Add(new Thing { Kind = Thing.Star, X = s.X, Y = s.Y, S = .021f, Alpha = 1, Seed = s.Seed, Tint = Gold });
            to.Add(new Thing { Kind = Thing.Plane, X = X, Y = Y, S = .060f, A = Clamp(vy * .85f, -.75f, .55f), E = Over ? 0 : V, Alpha = 1,
                Tint = Paper });
            foreach (Cloud c in Clouds)
                to.Add(new Thing { Kind = Thing.Storm, X = c.X, Y = c.Y + Sink(c), S = c.R, Alpha = 1, Seed = c.Seed, Tint = Dark });
            foreach (Pop p in pops)
                to.Add(new Thing { Kind = Thing.Star, X = p.X, Y = p.Y, S = .021f, E = p.Age / .7f, Alpha = 1, Tint = Gold });
        }
    }
}
