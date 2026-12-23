using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace WpMotor
{
    /// <summary>
    /// Tilt (pinball). Masa 10 birim eninde, 18 birim boyundadır; (0, 0) sol alt köşedir. Sağdaki dar kanaldan atılan top üstteki
    /// yarım daireyi dolaşıp masaya iner, iki kolun arasından düşerse kaybedilir.
    /// </summary>
    sealed class Pinball : Game
    {
        public const float W = 10, H = 18, Unit = .0465f, Ball = .27f, Wall = 9.15f;
        const float Pull = 13, Arc = 13, Long = 1.62f, Thick = .20f, Rest = -.50f, Raised = .52f;
        static readonly PointF[] Pivots = { new PointF(2.62f, 2.45f), new PointF(6.53f, 2.45f) };

        struct Line
        {
            public PointF A, B;
            /// <summary>Çarpan topu bu hızla iter; 0 yalnızca seker.</summary>
            public float Kick;
        }

        static readonly Line[] Lines =
        {
            Seg(0, 0, 0, 13, 0), Seg(Wall, 0, Wall, 12.6f, 0), Seg(10, 0, 10, 13, 0), Seg(0, 4.35f, 2.62f, 2.62f, 0), Seg(Wall, 4.35f, 6.53f, 2.62f, 0),
            Seg(1.05f, 7.1f, 1.05f, 5.3f, 0), Seg(1.05f, 5.3f, 2.35f, 4.45f, 0), Seg(1.05f, 7.1f, 2.35f, 4.45f, 9),
            Seg(8.1f, 7.1f, 8.1f, 5.3f, 0), Seg(8.1f, 5.3f, 6.8f, 4.45f, 0), Seg(8.1f, 7.1f, 6.8f, 4.45f, 9)
        };

        static readonly PointF[] Bumpers = { new PointF(2.75f, 11.9f), new PointF(6.4f, 11.9f), new PointF(4.58f, 9.4f) };
        const float BumperR = .72f;
        static readonly PointF[] Stars = { new PointF(2.2f, 14.6f), new PointF(4.58f, 15.4f), new PointF(6.95f, 14.6f) };
        static readonly PointF[] Targets = { new PointF(.12f, 9.9f), new PointF(.12f, 9.0f), new PointF(.12f, 8.1f), new PointF(9.03f, 9.9f),
            new PointF(9.03f, 9.0f), new PointF(9.03f, 8.1f) };

        public float X, Y, Vx, Vy;
        public int Balls = 3, Times = 1;
        public bool Lane = true;
        readonly float[] angle = { Rest, Rest }, spin = new float[2], flash = new float[3], kick = new float[2];
        readonly bool[] star = new bool[3], target = new bool[6];
        float power, waited, slow;
        bool held;

        public Pinball(int seed) : base(seed) { Serve(); }
        public override string Id { get { return "tilt"; } }
        public override string Hint { get { return L.T("Boşluğa basılı tut, bırakınca top atılır. A sol kolu, D sağ kolu kaldırır."); } }
        public override string Side { get { return L.T("Top"); } }
        public override string SideValue { get { return Balls + (Times > 1 ? "  ×" + Times : ""); } }

        static Line Seg(float ax, float ay, float bx, float by, float k) { return new Line { A = new PointF(ax, ay), B = new PointF(bx, by), Kick = k }; }

        void Serve()
        {
            X = 9.575f;
            Y = 1;
            Vx = Vy = power = waited = 0;
            Lane = true;
            held = false;
        }

        void Points(int n) { Score += n * Times; }

        protected override void Move(float dt)
        {
            for (int i = 0; i < 3; i++) flash[i] = Math.Max(0, flash[i] - dt * 4);
            for (int i = 0; i < 2; i++)
            {
                kick[i] = Math.Max(0, kick[i] - dt * 5);
                bool up = !Over && (i == 0 ? Left : Right);
                float to = up ? Raised : Rest, was = angle[i], step = (up ? 19 : 12) * dt;
                angle[i] = was < to ? Math.Min(to, was + step) : Math.Max(to, was - step);
                spin[i] = (angle[i] - was) / dt;
            }
            if (Over) return;
            if (Lane && Y < 1.05f && Vy <= 0)
            {
                Launch(dt);
                return;
            }
            for (int k = 0; k < 4 && !Over; k++) Roll(dt / 4);
        }

        void Launch(float dt)
        {
            waited += dt;
            bool now = Fire || Down;
            if (now) power = Math.Min(1, power + dt * 1.1f);
            // Tuş bırakılınca atılır; uzun süre dokunulmazsa kendi gider, oyun yarım kalmasın.
            if (!(held && !now) && waited < 12)
            {
                held = now;
                return;
            }
            Vy = 21 + 6 * power + Next(0, .5f);
            Vx = 0;
        }

        void Roll(float dt)
        {
            Vy -= Pull * dt;
            X += Vx * dt;
            Y += Vy * dt;
            if (Lane && (X < Wall - Ball || Y < 12 && Vy < 0 && X < Wall)) Lane = false;
            // Kanaldan çıkan top geri giremez.
            if (!Lane && Y > 12.6f && Y < 14.2f) Hit(Seg(Wall, 12.6f, 9.95f, 14.2f, 0), .4f);
            foreach (Line l in Lines) Hit(l, .42f);
            Dome();
            for (int i = 0; i < 3; i++)
            {
                float dx = X - Bumpers[i].X, dy = Y - Bumpers[i].Y, d = (float)Math.Sqrt(dx * dx + dy * dy) + 1e-5f;
                if (d < BumperR + Ball)
                {
                    float nx = dx / d, ny = dy / d;
                    X = Bumpers[i].X + nx * (BumperR + Ball);
                    Y = Bumpers[i].Y + ny * (BumperR + Ball);
                    float along = Vx * nx + Vy * ny;
                    Vx += nx * (10 - along);
                    Vy += ny * (10 - along);
                    flash[i] = 1;
                    Points(100);
                }
                float sx = X - Stars[i].X, sy = Y - Stars[i].Y;
                if (star[i] || sx * sx + sy * sy > .3f) continue;
                star[i] = true;
                Points(50);
                if (!Array.TrueForAll(star, On)) continue;
                Array.Clear(star, 0, 3);
                Times = Math.Min(5, Times + 1);
                Points(500);
                Say(L.F("Çarpan ×{0}", Times));
            }
            for (int i = 0; i < Targets.Length; i++)
            {
                if (target[i] || Math.Abs(Y - Targets[i].Y) > .42f || Math.Abs(X - Targets[i].X) > Ball + .16f) continue;
                target[i] = true;
                Points(150);
                if (!Array.TrueForAll(target, On)) continue;
                Array.Clear(target, 0, target.Length);
                Points(3000);
                Say(L.F("Bütün hedefler! +{0}", 3000 * Times));
            }
            for (int i = 0; i < 2; i++) Flipper(i);
            float v = (float)Math.Sqrt(Vx * Vx + Vy * Vy);
            if (v > 27)
            {
                Vx *= 27 / v;
                Vy *= 27 / v;
            }
            // Bir köşede durup kalan topu masa hafifçe iter.
            bool cradled = Y < 4 && (Left || Right);
            slow = v < .5f && !cradled ? slow + dt : 0;
            if (slow > 1.5f)
            {
                Vx += Next(-3, 3);
                Vy += Next(3, 6);
                slow = 0;
            }
            if (Lane && Y < 1 && Vy < 0)
            {
                Serve(); // yeterince hızlı atılmadı
                return;
            }
            if (Y > -Ball * 2) return;
            if (--Balls <= 0) End();
            else
            {
                Times = 1;
                Say(L.F("{0} top kaldı", Balls));
                Serve();
            }
        }

        static bool On(bool b) { return b; }

        /// <summary>Topu yüzeyden dışarı alır ve hızını yansıtır; n yüzeyden topa bakar.</summary>
        void Bounce(float nx, float ny, float back, float sx, float sy)
        {
            float along = (Vx - sx) * nx + (Vy - sy) * ny;
            if (along >= 0) return;
            Vx -= (1 + back) * along * nx;
            Vy -= (1 + back) * along * ny;
        }

        void Hit(Line l, float back)
        {
            float ex = l.B.X - l.A.X, ey = l.B.Y - l.A.Y, t = Clamp(((X - l.A.X) * ex + (Y - l.A.Y) * ey) / (ex * ex + ey * ey), 0, 1);
            float dx = X - l.A.X - ex * t, dy = Y - l.A.Y - ey * t, d = (float)Math.Sqrt(dx * dx + dy * dy);
            if (d >= Ball || d < 1e-5f) return;
            float nx = dx / d, ny = dy / d, speed = -(Vx * nx + Vy * ny);
            X += nx * (Ball - d);
            Y += ny * (Ball - d);
            Bounce(nx, ny, back, 0, 0);
            if (l.Kick <= 0 || speed < 1.2f) return;
            Vx += nx * l.Kick;
            Vy += ny * l.Kick;
            kick[l.A.X < 5 ? 0 : 1] = 1;
            Points(20);
        }

        void Dome()
        {
            if (Y < Arc) return;
            float dx = X - 5, dy = Y - Arc, d = (float)Math.Sqrt(dx * dx + dy * dy), max = 5 - Ball;
            if (d <= max) return;
            float nx = -dx / d, ny = -dy / d;
            X = 5 - nx * max;
            Y = Arc - ny * max;
            Bounce(nx, ny, .02f, 0, 0); // tavanı izleyerek kayar
        }

        void Flipper(int i)
        {
            float a = i == 0 ? angle[0] : (float)Math.PI - angle[1], w = i == 0 ? spin[0] : -spin[1];
            float ex = (float)Math.Cos(a) * Long, ey = (float)Math.Sin(a) * Long, px = X - Pivots[i].X, py = Y - Pivots[i].Y;
            float t = Clamp((px * ex + py * ey) / (Long * Long), 0, 1), dx = px - ex * t, dy = py - ey * t, d = (float)Math.Sqrt(dx * dx + dy * dy);
            float r = Ball + Thick * (1.15f - .4f * t);
            if (d >= r || d < 1e-5f) return;
            float nx = dx / d, ny = dy / d;
            X += nx * (r - d);
            Y += ny * (r - d);
            Bounce(nx, ny, .30f, -w * ey * t, w * ex * t); // kolun o noktadaki hızı topa geçer
        }

        // ---- çizim ----
        static PointF At(float x, float y) { return new PointF((x - W / 2) * Unit, (y - H / 2) * Unit + Lift); }

        const float Lift = -.045f;
        public override RectangleF Back { get { return new RectangleF(-(W / 2 + .5f) * Unit, (H / 2 + .5f) * Unit + Lift, (W + 1) * Unit, (H + 1) * Unit); } }
        public override string BackKey { get { return "masa"; } }

        static readonly Color Gold = Color.FromArgb(255, 206, 92), Aqua = Color.FromArgb(80, 220, 255), Rose = Color.FromArgb(255, 84, 130);

        public override void PaintBack(Graphics g, float k)
        {
            g.ScaleTransform(k * Unit, k * Unit);
            using (GraphicsPath p = Outline(.38f))
                using (var b = new SolidBrush(Color.FromArgb(236, 214, 170))) g.FillPath(b, p);
            using (GraphicsPath p = Outline(.20f))
                using (var b = new SolidBrush(Color.FromArgb(28, 92, 104))) g.FillPath(b, p);
            using (GraphicsPath p = Outline(0))
                using (var b = new LinearGradientBrush(new RectangleF(0, 0, 11, 19), Color.FromArgb(24, 132, 150), Color.FromArgb(10, 40, 84), 90f))
                {
                    g.FillPath(b, p);
                    g.SetClip(p);
                }
            // Buradan sonra masa birimi, yukarı artı.
            g.TranslateTransform(.5f, H + .5f);
            g.ScaleTransform(1, -1);
            var rnd = new Random(5);
            for (int i = 0; i < 90; i++)
                using (var p = new Pen(Color.FromArgb(24 + rnd.Next(70), 200, 245, 255), .03f))
                {
                    float r = .03f + .13f * (float)Math.Pow(rnd.NextDouble(), 3); // hava kabarcıkları
                    g.DrawEllipse(p, 10 * (float)rnd.NextDouble(), 18 * (float)rnd.NextDouble(), r * 2, r * 2);
                }
            Fish(g);
            using (var p = new Pen(Color.FromArgb(46, 170, 240, 240), .09f))
                for (int i = 0; i < 5; i++) // dalgalar
                    for (int n = -1; n < 8; n++) g.DrawArc(p, n * 1.4f + i % 2 * .7f, 12.4f + i * .95f, 1.4f, .8f, 180, 180);
            foreach (PointF s in Stars) Dot(g, s, .34f, Color.FromArgb(70, 255, 206, 92), Color.FromArgb(150, 255, 206, 92));
            foreach (PointF s in Bumpers)
            {
                Dot(g, new PointF(s.X + .10f, s.Y - .14f), BumperR * 1.1f, Color.FromArgb(110, 0, 0, 10), Color.Empty);
                Dot(g, s, BumperR, Rose, Color.FromArgb(255, 236, 240));
                Dot(g, s, BumperR * .60f, Color.FromArgb(255, 245, 235), Color.FromArgb(120, 200, 60, 100));
                Dot(g, s, BumperR * .30f, Gold, Color.Empty);
            }
            foreach (PointF t in Targets)
                using (var b = new SolidBrush(Color.FromArgb(120, 90, 130, 170))) g.FillRectangle(b, t.X - .10f, t.Y - .36f, .20f, .72f);
            foreach (int side in new[] { 0, 1 })
            {
                Line a = Lines[5 + side * 3], c = Lines[6 + side * 3];
                var tri = new[] { a.A, a.B, c.B };
                using (var b = new SolidBrush(Color.FromArgb(220, 14, 84, 110))) g.FillPolygon(b, tri);
                using (var p = new Pen(Aqua, .13f) { LineJoin = LineJoin.Round }) g.DrawPolygon(p, tri);
                using (var p = new Pen(Rose, .16f) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawLine(p, a.A, c.B);
            }
            using (var p = new Pen(Color.FromArgb(225, 200, 215, 240), .15f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                g.DrawLine(p, Lines[1].A, Lines[1].B);
                g.DrawLine(p, Lines[3].A, Lines[3].B);
                g.DrawLine(p, Lines[4].A, Lines[4].B);
            }
        }

        static void Fish(Graphics g)
        {
            using (var b = new SolidBrush(Color.FromArgb(205, 255, 150, 84)))
            {
                g.FillEllipse(b, 3.35f, 6.0f, 2.3f, 1.5f);
                g.FillPolygon(b, new[] { new PointF(3.65f, 6.75f), new PointF(2.75f, 7.45f), new PointF(2.95f, 6.75f), new PointF(2.75f, 6.05f) });
                g.FillPolygon(b, new[] { new PointF(4.1f, 7.35f), new PointF(4.55f, 7.95f), new PointF(4.95f, 7.35f) });
            }
            using (var p = new Pen(Color.FromArgb(190, 255, 240, 220), .16f)) g.DrawArc(p, 4.0f, 6.15f, .8f, 1.2f, -70, 140);
            using (var b = new SolidBrush(Color.White)) g.FillEllipse(b, 5.05f, 6.75f, .34f, .34f);
            using (var b = new SolidBrush(Color.FromArgb(20, 30, 50))) g.FillEllipse(b, 5.17f, 6.83f, .17f, .17f);
        }

        static void Dot(Graphics g, PointF c, float r, Color fill, Color edge)
        {
            using (var b = new SolidBrush(fill)) g.FillEllipse(b, c.X - r, c.Y - r, 2 * r, 2 * r);
            if (edge != Color.Empty)
                using (var p = new Pen(edge, .07f)) g.DrawEllipse(p, c.X - r, c.Y - r, 2 * r, 2 * r);
        }

        static GraphicsPath Outline(float grow)
        {
            var p = new GraphicsPath();
            float l = .5f - grow, w = W + 2 * grow, top = .5f - grow;
            p.AddArc(l, top, w, w, 180, 180);
            p.AddLine(l + w, 5.5f, l + w, H + .5f + grow);
            p.AddLine(l + w, H + .5f + grow, l, H + .5f + grow);
            p.CloseFigure();
            return p;
        }

        static Thing Lamp(PointF at, Color c, float size, float alpha)
        {
            PointF p = At(at.X, at.Y);
            return new Thing { Kind = Thing.Lamp, X = p.X, Y = p.Y, S = size * Unit, Alpha = alpha, Tint = c };
        }

        public override void Draw(List<Thing> to)
        {
            for (int i = 0; i < 3; i++)
            {
                if (star[i]) to.Add(Lamp(Stars[i], Gold, .30f, 1));
                if (flash[i] > 0) to.Add(Lamp(Bumpers[i], Color.FromArgb(255, 170, 190), BumperR, flash[i]));
            }
            for (int i = 0; i < Targets.Length; i++) to.Add(Lamp(Targets[i], target[i] ? Gold : Aqua, .14f, target[i] ? 1 : .55f));
            for (int i = 0; i < 2; i++)
                if (kick[i] > 0) to.Add(Lamp(new PointF(i == 0 ? 1.7f : 7.45f, 5.8f), Rose, .35f, kick[i]));
            for (int i = 0; i < 2; i++)
            {
                PointF p = At(Pivots[i].X, Pivots[i].Y);
                to.Add(new Thing { Kind = Thing.Flipper, X = p.X, Y = p.Y, S = Unit, Alpha = 1, Tint = Gold,
                    A = i == 0 ? angle[0] : (float)Math.PI - angle[1], E = Long, Seed = Thick });
            }
            if (Lane && Y < 1.05f)
            {
                PointF p = At(9.575f, Y - Ball - .15f - power * .35f);
                to.Add(new Thing { Kind = Thing.Flipper, X = p.X - .22f * Unit, Y = p.Y, S = Unit, Alpha = 1, Tint = Rose, A = 0, E = .44f, Seed = .10f });
            }
            if (Over) return;
            PointF at = At(X, Y);
            to.Add(new Thing { Kind = Thing.Ball, X = at.X, Y = at.Y, S = Ball * Unit, Alpha = 1, Tint = Color.FromArgb(225, 232, 245) });
        }
    }
}
