using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace WpMotor
{
    /// <summary>
    /// Galerinin küçük resimleri. Açık bir bit eşlem yarım megabayttan büyüktür; bu yüzden yalnızca görünen satırlarda ve ekran
    /// haritasında durur. Görünmeyen kartın son resmi sıkıştırılıp saklanır, kaydırınca dosyası yeniden çözülmez.
    /// </summary>
    partial class Ui
    {
        readonly Dictionary<string, WriteableBitmap> bmp = new Dictionary<string, WriteableBitmap>();
        readonly Dictionary<string, Border> faces = new Dictionary<string, Border>();
        readonly HashSet<string> filled = new HashSet<string>(); // resmi gelmiş bit eşlemler
        readonly List<string> order = new List<string>(); // kartların galerideki sırası
        readonly Shelf shelf = new Shelf(24 << 20);
        HashSet<string> onMap = new HashSet<string>();

        WriteableBitmap Bmp(string id)
        {
            WriteableBitmap b;
            if (bmp.TryGetValue(id, out b)) return b;
            bmp[id] = b = new WriteableBitmap(Engine.ThumbW, Engine.ThumbH, 96, 96, PixelFormats.Bgr32, null);
            byte[] kept = shelf.Take(id);
            if (kept != null)
            {
                Unpack(kept, b);
                filled.Add(id);
            }
            else if (id != "") eng.Redraw(id);
            return b;
        }

        ImageBrush Live(string id) { return new ImageBrush(Bmp(id)) { Stretch = Stretch.UniformToFill }; }

        void OnThumb(string id, PixelFrame f)
        {
            app.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(delegate
            {
                try
                {
                    WriteableBitmap b;
                    if (w == null || !bmp.TryGetValue(id, out b)) return; // bu arada kaydırılıp gitmiş
                    b.WritePixels(new Int32Rect(0, 0, f.W, f.H), f.Px, f.W * 4, 0);
                    filled.Add(id);
                }
                finally { f.Release(); }
            }));
        }

        /// <summary>Görünen satırların (birer satır da payı) resimlerini açar, ötekileri kaldırır ve motora yalnızca bunları çizdirir.</summary>
        void See()
        {
            if (w == null) return;
            var g = F<UniformGrid>("Kartlar");
            var sc = F<ScrollViewer>("Kaydir");
            if (g.ActualHeight <= 0 || !sc.IsVisible) return;
            int from, count;
            Rows(order.Count, g.Columns, g.ActualHeight, -g.TranslatePoint(new Point(0, 0), sc).Y, sc.ActualHeight, out from, out count);
            var near = new HashSet<string>(order.Skip(from).Take(count));
            foreach (string id in near)
                if (faces[id].Background == null) faces[id].Background = Live(id);
            foreach (string id in bmp.Keys.Where(delegate(string k) { return !near.Contains(k); }).ToList())
            {
                Border face;
                if (faces.TryGetValue(id, out face)) face.Background = null;
                if (id == "" || onMap.Contains(id)) continue;
                if (filled.Remove(id)) shelf.Put(id, Pack(bmp[id]));
                bmp.Remove(id);
            }
            Watch();
        }

        /// <summary>Seçili sahne kaydırılıp görünmez olsa da çizilir: resim olarak kaydedilebilir.</summary>
        void Watch() { eng.Wanted = new HashSet<string>(bmp.Keys) { sceneId ?? "" }; }

        /// <summary>Görünen satırlardaki kartlar: ilk sıra numarası ve sayı. top: listenin görünen kısımdan yukarı taşan boyu.</summary>
        internal static void Rows(int cards, int columns, double height, double top, double view, out int from, out int count)
        {
            int rows = (cards + columns - 1) / columns;
            double row = rows > 0 ? height / rows : 1;
            int a = Math.Max(0, (int)Math.Floor(top / row) - 1), b = Math.Min(rows, (int)Math.Ceiling((top + view) / row) + 1);
            from = Math.Min(cards, a * columns);
            count = Math.Max(0, Math.Min(cards, b * columns) - from);
        }

        void ForgetThumbs()
        {
            bmp.Clear();
            faces.Clear();
            filled.Clear();
            order.Clear();
            shelf.Clear();
            onMap = new HashSet<string>();
            eng.Wanted = null;
        }

        internal static byte[] Pack(BitmapSource b)
        {
            var e = new JpegBitmapEncoder { QualityLevel = 90 };
            e.Frames.Add(BitmapFrame.Create(b));
            using (var m = new MemoryStream())
            {
                e.Save(m);
                return m.ToArray();
            }
        }

        internal static void Unpack(byte[] jpeg, WriteableBitmap to)
        {
            using (var m = new MemoryStream(jpeg))
            {
                BitmapSource s = new JpegBitmapDecoder(m, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames[0];
                s = new FormatConvertedBitmap(s, PixelFormats.Bgr32, null, 0);
                var px = new byte[s.PixelWidth * s.PixelHeight * 4];
                s.CopyPixels(px, s.PixelWidth * 4, 0);
                to.WritePixels(new Int32Rect(0, 0, s.PixelWidth, s.PixelHeight), px, s.PixelWidth * 4, 0);
            }
        }
    }

    /// <summary>Sıkıştırılmış küçük resimler. Toplam boyu sınırlıdır; dolunca en eskisi gider ve o kart yeniden çizilir.</summary>
    class Shelf
    {
        readonly Dictionary<string, byte[]> kept = new Dictionary<string, byte[]>();
        readonly LinkedList<string> age = new LinkedList<string>();
        readonly long limit;

        public Shelf(long bytes) { limit = bytes; }
        public long Size { get; private set; }
        public int Count { get { return kept.Count; } }

        public void Put(string id, byte[] b)
        {
            Take(id);
            kept[id] = b;
            age.AddLast(id);
            Size += b.Length;
            while (Size > limit) Take(age.First.Value);
        }

        public byte[] Take(string id)
        {
            byte[] b;
            if (!kept.TryGetValue(id, out b)) return null;
            kept.Remove(id);
            age.Remove(id);
            Size -= b.Length;
            return b;
        }

        public void Clear()
        {
            kept.Clear();
            age.Clear();
            Size = 0;
        }
    }
}
