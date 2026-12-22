using System;
using System.Collections.Generic;
using System.Drawing;

namespace WpMotor
{
    /// <summary>
    /// Bir pencerenin art arda gelen küçük karelerinden videonun yerini bulur. Tarayıcılar bunu dışarıya söylemez; ama sayfa
    /// dururken video sürekli değişir. Hareketli bölge, çevresindeki düz renkli boşluğa kadar genişletilir.
    /// </summary>
    public class VideoFinder
    {
        const int Warm = 12;
        int w, h, fed, odd;
        byte[] last;
        float[] heat;
        float[] lum;
        Rectangle grown;

        /// <summary>Videonun küçük karedeki yeri; bulunmadıysa boş.</summary>
        public Rectangle Found { get; private set; }

        public void Reset()
        {
            last = null;
            Found = grown = Rectangle.Empty;
            fed = odd = 0;
        }

        /// <summary>Saniyede on kez çağrılması beklenir. Piksel düzeni BGRA.</summary>
        public void Feed(byte[] px, int width, int height)
        {
            if (last == null || width != w || height != h)
            {
                Reset();
                w = width;
                h = height;
                last = new byte[w * h * 4];
                heat = new float[w * h];
                lum = new float[w * h];
                Buffer.BlockCopy(px, 0, last, 0, last.Length);
                return;
            }
            for (int i = 0, k = 0; i < heat.Length; i++, k += 4)
            {
                int d = Math.Abs(px[k] - last[k]) + Math.Abs(px[k + 1] - last[k + 1]) + Math.Abs(px[k + 2] - last[k + 2]);
                heat[i] += ((d > 7 ? 1 : 0) - heat[i]) * .12f;
                lum[i] = (px[k] + 2 * px[k + 1] + px[k + 2]) * .25f;
            }
            Buffer.BlockCopy(px, 0, last, 0, last.Length);
            if (++fed >= Warm && fed % 3 == 0) Settle(Estimate());
        }

        /// <summary>Tek tük yanlış tahmin görüntüyü zıplatmasın: büyüme hemen, küçülme ve yer değiştirme ısrar ederse kabul edilir.</summary>
        void Settle(Rectangle e)
        {
            if (e.IsEmpty) return;
            if (Found.IsEmpty)
            {
                Found = e;
                return;
            }
            Rectangle wide = Rectangle.Inflate(Found, 2, 2);
            if (wide.Contains(e))
            {
                if (Area(e) > .72 * Area(Found))
                {
                    odd = 0;
                    return;
                }
                grown = odd == 0 ? e : Rectangle.Union(grown, e);
                if (++odd < 14) return;
                e = grown;
            }
            else if (!Rectangle.Inflate(e, 2, 2).Contains(Found) && ++odd < 3) return;
            Found = e;
            odd = 0;
        }

        static double Area(Rectangle r) { return (double)r.Width * r.Height; }

        Rectangle Estimate()
        {
            Rectangle core = Largest();
            if (core.IsEmpty) return core;
            Rectangle r = core;
            for (int pass = 0; pass < 2; pass++)
            {
                int l = r.Left, t = r.Top, right = r.Right, b = r.Bottom;
                for (int x = l - 1; x >= 0; x--)
                    if (Plain(x, t, 0, 1, b - t))
                    {
                        l = x + 1;
                        break;
                    }
                for (int x = right; x < w; x++)
                    if (Plain(x, t, 0, 1, b - t))
                    {
                        right = x;
                        break;
                    }
                for (int y = t - 1; y >= 0; y--)
                    if (Plain(l, y, 1, 0, right - l))
                    {
                        t = y + 1;
                        break;
                    }
                for (int y = b; y < h; y++)
                    if (Plain(l, y, 1, 0, right - l))
                    {
                        b = y;
                        break;
                    }
                r = Rectangle.FromLTRB(l, t, right, b);
            }
            if (!Shaped(r) || Area(r) > 9 * Area(core)) r = core;
            return Shaped(r) ? r : Rectangle.Empty;
        }

        /// <summary>Yatay bir video gibi mi? Dikey reklam, ilerleme çubuğu, küçük simge elenir.</summary>
        static bool Shaped(Rectangle r)
        {
            double a = r.Width / (double)Math.Max(1, r.Height);
            return r.Width >= 20 && r.Height >= 11 && a > 1.2 && a < 2.7;
        }

        /// <summary>Satır ya da sütun, sayfanın düz zemini gibi tek renk ve durgun mu?</summary>
        bool Plain(int x, int y, int dx, int dy, int n)
        {
            float mean = 0, still = 0, dev = 0;
            for (int i = 0; i < n; i++)
            {
                int k = (y + dy * i) * w + x + dx * i;
                mean += lum[k];
                still += heat[k];
            }
            mean /= n;
            if (still / n > .06f) return false;
            for (int i = 0; i < n; i++) dev += Math.Abs(lum[(y + dy * i) * w + x + dx * i] - mean);
            return dev / n < 2.5f;
        }

        /// <summary>Hareketli hücrelerin en büyük kümesini saran dikdörtgen. Küme 4x4'lük bloklarla aranır, küçük boşluklar köprülenir.</summary>
        Rectangle Largest()
        {
            const int B = 4;
            int bw = (w + B - 1) / B, bh = (h + B - 1) / B;
            var hot = new int[bw * bh];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    if (heat[y * w + x] > .3f) hot[y / B * bw + x / B]++;
            var seen = new bool[bw * bh];
            var stack = new Stack<int>();
            Rectangle best = Rectangle.Empty;
            int most = 60;
            for (int s = 0; s < hot.Length; s++)
            {
                if (seen[s] || hot[s] < 2) continue;
                int count = 0, x0 = bw, y0 = bh, x1 = 0, y1 = 0;
                seen[s] = true;
                stack.Push(s);
                while (stack.Count > 0)
                {
                    int k = stack.Pop(), cx = k % bw, cy = k / bw;
                    count += hot[k];
                    x0 = Math.Min(x0, cx);
                    y0 = Math.Min(y0, cy);
                    x1 = Math.Max(x1, cx);
                    y1 = Math.Max(y1, cy);
                    for (int ny = Math.Max(0, cy - 2); ny <= Math.Min(bh - 1, cy + 2); ny++)
                        for (int nx = Math.Max(0, cx - 2); nx <= Math.Min(bw - 1, cx + 2); nx++)
                        {
                            int q = ny * bw + nx;
                            if (seen[q] || hot[q] < 2) continue;
                            seen[q] = true;
                            stack.Push(q);
                        }
                }
                if (count <= most) continue;
                most = count;
                best = Tight(Rectangle.FromLTRB(x0 * B, y0 * B, Math.Min(w, (x1 + 1) * B), Math.Min(h, (y1 + 1) * B)));
            }
            return best;
        }

        Rectangle Tight(Rectangle r)
        {
            int x0 = r.Right, y0 = r.Bottom, x1 = r.Left, y1 = r.Top;
            for (int y = r.Top; y < r.Bottom; y++)
                for (int x = r.Left; x < r.Right; x++)
                    if (heat[y * w + x] > .3f)
                    {
                        x0 = Math.Min(x0, x);
                        y0 = Math.Min(y0, y);
                        x1 = Math.Max(x1, x + 1);
                        y1 = Math.Max(y1, y + 1);
                    }
            return x1 > x0 && y1 > y0 ? Rectangle.FromLTRB(x0, y0, x1, y1) : Rectangle.Empty;
        }
    }
}
