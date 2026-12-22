using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Automation;

namespace WpMotor
{
    /// <summary>
    /// Çalan medyanın sekmesini tarayıcıda öne alır. Tarayıcılar görünmeyen sekmeyi çizmediği için canlı görüntü ancak sekme
    /// öndeyken alınabilir. Yalnızca sekme adları okunur, sayfa içeriğine inilmez.
    /// </summary>
    static class Tabs
    {
        const int Limit = 3000;

        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int how);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out int pid);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);

        public static void Reveal(Music.Info i)
        {
            if (i == null) return;
            var t = new Thread(delegate()
            {
                ThreadName.Set("sekme");
                try { Go(i); }
                catch (ElementNotAvailableException) { } // pencere bu arada kapandı
                catch (COMException) { }
                catch (InvalidOperationException) { }
            }) { IsBackground = true };
            t.SetApartmentState(ApartmentState.MTA);
            t.Start();
        }

        static void Go(Music.Info i)
        {
            bool whole;
            IntPtr h = Players.Find(i, out whole); // zaten görünen pencere
            if (h == IntPtr.Zero)
                foreach (IntPtr b in Windows())
                {
                    AutomationElement tab = FindTab(b, i.Title);
                    if (tab == null) continue;
                    object p;
                    if (tab.TryGetCurrentPattern(SelectionItemPattern.Pattern, out p))
                        ((SelectionItemPattern)p).Select();
                    else if (tab.TryGetCurrentPattern(InvokePattern.Pattern, out p)) ((InvokePattern)p).Invoke();
                    h = b;
                    break;
                }
            if (h == IntPtr.Zero) return;
            if (Win.IsIconic(h)) ShowWindow(h, 9);
            SetForegroundWindow(h);
        }

        static List<IntPtr> Windows()
        {
            var l = new List<IntPtr>();
            Win.EnumWindows(delegate(IntPtr h, IntPtr x)
            {
                int cloaked, pid;
                if (!Win.IsWindowVisible(h) || GetWindowText(h, new StringBuilder(4), 4) == 0) return true;
                if (Win.DwmGetWindowAttribute(h, 14, out cloaked, 4) == 0 && cloaked != 0) return true;
                GetWindowThreadProcessId(h, out pid);
                try { using (Process p = Process.GetProcessById(pid)) if (Players.IsBrowser(p.ProcessName)) l.Add(h); }
                catch (ArgumentException) { }
                return true;
            }, IntPtr.Zero);
            return l;
        }

        internal static AutomationElement FindTab(IntPtr window, string title)
        {
            var walk = TreeWalker.ControlViewWalker;
            var todo = new Queue<AutomationElement>();
            todo.Enqueue(AutomationElement.FromHandle(window));
            for (int n = 0; todo.Count > 0 && n < Limit; n++)
            {
                AutomationElement e = todo.Dequeue();
                for (AutomationElement k = walk.GetFirstChild(e); k != null; k = walk.GetNextSibling(k))
                {
                    ControlType t = k.Current.ControlType;
                    if (t == ControlType.Document) continue;
                    if (t != ControlType.TabItem) todo.Enqueue(k);
                    else if (Players.Mentions(k.Current.Name, title)) return k;
                }
            }
            return null;
        }
    }
}
