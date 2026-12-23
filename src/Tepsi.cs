using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Controls;
using WF = System.Windows.Forms;

namespace WpMotor
{
    /// <summary>Saatin yanındaki simgenin sağ tık menüsü: pencereyi açmadan en sık kullanılan işler.</summary>
    partial class Ui
    {
        /// <summary>Menü her açılışta o anki duruma, dile ve temaya göre baştan doldurulur.</summary>
        void TrayMenu()
        {
            WF.ContextMenuStrip m = NewMenu();
            m.Opening += delegate(object s, System.ComponentModel.CancelEventArgs e)
            {
                FillTray(m);
                e.Cancel = false;
            };
            tray.ContextMenuStrip = m;
        }

        void FillTray(WF.ContextMenuStrip m)
        {
            foreach (WF.ToolStripItem old in m.Items.Cast<WF.ToolStripItem>().ToList()) old.Dispose();
            m.Items.Clear();
            WF.ToolStripMenuItem open = Item(L.T("WP MOTOR'u aç"), false, Show);
            open.Font = new System.Drawing.Font(m.Font, System.Drawing.FontStyle.Bold);
            m.Items.Add(open);
            m.Items.Add(new WF.ToolStripSeparator());

            m.Items.Add(Item(eng.Paused ? L.T("Devam et") : L.T("Duraklat"), false, TogglePause));
            m.Items.Add(Item(L.T("Sonraki sahne"), false, delegate
            {
                eng.Next();
                Follow();
            }));
            Sub(m, L.T("Sahne seç"), SceneItems);
            Sub(m, L.T("Sahne değişimi"), delegate(WF.ToolStripItemCollection to)
            {
                Choice(to, Rotations.Names, set.Rotation, SetRotation);
            });
            m.Items.Add(new WF.ToolStripSeparator());

            Sub(m, L.T("Widget ekle"), delegate(WF.ToolStripItemCollection to)
            {
                foreach (WKind kind in WKind.All)
                {
                    WKind k = kind;
                    to.Add(Item(L.T(k.Name), false, delegate { AddWidget(k, CursorMonitor()); }));
                }
            });
            if (set.Layouts.Count > 0)
                Sub(m, L.T("Widget düzeni"), delegate(WF.ToolStripItemCollection to)
                {
                    foreach (WLayout l in set.Layouts)
                    {
                        string id = l.Id;
                        to.Add(Item(LayoutTitle(l), set.LayoutOn == id, delegate { SwitchLayout(id); }));
                    }
                });
            m.Items.Add(Item(L.T("Widget'ları gizle"), set.WHide, ToggleWidgets));
            m.Items.Add(Item(L.T("Widget'ları yerinde kilitle"), set.WLock, delegate
            {
                set.WLock = !set.WLock;
                eng.RaiseChanged();
            }));
            m.Items.Add(new WF.ToolStripSeparator());

            foreach (MonitorInfo mon in MonitorInfo.All())
            {
                string id = mon.Id;
                bool runs = set.RunsOn(id), shown = set.WidgetsOn(id);
                Sub(m, mon.Label, delegate(WF.ToolStripItemCollection to)
                {
                    to.Add(Item(L.T("Bu ekranda çalıştır"), runs, delegate { RunOn(id, !runs); }));
                    WF.ToolStripMenuItem wid = Item(L.T("Widget'ları göster"), runs && shown, delegate { ShowWidgetsOn(id, !shown); });
                    wid.Enabled = runs;
                    to.Add(wid);
                });
            }
            Sub(m, L.T("Kare hızı"), delegate(WF.ToolStripItemCollection to)
            {
                int[] fps = { -1, 30, 60, 0 };
                Choice(to, new[] { "Akıllı", "30", "60", "Ekranın hızı" }, Array.IndexOf(fps, set.Fps), delegate(int i)
                {
                    set.Fps = fps[i];
                    Later();
                    SettingsChanged();
                });
            });
            Sub(m, L.T("Tema"), delegate(WF.ToolStripItemCollection to)
            {
                string[] themes = { "", "light", "dark" };
                Choice(to, new[] { "Otomatik", "Açık", "Koyu" }, Array.IndexOf(themes, set.Theme), delegate(int i)
                {
                    SetTheme(themes[i]);
                });
            });
            m.Items.Add(new WF.ToolStripSeparator());

            m.Items.Add(Item(L.T("Ayarlar"), false, delegate
            {
                Show();
                F<RadioButton>("SekAyar").IsChecked = true;
            }));
            m.Items.Add(Item(L.T("Çıkış"), false, Quit));
        }

        void Sub(WF.ContextMenuStrip m, string title, Action<WF.ToolStripItemCollection> fill)
        {
            WF.ToolStripMenuItem s = Item(title, false, null);
            s.DropDown.Renderer = m.Renderer;
            fill(s.DropDownItems);
            m.Items.Add(s);
        }

        static void Choice(WF.ToolStripItemCollection to, string[] names, int now, Action<int> pick)
        {
            for (int i = 0; i < names.Length; i++)
            {
                int n = i;
                to.Add(Item(L.T(names[i]), i == now, delegate { pick(n); }));
            }
        }

        /// <summary>Önce favoriler, sonra kalan sahneler. Dosya isteyen boş sahneler (video) listelenmez.</summary>
        void SceneItems(WF.ToolStripItemCollection to)
        {
            string now = Current();
            List<SceneDef> all = eng.Scenes.Where(delegate(SceneDef d) { return eng.Showable(d); }).OrderByDescending(delegate(SceneDef d)
            {
                return set.Favs.Contains(d.Id);
            }).ToList();
            int favs = all.Count(delegate(SceneDef d) { return set.Favs.Contains(d.Id); });
            for (int i = 0; i < all.Count; i++)
            {
                string id = all[i].Id;
                if (i == favs && favs > 0) to.Add(new WF.ToolStripSeparator());
                to.Add(Item(all[i].Title, id == now, delegate
                {
                    set.SetScene(Slot, id);
                    Later();
                    eng.Nudge();
                    Follow();
                }));
            }
        }

        static MonitorInfo CursorMonitor()
        {
            System.Drawing.Point p = WF.Cursor.Position;
            List<MonitorInfo> all = MonitorInfo.All();
            return all.FirstOrDefault(delegate(MonitorInfo q) { return p.X >= q.R.L && p.X < q.R.R && p.Y >= q.R.T && p.Y < q.R.B; }) ?? all[0];
        }

        void SetRotation(int mode)
        {
            set.Rotation = mode;
            eng.RestartDayPlan();
            Later();
            SettingsChanged();
        }

        /// <summary>Ayarlar sayfası açıksa menüden değişen değeri göstersin.</summary>
        void SettingsChanged()
        {
            if (w == null || F<RadioButton>("SekAyar").IsChecked != true) return;
            string open = navs.First(delegate(KeyValuePair<string, RadioButton> n) { return n.Value.IsChecked == true; }).Key;
            navs[open].IsChecked = false;
            AyarSec(open);
        }
    }
}
