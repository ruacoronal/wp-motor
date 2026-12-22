using System;
using System.Collections.Generic;
using System.Threading;

namespace WpMotor
{
    /// <summary>Odak sayacı widget'larının durumu. Süre dolunca Finished olayını yollar; ekran kapalı ya da örtülüyken de işler.</summary>
    public static class FocusTimer
    {
        public class State
        {
            public bool Running, Break;
            public DateTime End;
            public TimeSpan Left;
            public int Done;
            public int Version;
        }

        static readonly object gate = new object();
        static readonly Dictionary<string, State> all = new Dictionary<string, State>();
        static Timer timer;
        /// <summary>Widget kimliği ve biten bölümün mola olup olmadığı.</summary>
        public static event Action<string, bool> Finished;

        public static TimeSpan Length(WidgetCfg c, bool rest)
        {
            WOpt o = Array.Find(WKind.Of("odak").Options, delegate(WOpt q) { return q.Key == (rest ? "mola" : "sure"); });
            int i = Math.Max(0, Math.Min(o.Items.Length - 1, c.Int(o.Key)));
            return TimeSpan.FromMinutes(int.Parse(o.Items[i].Split(' ')[0]));
        }

        /// <summary>Anlık durumun kopyası; Left her zaman kalan süredir.</summary>
        public static State Of(WidgetCfg c)
        {
            lock (gate)
            {
                State s;
                if (!all.TryGetValue(c.Id, out s)) return new State { Left = Length(c, false) };
                TimeSpan left = s.Running ? s.End - DateTime.UtcNow : s.Left;
                return new State
                {
                    Running = s.Running, Break = s.Break, End = s.End, Done = s.Done, Version = s.Version,
                    Left = left < TimeSpan.Zero ? TimeSpan.Zero : left
                };
            }
        }

        public static void Toggle(WidgetCfg c)
        {
            lock (gate)
            {
                State s;
                if (!all.TryGetValue(c.Id, out s))
                {
                    s = new State { Left = Length(c, false) };
                    all[c.Id] = s;
                }
                if (s.Running)
                {
                    s.Left = s.End - DateTime.UtcNow;
                    s.Running = false;
                }
                else
                {
                    s.End = DateTime.UtcNow + s.Left;
                    s.Running = true;
                }
                s.Version++;
                if (timer == null) timer = new Timer(delegate { Tick(); }, null, 500, 500);
            }
        }

        public static void Reset(WidgetCfg c) { lock (gate) all.Remove(c.Id); }

        /// <summary>Çalışma ile mola arasında geçer.</summary>
        public static void Skip(WidgetCfg c)
        {
            lock (gate)
            {
                State s;
                if (!all.TryGetValue(c.Id, out s))
                {
                    s = new State();
                    all[c.Id] = s;
                }
                s.Break = !s.Break;
                s.Running = false;
                s.Left = Length(c, s.Break);
                s.Version++;
            }
        }

        static void Tick()
        {
            var over = new List<KeyValuePair<string, bool>>();
            lock (gate)
            {
                bool any = false;
                foreach (KeyValuePair<string, State> q in all)
                {
                    State s = q.Value;
                    if (!s.Running) continue;
                    if (DateTime.UtcNow < s.End)
                    {
                        any = true;
                        continue;
                    }
                    over.Add(new KeyValuePair<string, bool>(q.Key, s.Break));
                    if (!s.Break) s.Done++;
                    s.Running = false;
                    s.Break = !s.Break;
                    s.Left = TimeSpan.FromSeconds(-1); // uzunluğu widget ayarı belirler; aşağıda doldurulur
                    s.Version++;
                }
                if (!any && timer != null)
                {
                    timer.Dispose();
                    timer = null;
                }
            }
            Action<string, bool> f = Finished;
            foreach (KeyValuePair<string, bool> q in over)
                if (f != null) f(q.Key, q.Value);
        }

        /// <summary>Biten bölümden sonra sıradaki bölümün süresini kurar.</summary>
        public static void Prepare(WidgetCfg c)
        {
            lock (gate)
            {
                State s;
                if (all.TryGetValue(c.Id, out s) && !s.Running && s.Left < TimeSpan.Zero)
                {
                    s.Left = Length(c, s.Break);
                    s.Version++;
                }
            }
        }
    }
}
