using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace WpMotor
{
    /// <summary>
    /// Tarlada saklanan köstebekleri bulma bulmacası: açılan karedeki sayı, çevresindeki köstebekleri söyler.
    /// Fareyle ya da yön tuşlarıyla oynanır. Köstebeğe rastlamak bir havuç götürür; tarla bitince daha büyüğü gelir.
    /// </summary>
    sealed class Moles : Game
    {
        const float Room = .62f, Lift = -.02f;
        public int Cols, Rows, Count, Level, Carrots = 3, Cx, Cy;
        public float Time;
        public bool[] Mole, Open, Mark;
        bool laid, keys;
        float won, wait;
        int version, moved;
        readonly Queue<int> clicks = new Queue<int>(); // hücre * 2 + işaret mi

        public Moles(int seed) : base(seed) { Field(); }
        public override string Id { get { return "kostebek"; } }
        public override string Hint
        {
            get { return L.T("Sol tık kazar, sağ tık işaretler. Sayılar çevredeki köstebekleri söyler. Yön tuşları, boşluk ve Enter de olur."); }
        }

        public override string Side { get { return L.T("Havuç / Süre"); } }
        public override string SideValue { get { return Carrots + " / " + Math.Ceiling(Math.Max(0, Time)); } }
        public override bool Mouse { get { return true; } }

        void Field()
        {
            Cols = Math.Min(16, 9 + Level * 2);
            Rows = Math.Min(11, 8 + Level);
            int n = Cols * Rows;
            Count = (int)(n * Math.Min(.19f, .125f + Level * .018f));
            Mole = new bool[n];
            Open = new bool[n];
            Mark = new bool[n];
            Cx = Cols / 2;
            Cy = Rows / 2;
            Time = 100 + Level * 25;
            laid = false;
            won = 0;
            version++;
        }

        /// <summary>Hücrenin sekiz komşusu.</summary>
        public IEnumerable<int> Around(int i)
        {
            int x = i % Cols, y = i / Cols;
            for (int b = Math.Max(0, y - 1); b <= Math.Min(Rows - 1, y + 1); b++)
                for (int a = Math.Max(0, x - 1); a <= Math.Min(Cols - 1, x + 1); a++)
                    if (a != x || b != y) yield return b * Cols + a;
        }

        public int Near(int i)
        {
            int n = 0;
            foreach (int k in Around(i))
                if (Mole[k]) n++;
            return n;
        }

        /// <summary>İlk kazılan yer ve çevresi hep boştur.</summary>
        void Lay(int at)
        {
            laid = true;
            var near = new HashSet<int>(Around(at)) { at };
            for (int k = 0; k < Count;)
            {
                int i = Rnd.Next(Mole.Length);
                if (Mole[i] || near.Contains(i)) continue;
                Mole[i] = true;
                k++;
            }
        }

        void Dig(int at)
        {
            if (Mark[at] || Open[at]) return;
            if (!laid) Lay(at);
            version++;
            if (Mole[at])
            {
                Open[at] = true;
                Carrots--;
                Say(L.T("Köstebek bir havuç kaptı!"));
                if (Carrots <= 0) End();
                return;
            }
            var todo = new Stack<int>();
            todo.Push(at);
            while (todo.Count > 0)
            {
                int i = todo.Pop();
                if (Open[i]) continue;
                Open[i] = true;
                Mark[i] = false;
                Score += 5;
                if (Near(i) == 0)
                    foreach (int k in Around(i))
                        if (!Open[k]) todo.Push(k);
            }
            for (int i = 0; i < Open.Length; i++)
                if (!Open[i] && !Mole[i]) return;
            int bonus = 200 * (Level + 1) + 5 * (int)Time;
            Score += bonus;
            won = .001f;
            Say(L.F("Tarla temiz! +{0}", bonus));
        }

        public void Do(int cell, bool mark)
        {
            if (Over || won > 0 || cell < 0 || cell >= Open.Length) return;
            if (!mark) Dig(cell);
            else if (!Open[cell])
            {
                Mark[cell] = !Mark[cell];
                version++;
            }
        }

        float Cell { get { return Math.Min(Room / Rows, (Aspect - .3f) / Cols); } }

        int At(float x, float y)
        {
            float c = Cell;
            int a = (int)Math.Floor(x / c + Cols / 2f), b = (int)Math.Floor((Lift - y) / c + Rows / 2f);
            return a < 0 || b < 0 || a >= Cols || b >= Rows ? -1 : b * Cols + a;
        }

        public override bool Wants(float x, float y) { return !Over && At(x, y) >= 0; }

        public override void Click(float x, float y, bool right)
        {
            int i = At(x, y);
            if (i < 0) return;
            lock (clicks) clicks.Enqueue(i * 2 + (right ? 1 : 0));
        }

        protected override void Move(float dt)
        {
            int taps = Taken(), marks = TakenMarks();
            if (Over) return;
            if (won > 0)
            {
                won += dt;
                lock (clicks) clicks.Clear();
                if (won < 1.6f) return;
                Level++;
                Carrots = Math.Min(3, Carrots + 1);
                Field();
                return;
            }
            Time -= dt;
            if (Time <= 0)
            {
                version++;
                End();
                return;
            }
            // Yön tuşu basılı tutulunca kare kare ilerler.
            int way = AxisX + AxisY * 3;
            wait = way == moved ? wait - dt : 0;
            moved = way;
            if (way != 0 && wait <= 0)
            {
                wait = .16f;
                keys = true;
                Cx = Math.Max(0, Math.Min(Cols - 1, Cx + AxisX));
                Cy = Math.Max(0, Math.Min(Rows - 1, Cy - AxisY));
                version++;
            }
            if (taps > 0) Do(Cy * Cols + Cx, false);
            if (marks > 0) Do(Cy * Cols + Cx, true);
            while (true)
            {
                int c;
                lock (clicks)
                {
                    if (clicks.Count == 0) return;
                    c = clicks.Dequeue();
                }
                if (c / 2 >= Open.Length) continue;
                Cx = c / 2 % Cols;
                Cy = c / 2 / Cols;
                keys = false;
                Do(c / 2, c % 2 == 1);
            }
        }

        // ---- çizim ----
        const float Edge = .55f; // çitin eni, hücre birimiyle
        public override RectangleF Back
        {
            get
            {
                float c = Cell;
                return new RectangleF(-(Cols / 2f + Edge) * c, (Rows / 2f + Edge) * c + Lift, (Cols + 2 * Edge) * c, (Rows + 2 * Edge) * c);
            }
        }

        public override string BackKey { get { return "tarla" + Level + "." + version; } }
        public override void Draw(List<Thing> to) { }

        static readonly Color[] Digits =
        {
            Color.Empty, Color.FromArgb(30, 104, 176), Color.FromArgb(36, 122, 62), Color.FromArgb(196, 58, 44), Color.FromArgb(108, 58, 160),
            Color.FromArgb(150, 72, 20), Color.FromArgb(0, 118, 126), Color.FromArgb(60, 40, 36), Color.FromArgb(120, 110, 100)
        };

        public override void PaintBack(Graphics g, float k)
        {
            float u = Cell * k;
            using (GraphicsPath p = Sheet.Round(0, 0, (Cols + 2 * Edge) * u, (Rows + 2 * Edge) * u, .45f * u))
                using (var b = new SolidBrush(Color.FromArgb(146, 98, 58))) g.FillPath(b, p);
            using (GraphicsPath p = Sheet.Round(.12f * u, .12f * u, (Cols + 2 * Edge - .24f) * u, (Rows + 2 * Edge - .24f) * u, .36f * u))
                using (var b = new SolidBrush(Color.FromArgb(190, 138, 86))) g.FillPath(b, p);
            using (GraphicsPath p = Sheet.Round((Edge - .12f) * u, (Edge - .12f) * u, (Cols + .24f) * u, (Rows + .24f) * u, .2f * u))
                using (var b = new SolidBrush(Color.FromArgb(104, 68, 44))) g.FillPath(b, p);
            for (int i = 0; i < Open.Length; i++)
            {
                int x = i % Cols, y = i / Cols;
                GraphicsState s = g.Save();
                g.TranslateTransform((x + Edge) * u, (y + Edge) * u);
                g.ScaleTransform(u, u);
                Patch(g, i, (x + y) % 2 == 0);
                g.Restore(s);
            }
            if (!keys || Over) return;
            using (var p = new Pen(Color.FromArgb(255, 252, 226), .09f * u)) g.DrawRectangle(p, (Cx + Edge) * u, (Cy + Edge) * u, u, u);
        }

        void Patch(Graphics g, int i, bool light)
        {
            bool show = Open[i] || Over && Mole[i];
            Color fill = show ? light ? Color.FromArgb(232, 204, 156) : Color.FromArgb(222, 190, 140)
                : light ? Color.FromArgb(136, 198, 84) : Color.FromArgb(118, 182, 72);
            using (var b = new SolidBrush(fill)) g.FillRectangle(b, 0, 0, 1.01f, 1.01f);
            if (!show)
            {
                var r = new Random(i * 31 + Level);
                using (var p = new Pen(Color.FromArgb(110, 66, 132, 46), .035f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    for (int n = 0; n < 3; n++)
                    {
                        float a = .15f + .7f * (float)r.NextDouble(), b = .30f + .6f * (float)r.NextDouble();
                        g.DrawLine(p, a, b, a - .05f, b - .13f);
                        g.DrawLine(p, a, b, a + .05f, b - .12f);
                    }
                if (Mark[i]) Flag(g);
                return;
            }
            if (Mole[i])
            {
                Head(g);
                return;
            }
            int near = Near(i);
            if (near == 0) return;
            using (var f = new Font("Segoe UI", .62f, FontStyle.Bold, GraphicsUnit.Pixel))
                using (var b = new SolidBrush(Digits[near]))
                    using (var c = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                        g.DrawString(near.ToString(), f, b, new RectangleF(-.5f, -.5f, 2, 2), c);
        }

        static void Flag(Graphics g)
        {
            using (var p = new Pen(Color.FromArgb(96, 60, 38), .07f) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawLine(p, .34f, .18f, .34f, .84f);
            using (var b = new SolidBrush(Color.FromArgb(244, 112, 44)))
                g.FillPolygon(b, new[] { new PointF(.37f, .17f), new PointF(.82f, .24f), new PointF(.64f, .36f), new PointF(.82f, .48f), new PointF(.37f, .52f) });
        }

        static void Head(Graphics g)
        {
            using (var b = new SolidBrush(Color.FromArgb(126, 84, 56))) g.FillEllipse(b, .06f, .62f, .88f, .32f);
            using (var b = new SolidBrush(Color.FromArgb(88, 72, 84))) g.FillEllipse(b, .2f, .16f, .6f, .66f);
            using (var b = new SolidBrush(Color.FromArgb(222, 190, 178))) g.FillEllipse(b, .32f, .46f, .36f, .28f);
            using (var b = new SolidBrush(Color.FromArgb(240, 112, 130))) g.FillEllipse(b, .43f, .43f, .14f, .11f);
            using (var b = new SolidBrush(Color.FromArgb(24, 18, 24)))
            {
                g.FillEllipse(b, .33f, .33f, .09f, .10f);
                g.FillEllipse(b, .58f, .33f, .09f, .10f);
            }
            using (var b = new SolidBrush(Color.White)) g.FillRectangle(b, .455f, .62f, .09f, .09f);
        }
    }
}
