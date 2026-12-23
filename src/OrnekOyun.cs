using System;
using System.Collections.Generic;

namespace WpMotor
{
    /// <summary>Kuş, tilki, köstebek ve tilt oyunlarını kendi kendine oynayan deneme oyuncusu.</summary>
    static partial class Ornek
    {
        static void PilotNew(Game game)
        {
            var k = game as Flap;
            var t = game as Runner;
            var m = game as Moles;
            if (k != null) Fly(k);
            else if (t != null) Run(t);
            else if (m != null) Dig(m);
            else Tilt((Pinball)game);
        }

        /// <summary>Saniyede n kez true döner.</summary>
        static bool Beat(Game g, float n) { return (int)(g.Age * n) != (int)((g.Age - 1 / 60f) * n); }

        static void Fly(Flap k)
        {
            float to = 0, near = 9;
            foreach (Flap.Pole p in k.Poles)
                if (p.X > k.X - Flap.Width / 2 - Flap.Radius && p.X < near)
                {
                    near = p.X;
                    to = p.Mid;
                }
            if (k.Y < to - .045f && k.Vy < 0) k.Tap();
        }

        static void Run(Runner t)
        {
            t.Right = true;
            int c = (int)Math.Floor(t.X), h = (int)Math.Floor(t.Y + .1f);
            bool jump = false;
            for (int i = 1; i <= 2; i++)
                if (t.HeightAt(c + i) > h || t.HeightAt(c + i) == 0 && !t.Solid(c + i, h - 1) && t.X - c > .35f) jump = true;
            foreach (Runner.Foe f in t.Foes)
                if (f.Dead < 0 && f.X > t.X && f.X - t.X < 2.6f && Math.Abs(f.Y - t.Y) < 1.5f) jump = true;
            if (t.Grounded)
            {
                t.Up = false;
                if (jump)
                {
                    t.Tap();
                    t.Up = true;
                }
            }
            else if (t.Vy < 0) t.Up = false;
        }

        static void Dig(Moles m)
        {
            if (!Beat(m, 3)) return;
            for (int i = 0; i < m.Open.Length; i++)
            {
                if (!m.Open[i] || m.Mole[i]) continue;
                int shut = 0, marked = 0, first = -1;
                foreach (int k in m.Around(i))
                {
                    if (m.Mark[k] || m.Open[k] && m.Mole[k]) marked++;
                    else if (!m.Open[k])
                    {
                        shut++;
                        first = k;
                    }
                }
                int near = m.Near(i);
                if (shut == 0 || near != marked && near != marked + shut) continue;
                m.Do(first, near != marked);
                return;
            }
            // Çıkarım yetmezse köstebeksiz bir yer kazar; oyuncunun ustalığı değil oyunun akışı deneniyor.
            int at = m.Rows / 2 * m.Cols + m.Cols / 2;
            for (int i = 0; i < m.Open.Length; i++)
            {
                int k = (at + i * 7) % m.Open.Length;
                if (m.Open[k] || m.Mole[k]) continue;
                if (m.Mark[k]) m.Do(k, true);
                m.Do(k, false);
                return;
            }
        }

        static void Tilt(Pinball p)
        {
            p.Fire = p.Lane && p.Y < 1.05f && p.Age % 2 < 1.2f;
            bool low = p.Y < 2.75f && p.Y > 1 && p.Vy < 2;
            p.Left = low && p.X > 2.9f && p.X < 4.7f;
            p.Right = low && p.X > 4.45f && p.X < 6.3f;
        }
    }
}
