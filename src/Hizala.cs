using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace WpMotor
{
    /// <summary>Widget yerleşimi: mıknatıs gibi yapışma, boş yer bulma ve otomatik hizalama. Ekran pikseliyle çalışır, arayüz bilmez.</summary>
    public static class Align
    {
        /// <summary>İki widget arasındaki boşluk (1080p birimi).</summary>
        public const float Gap = 16;
        /// <summary>Küçük widget'ın yarısı artı yarım boşluk; ızgaranın adımı.</summary>
        const float Step = 93;

        /// <summary>Kenarlara, ekranın ortasına ve öbür widget'lara yaklaşınca yapışır. gx, gy: gösterilecek kılavuz çizgileri.</summary>
        public static void Snap(IEnumerable<RectangleF> others, SizeF size, int W, int H, float reach, ref float x, ref float y, out float? gx,
            out float? gy)
        {
            float u = Widgets.Unit(W, H), gap = Gap * u;
            // Her aday: { yeni konum, kılavuz çizgisi }
            var vx = Edges(Widgets.Side * u, W - Widgets.Side * u, W / 2f, size.Width);
            var vy = Edges(Widgets.Top * u, H - Widgets.Bottom * u, H / 2f, size.Height);
            foreach (RectangleF r in others)
            {
                Around(vx, r.X, r.Right, size.Width, gap);
                Around(vy, r.Y, r.Bottom, size.Height, gap);
            }
            gx = Pull(vx, reach, ref x);
            gy = Pull(vy, reach, ref y);
        }

        static List<float[]> Edges(float lo, float hi, float mid, float len)
        {
            return new List<float[]> { new[] { lo, lo }, new[] { hi - len, hi }, new[] { mid - len / 2, mid } };
        }

        static void Around(List<float[]> v, float a, float b, float len, float gap)
        {
            v.Add(new[] { a, a });
            v.Add(new[] { b - len, b });
            v.Add(new[] { b + gap, b + gap });
            v.Add(new[] { a - gap - len, a - gap });
            v.Add(new[] { (a + b - len) / 2, (a + b) / 2 });
        }

        static float? Pull(List<float[]> v, float reach, ref float p)
        {
            float at = p;
            float[] best = v.OrderBy(delegate(float[] q) { return Math.Abs(q[0] - at); }).First();
            if (Math.Abs(best[0] - at) >= reach) return null;
            p = best[0];
            return best[1];
        }

        /// <summary>İstenen yere en yakın, hiçbir widget'a binmeyen hizalı yeri bulur. Yer yoksa false döner, konuma dokunmaz.</summary>
        public static bool Nearest(ICollection<RectangleF> others, SizeF size, int W, int H, ref float x, ref float y)
        {
            float u = Widgets.Unit(W, H), gap = Gap * u;
            List<float> xs = Slots(Widgets.Side * u, W - Widgets.Side * u - size.Width, Step * u, others.Select(delegate(RectangleF r)
            {
                return new[] { r.X, r.Right };
            }), size.Width, gap);
            List<float> ys = Slots(Widgets.Top * u, H - Widgets.Bottom * u - size.Height, Step * u, others.Select(delegate(RectangleF r)
            {
                return new[] { r.Y, r.Bottom };
            }), size.Height, gap);
            float bx = 0, by = 0;
            double best = double.MaxValue;
            foreach (float cx in xs)
                foreach (float cy in ys)
                {
                    double d = (cx - x) * (double)(cx - x) + (cy - y) * (double)(cy - y);
                    if (d >= best) continue;
                    var r = new RectangleF(cx - gap + 1, cy - gap + 1, size.Width + 2 * gap - 2, size.Height + 2 * gap - 2);
                    if (others.Any(delegate(RectangleF o) { return o.IntersectsWith(r); })) continue;
                    best = d;
                    bx = cx;
                    by = cy;
                }
            if (best == double.MaxValue) return false;
            x = bx;
            y = by;
            return true;
        }

        static List<float> Slots(float lo, float hi, float step, IEnumerable<float[]> spans, float len, float gap)
        {
            var l = new List<float> { hi, (lo + hi) / 2 };
            for (float p = lo; p <= hi + .5f; p += step) l.Add(p);
            foreach (float[] s in spans)
            {
                l.Add(s[0]);
                l.Add(s[1] - len);
                l.Add(s[1] + gap);
                l.Add(s[0] - gap - len);
            }
            return l.Where(delegate(float p) { return p >= lo - .5f && p <= hi + .5f; }).Distinct().ToList();
        }

        public static List<RectangleF> Others(IEnumerable<WidgetCfg> all, WidgetCfg c, int W, int H)
        {
            return all.Where(delegate(WidgetCfg o) { return o.Id != c.Id; }).Select(delegate(WidgetCfg o)
            {
                return Widgets.Place(o, W, H);
            }).ToList();
        }

        /// <summary>Tek bir widget'ı bulunduğu yere en yakın boş ve hizalı yere oturtur.</summary>
        public static void Settle(IEnumerable<WidgetCfg> all, WidgetCfg c, int W, int H)
        {
            RectangleF r = Widgets.Place(c, W, H);
            float x = r.X, y = r.Y;
            if (Nearest(Others(all, c, W, H), r.Size, W, H, ref x, ref y)) Widgets.MoveTo(c, x, y, W, H);
        }

        /// <summary>Bütün widget'ları sütun sütun gezer, yerlerini en az değiştirerek hizalar ve üst üste binenleri ayırır.</summary>
        public static void Tidy(List<WidgetCfg> all, int W, int H)
        {
            float col = 2 * Step * Widgets.Unit(W, H);
            var placed = new List<RectangleF>();
            var order = all.OrderBy(delegate(WidgetCfg c) { return Math.Round(Widgets.Place(c, W, H).X / col); }).ThenBy(delegate(WidgetCfg c)
            {
                return Widgets.Place(c, W, H).Y;
            }).ToList();
            foreach (WidgetCfg c in order)
            {
                RectangleF r = Widgets.Place(c, W, H);
                float x = r.X, y = r.Y;
                if (Nearest(placed, r.Size, W, H, ref x, ref y)) Widgets.MoveTo(c, x, y, W, H);
                placed.Add(Widgets.Place(c, W, H));
            }
        }
    }
}
