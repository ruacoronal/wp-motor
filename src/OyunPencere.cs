using System;
using WF = System.Windows.Forms;

namespace WpMotor
{
    /// <summary>
    /// Oynarken klavyeyi alan görünmez pencere. Duvar kağıdı simgelerin altında durduğu için odak alamaz;
    /// genel bir klavye kancası yerine bu pencere kullanılır, böylece başka uygulamalara yazılanlar hiç okunmaz.
    /// </summary>
    sealed class GameWindow : WF.Form
    {
        readonly Engine eng;

        public GameWindow(Engine e, MonitorInfo m)
        {
            eng = e;
            Text = "WP MOTOR";
            FormBorderStyle = WF.FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = WF.FormStartPosition.Manual;
            Opacity = 0;
            Bounds = new System.Drawing.Rectangle(m.R.L, m.R.T, 1, 1);
            Deactivate += delegate { eng.PauseGame(); };
        }

        protected override WF.CreateParams CreateParams
        {
            get
            {
                WF.CreateParams p = base.CreateParams;
                p.ExStyle |= 0x80; // araç penceresi: Alt+Tab listesinde görünmez
                return p;
            }
        }

        protected override void WndProc(ref WF.Message m)
        {
            if (m.Msg == 0x100 || m.Msg == 0x101)
            {
                bool down = m.Msg == 0x100, repeat = down && (m.LParam.ToInt64() & 0x40000000) != 0;
                if (!repeat) eng.GameKey(m.WParam.ToInt32(), down);
                return;
            }
            base.WndProc(ref m);
        }
    }

    partial class Ui
    {
        GameWindow game;

        void GameEvents()
        {
            eng.GameFocus += delegate(MonitorInfo m)
            {
                UiRun(delegate
                {
                    if (game == null) game = new GameWindow(eng, m);
                    game.Location = new System.Drawing.Point(m.R.L, m.R.T);
                    if (!game.Visible) game.Show();
                    BringForward(game.Handle);
                });
            };
            eng.GameClosed += delegate
            {
                UiRun(delegate
                {
                    if (game == null) return;
                    GameWindow g = game;
                    game = null;
                    g.Dispose();
                });
            };
        }
    }
}
