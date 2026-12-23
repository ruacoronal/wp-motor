using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;

namespace WpMotor
{
    /// <summary>Kısayol, haber, döviz, alışkanlık, pil ve şarkı sözü widget'larının çizimi.</summary>
    partial class Sheet
    {
        // ---- kısayollar ----
        void Shortcuts()
        {
            List<string> all = Lines(c.Get("yollar"));
            int cols = c.Size == "S" ? 2 : 4, rows = c.Size == "L" ? 4 : 2, max = cols * rows;
            if (all.Count == 0)
            {
                Empty("\uE71D", L.T("Kısayol ekle"), c.Size == "S" ? "" : L.T("Program, dosya ya da klasör seç"));
                Click("uygulama:ekle", 0, 0, w, h);
                return;
            }
            bool more = all.Count < max;
            float cw = (w - 16) / cols, ch = (h - 14) / rows, side = c.Size == "S" ? 42 : 40;
            for (int i = 0; i < Math.Min(max, all.Count + (more ? 1 : 0)); i++)
            {
                float x = 8 + cw * (i % cols), y = 7 + ch * (i / cols), cx = x + cw / 2;
                if (i == all.Count)
                {
                    T("\uE710", glyph, 17, cx, y + ch / 2 + 6, 0, faint);
                    Click("uygulama:ekle", x, y, cw, ch);
                    return;
                }
                Bitmap b = Icons.Of(all[i]);
                float top = y + (ch - side - 16) / 2;
                if (b != null) g.DrawImage(b, new RectangleF(cx - side / 2, top, side, side));
                else T("\uE9CE", glyph, 26, cx, top + side / 2 + 10, 0, faint);
                T(Fit(Icons.NameOf(all[i]), ui, 11, cw - 6), ui, 11, cx, top + side + 14, 0, b == null ? faint : ink);
                Click("baslat:" + i, x, y, cw, ch);
            }
        }

        // ---- haber başlıkları ----
        static string Ago(DateTime at, DateTime now)
        {
            double m = (now - at).TotalMinutes;
            if (m < 1) return L.T("şimdi");
            if (m < 60) return L.F("{0} dk", (int)m);
            if (m < 1440) return L.F("{0} sa", (int)(m / 60));
            return at.ToString("d MMM", Tr);
        }

        void Headlines()
        {
            string typed = c.Get("adres"), address = Feeds.Address(typed);
            var box = new RectangleF(8, 8, w - 16, 36);
            if (address == null)
            {
                Empty("\uE789", typed.Trim() == "" ? L.T("Haber kaynağı ekle") : L.T("Adres geçersiz"),
                    L.T("RSS ya da Atom adresini yazmak için tıkla"));
                Click("yaz:adres", 0, 0, w, h, box);
                return;
            }
            Feeds.Channel ch = Feeds.Of(address);
            if (ch == null || ch.Items.Count == 0)
            {
                Empty("\uE789", ch == null ? L.T("Alınıyor…") : ch.Error ?? L.T("Başlık yok"), new Uri(address).Host);
                Click("yaz:adres", 0, 0, w, h, box);
                return;
            }
            T(Fit(ch.Title == "" ? new Uri(address).Host : ch.Title, semi, 14.5f, w - 80), semi, 14.5f, 17, 31, -1, acc);
            T("\uE70F", glyph, 12, w - 48, 30, 0, faint);
            Click("yaz:adres", w - 62, 10, 28, 30, box);
            T("\uE72C", glyph, 12, w - 24, 30, 0, faint);
            Click("haber:yenile", w - 38, 10, 32, 30);
            float y = 45, end = h - 8;
            for (int i = 0; i < ch.Items.Count; i++)
            {
                Feeds.News n = ch.Items[i];
                List<string> l = Wrap(n.Title, ui, 13, w - 78, c.Size == "L" ? 2 : 1);
                float row = 13 + 17 * l.Count;
                if (y + row > end) break;
                if (i > 0) Line(line, 17, y, w - 17, y, 1);
                for (int k = 0; k < l.Count; k++) T(l[k], ui, 13, 17, y + 20 + 17 * k, -1, ink);
                if (n.At.HasValue) T(Ago(n.At.Value, now), ui, 11, w - 17, y + 20, 1, dim);
                if (n.Link != null) Click("haber:" + i, 8, y, w - 16, row);
                y += row;
            }
        }

