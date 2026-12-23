using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using WF = System.Windows.Forms;

namespace WpMotor
{
    /// <summary>Kullanıcının bilmesi gereken durumlar: pencerenin üstündeki şerit ve tepsi bildirimi. Güvenli mod da burada.</summary>
    partial class Ui
    {
        class Note
        {
            public string Id;
            public Func<string> Text, Button; // dil değişince yeniden sorulur
            public Action Act;
        }

        readonly List<Note> notes = new List<Note>();
        Action balloonAct;

        /// <summary>Şeride bir not koyar. Aynı kimlikli eski notun yerine geçer; en son gelen görünür.</summary>
        void Tell(string id, Func<string> text, Func<string> button, Action act, bool balloon)
        {
            notes.RemoveAll(delegate(Note n) { return n.Id == id; });
            notes.Add(new Note { Id = id, Text = text, Button = button, Act = act });
            Band();
            if (balloon) Balloon(text(), Show);
        }

        void Untell(string id)
        {
            if (notes.RemoveAll(delegate(Note n) { return n.Id == id; }) > 0) Band();
        }

        void Balloon(string text, Action click)
        {
            if (tray == null) return;
            balloonAct = click;
            tray.ShowBalloonTip(8000, "WP MOTOR", text, WF.ToolTipIcon.None);
        }

        void Band()
        {
            if (w == null) return;
            var b = F<Border>("Bant");
            Note n = notes.Count > 0 ? notes[notes.Count - 1] : null;
            b.Visibility = n == null ? Visibility.Collapsed : Visibility.Visible;
            if (n == null) return;
            F<TextBlock>("BantYazi").Text = n.Text();
            var act = F<Button>("BantDugme");
            act.Visibility = n.Act == null ? Visibility.Collapsed : Visibility.Visible;
            if (n.Act != null) act.Content = n.Button();
        }

        void BandButtons()
        {
            F<Button>("BantDugme").Click += delegate { notes[notes.Count - 1].Act(); };
            F<Button>("BantKapat").Click += delegate { Untell(notes[notes.Count - 1].Id); };
            Band();
        }

        // ---- güvenli mod ----
        bool safe;

        /// <summary>Ekran kartına, sese ve ağa dokunan hiçbir şey başlatılmaz; ayarlar ve sahne seçimi açılabilir.</summary>
        void SafeMode(bool automatic, Action go)
        {
            Tell("guvenli", delegate
            {
                string bad = automatic ? Culprit() : null;
                return bad != null ? L.F("“{0}” sahnesi ekrandayken çizim art arda başarısız oldu. Güvenli moddasın; başka bir sahne seçip yeniden dene.",
                    bad) : automatic ? L.T("Çizim art arda başarısız oldu. Güvenli moddasın: duvar kağıdı ve widget'lar çizilmiyor. Başka bir sahne seçip yeniden dene.")
                    : L.T("Güvenli moddasın: duvar kağıdı ve widget'lar çizilmiyor.");
            }, delegate { return L.T("Normal başlat"); }, delegate
            {
                Untell("guvenli");
                safe = false;
                StartGuard.Enter();
                go();
            }, automatic);
        }

        /// <summary>
        /// Çizim art arda çöktü ya da yeniden başlatmak da işe yaramadı. Duvar kağıdı kaldırılır ve güvenli moda geçilir: suçlu büyük
        /// olasılıkla seçili sahnedir, ama sürücü de olabilir; bu yüzden sahne değiştirilmez, seçim kullanıcıya bırakılır.
        /// </summary>
        void Halt()
        {
            if (quitting) return;
            eng.Halted = safe = true;
            StartGuard.Blame();
            SafeMode(true, delegate { eng.Halted = false; });
        }

        /// <summary>Yeni kurala uymayan kısayol sessizce kaybolmaz. Ayarlar hemen kaydedilir, bir sonraki açılışta yeniden söylenmez.</summary>
        void ShortcutNote()
        {
            if (set.Dropped.Count == 0) return;
            string list = string.Join(", ", set.Dropped.Values.Select(Shortcut.Show).ToArray());
            Tell("kisayol", delegate
            {
                return L.F("Şu klavye kısayolları kaldırıldı: {0}. Artık iki değiştirici tuş gerekiyor ve karakter yazan tuşlar kullanılamıyor.", list);
            }, delegate { return L.T("Yenisini seç"); }, delegate
            {
                Untell("kisayol");
                AyarSec("genel");
                F<RadioButton>("SekAyar").IsChecked = true;
            }, true);
            Later();
        }

        // ---- ayar dosyasının durumu ----
        void SettingsNote()
        {
            ShortcutNote();
            if (set.Loaded == Settings.LoadResult.Restored)
                Tell("ayar", delegate
                {
                    return L.T("Ayar dosyası bozulmuştu; son sağlam yedek yüklendi. Son bir günde yaptığın değişiklikler eksik olabilir.");
                }, null, null, true);
            else if (set.Loaded == Settings.LoadResult.Lost)
                Tell("ayar", delegate
                {
                    return L.T("Ayar dosyası bozulmuştu ve yedeği yoktu; ilk ayarlarla başlandı. Eski dosya veri klasöründe ayarlar.json.bozuk adıyla duruyor.");
                }, null, null, true);
            if (set.Loaded != Settings.LoadResult.Unreadable) return;
            Tell("ayar", delegate { return L.T("Ayar dosyası şu an okunamıyor. Okunana dek yaptığın değişiklikler kaydedilmez."); }, null, null,
                true);
            DispatcherTimer again = null;
            again = Timer(5000, delegate
            {
                if (dirty || !set.Retry()) return; // ayarlar gelince pencere yeniden kurulur; yazılan sahne kodu silinmesin
                again.Stop();
                Untell("ayar");
                ShortcutNote();
                Adopt();
            });
            again.Start();
        }
    }
}
