using System;
using System.Drawing;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading;
using Windows.Foundation;
using Point = System.Drawing.Point;
using Windows.Media.Control;

namespace WpMotor
{
    /// <summary>Windows'un "şu an çalan" bilgisi (Spotify, tarayıcı, medya oynatıcı...). Yalnızca widget'ı varken okunur.</summary>
    public static class Music
    {
        public class Info
        {
            public string Title = "", Artist = "", App = "";
            public bool Playing;
            public Bitmap Art;
            public TimeSpan Length, Pos;
            public DateTime At;
            public TimeSpan Now
            {
                get
                {
                    TimeSpan p = Playing ? Pos + (DateTime.UtcNow - At) : Pos;
                    return p > Length ? Length : p < TimeSpan.Zero ? TimeSpan.Zero : p;
                }
            }
        }

        public static volatile Info Now;
        public static int Version;
        static string artKey;
        static Bitmap art;
        static readonly AutoResetEvent wake = new AutoResetEvent(false);
        static volatile string command;

        public static void Start(Settings s)
        {
            new Thread(delegate()
            {
                ThreadName.Set("muzik");
                int bad = 0;
                while (true)
                {
                    if (Widgets.Uses(s, "muzik", "soz"))
                        try
                        {
                            Read();
                            bad = 0;
                        }
                    catch (Exception e)
                    {
                        // Hizmet yeniden başlamış olabilir; eski Windows'ta ise hiç yoktur. Beklemeler uzar ama deneme bitmez.
                        bad++;
                        man = null;
                        if (Now != null)
                        {
                            Now = null;
                            Version++;
                        }
                        Log.Write("müzik", e);
                    }
                    wake.WaitOne(Backoff(bad) * 1000);
                }
            }) { IsBackground = true, Name = "muzik", Priority = ThreadPriority.BelowNormal }.Start();
        }

        /// <summary>Üst üste bu kadar hatadan sonra kaç saniye beklenir.</summary>
        internal static int Backoff(int bad) { return Math.Min(60, 1 << Math.Min(bad, 6)); }

        public static void Command(string c)
        {
            command = c;
            wake.Set();
        }

        static T Get<T>(IAsyncOperation<T> o)
        {
            for (int n = 0; o.Status == AsyncStatus.Started && n < 300; n++) Thread.Sleep(10);
            if (o.Status != AsyncStatus.Completed) throw new TimeoutException();
            return o.GetResults();
        }

        static GlobalSystemMediaTransportControlsSessionManager man;

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Read()
        {
            if (man == null) man = Get(GlobalSystemMediaTransportControlsSessionManager.RequestAsync());
            var s = man.GetCurrentSession();
            string c = command;
            command = null;
            if (s == null)
            {
                if (Now != null)
                {
                    Now = null;
                    Version++;
                }
                return;
            }
            if (c != null && c.StartsWith("konum:"))
            {
                var tl = s.GetTimelineProperties();
                Get(s.TryChangePlaybackPositionAsync((tl.StartTime
                    + TimeSpan.FromSeconds((tl.EndTime - tl.StartTime).TotalSeconds * double.Parse(c.Substring(6),
                    System.Globalization.CultureInfo.InvariantCulture))).Ticks));
                Thread.Sleep(150);
            }
            else if (c != null)
            {
                Get(c == "onceki" ? s.TrySkipPreviousAsync() : c == "sonraki" ? s.TrySkipNextAsync() : s.TryTogglePlayPauseAsync());
                Thread.Sleep(150);
            }
            var p = Get(s.TryGetMediaPropertiesAsync());
            var t = s.GetTimelineProperties();
            string key = p.Title + "|" + p.Artist + "|" + p.AlbumTitle + (p.Thumbnail != null);
            if (key != artKey)
            {
                artKey = key;
                art = null;
                if (p.Thumbnail != null)
                    try
                    {
                        {
                            var st = Get(p.Thumbnail.OpenReadAsync());
                            var rd = new Windows.Storage.Streams.DataReader(st);
                            Get(rd.LoadAsync((uint)st.Size));
                            var by = new byte[rd.UnconsumedBufferLength];
                            rd.ReadBytes(by);
                            using (var ms = new MemoryStream(by)) using (var b = new Bitmap(ms)) art = Square(b);
                        }
                    }
                catch (Exception) { artKey = null; }
            }
            var i = new Info
            {
                Title = p.Title ?? "", Artist = p.Artist ?? "", App = s.SourceAppUserModelId ?? "",
                Playing = s.GetPlaybackInfo().PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing,
                Art = art, Length = t.EndTime - t.StartTime, Pos = t.Position - t.StartTime, At = t.LastUpdatedTime.UtcDateTime
            };
            if (i.At.Year < 2000) i.At = DateTime.UtcNow;
            Info o = Now;
            if (o == null || o.Title != i.Title || o.Artist != i.Artist || o.Playing != i.Playing || o.Art != i.Art || o.Pos != i.Pos)
            {
                Now = i;
                Version++;
            }
        }

        static Bitmap Square(Bitmap b)
        {
            int n = Math.Min(b.Width, b.Height);
            var r = new Bitmap(360, 360, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(r))
            {
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.DrawImage(b, new Rectangle(0, 0, 360, 360), new Rectangle((b.Width - n) / 2, (b.Height - n) / 2, n, n), GraphicsUnit.Pixel);
            }
            return r;
        }

        public static void Fake()
        {
            var b = new Bitmap(360, 360, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(b))
                using (var l = new System.Drawing.Drawing2D.LinearGradientBrush(new Point(0, 0), new Point(360, 360), Color.FromArgb(255, 94, 98),
                    Color.FromArgb(70, 40, 140)))
                {
                    g.FillRectangle(l, 0, 0, 360, 360);
                    g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    g.FillEllipse(Brushes.Gold, 180, 70, 110, 110);
                }
            Now = new Info
            {
                Title = L.English ? "Sample Track" : "Örnek Parça", Artist = L.English ? "Sample Artist" : "Örnek Sanatçı", Playing = true, Art = b,
                Length = TimeSpan.FromSeconds(214), Pos = TimeSpan.FromSeconds(78), At = DateTime.UtcNow
            };
        }
    }
}
