using System;
using System.Collections.Generic;
using System.Linq;

namespace WpMotor
{
    /// <summary>Kullanıcının adlandırdığı sahne sırası.</summary>
    public class Playlist
    {
        public const int MaxItems = 500;
        public static readonly int[] Times = { 1, 5, 10, 15, 30, 60, 120, 240, 1440 };
        public string Id = WidgetCfg.NewId(), Name = "";
        public List<string> Items = new List<string>();
        public int Minutes = 15;
        public bool Random;
        /// <summary>Geçiş türü; -1 genel ayar.</summary>
        public int Fade = -1;

        public Playlist Copy()
        {
            return new Playlist { Id = Id, Name = Name, Items = new List<string>(Items), Minutes = Minutes, Random = Random, Fade = Fade };
        }

        /// <summary>
        /// Şu anki sahneden sonraki. Sırayla: listede sonra gelen. Karışık: torbadan; torba bitmeden hiçbir sahne yinelenmez.
        /// Gösterilemeyen (silinmiş, dosyası kaybolmuş) sahneler atlanır. Geçilecek başka sahne yoksa null.
        /// </summary>
        internal string After(string now, Queue<string> bag, Random rnd, Func<string, bool> ok)
        {
            if (!Random)
            {
                int at = Items.IndexOf(now);
                for (int i = 1; i <= Items.Count; i++)
                {
                    string id = Items[(at + i) % Items.Count];
                    if (id != now && ok(id)) return id;
                }
                return null;
            }
            for (int turn = 0; turn < 2; turn++)
            {
                while (bag.Count > 0)
                {
                    string id = bag.Dequeue();
                    if (id != now && Items.Contains(id) && ok(id)) return id;
                }
                foreach (string id in Items.Distinct().OrderBy(delegate(string q) { return rnd.Next(); }))
                    bag.Enqueue(id);
            }
            return null;
        }
    }

    /// <summary>Sahnenin kendiliğinden nasıl değiştiği.</summary>
    public static class Rotations
    {
        public const int Off = 0, Shuffle = 1, Day = 2, Lists = 3, Rules = 4;
        public static readonly string[] Names = { "Kapalı", "Sırayla", "Güne göre", "Çalma listesi", "Kurallara göre" };
    }

    /// <summary>Sahne geçişleri. Sıra, Engine.cs içindeki BlitFs'in uKind değeridir.</summary>
    public static class Fades
    {
        public const int Random = 6;
        public static readonly string[] Names = { "Yumuşak", "Karartarak", "Silerek", "Daire", "Kaydırarak", "Tanecikli", "Rastgele" };
    }
}