        // ---- döviz ----
        void Currency()
        {
            int source = c.Int("kaynak");
            if (source == 0)
            {
                Empty("\uE8C7", L.T("Kaynak seç"), c.Size == "S" ? "" : L.T("Seçene dek internete bağlanmaz"));
                Click("sec:kaynak", 0, 0, w, h);
                return;
            }
            Feeds.Rates r = Feeds.Bank(source);
            if (r == null || r.Worth.Count == 0)
            {
                Empty("\uE8C7", r == null ? L.T("Alınıyor…") : r.Error ?? L.T("Yanıt okunamadı"), "");
                Click("kur:yenile", 0, 0, w, h);
                return;
            }
            string into = Code("temel");
            string day = r.Day.Year < 2000 ? "" : r.Day.ToString("d MMM", Tr);
            if (c.Size == "S")
            {
                string of = Code("k1");
                T(of, semi, 15, 16, 32, -1, acc);
                T(Money(r.Of(of, into)), light, 34, 15, 93, -1, ink);
                T(of + " / " + into, ui, 12.5f, 16, 116, -1, dim);
                T(day, ui, 11.5f, 16, 152, -1, faint);
                Click("sec:k1", 0, 0, w, h);
                return;
            }
            T(source == 1 ? "TCMB" : "ECB", semi, 14.5f, 17, 31, -1, acc);
            Click("sec:kaynak", 8, 8, 90, 32);
            T(day, ui, 12, w - 17, 31, 1, dim);
            for (int i = 0; i < 4; i++)
            {
                string of = Code("k" + (i + 1));
                float y = 45 + 29 * i;
                if (i > 0) Line(line, 17, y, w - 17, y, 1);
                T(of, semi, 14, 17, y + 20, -1, ink);
                T(Money(r.Of(of, into)), semi, 15, w - 58, y + 20, 1, ink);
                T(into, ui, 11.5f, w - 17, y + 20, 1, dim);
                Click("sec:k" + (i + 1), 8, y, w / 2 - 8, 29);
                Click("sec:temel", w / 2, y, w / 2 - 8, 29);
            }
        }

        string Code(string key) { return Feeds.Codes[Math.Max(0, Math.Min(Feeds.Codes.Length - 1, c.Int(key)))]; }

        static string Money(double? v)
        {
            if (v == null) return "—";
            return v.Value.ToString(v.Value >= 1000 ? "N0" : v.Value >= 10 ? "0.00" : v.Value >= .1 ? "0.0000" : "0.000000", Tr);
        }

        // ---- alışkanlıklar ----
        internal static int HabitRows(WidgetCfg c) { return c.Size == "L" ? 9 : 3; }

