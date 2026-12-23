using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace WpMotor
{
    /// <summary>Sahnenin kendiliğinden değişmesi: çalma listeleri ve kurallar. Çizim iş parçacığında saniyede bir yürür.</summary>
    public partial class Engine
    {
        class Turn
        {
            public string List;
            public double At;
            public readonly Queue<string> Bag = new Queue<string>();
        }

        readonly Dictionary<string, Turn> turns = new Dictionary<string, Turn>();
        readonly Random dice = new Random();
        const double SmartWait = 2; // kısa süren değişiklik sahneyi zıplatmasın

        /// <summary>Sahnesi ayrı ayrı seçilebilen yerler: bütün ekranlar birlikteyse tek yer, değilse her ekran.</summary>
        List<string> Places()
        {
            return set.SameOnAll ? new List<string> { "*" }
                : MonitorInfo.All().Where(delegate(MonitorInfo m) { return set.RunsOn(m.Id); }).Select(delegate(MonitorInfo m)
            {
                return m.Id;
            }) .ToList();
        }

        bool Playable(string id)
        {
            SceneDef d = Find(id);
            return d != null && Showable(d);
        }

        void SyncScenes()
        {
            int mode = set.Rotation;
            if (mode == Rotations.Day) DayScene();
            else dayPart = -1;
            Playlist forced = null;
            if (mode == Rotations.Rules) forced = Choose();
            else if (smartKey != null || set.Before.Count > 0) LeaveRules();
            if (mode == Rotations.Lists || forced != null) PlayLists(forced);
            else turns.Clear();
        }

        // ---- çalma listesi ----
        Playlist ListAt(string place)
        {
            Playlist f = smartList == null ? null : set.ListOf(smartList);
            return set.Rotation == Rotations.Rules ? f : set.Rotation == Rotations.Lists ? set.ListFor(place) : null;
        }

        void PlayLists(Playlist forced)
        {
            List<string> places = Places();
            foreach (string gone in turns.Keys.Except(places).ToList()) turns.Remove(gone);
            foreach (string k in places)
            {
                Playlist p = forced ?? set.ListFor(k);
                if (p == null || p.Items.Count == 0)
                {
                    turns.Remove(k);
                    continue;
                }
                Turn t;
                string now_ = set.SceneFor(k);
                if (!turns.TryGetValue(k, out t) || t.List != p.Id)
                {
                    turns[k] = t = new Turn { List = p.Id, At = now };
                    if (!p.Items.Contains(now_) || !Playable(now_)) Step(k, p, t);
                    continue;
                }
                if (now - t.At < p.Minutes * 60) continue;
                if (!resting && play == null) Step(k, p, t);
                t.At = now;
            }
        }

        void Step(string place, Playlist p, Turn t)
        {
            string id = p.After(set.SceneFor(place), t.Bag, dice, Playable);
            if (id != null) set.AutoScene(place, id);
        }

        /// <summary>Çalma listesi çalan yerleri bir sonraki sahneye geçirir; liste çalmıyorsa false.</summary>
        bool NextInLists()
        {
            bool any = false;
            foreach (string k in Places())
            {
                Playlist p = ListAt(k);
                if (p == null || p.Items.Count == 0) continue;
                any = true;
                // Liste sırası çizim iş parçacığınındır; burada yalnızca süresi dolmuş sayılır.
                skip = true;
            }
            return any;
        }

        volatile bool skip;

        /// <summary>"Sonraki sahne" istendi: listeler süreyi beklemeden ilerler.</summary>
        void SkipLists()
        {
            if (!skip) return;
            skip = false;
            foreach (KeyValuePair<string, Turn> t in turns.ToList())
            {
                Playlist p = ListAt(t.Key);
                if (p == null) continue;
                Step(t.Key, p, t.Value);
                t.Value.At = now;
            }
        }

        // ---- kurallar ----
        volatile SmartState smart = new SmartState();
        /// <summary>Kuralların son sonucu; ayarlar sayfası nedenini bununla gösterir.</summary>
        public SmartState Smart { get { return smart; } }
        string smartKey, smartNext;
        volatile string smartList;
        double smartAt;

        Facts Look_()
        {
            float[] s = Sun(DateTime.Now);
            Forecast f = Weather.Now;
            return new Facts
            {
                Part = DayPart(s[0], s[1]), Season = Facts.SeasonOf(DateTime.Now, Weather.Lat), Sky = f == null ? -1 : Facts.SkyOf(f.Code),
                Apps = rules.Apps
            };
        }

        /// <summary>Kuralın seçtiği şey gösterilebiliyor mu: sahne duruyor ya da listede en az bir sahne var.</summary>
        bool CanPick(string pick)
        {
            if (!pick.StartsWith(SceneRule.ListMark)) return Playable(pick);
            Playlist p = set.ListOf(pick.Substring(SceneRule.ListMark.Length));
            return p != null && p.Items.Any(Playable);
        }

        /// <summary>Kazanan kuralı uygular; seçtiği bir liste ise onu döndürür.</summary>
        Playlist Choose()
        {
            List<SceneRule> all = set.SceneRules;
            Facts f = Look_();
            int win = f.Winner(all, CanPick);
            smart = new SmartState
            {
                Win = win, Holds = all.Select(f.Holds).ToArray(), NoSky = f.Sky < 0 && all.Any(delegate(SceneRule r)
                {
                    return r.Kind == "hava";
                })
            };
            string key = win < 0 ? "" : all[win].Kind + "|" + all[win].Value + "|" + all[win].Pick;
            if (key != smartNext)
            {
                smartNext = key;
                smartAt = now;
            }
            if (key != smartKey && now - smartAt >= SmartWait)
            {
                smartKey = key;
                smartList = null;
                if (win < 0) set.ReleaseScenes();
                else
                {
                    set.HoldScenes(Places());
                    string pick = all[win].Pick;
                    if (pick.StartsWith(SceneRule.ListMark)) smartList = pick.Substring(SceneRule.ListMark.Length);
                    else
                        foreach (string k in Places()) set.AutoScene(k, pick);
                }
            }
            if (win >= 0 && key == smartKey) JoinRules(set, Places(), smartList == null ? all[win].Pick : null);
            return smartList == null ? null : set.ListOf(smartList);
        }

        /// <summary>Kural sürerken bağlanan ekran: önce kendi sahnesi saklanır, sonra kuralın sahnesi gelir.</summary>
        internal static void JoinRules(Settings set, List<string> places, string pick)
        {
            foreach (string k in places.Where(delegate(string p) { return !set.Before.ContainsKey(p); }).ToList())
            {
                set.HoldScenes(new[] { k });
                if (pick != null) set.AutoScene(k, pick);
            }
        }

        void LeaveRules()
        {
            set.ReleaseScenes();
            smartKey = smartNext = null;
            smartList = null;
            smart = new SmartState();
        }

        // ---- geçiş ----
        /// <summary>Bu ekrandaki yeni geçişin türü; rastgele seçilmişse burada belirlenir.</summary>
        int FadeKind(string mon)
        {
            Playlist p = ListAt(set.SameOnAll ? "*" : mon);
            int k = p != null && p.Fade >= 0 ? p.Fade : set.Fade;
            return k == Fades.Random ? dice.Next(Fades.Random) : k;
        }
    }
}
