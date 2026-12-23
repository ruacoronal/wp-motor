using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;

namespace WpMotor
{
    /// <summary>Genel klavye kısayolu: "Ctrl+Alt+F9" gibi yazılır, ayar dosyasında da böyle durur.</summary>
    public static class Shortcut
    {
        /// <summary>Kısayol atanabilen işler. Sıra, Windows'a verilen numaradır (1'den başlar).</summary>
        public static readonly string[] Ids = { "durakla", "sonraki", "widget", "pencere" };
        public static readonly string[] Names = { "Duraklat ve sürdür", "Sonraki sahne", "Widget'ları gizle ve göster", "Pencereyi aç" };

        /// <summary>Windows'un sanal tuş kodu ve değiştirici bitleri; geçersizse false.</summary>
        public static bool Parse(string text, out uint mods, out uint key)
        {
            mods = key = 0;
            string[] p = (text ?? "").Split('+');
            for (int i = 0; i < p.Length - 1; i++)
            {
                uint m = p[i] == "Alt" ? 1u : p[i] == "Ctrl" ? 2u : p[i] == "Shift" ? 4u : p[i] == "Win" ? 8u : 0;
                if (m == 0 || (mods & m) != 0) return false;
                mods |= m;
            }
            Key k;
            if (!Enum.TryParse(p[p.Length - 1], false, out k) || p[p.Length - 1].All(char.IsDigit)) return false;
            key = (uint)KeyInterop.VirtualKeyFromKey(k);
            return key != 0 && Allowed(mods, k);
        }

        /// <summary>
        /// Kısayol bütün programlardan alınır. Ctrl+C, Alt+F4 gibi tek değiştiricili tuşlar programların kendisinindir; iki değiştirici gerekir.
        /// </summary>
        static bool Allowed(uint mods, Key k)
        {
            if (k == Key.None || k >= Key.LeftShift && k <= Key.RightAlt || k == Key.LWin || k == Key.RWin || k == Key.System)
                return false;
            uint m = mods & 15;
            return (m & 11) != 0 && (m & m - 1) != 0 || k >= Key.F13 && k <= Key.F24;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int ToUnicodeEx(uint key, uint scan, byte[] state, [Out] char[] to, int size, uint flags, IntPtr layout);
        [DllImport("user32.dll")] static extern uint MapVirtualKeyEx(uint code, uint kind, IntPtr layout);
        [DllImport("user32.dll")] static extern IntPtr GetKeyboardLayout(uint thread);

        /// <summary>Ctrl+Alt, AltGr ile aynıdır: Türkçe klavyede Ctrl+Alt+Q "@" yazar. Karakter yazan tuşlar alınmaz.</summary>
        internal static bool Writes(string keys)
        {
            uint mods, key;
            if (!Parse(keys, out mods, out key) || (mods & 11) != 3) return false;
            var s = new byte[256];
            s[0x10] = (byte)((mods & 4) != 0 ? 0x80 : 0);
            s[0x11] = s[0x12] = 0x80;
            IntPtr layout = GetKeyboardLayout(0);
            var c = new char[8];
            int n = ToUnicodeEx(key, MapVirtualKeyEx(key, 0, layout), s, c, c.Length, 4, layout); // 4: klavyenin durumu değişmez
            return n < 0 || n > 0 && !char.IsControl(c[0]);
        }

        /// <summary>Ayarlar yüklenirken kullanılan denetim; klavye düzenine bağlı olmasın diye testlerde değiştirilir.</summary>
        internal static Func<string, bool> Types = Writes;

        public static string Of(ModifierKeys m, Key k)
        {
            string s = ((m & ModifierKeys.Control) != 0 ? "Ctrl+" : "") + ((m & ModifierKeys.Alt) != 0 ? "Alt+" : "")
                + ((m & ModifierKeys.Shift) != 0 ? "Shift+" : "") + ((m & ModifierKeys.Windows) != 0 ? "Win+" : "") + k;
            uint a, b;
            return Parse(s, out a, out b) ? s : null;
        }

        /// <summary>Ekranda görünen hali: "D1" yerine "1".</summary>
        public static string Show(string s)
        {
            int cut = s.LastIndexOf('+') + 1;
            string k = s.Substring(cut);
            return s.Substring(0, cut) + (k.Length == 2 && k[0] == 'D' && char.IsDigit(k[1]) ? k.Substring(1) : k);
        }
    }

    partial class Ui
    {
        readonly Dictionary<string, TextBlock> keyNotes = new Dictionary<string, TextBlock>();

        void ShortcutRows()
        {
            Head(L.T("Klavye kısayolları"));
            keyNotes.Clear();
            var rows = new List<FrameworkElement>();
            for (int i = 0; i < Shortcut.Ids.Length; i++)
                rows.Add(ShortcutRow(Shortcut.Ids[i], L.T(Shortcut.Names[i])));
            Group(rows.ToArray());
            HotkeyCheck();
        }

