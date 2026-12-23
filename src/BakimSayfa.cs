using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace WpMotor
{
    /// <summary>Ayarlar > Bakım: bellek boşaltma ve disk temizliği.</summary>
    partial class Ui
    {
        Action care; // sayfa açıkken göstergeleri yeniler

        void StopCare()
        {
            care = null;
            Care.Watched = false;
        }

        void Bakim()
        {
            Title(L.T("Bakım"), L.T("Belleği boşalt, gereksiz dosyaları temizle."));
            Care.Watched = true;
            Feeds.Kick(); // ilk ölçüm beklemesin

            TextBlock ram = Quiet(), note = Quiet();
            var free = new Button { Content = L.T("Şimdi boşalt") };
            free.Click += delegate
            {
                Care.Command("ram", set);
                care();
            };
            int[] limits = { 0, 80, 90 };
            Group(Item(L.T("Kullanılan bellek"),
                L.T("O an çalışmayan arka plan programlarının belleğini Windows'a geri verir. Programlar kapanmaz; kullandığında yine dolar, kazanç geçicidir."),
                Beside(ram, free)), Item(L.T("Kendiliğinden boşalt"),
                L.T("Bellek seçtiğin orana gelince, en çok 15 dakikada bir; az işe yarıyorsa daha seyrek. Tam ekranda, oyunda ve kilitliyken beklenir."),
                Combo(new[] { "Kapalı", "%80 dolunca", "%90 dolunca" }, Array.IndexOf(limits, set.RamAuto), delegate(int i)
            {
                set.RamAuto = limits[i];
                Later();
            })));

            Head(L.T("Disk temizliği"));
            var rows = new List<FrameworkElement>();
            var sizes = new Dictionary<string, TextBlock>();
            foreach (Care.Kind k in Care.Kinds)
            {
                string id = k.Id;
                var on = new CheckBox { IsChecked = set.Clean.Contains(id) };
                on.Click += delegate
                {
                    // Liste yerinde değişmez; çizim iş parçacığı da okur.
                    set.Clean = Care.Kinds.Select(delegate(Care.Kind x) { return x.Id; }).Where(delegate(string x)
                    {
                        return x == id ? on.IsChecked == true : set.Clean.Contains(x);
                    }).ToList();
                    Later();
                    Widgets.Touch();
                    eng.Nudge();
                    care();
                };
                sizes[id] = Quiet();
                FrameworkElement row = Item(L.T(k.Name), L.T(k.Desc), Beside(sizes[id], on));
                AutomationProperties.SetName(on, L.T(k.Name));
                AutomationProperties.SetHelpText(on, L.T(k.Desc));
                rows.Add(row);
            }
            var look = new Button { Content = L.T("Yeniden tara"), Margin = new Thickness(0, 0, 8, 0) };
            look.Click += delegate
            {
                Care.Look();
                care();
            };
            var clean = new Button { Content = L.T("Temizle"), Style = (Style)w.FindResource("Ana") };
            clean.Click += delegate
            {
                Care.Ask(set.Clean, delegate(Care.Offer o)
                {
                    InWindow(delegate { Offered(o, false); });
                });
                care();
            };
            rows.Add(Item(L.T("Seçilenler"), L.T("Dosyalar kalıcı olarak silinir. Kullanımda olanlar yerinde kalır."), Beside(note, look, clean)));
            Group(rows.ToArray());

            var open = new Button { Content = L.T("Aç") };
            open.Click += delegate { Links.Start("ms-settings:storagesense"); };
            FrameworkElement more = Item(L.T("Windows depolama ayarları"),
                L.T("Güncelleme artıkları gibi yönetici izni isteyen dosyalar oradan silinir."), open);
            Group(more);
            AutomationProperties.SetLiveSetting(note, AutomationLiveSetting.Polite);
            AutomationProperties.SetLiveSetting(ram, AutomationLiveSetting.Off);

            care = delegate
            {
                Care.Info i = Care.Now;
                bool rest = Care.Job == "";
                ram.Text = Care.Job == "ram" ? L.T("Boşaltılıyor…") : Care.RamNote ?? (i.RamTotal == 0 ? L.T("Ölçülüyor…")
                    : L.F("{0} / {1} GB", i.RamUsed.ToString("0.0", L.Culture), Math.Round(i.RamTotal)));
                foreach (KeyValuePair<string, TextBlock> s in sizes)
                    s.Value.Text = Care.Found == null ? "…" : Care.Size(Care.Sum(new[] { s.Key }));
                long sum = Care.Sum(set.Clean);
                note.Text = Care.Job == "tara" ? L.T("Taranıyor…") : Care.Job == "sil" ? L.T("Siliniyor…") : Care.DiskNote ?? Care.Size(sum);
                free.IsEnabled = look.IsEnabled = rest;
                clean.IsEnabled = rest && sum > 0;
            };
            care();
        }

        /// <summary>Onay kutusu; testlerde değiştirilir.</summary>
        internal Func<string, bool> Confirm;

        /// <summary>Taze taramanın sonucunu sorar; yalnızca burada yazılanlar silinir.</summary>
        void Offered(Care.Offer o, bool again)
        {
            string names = string.Join("\n", Care.Kinds.Where(delegate(Care.Kind k)
            {
                return o.Sizes.ContainsKey(k.Id);
            }).Select(delegate(Care.Kind k) { return "• " + L.T(k.Name) + ", " + Care.Size(o.Sizes[k.Id]); }).ToArray());
            string text = (again ? L.T("Geri dönüşüm kutusu bu arada değişti.") + " " : "") + L.F("Bunlar kalıcı olarak silinsin mi?\n\n{0}", names);
            bool ok = Confirm != null ? Confirm(text) : MessageBox.Show(w, text, "WP MOTOR", MessageBoxButton.YesNo, MessageBoxImage.Warning,
                MessageBoxResult.No) == MessageBoxResult.Yes;
            if (ok)
                Care.Clean(o, delegate(Care.Offer n)
                {
                    InWindow(delegate { Offered(n, true); });
                });
            if (care != null) care();
        }

        TextBlock Quiet()
        {
            return new TextBlock { Foreground = Br("Soluk"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) };
        }

        static StackPanel Beside(params FrameworkElement[] parts)
        {
            var p = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (FrameworkElement f in parts) p.Children.Add(f);
            return p;
        }
    }
}
