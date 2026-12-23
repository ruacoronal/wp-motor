using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace WpMotor
{
    /// <summary>Canlı shader düzenleyicisi.</summary>
    partial class Ui
    {
        string editId, editPath;
        bool dirty;

        const string Blank = @"// @name Yeni sahne
// @desc
uniform float uHiz; // @slider ""Hız"" 0 3 1
uniform vec3 uRenk; // @color ""Renk"" #ff8a3c

void mainImage(out vec4 o, in vec2 fc){
  vec2 p = (fc - .5*iResolution.xy) / iResolution.y;
  vec2 c = (iCursor.xy - .5) * vec2(iResolution.x/iResolution.y, 1.);
  float d = length(p - c*.5);
  float w = sin(d*22. - iTime*uHiz*2.) * exp(-d*2.5);
  o = vec4(uRenk * (.12 + .5*w*w + .1/(d*9.+.3)), 1.);
}
";
        const string BlankEn = @"// @name New scene
// @desc
uniform float uHiz; // @slider ""Speed"" 0 3 1
uniform vec3 uRenk; // @color ""Color"" #ff8a3c

void mainImage(out vec4 o, in vec2 fc){
  vec2 p = (fc - .5*iResolution.xy) / iResolution.y;
  vec2 c = (iCursor.xy - .5) * vec2(iResolution.x/iResolution.y, 1.);
  float d = length(p - c*.5);
  float w = sin(d*22. - iTime*uHiz*2.) * exp(-d*2.5);
  o = vec4(uRenk * (.12 + .5*w*w + .1/(d*9.+.3)), 1.);
}
";
        const string Help = @"// @name Sahnenin adı
uniform float uHiz;  // @slider ""Hız"" 0 3 1
uniform vec3 uRenk;  // @color ""Renk"" #ff8a3c
uniform float uMod;  // @select ""Mod"" ""A|B"" 0
uniform float uAcik; // @toggle ""Açık"" 1

iCursor.xy   imleç (0-1), .w masaüstünde mi
iClick.xyz   son tıklama ve geçen süre
iBass iMid iTreble   çalan ses
spectrum(x)  ses tayfı (x: 0-1)
iSun.x       güneşin yüksekliği (derece)

Çok geçişli sahneler:
#pass A size=512x512 fmt=32
#pass points count=100000
#pass image";

        const string HelpEn = @"// @name Name of the scene
uniform float uHiz;  // @slider ""Speed"" 0 3 1
uniform vec3 uRenk;  // @color ""Color"" #ff8a3c
uniform float uMod;  // @select ""Mode"" ""A|B"" 0
uniform float uAcik; // @toggle ""On"" 1

iCursor.xy   cursor (0-1), .w is it over the desktop
iClick.xyz   last click and time since
iBass iMid iTreble   sound playing
spectrum(x)  audio spectrum (x: 0-1)
iSun.x       height of the sun (degrees)

Multi-pass scenes:
#pass A size=512x512 fmt=32
#pass points count=100000
#pass image";

        void Editor()
        {
            var k = F<TextBox>("Kod");
            var ln = F<TextBox>("Satirlar");
            int n = 0;
            F<TextBox>("Yardim").Text = (L.English ? HelpEn : Help).Replace("\r", "");
            k.TextChanged += delegate
            {
                int c = k.Text.Count(delegate(char x) { return x == '\n'; }) + 1;
                if (c != n)
                {
                    n = c;
                    ln.Text = string.Join("\n", Enumerable.Range(1, c).Select(delegate(int i) { return i.ToString(); }).ToArray());
                }
                if (!filling)
                {
                    dirty = true;
                    Title();
                    compile.Stop();
                    compile.Start();
                }
            };
            k.AddHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler(delegate(object s, ScrollChangedEventArgs e)
            {
                ln.ScrollToVerticalOffset(e.VerticalOffset);
            }));
            w.PreviewKeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.S && Keyboard.Modifiers == ModifierKeys.Control && F<Grid>("SayfaKod").IsVisible)
                {
                    e.Handled = true;
                    SaveCode();
                }
            };
            F<Button>("KodKaydet").Click += delegate { SaveCode(); };
            F<Button>("KodYeni").Click += delegate { if (Discard()) Load(null, null, L.English ? BlankEn : Blank); };
            F<Button>("KodSil").Click += delegate
            {
                if (MessageBox.Show(L.F("“{0}” silinsin mi? Bu geri alınamaz.", SceneDef.Parse(L.T("Adsız"), k.Text).Name), "WP MOTOR",
                    MessageBoxButton.YesNo) != MessageBoxResult.Yes)
                    return;
                try { File.Delete(editPath); }
                catch (Exception e)
                {
                    MessageBox.Show(L.T("Silinemedi: ") + e.Message, "WP MOTOR");
                    return;
                }
                eng.Refresh();
                Load(null, null, L.English ? BlankEn : Blank);
            };
            F<Border>("Onizleme").Background = Live("");
            GuideBox();
        }
        bool Discard()
        {
            return !dirty || MessageBox.Show(L.T("Kaydedilmemiş değişiklikler silinsin mi?"), "WP MOTOR",
                MessageBoxButton.YesNo) == MessageBoxResult.Yes;
        }

        void OpenEditor(SceneDef d)
        {
            if (d == null) return;
            if ((d.Id != editId || !dirty) && Discard()) Load(d.Id, d.User ? d.Path : null, d.Source);
            F<RadioButton>("SekKod").IsChecked = true;
        }

        void Load(string id, string path, string src)
        {
            filling = true;
            editId = id;
            editPath = path;
            F<TextBox>("Kod").Text = src.Replace("\r", "");
            F<TextBox>("Kod").ScrollToHome();
            filling = false;
            dirty = false;
            Title();
            eng.SetDraft(id ?? "taslak", src);
        }

        void Title()
        {
            F<TextBlock>("KodAd").Text = L.T(SceneDef.Parse(L.T("Adsız"), F<TextBox>("Kod").Text).Name)
                + (editPath == null && editId != null ? L.T("  (kaydedince kopyası oluşur)") : "") + (dirty ? "  •" : "");
            F<Button>("KodSil").Visibility = editPath != null ? Visibility.Visible : Visibility.Collapsed;
        }

        static string Free(string b)
        {
            b = b.ToLowerInvariant().Replace('ı', 'i').Replace('ğ', 'g').Replace('ü', 'u').Replace('ş', 's').Replace('ö', 'o').Replace('ç', 'c');
            b = Regex.Replace(b, "[^a-z0-9]+", "-").Trim('-');
            if (b == "") b = "sahne";
            for (int i = 1; ; i++)
            {
                string n = i == 1 ? b : b + "-" + i, p = Path.Combine(Engine.UserDir, n + ".glsl");
                if (!File.Exists(p) && !File.Exists(Path.Combine(Engine.BuiltinDir, n + ".glsl"))) return p;
            }
        }

        void SaveCode()
        {
            try
            {
                var k = F<TextBox>("Kod");
                string src = k.Text;
                Directory.CreateDirectory(Engine.UserDir);
                if (editPath == null)
                {
                    string name = SceneDef.Parse("", src).Name;
                    SceneDef o = editId != null ? eng.Find(editId) : null;
                    if (name == "")
                    {
                        name = L.T("Sahnem");
                        src = "// @name " + name + "\n" + src;
                    }
                    else if (o != null && o.Name == name)
                    {
                        name = L.T(name) + L.T(" (kopya)");
                        src = new Regex(@"^(//[ \t]*@name[ \t]+).*$", RegexOptions.Multiline).Replace(src, "${1}" + name.Replace("$", "$$"), 1);
                    }
                    editPath = Free(name);
                    editId = Path.GetFileNameWithoutExtension(editPath);
                    int c = k.CaretIndex;
                    double y = k.VerticalOffset;
                    filling = true;
                    k.Text = src;
                    k.CaretIndex = Math.Min(c, src.Length);
                    k.ScrollToVerticalOffset(y);
                    filling = false;
                }
                File.WriteAllText(editPath, src, new UTF8Encoding(false));
                dirty = false;
                Title();
                eng.Refresh();
            }
            catch (Exception e) { MessageBox.Show(L.T("Kaydedilemedi: ") + e.Message, "WP MOTOR"); }
        }

        void DraftResult(string e)
        {
            var h = F<StackPanel>("Hatalar");
            h.Children.Clear();
            var t = F<TextBlock>("KodDurum");
            t.Text = e == null ? L.T("Derlendi.") : L.T("Derlenemedi. Önizleme son çalışan sürümü gösteriyor.");
            t.Foreground = e == null ? Br("Soluk") : Br("Hata");
            CodeError(e == null ? null : e.Length > 3000 ? e.Substring(0, 3000) : e);
            if (e == null) return;
            int n = 0;
            foreach (string l in e.Split('\n'))
            {
                if (l.Trim() == "" || n++ > 7) continue;
                int line = 0;
                string msg = l.Trim();
                Match m = Regex.Match(l, @"\b0\((\d+)\)\s*:\s*(.*)");
                if (!m.Success) m = Regex.Match(l, @"\b0:(\d+)(?:\(\d+\))?:\s*(.*)"); // NVIDIA / AMD, Intel
                if (m.Success)
                {
                    line = int.Parse(m.Groups[1].Value);
                    msg = m.Groups[2].Value;
                }
                var b = new Button
                {
                    Style = (Style)w.FindResource("Metin"), HorizontalAlignment = HorizontalAlignment.Left,
                    Content = new TextBlock { Text = (line > 0 ? L.T("Satır ") + line + ": " : "") + msg, TextWrapping = TextWrapping.Wrap }
                };
                b.Click += delegate
                {
                    var k = F<TextBox>("Kod");
                    if (line < 1 || line > k.LineCount) return;
                    k.Focus();
                    k.Select(k.GetCharacterIndexFromLineIndex(line - 1), k.GetLineLength(line - 1));
                    k.ScrollToLine(line - 1);
                };
                h.Children.Add(b);
            }
        }
    }
}