        FrameworkElement ShortcutRow(string id, string name)
        {
            string now;
            set.Shortcuts.TryGetValue(id, out now);
            var box = new TextBox
            {
                Style = (Style)w.FindResource("Girdi"), Width = 190, IsReadOnly = true, IsReadOnlyCaretVisible = false,
                TextAlignment = TextAlignment.Center, Text = now == null ? L.T("Yok") : Shortcut.Show(now)
            };
            Action<string> put = null;
            var clear = Small(L.T("Kaldır"), name + ", " + L.T("Kaldır"), null, delegate { put(null); });
            clear.Visibility = now == null ? Visibility.Hidden : Visibility.Visible;
            var note = new TextBlock
            {
                Foreground = Br("Hata"), FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(18, -6, 18, 10),
                Visibility = Visibility.Collapsed
            };
            AutomationProperties.SetLiveSetting(note, AutomationLiveSetting.Polite);
            keyNotes[id] = note;
            put = delegate(string s)
            {
                PutShortcut(id, s);
                box.Text = s == null ? L.T("Yok") : Shortcut.Show(s);
                clear.Visibility = s == null ? Visibility.Hidden : Visibility.Visible;
            };
            box.GotKeyboardFocus += delegate { if (!set.Shortcuts.ContainsKey(id)) box.Text = L.T("Tuşlara bas"); };
            box.LostKeyboardFocus += delegate { if (!set.Shortcuts.ContainsKey(id)) box.Text = L.T("Yok"); };
            box.PreviewKeyDown += delegate(object s, KeyEventArgs e)
            {
                Key k = e.Key == Key.System ? e.SystemKey : e.Key;
                ModifierKeys m = Keyboard.Modifiers;
                if (k == Key.Tab || m == ModifierKeys.Alt && k == Key.F4) return; // klavyeyle gezilebilsin, pencere kapatılabilsin
                e.Handled = true;
                if (m == ModifierKeys.None && (k == Key.Delete || k == Key.Back))
                {
                    put(null);
                    return;
                }
                string keys = Shortcut.Of(m, k);
                bool modifier = k >= Key.LeftShift && k <= Key.RightAlt || k == Key.LWin || k == Key.RWin;
                if (keys == null && !modifier)
                    KeyNote(note, L.T("Ctrl, Alt, Shift ve Win'den ikisini birlikte kullan, örneğin Ctrl+Alt+F9. Tek başına Ctrl'lü kısayollar programların kendisinindir."));
                if (keys == null) return;
                if (Shortcut.Writes(keys))
                {
                    KeyNote(note, L.F("{0} klavyende bir karakter yazıyor, başka bir tuş seç.", Shortcut.Show(keys)));
                    return;
                }
                string other = set.Shortcuts.Where(delegate(KeyValuePair<string, string> q) { return q.Key != id && q.Value == keys;
                    }) .Select(delegate(KeyValuePair<string, string> q)
                {
                    return q.Key;
                }).FirstOrDefault();
                if (other == null) put(keys);
                else
                    KeyNote(note, L.F("{0} zaten “{1}” için kullanılıyor.", Shortcut.Show(keys),
                        L.T(Shortcut.Names[Array.IndexOf(Shortcut.Ids, other)])));
            };
            clear.Margin = new Thickness(0, 0, 8, 0);
            var line = Line(clear, box);
            FrameworkElement row = Item(name, null, line);
            AutomationProperties.SetName(box, name);
            AutomationProperties.SetHelpText(box, L.T("Yeni kısayol için tuşlara birlikte bas. Silmek için Delete."));
            var all = new StackPanel();
            all.Children.Add(row);
            all.Children.Add(note);
            return all;
        }

        static void KeyNote(TextBlock t, string text)
        {
            t.Text = text ?? "";
            t.Visibility = text == null ? Visibility.Collapsed : Visibility.Visible;
        }

        void PutShortcut(string id, string keys)
        {
            var d = new Dictionary<string, string>(set.Shortcuts); // motor eskisini okuyor olabilir
            if (keys == null) d.Remove(id);
            else d[id] = keys;
            set.Shortcuts = d;
            Later();
            HotkeyCheck();
        }

        /// <summary>Motor kısayolları bir saniye içinde kaydeder; başka programın tuttuğu varsa satırında yazar.</summary>
        void HotkeyCheck()
        {
            System.Windows.Threading.DispatcherTimer t = null;
            t = Timer(1300, delegate
            {
                t.Stop();
                string[] taken = eng.HotkeysTaken;
                foreach (KeyValuePair<string, TextBlock> q in keyNotes)
                {
                    string now;
                    set.Shortcuts.TryGetValue(q.Key, out now);
                    KeyNote(q.Value, now != null && taken.Contains(q.Key) ? L.F("{0} başka bir uygulamada kullanılıyor.", Shortcut.Show(now)) : null);
                }
            });
            t.Start();
        }
    }
}