        void Habits()
        {
            List<Habit> all = Habit.Read(c.Get("kayit"));
            int rows = HabitRows(c);
            float left = w - 17 - 7 * 23, top = 54, rh = (h - top - 8) / rows;
            T(L.T("Alışkanlıklar"), semi, 14.5f, 17, 31, -1, acc);
            for (int d = 0; d < 7; d++)
            {
                DateTime day = now.Date.AddDays(d - 6);
                T(Tr.DateTimeFormat.GetShortestDayName(day.DayOfWeek), d == 6 ? semi : ui, 11, left + 23 * d + 11, 46, 0, d == 6 ? ink : dim);
            }
            for (int i = 0; i < Math.Min(rows, all.Count); i++)
            {
                Habit b = all[i];
                float y = top + rh * i, mid = y + rh / 2;
                int n = b.Streak(now.Date);
                string s = n > 1 ? n.ToString() : "";
                float sw = s == "" ? 0 : Width(s, semi, 0, 12) + 20;
                T(Fit(b.Name, ui, 13.5f, left - 24 - sw), ui, 13.5f, 17, mid + 5, -1, ink);
                if (s != "")
                {
                    T("\uE945", glyph, 10, left - 8 - sw + 8, mid + 4, 0, acc);
                    T(s, semi, 12, left - 6, mid + 4.5f, 1, acc);
                }
                Click("yaz:huy:" + i, 8, y, left - 12, rh, new RectangleF(8, mid - 16, left - 12, 32));
                for (int d = 0; d < 7; d++)
                {
                    float x = left + 23 * d + 11;
                    bool done = b.Done(now.Date.AddDays(d - 6));
                    if (done) Fill(d == 6 ? acc : A(150, acc), x, mid, 8);
                    else
                        using (var p = new Pen(d == 6 ? dim : line, 1.5f))
                            g.DrawEllipse(p, x - 7.4f, mid - 7.4f, 14.8f, 14.8f);
                    Click("huy:" + i + ":" + (6 - d), x - 11.5f, y, 23, rh);
                }
            }
            if (all.Count >= rows)
            {
                if (all.Count > rows) T("+" + (all.Count - rows), ui, 12, left - 12, 31, 1, dim);
                return;
            }
            float ny = top + rh * all.Count + rh / 2;
            T(all.Count == 0 ? L.T("Yazmak için tıkla") : L.T("Yeni alışkanlık"), ui, 13, 17, ny + 5, -1, faint);
            Click("yaz:huy:" + all.Count, 8, ny - rh / 2, w - 16, rh, new RectangleF(8, ny - 16, left - 12, 32));
        }

        // ---- bakım ----
        List<string> clean; // temizlik için seçilen türler
        void Upkeep()
        {
            if (c.Size == "S")
            {
                if (c.Int("icerik") == 1) DiskPart(0);
                else RamPart(0);
                return;
            }
            float mid = w / 2;
            RamPart(4);
            DiskPart(mid + 4);
            Line(line, mid, 20, mid, 150, 1);
            if (c.Size != "L") return;
            Line(line, 17, 172, w - 17, 172, 1);
            T(L.T("En çok bellek kullananlar"), semi, 12.5f, 17, 194, -1, ink);
            List<Care.App> top = Care.Now.Top;
            for (int i = 0; i < Math.Min(5, top.Count); i++)
            {
                float y = 217 + 28 * i;
                string s = Care.Size(top[i].Bytes);
                T(Fit(top[i].Name, ui, 12.5f, w - 50 - Width(s, semi, 0, 12.5f)), ui, 12.5f, 17, y, -1, ink);
                T(s, semi, 12.5f, w - 17, y, 1, dim);
                Bar(17, y + 6, w - 34, 4, top[i].Bytes / (float)Math.Max(1, top[0].Bytes), Green);
            }
        }

        void RamPart(float x)
        {
            Care.Info i = Care.Now;
            Ring(x + 85, 54, 33, 8, i.Ram / 100, i.Ram > 90 ? Red : Green);
            T(Pct(i.Ram), semi, 16, x + 85, 59.5f, 0, ink);
            string s = Care.RamNote ?? L.F("Bellek {0} / {1} GB", i.RamUsed.ToString("0.0", Tr), Math.Round(i.RamTotal));
            T(Fit(s, ui, 12, 154), ui, 12, x + 85, 111, 0, Care.RamNote != null ? acc : dim);
            if (Care.Job == "ram") Waiting(L.T("Boşaltılıyor…"), x + 12, 124, 146);
            else Button("bakim:ram", L.T("Boşalt"), x + 12, 124, 146);
        }

