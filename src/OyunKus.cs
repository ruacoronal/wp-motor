using System;
using System.Collections.Generic;
using System.Drawing;

namespace WpMotor
{
    /// <summary>Tek tuşla kanat çırpılır; bambuların arasındaki boşluklardan geçilir.</summary>
    sealed class Flap : Game
    {
        // sahneler/bambu.glsl ön zemini uHiz 1 iken saniyede bu kadar kaydırır (ekran yüksekliği).
        const float SceneSpeed = .10f;
        const float Pull = 2.05f, Beat = .60f, Floor = -.405f, Top = .47f;
        public const float Radius = .027f, Width = .088f;

        public class Pole
        {
            public float X, Mid, Gap, Seed;
            public bool Passed;
        }

        static readonly Color Body = Color.FromArgb(38, 150, 168), Stalk = Color.FromArgb(222, 172, 78);
        public readonly List<Pole> Poles = new List<Pole>();
        public float X, Y = .04f, V = .36f, Vy;
        float wait, wing, mid = .02f;
        bool flying;

        public Flap(int seed) : base(seed) { }
        public override string Id { get { return "kus"; } }
        public override string Hint { get { return L.T("Boşluk, W ya da fare tıklaması kanat çırpar. Bambulara ve yere değme."); } }
        public override string Side { get { return L.T("Süre"); } }
        public override string SideValue { get { return (int)Age + L.T(" sn"); } }
        public override bool Mouse { get { return true; } }
        public override float Flow { get { return V / SceneSpeed; } }

        protected override void Move(float dt)
        {
            float edge = Aspect / 2;
            X = -edge * .32f;
            int taps = Taken();
            wing += dt;
            if (Over)
            {
                V = Ease(V, 0, dt, 9);
                if (Y > Floor + Radius) Vy -= Pull * dt;
                else Vy = 0;
                Y = Math.Max(Floor + Radius, Y + Vy * dt);
                return;
            }
            // İlk çırpışa kadar havada asılı kalır; hiç çırpılmazsa üç saniye sonra düşmeye başlar.
            if (taps > 0 || Age > 3) flying = true;
            V = Math.Min(.58f, .36f + (float)Score * .0045f);
            if (!flying)
            {
                Y = .04f + .012f * (float)Math.Sin(Age * 5);
                return;
            }
            if (taps > 0)
            {
                Vy = Beat;
                wing = 0;
            }
            Vy = Math.Max(-1.1f, Vy - Pull * dt);
            Y = Math.Min(Top, Y + Vy * dt);
            if (Y < Floor + Radius)
            {
                End();
                return;
            }
            for (int i = Poles.Count - 1; i >= 0; i--)
            {
                Pole p = Poles[i];
                p.X -= V * dt;
                if (p.X < -edge - Width)
                {
                    Poles.RemoveAt(i);
                    continue;
                }
                if (Touches(p))
                {
                    Vy = Math.Min(Vy, .15f);
                    End();
                    return;
                }
                if (p.Passed || p.X > X) continue;
                p.Passed = true;
                Score++;
                if (Score % 10 == 0) Say(L.F("{0} bambu!", (int)Score));
            }
            wait -= V * dt;
            if (wait > 0) return;
            float gap = Math.Max(.205f, .275f - (float)Score * .0016f);
            // Boşluk bir öncekinden kuşun yetişebileceğinden fazla uzaklaşmaz.
            mid = Clamp(mid + Next(-.20f, .20f), Floor + gap / 2 + .06f, .40f - gap / 2);
            Poles.Add(new Pole { X = edge + Width, Mid = mid, Gap = gap, Seed = Next(0, 50) });
            wait = .47f;
        }

        /// <summary>Daire ile boşluğun üstündeki ve altındaki dikdörtgenler.</summary>
        bool Touches(Pole p)
        {
            float dx = Math.Max(0, Math.Abs(X - p.X) - Width / 2), r = Radius * .86f;
            if (dx >= r) return false;
            float dy = Math.Max(0, p.Gap / 2 - Math.Abs(Y - p.Mid));
            return dx * dx + dy * dy < r * r;
        }

        public override void Draw(List<Thing> to)
        {
            foreach (Pole p in Poles)
                foreach (bool up in new[] { true, false })
                {
                    float end = p.Mid + (up ? p.Gap : -p.Gap) / 2, h = up ? .56f - end : end + .56f;
                    to.Add(new Thing { Kind = Thing.Bamboo, X = p.X, Y = up ? end + h / 2 : end - h / 2, S = 1, W = Width * 1.9f, H = h, Alpha = 1,
                        E = up ? 1 : 0, Seed = p.Seed, Tint = Stalk });
                }
            to.Add(new Thing { Kind = Thing.Bird, X = X, Y = Y, S = .036f, Alpha = 1, Tint = Body, E = Over ? .9f : Math.Min(1, wing * 5.5f),
                A = flying ? Clamp(Vy * 1.15f, -1.25f, .42f) : 0 });
        }
    }
}
