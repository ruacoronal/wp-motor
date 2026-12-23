using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace WpMotor
{
    /// <summary>Sahneyi paylaşma ve gelen paketi önizleyip ekleme.</summary>
    partial class Ui
    {
        void AskPack(Button b)
        {
            SceneDef d = eng.Find(sceneId);
            if (d == null) return;
            var dlg = new Microsoft.Win32.SaveFileDialog { Filter = L.T("WP MOTOR sahnesi|*.wpsahne"), FileName = FileNameOf(d.Title) };
            if (dlg.ShowDialog(w) != true) return;
            try { File.WriteAllBytes(dlg.FileName, Packed(d)); }
            catch (Exception e)
            {
                if (!(e is IOException) && !(e is UnauthorizedAccessException)) throw;
                MessageBox.Show(w, L.F("Dosya kaydedilemedi: {0}", e.Message), "WP MOTOR");
            }
        }

        byte[] Packed(SceneDef d)
        {
            byte[] png = null;
            WriteableBitmap shot;
            if (bmp.TryGetValue(d.Id, out shot))
            {
                var m = new MemoryStream();
                var e = new PngBitmapEncoder();
                e.Frames.Add(BitmapFrame.Create(shot));
                e.Save(m);
                png = m.ToArray();
            }
            return ScenePack.Write(d, delegate(string p) { return set.Get(d.Id, p); }, png);
        }

        void ImportScene(string file)
        {
            string bad;
            ScenePack p = ScenePack.Read(file, out bad);
            if (p == null)
            {
                MessageBox.Show(w, Path.GetFileName(file) + "\n\n" + bad, "WP MOTOR");
                return;
            }
            Window q = PackWindow(p);
            q.Owner = w;
            if (q.ShowDialog() == true) AddScene(p);
        }

        /// <summary>Paketi galeriye ekler; masaüstüne koymaz.</summary>
        string AddScene(ScenePack p)
        {
            Directory.CreateDirectory(Engine.UserDir);
            string path = Free(p.Def.Name.Length > 60 ? p.Def.Name.Substring(0, 60) : p.Def.Name), id = Path.GetFileNameWithoutExtension(path);
            File.WriteAllText(path, p.Source, new UTF8Encoding(false));
            foreach (Param q in p.Def.Params)
            {
                float[] v;
                set.Set(id, q.Name, p.Values.TryGetValue(q.Name, out v) ? v : null); // silinmiş eski bir sahneden kalan ayar olabilir
            }
            Later();
            eng.Reload();
            Cards();
            Button card;
            if (cardButtons.TryGetValue(id, out card)) card.Focus();
            return id;
        }

        Window PackWindow(ScenePack p)
        {
            string name = p.Def.Name.Trim() == "" ? L.T("Adsız") : p.Def.Name;
            var q = new Window
            {
                Title = L.T("Sahne ekle"), Width = 540, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Resources = w.Resources, Background = w.Background, Foreground = w.Foreground, FontFamily = w.FontFamily, FontSize = w.FontSize,
                UseLayoutRounding = true
            };
            q.SourceInitialized += delegate
            {
                int dark = Theme.Light ? 0 : 1;
                Win.DwmSetWindowAttribute(new WindowInteropHelper(q).Handle, 20, ref dark, 4);
            };
            var all = new StackPanel { Margin = new Thickness(24, 20, 24, 22) };
            all.Children.Add(new TextBlock { Text = name, FontSize = 19, FontWeight = FontWeights.SemiBold,
                TextTrimming = TextTrimming.CharacterEllipsis });
            if (p.Def.Desc != "")
                all.Children.Add(new TextBlock { Text = p.Def.Desc, Foreground = Br("Soluk"), TextWrapping = TextWrapping.Wrap, MaxHeight = 60,
                    TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 4, 0, 0) });
            var picture = new Image { Stretch = Stretch.UniformToFill };
            var note = new TextBlock { Text = L.T("Ayrı bir süreçte deneniyor…"), TextWrapping = TextWrapping.Wrap, Foreground = Br("Soluk") };
            AutomationProperties.SetLiveSetting(note, AutomationLiveSetting.Polite);
            all.Children.Add(new Border { Height = 275, CornerRadius = new CornerRadius(8), Background = Br("Ust"),
                Margin = new Thickness(0, 14, 0, 14), ClipToBounds = true, Child = picture });
            all.Children.Add(note);
            var add = new Button { Content = L.T("Galeriye ekle"), Style = (Style)w.FindResource("Ana"), IsEnabled = false, IsDefault = true };
            var no = new Button { Content = L.T("Vazgeç"), IsCancel = true, Margin = new Thickness(0, 0, 8, 0) };
            add.Click += delegate { q.DialogResult = true; };
            var line = new StackPanel
            {
                Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 18, 0, 0)
            };
            line.Children.Add(no);
            line.Children.Add(add);
            all.Children.Add(line);
            q.Content = all;
            ThreadPool.QueueUserWorkItem(delegate
            {
                Trial.Result r = Trial.Run(p.Source, p.Values);
                InWindow(delegate
                {
                    if (r.Bad != null)
                    {
                        note.Text = r.Bad;
                        note.Foreground = Br("Hata");
                        no.Content = L.T("Kapat");
                        return;
                    }
                    picture.Source = Decode(r.Picture);
                    note.Text = r.Ms > 16 ? L.T("Çalışıyor ama ağır: bu bilgisayarda akıcı olmayabilir ve çok güç harcar.")
                        : L.T("Denendi, sorunsuz çalışıyor.");
                    add.IsEnabled = true;
                });
            });
            return q;
        }

        static BitmapImage Decode(byte[] png)
        {
            var b = new BitmapImage();
            b.BeginInit();
            b.CacheOption = BitmapCacheOption.OnLoad;
            b.StreamSource = new MemoryStream(png);
            b.EndInit();
            return b;
        }

        /// <summary>Çizim düştüğünde ekranda olan, kullanıcının eklediği sahne; yoksa null.</summary>
        string Culprit()
        {
            if (eng == null) return null;
            foreach (string id in MonitorInfo.All().Select(delegate(MonitorInfo m) { return set.SceneFor(set.SameOnAll ? "*" : m.Id); }).Distinct())
            {
                SceneDef d = eng.Find(id);
                if (d != null && d.User) return d.Title;
            }
            return null;
        }
    }
}
