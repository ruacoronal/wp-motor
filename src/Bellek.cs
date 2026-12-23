using System;
using System.Runtime;
using System.Runtime.InteropServices;
using System.Threading;

namespace WpMotor
{
    /// <summary>
    /// Bir kez kullanılıp bırakılan sayfaları (açılış kodu, sürücünün derleyicisi, kapanan pencere) Windows'a geri verir. Düzenli çağrılmaz:
    /// kullanılan sayfalar zaten hemen geri gelir, sürekli boşaltmak yalnızca işlemci harcardı.
    /// </summary>
    static class Memory
    {
        [DllImport("kernel32.dll")] static extern bool SetProcessWorkingSetSize(IntPtr process, IntPtr min, IntPtr max);
        [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
        static Timer later;

        /// <summary>Verilen süre sonra bir kez boşaltır; bu arada yeniden istenirse süre baştan başlar.</summary>
        public static void RestSoon(int seconds)
        {
            Timer t = new Timer(delegate { Rest(); }, null, seconds * 1000, Timeout.Infinite), old = Interlocked.Exchange(ref later, t);
            if (old != null) old.Dispose();
        }

        /// <summary>Bekleyen boşaltmadan vazgeçer; pencere yeniden açıldıysa sayfaları hemen geri istenir.</summary>
        public static void Keep()
        {
            Timer old = Interlocked.Exchange(ref later, null);
            if (old != null) old.Dispose();
        }

        public static bool Rest()
        {
            GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            return SetProcessWorkingSetSize(GetCurrentProcess(), new IntPtr(-1), new IntPtr(-1));
        }
    }
}
