using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;

namespace WpMotor
{
    /// <summary>
    /// Widget yazılarının büyütülüp küçültülmesi. Not ve yapılacaklar satırlarını yeni boya göre dizer; yerleşimi sabit olan
    /// widget'larda her yazı, komşusuna ya da kenara değmeyecek kadar büyür. Aynı türden yazılar hep aynı boyda kalır.
    /// </summary>
    partial class Sheet
    {
        public const float MinText = .7f, MaxText = 2;

        class Label
        {
            public string S;
            public FontFamily F;
            public float Em, X, Y;
            public int A;
            public Color K;
            public RectangleF Base; // yazının 1 ölçeğinde kapladığı yer
            public string Group { get { return F.Name + "|" + Em + "|" + A; } }
            public RectangleF At(float f)
            {
                float cy = Base.Y + Base.Height / 2;
                return new RectangleF(X + (Base.X - X) * f, cy - Base.Height * f / 2, Base.Width * f, Base.Height * f);
            }
        }

        class Shape
        {
            public RectangleF R;
            public float Inner; // sıfırdan büyükse içi boş ya da dolu daire: yazının kalması gereken yarıçap
        }

        readonly List<Label> labels = new List<Label>();
        readonly List<Shape> shapes = new List<Shape>();
        float text = 1; // istenen yazı ölçeği
        bool direct; // yazı boyunu çizen kendisi ayarladı; T olduğu gibi çizer
        bool mute; // dönüştürülmüş koordinatlarda çizilen simgeler engel sayılmaz, tek kutu olarak eklenir

        public static float TextScale(WidgetCfg c, Settings s) { return Math.Max(MinText, Math.Min(MaxText, c.Text * s.WText)); }

        /// <summary>Yapılacaklar satırlarının ilk taban çizgisi, yüksekliği ve sığan satır sayısı.</summary>
        public static int TodoRows(WidgetCfg c, float k, out float top, out float height)
        {
            top = 60 + (k > 1 ? 14 * (k - 1) : 0);
            height = (c.Size == "L" ? 28 : 27) * k;
            return Math.Max(1, (int)((c.Units.Height - 20 - top) / height) + 1);
        }

        void Blocks(float x, float y, float ww, float hh, float inner = 0)
        {
            if (!mute && text > 1) shapes.Add(new Shape { R = new RectangleF(x, y, ww, hh), Inner = inner });
        }

        static bool InCircle(RectangleF r, Shape s)
        {
            float cx = s.R.X + s.R.Width / 2, cy = s.R.Y + s.R.Height / 2;
            float dx = Math.Max(Math.Abs(r.Left - cx), Math.Abs(r.Right - cx)), dy = Math.Max(Math.Abs(r.Top - cy), Math.Abs(r.Bottom - cy));
            return dx * dx + dy * dy <= s.Inner * s.Inner;
        }

        static RectangleF Grow(RectangleF r, float d) { return RectangleF.FromLTRB(r.Left - d, r.Top - d, r.Right + d, r.Bottom + d); }

        /// <summary>Yazı bu boyda kenara, bir şekle ya da başka bir yazıya değiyor mu? 1 ölçeğinde zaten değenler sayılmaz.</summary>
        bool Fits(Label l, float f, Dictionary<string, float> sizes)
        {
            RectangleF r = l.At(f), near = RectangleF.FromLTRB(r.Left - 7, r.Top - 4, r.Right + 7, r.Bottom + 4);
            var room = new RectangleF(7, 5, w - 14, h - 10);
            if (room.Contains(l.Base) && !room.Contains(r)) return false;
            foreach (Shape s in shapes)
            {
                if (s.Inner > 0 && InCircle(l.Base, s)) { if (!InCircle(r, s)) return false; }
                else if (s.Inner <= 0 && s.R.Contains(l.Base)) { if (!Grow(s.R, -3).Contains(r)) return false; }
                else if (!s.R.IntersectsWith(l.Base) && s.R.IntersectsWith(near)) return false;
            }
            foreach (Label o in labels)
                if (o != l && !o.Base.IntersectsWith(l.Base) && o.At(sizes[o.Group]).IntersectsWith(near)) return false;
            return true;
        }

        /// <summary>Biriken yazıları çizer. Büyütürken bütün gruplar birlikte küçük adımlarla büyür; sığmayan grup olduğu yerde durur.</summary>
        void Labels()
        {
            var sizes = new Dictionary<string, float>();
            foreach (Label l in labels) sizes[l.Group] = l.F == glyph ? 1 : Math.Min(1, text);
            if (text > 1)
            {
                var open = labels.Where(delegate(Label l) { return l.F != glyph; }).GroupBy(delegate(Label l) { return l.Group; }).ToList();
                for (float f = 1.04f; f <= text + .001f && open.Count > 0; f += .04f)
                    foreach (var g_ in open.ToList())
                    {
                        float old = sizes[g_.Key], em = g_.First().Em;
                        // Küçük yazı, durmuş olan daha büyük bir yazıyı geçmez; başlık hep başlık gibi kalır.
                        if (labels.Any(delegate(Label l) { return l.F != glyph && l.Em > em && l.Em * sizes[l.Group] < em * f; }))
                        {
                            open.Remove(g_);
                            continue;
                        }
                        sizes[g_.Key] = f;
                        if (g_.All(delegate(Label l) { return Fits(l, f, sizes); })) continue;
                        sizes[g_.Key] = old;
                        open.Remove(g_);
                    }
            }
            foreach (Label l in labels) Put(l, sizes[l.Group]);
            Grown = labels.Count == 0 ? 1 : labels.Where(delegate(Label l) { return l.F != glyph; }).Select(delegate(Label l)
            {
                return sizes[l.Group];
            }).DefaultIfEmpty(1).Average();
        }

        /// <summary>Yazıların ortalama büyümesi; testler ve ölçüm için.</summary>
        public float Grown = 1;

        GraphicsPath Outline(Label l)
        {
            var p = new GraphicsPath();
            p.AddString(l.S, l.F, 0, l.Em, new PointF(l.X - Width(l.S, l.F, 0, l.Em) * (l.A + 1) / 2f,
                l.Y - l.Em * l.F.GetCellAscent(0) / l.F.GetEmHeight(0)), Typo);
            return p;
        }

        void Put(Label l, float f)
        {
            using (GraphicsPath p = Outline(l))
                using (var b = new SolidBrush(l.K))
                {
                    if (f != 1)
                        using (var mx = new Matrix(f, 0, 0, f, l.X * (1 - f), (l.Base.Y + l.Base.Height / 2) * (1 - f)))
                            p.Transform(mx);
                    g.FillPath(b, p);
                }
        }

        // y taban çizgisidir; a: -1 sol, 0 orta, 1 sağ
        void T(string s, FontFamily f, float em, float x, float y, int a, Color k)
        {
            if (string.IsNullOrEmpty(s)) return;
            var l = new Label { S = s, F = f, Em = em, X = x, Y = y, A = a, K = k };
            if (direct || text == 1)
            {
                Put(l, 1);
                if (text <= 1) return;
                using (GraphicsPath p = Outline(l)) l.Base = p.GetBounds(); // öbür yazılar buna değmesin
                Blocks(l.Base.X, l.Base.Y, l.Base.Width, l.Base.Height);
                return;
            }
            using (GraphicsPath p = Outline(l)) l.Base = p.GetBounds();
            if (l.Base.Width > 0) labels.Add(l);
        }
    }
}
