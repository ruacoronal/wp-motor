using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace WpMotor
{
    /// <summary>Zamanlı şarkı sözü. Yalnızca kullanıcının seçtiği klasördeki .lrc dosyaları okunur; internette aranmaz.</summary>
    public static class Lyrics
    {
        public class Line
        {
            public double At;
            public string Text;
        }

        public class Song
        {
            /// <summary>null: dosya bulunamadı.</summary>
            public List<Line> Lines;
        }

        const int MaxFile = 512 * 1024, MaxFiles = 20000;
        /// <summary>Son şarkılar; değer null ise dosyası aranıyor. Farklı klasörlü iki widget birbirinin sonucunu silmez.</summary>
        static readonly Dictionary<string, Song> songs = new Dictionary<string, Song>();

        /// <summary>Çalan şarkının sözü. Dosya arka planda aranır; o sırada null döner.</summary>
        public static Song Of(string folder, Music.Info i)
        {
            if (i == null || folder == "") return null;
            string key = folder + "|" + i.Artist + "|" + i.Title;
            lock (songs)
            {
                Song s;
                if (songs.TryGetValue(key, out s)) return s;
                if (songs.Count > 8) songs.Clear();
                songs[key] = null;
            }
            string artist = i.Artist, title = i.Title;
            ThreadPool.QueueUserWorkItem(delegate
            {
                List<Line> l = null;
                try
                {
                    string f = Find(folder, artist, title);
                    if (f != null) l = Parse(Read(f));
                }
                catch (Exception e) { if (!(e is IOException) && !(e is UnauthorizedAccessException)) Log.Write("şarkı sözü", e); }
                lock (songs) songs[key] = new Song { Lines = l };
            });
            return null;
        }

        /// <summary>O anda söylenen satır; daha başlamadıysa -1.</summary>
        public static int At(List<Line> l, double t)
        {
            int lo = 0, hi = l.Count;
            while (lo < hi)
            {
                int mid = (lo + hi) / 2;
                if (l[mid].At <= t) lo = mid + 1;
                else hi = mid;
            }
            return lo - 1;
        }

        static string Plain(string s)
        {
            s = Regex.Replace(s ?? "", @"[\(\[].*?[\)\]]", " "); // (Official Video), [Live]
            s = Regex.Replace(s, @"\b(feat|ft)\b\.?.*$", " ", RegexOptions.IgnoreCase);
            return new string(Links.Plain(s).ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
        }

        internal static string Find(string folder, string artist, string title)
        {
            string a = Plain(artist), t = Plain(title), loose = null;
            if (t == "") return null;
            foreach (string f in Files(folder).Take(MaxFiles))
            {
                string n = Plain(Path.GetFileNameWithoutExtension(f));
                if (n == a + t || n == t + a) return f;
                // Tarayıcıda çalan videonun başlığı çoğu zaman "Sanatçı - Şarkı"dır; dosya adı yalnızca şarkı ya da sıra numaralı olabilir.
                if (n == t || a != "" && n.EndsWith(a + t)) loose = loose ?? f;
            }
            return loose;
        }

        /// <summary>Alt klasörlerle birlikte .lrc dosyaları; açılamayan klasör aramayı bitirmez, bağlantılı klasöre girilmez.</summary>
        static IEnumerable<string> Files(string folder)
        {
            var left = new Queue<string>();
            left.Enqueue(folder);
            while (left.Count > 0)
            {
                string[] files, dirs;
                try
                {
                    var d = new DirectoryInfo(left.Dequeue());
                    files = d.GetFiles("*.lrc").Select(delegate(FileInfo f) { return f.FullName; }).ToArray();
                    dirs = d.GetDirectories().Where(delegate(DirectoryInfo k)
                    {
                        return (k.Attributes & FileAttributes.ReparsePoint) == 0;
                    }) .Select(delegate(DirectoryInfo k) { return k.FullName; }).ToArray();
                }
                catch (IOException) { continue; }
                catch (UnauthorizedAccessException) { continue; }
                foreach (string f in files) yield return f;
                foreach (string k in dirs) left.Enqueue(k);
            }
        }

        static string Read(string file)
        {
            if (new FileInfo(file).Length > MaxFile) throw new IOException("çok büyük");
            byte[] b = File.ReadAllBytes(file);
            try { return new UTF8Encoding(false, true).GetString(b).TrimStart('\uFEFF'); }
            catch (DecoderFallbackException) { return Encoding.Default.GetString(b); } // eski dosyalar Windows'un kod sayfasıyla yazılmıştır
        }

        internal static List<Line> Parse(string text)
        {
            var l = new List<Line>();
            double shift = 0;
            Match o = Regex.Match(text, @"^\[offset:\s*([+-]?\d{1,7})\s*\]", RegexOptions.Multiline | RegexOptions.IgnoreCase);
            if (o.Success) shift = int.Parse(o.Groups[1].Value, CultureInfo.InvariantCulture) / 1000.0; // artı değer sözü öne alır
            foreach (string raw in text.Replace("\r", "").Split('\n'))
            {
                MatchCollection m = Regex.Matches(raw, @"\G\s*\[(\d{1,3}):(\d{1,2}(?:[.:]\d{1,3})?)\]");
                if (m.Count == 0) continue;
                Match last = m[m.Count - 1];
                string s = Regex.Replace(raw.Substring(last.Index + last.Length), @"<\d{1,3}:\d{1,2}(\.\d{1,3})?>", "").Trim();
                foreach (Match k in m)
                    l.Add(new Line { At = Math.Max(0,
                        int.Parse(k.Groups[1].Value) * 60 + double.Parse(k.Groups[2].Value.Replace(':', '.'), CultureInfo.InvariantCulture) - shift),
                        Text = s });
            }
            return l.OrderBy(delegate(Line x) { return x.At; }).ToList();
        }

        /// <summary>Ekran görüntüleri için.</summary>
        internal static void Fake(string folder, Music.Info i)
        {
            string[] t = L.English ? new[]
            {
                "Morning settles on the harbour", "Boats are talking to the tide", "I left the window open", "to let the light inside", "Stay"
            } : new[] { "Sabah iniyor limana", "Tekneler suyla konuşur", "Pencereyi açık bıraktım", "ışık içeri dolsun", "Kal" };
            double at = i.Now.TotalSeconds - 6;
            lock (songs)
                songs[folder + "|" + i.Artist + "|" + i.Title] = new Song
                {
                    Lines = t.Select(delegate(string s, int n)
                    {
                        return new Line { Text = s, At = at + 4 * n };
                    }).ToList()
                };
        }
    }
}
