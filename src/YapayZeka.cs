using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace WpMotor
{
    /// <summary>
    /// Sahneyi yapay zekâya yazdırma: kopyalanan rehber sahne biçimini anlatır, gelen cevabın içindeki kod ayıklanıp denenir. Program
    /// hiçbir yapay zekâ hizmetine bağlanmaz; metni kullanıcı kendi taşır.
    /// </summary>
    static class SceneGuide
    {
        public static string Text { get { return Read(L.Code); } }

        internal static string Read(string lang)
        {
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("rehber." + lang + ".md"))
                using (var r = new StreamReader(s, Encoding.UTF8)) return r.ReadToEnd().Replace("\r", "");
        }

        /// <summary>Yapay zekâya yapıştırılacak metnin tamamı: kurallar ve en altta istenen sahne.</summary>
        public static string Command(string wish) { return Text.TrimEnd() + "\n\n" + wish.Trim() + "\n"; }

        const string Entry = @"\bvoid\s+main(Image|Point)\s*\(";
        static readonly Regex fence = new Regex(@"^[ \t]*(`{3,}|~{3,})[^\n]*\n(.*?)(?:^[ \t]*\1|\z)",
            RegexOptions.Multiline | RegexOptions.Singleline);
        /// <summary>Programın kendi eklediği, yeniden yazılınca derlemeyi bozan satırlar.</summary>
        static readonly Regex given = new Regex(@"^[ \t]*(#version\b|precision\s+\w+\s+\w+\s*;|out\s+vec4\s+\w+\s*;|uniform\s+\w+\s+i[A-Z]\w*(\s*\[\d+\])?\s*;)[^\n]*$",
            RegexOptions.Multiline);

        /// <summary>Metin, cevap yerine yanlışlıkla geri yapıştırılan rehberin kendisi mi?</summary>
        public static bool IsGuide(string t)
        {
            return (t ?? "").Contains(Read("tr").Split('\n')[0]) || (t ?? "").Contains(Read("en").Split('\n')[0]);
        }

        /// <summary>Cevabın içindeki sahne kodu; yoksa null. Açıklamalar ve ``` işaretleri atılır.</summary>
        public static string Extract(string answer)
        {
            string t = (answer ?? "").Replace("\r\n", "\n").Replace('\r', '\n').Replace('\u00A0', ' ').Replace("\u200B", "").Replace("\uFEFF", "");
            if (!Regex.IsMatch(t, Entry) || IsGuide(t)) return null;
            // Birden çok sürüm verdiyse sonuncusu; açıklama için verilen kısa parçalarda giriş işlevi olmaz.
            string code = fence.Matches(t).Cast<Match>().Select(delegate(Match m) { return m.Groups[2].Value; }).LastOrDefault(delegate(string c)
            {
                return Regex.IsMatch(c, Entry);
            });
            if (code == null)
            {
                // İşaretsiz yapıştırılmış: kod, ilk kod satırından son kapanan ayraca kadardır.
                Match first = Regex.Match(t, @"^[ \t]*(//|/\*|#|uniform\b|const\b|(float|int|bool|void|[bi]?vec[234]|mat[234])\s+\w)",
                    RegexOptions.Multiline);
                int end = t.LastIndexOf('}');
                if (!first.Success || end < first.Index) return null;
                code = t.Substring(first.Index, end - first.Index + 1);
            }
            return given.Replace(code, "").Trim('\n', ' ', '\t') + "\n";
        }
    }

    partial class Ui
    {
        string codeError; // yapay zekâya geri götürülecek son hata

        string wish = ""; // pencere kapanınca yazılan kaybolmasın
        ScenePack answer; // denenmiş, daha eklenmemiş sahne

        /// <summary>Kısa ad düğmede yazar, uzunu kutuya girer.</summary>
        internal static readonly string[,] Wishes =
        {
            { "Ateş böcekli göl", "Gece, sisli ve sakin bir göl. Üstünde yavaşça uçan sıcak sarı ateş böcekleri olsun, ışıkları suya yansısın. Fareye yaklaşınca biraz dağılsınlar." },
            { "Müzikle atan neon", "Koyu mor zeminde ince neon halkalar. Bas vurdukça genişlesin, müzik yokken yavaşça nefes alsınlar." },
            { "Suluboya bulutlar", "Suluboya gibi yumuşak pastel bulutlar çok yavaş aksın. Günün saatine göre renkleri değişsin; sabah pembe, akşam turuncu, gece lacivert." },
            { "Derin uzay", "Yavaşça dönen, renkli bir bulutsu ve üç katman yıldız. Fare hareket edince katmanlar hafifçe kaysın, arada bir yıldız kaysın." }
        };

        void GuideBox()
        {
            F<Button>("YzAc").Click += delegate { F<RadioButton>("SekYz").IsChecked = true; };
            F<Button>("HataKopyala").Click += delegate { CopyError(F<Button>("HataKopyala")); };
            F<Button>("YzHata").Click += delegate { CopyError(F<Button>("YzHata")); };

            var box = F<TextBox>("YzIstek");
            box.Text = wish;
            box.TextChanged += delegate { wish = box.Text; };
            for (int i = 0; i < Wishes.GetLength(0); i++)
            {
                string text = L.T(Wishes[i, 1]);
                var b = new Button { Content = L.T(Wishes[i, 0]), Margin = new Thickness(0, 0, 6, 6), Padding = new Thickness(12, 5, 12, 5), ToolTip = text };
                b.Click += delegate
                {
                    box.Text = text;
                    box.Focus();
                    box.CaretIndex = text.Length;
                };
                F<WrapPanel>("YzOrnekler").Children.Add(b);
            }
            var copy = F<Button>("RehberKopyala");
            copy.Click += delegate
            {
                if (wish.Trim() == "")
                {
                    Say(L.T("Önce ne görmek istediğini yaz ya da bir örnek seç."), true);
                    box.Focus();
                    return;
                }
                CopyText(SceneGuide.Command(wish), copy, L.T("Komutu kopyala"));
                if (answer == null) Say(L.T("Şimdi sohbeti aç, komutu yapıştır ve gönder. Cevap gelince kopyalayıp buraya dön."), false);
            };
            F<Button>("KodYapistir").Click += delegate
            {
                string t = null;
                try { t = Clipboard.GetText(); }
                catch (System.Runtime.InteropServices.COMException) { } // pano başka programda açık
                PasteAnswer(t);
            };
            F<Button>("YzEkle").Click += delegate { AddAnswer(); };
            F<Button>("YzKod").Click += delegate { EditAnswer((string)F<Button>("YzKod").Tag); };
        }

        void CopyError(Button b)
        {
            CopyText(L.T("Bu kod WP MOTOR'da çalışmadı. Hatayı düzelt ve kodun tamamını yeniden yaz:") + "\n\n" + codeError, b, L.T("Hatayı kopyala"));
        }

        void CopyText(string text, Button b, string label)
        {
            try { Clipboard.SetDataObject(text, true); }
            catch (System.Runtime.InteropServices.COMException)
            {
                b.Content = L.T("Pano meşgul, yeniden dene");
                return;
            }
            b.Content = L.T("Kopyalandı");
            System.Windows.Threading.DispatcherTimer back = null;
            back = Timer(2500, delegate
            {
                back.Stop();
                b.Content = label;
            });
            back.Start();
        }

        void Say(string text, bool bad)
        {
            var t = F<TextBlock>("YzDurum");
            t.Text = text;
            t.Foreground = Br(bad ? "Hata" : "Soluk");
        }

        void CodeError(string e)
        {
            codeError = e;
            F<Button>("HataKopyala").Visibility = e == null ? Visibility.Collapsed : Visibility.Visible;
        }

        /// <summary>Sağdaki sonuç bölümünü boşaltır.</summary>
        void ClearAnswer()
        {
            answer = null;
            F<Border>("YzResim").Background = null;
            F<TextBlock>("YzBos").Visibility = Visibility.Visible;
            foreach (string n in new[] { "YzAd", "YzIpucu", "YzEkle", "YzHata", "YzKod" }) ((UIElement)w.FindName(n)).Visibility = Visibility.Collapsed;
        }

        void Failed(string bad)
        {
            Say(bad, true);
            codeError = bad;
            F<Button>("YzHata").Visibility = Visibility.Visible;
            Hint(L.T("Hatayı kopyalayıp aynı sohbete yapıştır, düzeltilmiş cevabı yeniden buraya getir."));
        }

        void Hint(string text)
        {
            F<TextBlock>("YzIpucu").Text = text;
            F<TextBlock>("YzIpucu").Visibility = Visibility.Visible;
        }

        /// <summary>Kod önce ayrı süreçte denenir. Derlenmeyen kod düzenleyicide düzeltilebilir; ağır ya da takılan açılmaz.</summary>
        void PasteAnswer(string text)
        {
            ClearAnswer();
            string code = SceneGuide.Extract(text);
            if (code == null)
            {
                Say(SceneGuide.IsGuide(text)
                    ? L.T("Panoda komutun kendisi var. Önce onu yapay zekâya yapıştır, sonra gelen cevabı kopyala.")
                    : L.T("Panoda sahne kodu yok. Yapay zekânın cevabını kopyalayıp yeniden dene."), true);
                return;
            }
            var p = new ScenePack { Source = code, Def = SceneDef.Parse(L.T("Adsız"), code) };
            string bad = code.Length > ScenePack.MaxCode ? L.T("Sahne paketi çok büyük.")
                : ScenePack.Memory(p.Def, 1920, 1080) > ScenePack.MaxMemory ? L.T("Bu sahne çok fazla ekran kartı belleği istiyor.") : null;
            if (bad != null)
            {
                Failed(bad);
                return;
            }
            var paste = F<Button>("KodYapistir");
            paste.IsEnabled = false;
            Say(L.T("Ayrı bir süreçte deneniyor…"), false);
            ThreadPool.QueueUserWorkItem(delegate
            {
                Trial.Result r = Trial.Run(code, p.Values);
                InWindow(delegate
                {
                    if (F<Button>("KodYapistir") != paste) return; // pencere bu arada kapanıp yeniden açıldı
                    paste.IsEnabled = true;
                    Tried(p, r);
                });
            });
        }

        void Tried(ScenePack p, Trial.Result r)
        {
            if (r.Bad == null || r.Compile)
            {
                var open = F<Button>("YzKod");
                open.Visibility = Visibility.Visible;
                open.Tag = p.Source;
            }
            if (r.Bad != null)
            {
                Failed(r.Bad);
                return;
            }
            answer = p;
            F<TextBlock>("YzBos").Visibility = Visibility.Collapsed;
            F<Border>("YzResim").Background = new ImageBrush(Decode(r.Picture)) { Stretch = Stretch.UniformToFill };
            F<TextBlock>("YzAd").Text = p.Def.Name;
            F<TextBlock>("YzAd").Visibility = F<Button>("YzEkle").Visibility = Visibility.Visible;
            Say(r.Ms > 16 ? L.T("Çalışıyor ama ağır: bu bilgisayarda akıcı olmayabilir ve çok güç harcar.") : L.T("Denendi, sorunsuz çalışıyor."), false);
            Hint(L.T("Değişsin istediğin bir şey varsa aynı sohbete yaz, yeni cevabı yine buraya yapıştır."));
        }

        /// <summary>Sahneyi galeriye ekler ve kartına gider; masaüstüne kullanıcı koyar.</summary>
        void AddAnswer()
        {
            if (answer == null) return;
            ScenePack p = answer;
            ClearAnswer();
            Say(L.F("{0} galeriye eklendi.", p.Def.Name), false);
            F<RadioButton>("SekGaleri").IsChecked = true;
            ClearFilter();
            AddScene(p);
        }

        void EditAnswer(string code)
        {
            if (!Discard()) return;
            Load(null, null, code);
            dirty = true; // daha kaydedilmedi
            Title();
            F<RadioButton>("SekKod").IsChecked = true;
        }
    }
}