        void DiskPart(float x)
        {
            Care.Info i = Care.Now;
            long sum = Care.Sum(clean);
            Care.Offer ask = Care.Asking;
            if (ask != null)
            {
                T(Care.Size(ask.Total), semi, 20, x + 85, 34, 0, ink);
                T(L.T("kalıcı olarak silinsin mi?"), ui, 12, x + 85, 53, 0, dim);
                if (ask.Sizes.ContainsKey("kutu")) T(L.T("Geri dönüşüm kutusu dahil"), semi, 12, x + 85, 72, 0, Red);
                Button("bakim:sil", L.T("Sil"), x + 12, 86, 146);
                Button("bakim:vazgec", L.T("Vazgeç"), x + 12, 124, 146); // "Temizle"nin yerinde: ikinci tıklama en kötü vazgeçirir
                return;
            }
            Ring(x + 85, 54, 33, 8, i.Disk / 100, i.Disk > 92 ? Red : Blue);
            T(Pct(i.Disk), semi, 16, x + 85, 59.5f, 0, ink);
            string s = Care.DiskNote ?? (clean.Count == 0 ? L.T("Temizlik için tür seç") : sum > 0 ? L.F("Disk: {0} silinebilir", Care.Size(sum))
                : Care.Found == null ? L.F("Disk: {0} GB boş", Math.Round(i.DiskFree)) : L.T("Silinecek bir şey yok"));
            T(Fit(s, ui, 12, 154), ui, 12, x + 85, 111, 0, Care.DiskNote != null ? acc : dim);
            if (Care.Job == "tara") Waiting(L.T("Taranıyor…"), x + 12, 124, 146);
            else if (Care.Job == "sil") Waiting(L.T("Siliniyor…"), x + 12, 124, 146);
            else if (clean.Count == 0) Button("bakim:ayar", L.T("Seç"), x + 12, 124, 146);
            else if (sum > 0) Button("bakim:sor", L.T("Temizle"), x + 12, 124, 146);
            else Button("bakim:tara", L.T("Tara"), x + 12, 124, 146);
        }

        /// <summary>İş sürerken düğmenin yerinde durur, tıklanmaz.</summary>
        void Waiting(string s, float x, float y, float ww)
        {
            Box(A(lightTheme ? 10 : 16, ink), x, y, ww, 28, 8);
            T(s, semi, 12, x + ww / 2, y + 18.5f, 0, dim);
            Click(null, x, y, ww, 28);
        }

        /// <summary>Sistem widget'ındaki bellek boşaltma düğmesi; sonucu kısa bir süre kendi yerinde gösterir.</summary>
        void FreeButton(float cx, float y)
        {
            string s = Care.RamNote ?? (Care.Job == "ram" ? L.T("Boşaltılıyor…") : c.Size == "L" ? L.T("Boşalt") : L.T("Bellek"));
            bool idle = Care.RamNote == null && Care.Job != "ram";
            s = Fit(s, ui, 12, 82);
            float tw = Width(s, ui, 0, 12);
            T(s, ui, 12, cx + (idle ? 8 : 0), y, 0, Care.RamNote != null ? acc : dim);
            if (!idle) return;
            T("\uEA99", glyph, 11, cx - tw / 2 - 2, y + .5f, 0, dim);
            Click("bakim:ram", cx - tw / 2 - 14, y - 17, tw + 28, 24);
        }

        // ---- pil ----
        void Power()
        {
            List<Batteries.Cell> all = Batteries.Now;
            if (all.Count == 0)
            {
                Empty("\uE702", L.T("Pilli aygıt yok"), c.Size == "S" ? "" : L.T("Bağlı bluetooth aygıtları burada görünür"));
                return;
            }
            if (c.Size == "S")
            {
                Cell(all.OrderBy(delegate(Batteries.Cell b) { return b.Charging ? 101 : b.Level; }).First(), w / 2, 67, 42, w - 24);
                return;
            }
            int n = Math.Min(4, all.Count);
            for (int i = 0; i < n; i++) Cell(all[i], w * (i + .5f) / n, 72, n > 3 ? 32 : 38, w / n - 8);
        }

