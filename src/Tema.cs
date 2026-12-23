using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using Drawing = System.Drawing;

namespace WpMotor
{
    /// <summary>
    /// Pencerenin ve menülerin açık ya da koyu görünümü. pencere.xaml koyu renklerle yazılıdır; açık temada her renk
    /// aşağıdaki karşılığıyla değiştirilir. Duvar kağıdının ve widget'ların görünümü bundan etkilenmez.
    /// </summary>
    static class Theme
    {
        public static bool Light { get; private set; }
        /// <summary>Windows'un yüksek karşıtlık teması açık: seçilen tema yerine kullanıcının sistem renkleri kullanılır.</summary>
        public static bool Contrast { get; private set; }
        /// <summary>Testler sistem ayarını değiştirmeden dener.</summary>
        internal static Func<bool> SystemContrast = delegate { return System.Windows.Forms.SystemInformation.HighContrast; };

        /// <summary>Koyu renk -> açık temadaki karşılığı. Görsellerin üstünde duran yarı saydam zeminler ("#B0…", "#A0…") değişmez.</summary>
        internal static readonly Dictionary<string, string> Map = new Dictionary<string, string>
        {
            { "#FF131316", "#FFF6F6F8" }, { "#FFECECEE", "#FF1D1D22" }, { "#1C1C21", "#FFFFFF" }, { "#2C2C33", "#DCDCE2" }, { "#292930", "#E6E6EB" },
            { "#ECECEE", "#1D1D22" }, { "#A0A0AA", "#5C5C66" }, { "#FFA06B", "#BF4E19" }, { "#FF7B7B", "#C62828" }, { "#26262D", "#EAEAEF" },
            { "#484853", "#FFFFFF" }, { "#FFFFFF", "#1D1D22" }, { "#241309", "#FFFFFF" }, { "#3A2A20", "#FBE6DB" }, { "#3A3A43", "#C9C9D2" },
            { "#D6D6DC", "#FFFFFF" }, { "#F4F4F6", "#BF4E19" }, { "#44444E", "#BEBEC8" }, { "#33333B", "#DADAE1" }, { "#2E2E36", "#DFDFE6" },
            { "#0F0F12", "#FCFCFD" }, { "#6A6A75", "#85858F" }, { "#DADAE0", "#26262C" }, { "#8A8A95", "#6A6A75" }, { "#C8C8D0", "#3A3A42" },
            { "#FFC24A", "#EE8A1C" }, { "#FF4D5E", "#E0394C" } // ad yazısı: açık zeminde biraz koyu
        };

        /// <summary>choice: "light", "dark" ya da boş. Boşsa Windows'un uygulama teması kullanılır. Görünüm değiştiyse true döner.</summary>
        public static bool Init(string choice)
        {
            bool old = Light, was = Contrast;
            Contrast = SystemContrast();
            Light = Contrast ? Drawing.SystemColors.Window.GetBrightness() > .5f : choice == "light" || choice != "dark" && WindowsLight();
            return Light != old || Contrast != was || Contrast; // karşıtlık temaları arasında da geçilebilir
        }

        // ---- yüksek karşıtlık ----
        // Her koyu rengin görevi: z zemin, s seçili ya da üstüne gelinen zemin, y yazı ve kenar, v vurgu, u vurgunun üstündeki yazı.
        static readonly Dictionary<string, char> Role = new Dictionary<string, char>
        {
            { "#FF131316", 'z' }, { "#FFECECEE", 'y' }, { "#1C1C21", 'z' }, { "#2C2C33", 'y' }, { "#292930", 's' }, { "#ECECEE", 'y' },
            { "#A0A0AA", 'y' }, { "#FFA06B", 'v' }, { "#FF7B7B", 'y' }, { "#26262D", 'z' }, { "#484853", 's' }, { "#FFFFFF", 'y' },
            { "#241309", 'u' }, { "#3A2A20", 's' }, { "#3A3A43", 'y' }, { "#D6D6DC", 'z' }, { "#F4F4F6", 'v' }, { "#44444E", 'y' },
            { "#33333B", 's' }, { "#2E2E36", 's' }, { "#0F0F12", 'z' }, { "#6A6A75", 'y' }, { "#DADAE0", 'y' }, { "#8A8A95", 'y' },
            { "#C8C8D0", 'y' }, { "#FFC24A", 'y' }, { "#FF4D5E", 'y' }
        };

        internal static bool HasRole(string color) { return Role.ContainsKey(color.ToUpperInvariant()); }

        static Drawing.Color ColorOf(char role)
        {
            Drawing.Color back = Drawing.SystemColors.Window, mark = Drawing.SystemColors.Highlight;
            if (role == 'z') return back;
            if (role == 'v') return mark;
            if (role == 'u') return Drawing.SystemColors.HighlightText;
            if (role == 's')
                return Drawing.Color.FromArgb((back.R * 3 + mark.R) / 4, (back.G * 3 + mark.G) / 4, (back.B * 3 + mark.B) / 4);
            return Drawing.SystemColors.WindowText;
        }

        static string Hex(Drawing.Color c) { return "#FF" + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2"); }

        static bool WindowsLight()
        {
            object v = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1);
            return !(v is int) || (int)v != 0;
        }

        public static string Xaml(string xaml)
        {
            if (!Light && !Contrast) return xaml;
            return Regex.Replace(xaml, "(?<=\")#[0-9A-Fa-f]{6,8}(?=\")", delegate(Match m)
            {
                string v, k = m.Value.ToUpperInvariant();
                char r;
                if (Contrast) return Role.TryGetValue(k, out r) ? Hex(ColorOf(r)) : m.Value;
                return Map.TryGetValue(k, out v) ? v : m.Value;
            });
        }

        // ---- bildirim alanı ve sağ tık menüleri ----
        public static Drawing.Color MenuBack
        {
            get { return Contrast ? ColorOf('z') : Light ? Drawing.Color.FromArgb(252, 252, 253) : Drawing.Color.FromArgb(38, 38, 45); }
        }

        public static Drawing.Color MenuHover
        {
            get { return Contrast ? ColorOf('s') : Light ? Drawing.Color.FromArgb(230, 230, 236) : Drawing.Color.FromArgb(62, 62, 72); }
        }

        public static Drawing.Color MenuEdge
        {
            get { return Contrast ? ColorOf('y') : Light ? Drawing.Color.FromArgb(214, 214, 221) : Drawing.Color.FromArgb(64, 64, 74); }
        }

        public static Drawing.Color MenuInk
        {
            get { return Contrast ? ColorOf('y') : Light ? Drawing.Color.FromArgb(29, 29, 34) : Drawing.Color.FromArgb(236, 236, 238); }
        }

        public static Drawing.Color MenuDim
        {
            get { return Contrast ? ColorOf('y') : Light ? Drawing.Color.FromArgb(150, 150, 160) : Drawing.Color.FromArgb(120, 120, 130); }
        }

        public static Drawing.Color MenuMark
        {
            get { return Contrast ? ColorOf('v') : Light ? Drawing.Color.FromArgb(191, 78, 25) : Drawing.Color.FromArgb(255, 160, 107); }
        }
    }
}