        void Cell(Batteries.Cell b, float cx, float cy, float r, float room)
        {
            Color k = b.Level <= 20 && !b.Charging ? Red : b.Charging ? Green : acc;
            Ring(cx, cy, r, 7, b.Level / 100f, k);
            T(b.Charging ? "\uE945" : b.Pc ? "\uE7F8" : "\uE702", glyph, r * .5f, cx, cy + r * .2f, 0, b.Charging ? Green : ink);
            T(Pct(b.Level), semi, 15, cx, cy + r + 27, 0, ink);
            T(Fit(b.Name, ui, 12, room), ui, 12, cx, cy + r + 44, 0, dim);
        }

        // ---- şarkı sözü ----
        internal static readonly double[] LyricShift = { -1, -.5, 0, .5, 1 };
        /// <summary>Gösterilecek söz satırı: -2 söz yok.</summary>
        static int LyricAt(WidgetCfg c, Lyrics.Song s, Music.Info i)
        {
            if (s == null || s.Lines == null || s.Lines.Count == 0) return -2;
            return Lyrics.At(s.Lines, i.Now.TotalSeconds + LyricShift[Math.Max(0, Math.Min(4, c.Int("kayma")))]);
        }

        static string LyricKey(WidgetCfg c)
        {
            Music.Info i = Music.Now;
            Lyrics.Song s = Lyrics.Of(c.Get("klasor"), i);
            return Music.Version + "|" + (s == null) + LyricAt(c, s, i);
        }

        void LyricLines()
        {
            Music.Info i = Music.Now;
            string dir = c.Get("klasor");
            if (dir == "")
            {
                Empty("\uE8D6", L.T("Söz klasörünü seç"), L.T(".lrc dosyaları yalnızca bu bilgisayardan okunur"));
                Click("klasor:klasor", 0, 0, w, h);
                return;
            }
            Lyrics.Song s = Lyrics.Of(dir, i);
            int at = i == null ? -2 : LyricAt(c, s, i);
            if (at == -2)
            {
                Empty("\uE8D6", i == null ? L.T("Çalan bir şey yok") : s == null ? L.T("Aranıyor…") : L.T("Söz dosyası yok"),
                    i == null ? "" : i.Artist == "" ? i.Title : i.Artist + " - " + i.Title);
                return;
            }
            bool big = c.Size == "L";
            T(Fit(i.Artist == "" ? i.Title : i.Title + ", " + i.Artist, ui, 12, w - 34), ui, 12, 17, 28, -1, dim);
            float em = big ? 24 : 20, y = big ? 150 : 82;
            string cur = at < 0 ? "" : s.Lines[at].Text;
            List<string> l = Wrap(cur == "" ? "♪" : cur, semi, em, w - 34, 2);
            if (l.Count > 1 && !big) y -= 10;
            for (int k = 0; k < l.Count; k++) T(l[k], semi, em, 17, y + (em + 5) * k, -1, ink);
            float below = y + (em + 5) * (l.Count - 1);
            if (big)
                for (int k = 1; k <= 2; k++)
                    if (at - k >= 0)
                        T(Fit(s.Lines[at - k].Text, ui, 16, w - 34), ui, 16, 17, y - 14 - 27 * k, -1, k == 1 ? dim : faint);
            for (int k = 1; k <= (big ? 5 : 2); k++)
            {
                float ly = below + (big ? 10 + 29 * k : 6 + 24 * k);
                if (at + k < s.Lines.Count && ly < h - 12)
                    T(Fit(s.Lines[at + k].Text, ui, big ? 16 : 14, w - 34), ui, big ? 16 : 14, 17, ly, -1, k == 1 ? dim : faint);
            }
        }
    }
}
