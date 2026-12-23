using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

namespace WpMotor
{
    [StructLayout(LayoutKind.Sequential)]
    public struct RECT
    {
        public int L, T, R, B;
        public int W { get { return R - L; } }
        public int H { get { return B - T; } }
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct POINT { public int X, Y; }

    [System.Security.SuppressUnmanagedCodeSecurity]
    static class Win
    {
        public delegate bool EnumProc(IntPtr h, IntPtr l);
        public delegate bool MonProc(IntPtr mon, IntPtr dc, ref RECT r, IntPtr l);
        public delegate IntPtr WndProc(IntPtr h, uint m, IntPtr w, IntPtr l);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct WNDCLASSEX
        {
            public int cbSize;
            public uint style;
            public WndProc lpfnWndProc;
            public int cbClsExtra, cbWndExtra;
            public IntPtr hInstance, hIcon, hCursor, hbrBackground;
            public string lpszMenuName, lpszClassName;
            public IntPtr hIconSm;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct MONITORINFOEX
        {
            public int cbSize;
            public RECT rcMonitor, rcWork;
            public uint dwFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string szDevice;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct DEVMODE
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
            public short dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra;
            public int dmFields;
            public int dmPositionX, dmPositionY, dmDisplayOrientation, dmDisplayFixedOutput;
            public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
            public short dmLogPixels;
            public int dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency;
            public int a, b, c, d, e, f, g, h;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct MSG
        {
            public IntPtr hwnd;
            public uint message;
            public IntPtr w, l;
            public uint time;
            public POINT pt;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct POWERSTATUS
        {
            public byte AC, Flag, Percent, Saver;
            public int Life, FullLife;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern ushort RegisterClassEx(ref WNDCLASSEX c);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern IntPtr CreateWindowEx(uint ex, string cls, string name, uint style, int x, int y, int w, int h, IntPtr parent,
            IntPtr menu, IntPtr inst, IntPtr p);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr DefWindowProc(IntPtr h, uint m, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] public static extern bool DestroyWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern int GetMessage(out MSG m, IntPtr h, uint a, uint b);
        [DllImport("user32.dll")] public static extern bool TranslateMessage(ref MSG m);
        [DllImport("user32.dll")] public static extern IntPtr DispatchMessage(ref MSG m);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string c, string n);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr p, IntPtr after, string c, string n);
        [DllImport("user32.dll")] public static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, IntPtr l, uint flags, uint ms,
            out IntPtr res);
        [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc p, IntPtr l);
        [DllImport("user32.dll")] public static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, MonProc p, IntPtr l);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool GetMonitorInfo(IntPtr m, ref MONITORINFOEX i);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool EnumDisplaySettings(string dev, int mode, ref DEVMODE m);
        [DllImport("user32.dll")] public static extern IntPtr SetParent(IntPtr c, IntPtr p);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] public static extern IntPtr GetWindowLongPtr(IntPtr h, int i);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] public static extern IntPtr SetWindowLongPtr(IntPtr h, int i, IntPtr v);
        [DllImport("user32.dll")] public static extern bool SetLayeredWindowAttributes(IntPtr h, uint key, byte alpha, uint flags);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint f);
        [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int c);
        [DllImport("user32.dll")] public static extern int MapWindowPoints(IntPtr from, IntPtr to, ref RECT r, int n);
        [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] public static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("kernel32.dll")] public static extern bool CloseHandle(IntPtr h);
        [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
        [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int k);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(POINT p);
        [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr h, uint f);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll")] public static extern IntPtr RegisterPowerSettingNotification(IntPtr h, ref Guid g, int flags);
        [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int a, out RECT r, int sz);
        [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int a, out int r, int sz);
        [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int sz);
        [DllImport("kernel32.dll")] public static extern bool GetSystemPowerStatus(out POWERSTATUS s);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr GetModuleHandle(string n);
        [DllImport("kernel32.dll")] public static extern bool AttachConsole(int pid);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr CreateWaitableTimerEx(IntPtr a, string n, uint f,
            uint acc);
        [DllImport("kernel32.dll")] public static extern bool SetWaitableTimer(IntPtr h, ref long due, int period, IntPtr cb, IntPtr arg,
            bool resume);
        [DllImport("kernel32.dll")] public static extern uint WaitForSingleObject(IntPtr h, uint ms);

        public static string ClassOf(IntPtr h)
        {
            var s = new StringBuilder(128);
            GetClassName(h, s, 128);
            return s.ToString();
        }

        public static long Ex(IntPtr h) { return GetWindowLongPtr(h, -20).ToInt64(); }
    }

    public class MonitorInfo
    {
        /// <summary>Ekranın kalıcı kimliği (Ekran.cs); okunamazsa Dev ile aynıdır.</summary>
        public string Id;
        /// <summary>Windows'un o anki adı (\\.\DISPLAY1) ve ekranın model adı.</summary>
        public string Dev, Model = "";
        public RECT R;
        /// <summary>Görev çubuğunun üst kenarı, ekranın üstünden piksel olarak.</summary>
        public int Bottom;
        public bool Primary;
        public int Hz;
        public string Label;
        /// <summary>Ana ekran. Hiç ekran okunamadıysa (uzak masaüstü geçişi, kapalı kapak) yer tutan bir ekran; program bu yüzden kapanmaz.</summary>
        public static MonitorInfo Main(List<MonitorInfo> l)
        {
            return l.Find(delegate(MonitorInfo m) { return m.Primary; })
                ?? (l.Count > 0 ? l[0] : new MonitorInfo { Id = "", Dev = "", Label = "", Hz = 60, Bottom = 1040, Primary = true,
                R = new RECT { R = 1920, B = 1080 } });
        }

        static volatile List<MonitorInfo> cached;
        static int cachedAt;
        /// <summary>Ekran düzeni değişince çağrılır; sonraki All() yeniden sorar.</summary>
        public static void Forget()
        {
            ids = null;
            cached = null;
        }

        static volatile Dictionary<string, KeyValuePair<string, string>> ids;
        static string idsFor;
        static int idsAt, idsTries;
        /// <summary>
        /// Kimliği okunamayan ekran kaldıysa iki saniye arayla, en çok on kez yeniden sorulur. Uyanırken ya da ekran takılırken sorgu
        /// geçici olarak başarısız olabilir; kimliği hiç olmayan ekranlar (uzak masaüstü) içinse sorgu sürüp gitmez.
        /// </summary>
        internal static bool AskAgain(bool missing, int tries, int ms) { return missing && tries < 10 && (uint)ms >= 2000; }
        /// <summary>Kimlikleri okur; testler değiştirir.</summary>
        internal static Func<Dictionary<string, KeyValuePair<string, string>>> ReadIds = DisplayIds.Read;
        /// <summary>Önce okunamayan bir kimlik sonradan bulundu: ayarlar artık o ekranla eşleşir.</summary>
        public static event Action Identified;
        /// <summary>Bağlı ekranlar, soldan sağa. Yarım saniye önbellekte tutulur; dönen liste değiştirilmez.</summary>
        public static List<MonitorInfo> All()
        {
            List<MonitorInfo> l = cached;
            if (l != null && unchecked(Environment.TickCount - cachedAt) < 500) return l;
            l = Read();
            cachedAt = Environment.TickCount;
            cached = l;
            return l;
        }

        static List<MonitorInfo> Read()
        {
            var l = new List<MonitorInfo>();
            Win.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, delegate(IntPtr m, IntPtr dc, ref RECT r, IntPtr p)
            {
                var i = new Win.MONITORINFOEX();
                i.cbSize = Marshal.SizeOf(typeof(Win.MONITORINFOEX));
                if (Win.GetMonitorInfo(m, ref i))
                {
                    var d = new Win.DEVMODE();
                    d.dmSize = (short)Marshal.SizeOf(typeof(Win.DEVMODE));
                    int hz = 60;
                    if (Win.EnumDisplaySettings(i.szDevice, -1, ref d) && d.dmDisplayFrequency > 20)
                        hz = d.dmDisplayFrequency;
                    l.Add(new MonitorInfo { Id = i.szDevice, Dev = i.szDevice, R = i.rcMonitor, Bottom = i.rcWork.B - i.rcMonitor.T,
                        Primary = (i.dwFlags & 1) != 0, Hz = hz });
                }
                return true;
            }, IntPtr.Zero);
            l.Sort(delegate(MonitorInfo a, MonitorInfo b) { return a.R.L != b.R.L ? a.R.L.CompareTo(b.R.L) : a.R.T.CompareTo(b.R.T); });
            // Kimlik sorgusu ağırca olduğu için yalnızca ekran düzeni değişince yinelenir.
            string layout = string.Join("|", l.ConvertAll(delegate(MonitorInfo m) { return m.Dev; }).ToArray());
            var map = ids;
            bool first = map == null || idsFor != layout;
            Func<Dictionary<string, KeyValuePair<string, string>>, int> known = delegate(Dictionary<string, KeyValuePair<string, string>> q)
            {
                return l.FindAll(delegate(MonitorInfo m) { return q.ContainsKey(m.Dev); }).Count;
            };
            if (first || AskAgain(known(map) < l.Count, idsTries, unchecked(Environment.TickCount - idsAt)))
            {
                int before = first ? l.Count : known(map);
                idsTries = first ? 0 : idsTries + 1;
                idsAt = Environment.TickCount;
                idsFor = layout;
                var got = ReadIds();
                if (first || known(got) > before) ids = map = got;
                Action a = Identified;
                if (known(map) > before && a != null) a();
            }
            foreach (MonitorInfo m in l)
            {
                KeyValuePair<string, string> v;
                if (!map.TryGetValue(m.Dev, out v)) continue;
                m.Id = v.Key;
                m.Model = v.Value;
            }
            for (int k = 0; k < l.Count; k++)
                l[k].Label = L.T("Ekran ") + (k + 1) + (l[k].Primary && l.Count > 1 ? L.T(" (ana)") : "");
            return l;
        }
    }

    [System.Security.SuppressUnmanagedCodeSecurity]
    static class GL
    {
        const string D = "opengl32.dll";
        [StructLayout(LayoutKind.Sequential)]
        public struct PFD
        {
            public ushort nSize, nVersion;
            public uint dwFlags;
            public byte iPixelType, cColorBits, r, rs, g, gs, b, bs, a, ash, acc, ar, ag, ab, aa, cDepthBits, cStencilBits, aux, layer, res;
            public uint lm, vm, dm;
        }

        [DllImport("gdi32.dll")] public static extern int ChoosePixelFormat(IntPtr dc, ref PFD p);
        [DllImport("gdi32.dll")] public static extern bool SetPixelFormat(IntPtr dc, int f, ref PFD p);
        [DllImport("gdi32.dll")] public static extern bool SwapBuffers(IntPtr dc);
        [DllImport(D)] public static extern IntPtr wglCreateContext(IntPtr dc);
        [DllImport(D)] public static extern bool wglMakeCurrent(IntPtr dc, IntPtr rc);
        [DllImport(D)] static extern IntPtr wglGetCurrentDC();
        [DllImport(D)] static extern IntPtr wglGetCurrentContext();
        /// <summary>Bağlam zaten o penceredeyse dokunmaz: sürücü boş geçişte bile kuyruğu boşaltır.</summary>
        public static bool Use(IntPtr dc, IntPtr rc) { return wglGetCurrentDC() == dc && wglGetCurrentContext() == rc || wglMakeCurrent(dc, rc); }
        [DllImport(D)] public static extern bool wglDeleteContext(IntPtr rc);
        [DllImport(D, CharSet = CharSet.Ansi)] public static extern IntPtr wglGetProcAddress(string n);
        [DllImport(D)] public static extern void glClear(uint m);
        [DllImport(D)] public static extern void glClearColor(float r, float g, float b, float a);
        [DllImport(D)] public static extern void glViewport(int x, int y, int w, int h);
        [DllImport(D)] public static extern void glGenTextures(int n, out uint t);
        [DllImport(D)] public static extern void glDeleteTextures(int n, ref uint t);
        [DllImport(D)] public static extern void glBindTexture(uint t, uint id);
        [DllImport(D)] public static extern void glTexImage2D(uint t, int l, int fi, int w, int h, int b, uint f, uint ty, IntPtr d);
        [DllImport(D)] public static extern void glTexSubImage2D(uint t, int l, int x, int y, int w, int h, uint f, uint ty, IntPtr d);
        [DllImport(D)] public static extern void glTexParameteri(uint t, uint n, int v);
        [DllImport(D)] public static extern void glDrawArrays(uint m, int f, int c);
        [DllImport(D)] public static extern void glEnable(uint c);
        [DllImport(D)] public static extern void glDisable(uint c);
        [DllImport(D)] public static extern void glBlendFunc(uint a, uint b);
        [DllImport(D)] public static extern void glReadPixels(int x, int y, int w, int h, uint f, uint t, IntPtr d);
        [DllImport(D)] public static extern void glPixelStorei(uint p, int v);
        [DllImport(D)] public static extern IntPtr glGetString(uint n);
        [DllImport(D)] public static extern uint glGetError();
        [DllImport(D)] public static extern void glFlush();
        [DllImport(D)] public static extern void glFinish();

        public delegate void V_u(uint a);
        public delegate void V_uu(uint a, uint b);
        public delegate uint U_u(uint a);
        public delegate uint U_();
        public delegate void V_nu(int n, out uint a);
        public delegate void V_nru(int n, ref uint a);
        public delegate void DSrc(uint s, int n, string[] src, int[] len);
        public delegate void DGetiv(uint s, uint p, out int v);
        public delegate void DLog(uint s, int max, out int len, StringBuilder log);
        public delegate int DLoc(uint p, [MarshalAs(UnmanagedType.LPStr)] string n);
        public delegate void U1i(int l, int a);
        public delegate void U1f(int l, float a);
        public delegate void U2f(int l, float a, float b);
        public delegate void U3f(int l, float a, float b, float c);
        public delegate void U4f(int l, float a, float b, float c, float d);
        public delegate void Ufv(int l, int n, float[] v);
        public delegate void DFbTex(uint t, uint a, uint tt, uint tex, int l);
        public delegate void DBufData(uint t, IntPtr sz, IntPtr d, uint u);
        public delegate IntPtr DMap(uint t, uint a);
        public delegate bool B_u(uint a);
        public delegate void DQi(uint q, uint p, out int v);
        public delegate void DQ64(uint q, uint p, out ulong v);
        public delegate IntPtr DCtx(IntPtr dc, IntPtr share, int[] attr);
        public delegate bool DSwap(int i);

        public static V_u glActiveTexture, glCompileShader, glLinkProgram, glUseProgram, glDeleteShader, glDeleteProgram, glBindVertexArray,
            glGenerateMipmap, glEndQuery;
        public static V_uu glAttachShader, glBindFramebuffer, glBindBuffer, glBeginQuery;
        public static U_u glCreateShader, glCheckFramebufferStatus;
        public static U_ glCreateProgram;
        public static V_nu glGenFramebuffers, glGenVertexArrays, glGenBuffers, glGenQueries;
        public static V_nru glDeleteFramebuffers, glDeleteBuffers, glDeleteQueries;
        public static DSrc glShaderSource;
        public static DGetiv glGetShaderiv, glGetProgramiv;
        public static DLog glGetShaderInfoLog, glGetProgramInfoLog;
        public static DLoc glGetUniformLocation;
        public static U1i glUniform1i;
        public static U1f glUniform1f;
        public static U2f glUniform2f;
        public static U3f glUniform3f;
        public static U4f glUniform4f;
        public static Ufv glUniform3fv;
        public static DFbTex glFramebufferTexture2D;
        public static DBufData glBufferData;
        public static DMap glMapBuffer;
        public static B_u glUnmapBuffer;
        public static DQi glGetQueryObjectiv;
        public static DQ64 glGetQueryObjectui64v;
        public static DSwap wglSwapIntervalEXT;
        /// <summary>Sürücü sıfırlanınca haber verir; eski sürücülerde yoktur (null).</summary>
        public static U_ glGetGraphicsResetStatusARB;

        public const uint TEX2D = 0x0DE1, FB = 0x8D40, RGBA = 0x1908, BGRA = 0x80E1, RED = 0x1903, RG = 0x8227, UBYTE = 0x1401, FLOAT = 0x1406,
            HALF = 0x140B;
        public const int RGBA8 = 0x8058, RGBA16F = 0x881A, RGB10A2 = 0x8059, RGBA32F = 0x8814, R8 = 0x8229, RG8 = 0x822B, R32F = 0x822E;

        static PFD pfd;
        static int format;
        /// <summary>Sürücü değiştiyse eski piksel biçiminin numarası artık başka bir biçimi gösterebilir; yeniden seçilir.</summary>
        public static void Forget() { format = 0; }

        public static bool PrepareDc(IntPtr dc)
        {
            pfd = new PFD();
            pfd.nSize = 40;
            pfd.nVersion = 1;
            pfd.dwFlags = 0x4 | 0x20 | 0x1;
            pfd.cColorBits = 24;
            pfd.cDepthBits = 0;
            if (format == 0) format = ChoosePixelFormat(dc, ref pfd);
            return SetPixelFormat(dc, format, ref pfd);
        }

        public static IntPtr CreateContext(IntPtr dc)
        {
            PrepareDc(dc);
            IntPtr tmp = wglCreateContext(dc), rc = IntPtr.Zero;
            try
            {
                if (tmp == IntPtr.Zero || !wglMakeCurrent(dc, tmp))
                    throw new Exception(L.T("OpenGL bağlamı oluşturulamadı."));
                var create = (DCtx)Load("wglCreateContextAttribsARB", typeof(DCtx));
                if (create == null) throw new Exception(L.T("Ekran kartı sürücüsü OpenGL 3.3 desteklemiyor."));
                // Sürücü sıfırlanınca bağlam "kayıp" sayılsın; bunu bilmeyen sürücüde sade bağlam açılır.
                rc = create(dc, IntPtr.Zero, new[] { 0x2091, 3, 0x2092, 3, 0x9126, 1, 0x8256, 0x8252, 0 });
                if (rc == IntPtr.Zero) rc = create(dc, IntPtr.Zero, new[] { 0x2091, 3, 0x2092, 3, 0x9126, 1, 0 });
                if (rc == IntPtr.Zero) throw new Exception(L.T("Ekran kartı sürücüsü OpenGL 3.3 desteklemiyor."));
                wglMakeCurrent(dc, rc);
                Ready();
                return rc;
            }
            catch (Exception)
            {
                // Yarım kalan her deneme bir bağlam bırakırdı; motor sürücü gelene dek defalarca dener.
                wglMakeCurrent(IntPtr.Zero, IntPtr.Zero);
                if (rc != IntPtr.Zero) wglDeleteContext(rc);
                throw;
            }
            finally { if (tmp != IntPtr.Zero) wglDeleteContext(tmp); }
        }

        /// <summary>İşlevleri yükler ve hiç değişmeyen durumu kurar.</summary>
        static void Ready()
        {
            foreach (FieldInfo f in typeof(GL).GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                if (!typeof(Delegate).IsAssignableFrom(f.FieldType)) continue;
                Delegate d = Load(f.Name, f.FieldType);
                if (d == null && !f.Name.StartsWith("wgl") && !f.Name.EndsWith("ARB"))
                    throw new Exception(L.T("OpenGL işlevi eksik: ") + f.Name);
                f.SetValue(null, d);
            }
            storage = (DStorage)Load("glTexStorage2D", typeof(DStorage));
            uint vao;
            glGenVertexArrays(1, out vao);
            glBindVertexArray(vao);
            glPixelStorei(0x0CF5, 1);
            glPixelStorei(0x0D05, 1);
            glEnable(0x8642); // PROGRAM_POINT_SIZE
        }

        /// <summary>Yalnızca ekran kartının yazacağı boş doku. glTexImage2D'de sürücü ayrıca ana bellekte bir kopya tutar.</summary>
        public delegate void DStorage(uint t, int levels, int fi, int w, int h);
        static DStorage storage; // OpenGL 4.2; yoksa eski yol

        static Delegate Load(string n, Type t)
        {
            IntPtr p = wglGetProcAddress(n);
            long v = p.ToInt64();
            if (v >= -1 && v <= 3) return null;
            return Marshal.GetDelegateForFunctionPointer(p, t);
        }

        public static uint Tex(int w, int h, int ifmt, uint fmt, uint type, IntPtr data, bool linear, bool repeat, bool mips)
        {
            uint t;
            glGenTextures(1, out t);
            glBindTexture(TEX2D, t);
            if (data == IntPtr.Zero && !mips && storage != null) storage(TEX2D, 1, ifmt, w, h);
            else glTexImage2D(TEX2D, 0, ifmt, w, h, 0, fmt, type, data);
            glTexParameteri(TEX2D, 0x2801, mips ? 0x2703 : linear ? 0x2601 : 0x2600);
            glTexParameteri(TEX2D, 0x2800, linear ? 0x2601 : 0x2600);
            glTexParameteri(TEX2D, 0x2802, repeat ? 0x2901 : 0x812F);
            glTexParameteri(TEX2D, 0x2803, repeat ? 0x2901 : 0x812F);
            if (mips) glGenerateMipmap(TEX2D);
            return t;
        }

        public static void Del(ref uint t)
        {
            if (t != 0)
            {
                glDeleteTextures(1, ref t);
                t = 0;
            }
        }

        public static void Bind(int unit, uint tex)
        {
            glActiveTexture(0x84C0u + (uint)unit);
            glBindTexture(TEX2D, tex);
        }

        public static uint Program(string vs, string fs, out string error)
        {
            error = null;
            uint p = glCreateProgram();
            string[] src = { vs, fs };
            uint[] ty = { 0x8B31, 0x8B30 };
            for (int i = 0; i < 2; i++)
            {
                uint s = glCreateShader(ty[i]);
                // ASCII dışı karakterler yalnızca yorumlarda olur; sürücüye temiz metin gider.
                var sb = new StringBuilder(src[i].Length);
                foreach (char c in src[i]) sb.Append(c < 128 ? c : ' ');
                string clean = sb.ToString();
                glShaderSource(s, 1, new[] { clean }, new[] { clean.Length });
                glCompileShader(s);
                int ok;
                glGetShaderiv(s, 0x8B81, out ok);
                if (ok == 0)
                {
                    var log = new StringBuilder(8192);
                    int n;
                    glGetShaderInfoLog(s, 8192, out n, log);
                    error = log.ToString();
                    glDeleteShader(s);
                    glDeleteProgram(p);
                    return 0;
                }
                glAttachShader(p, s);
                glDeleteShader(s);
            }
            glLinkProgram(p);
            int lk;
            glGetProgramiv(p, 0x8B82, out lk);
            if (lk == 0)
            {
                var log = new StringBuilder(8192);
                int n;
                glGetProgramInfoLog(p, 8192, out n, log);
                error = log.ToString();
                glDeleteProgram(p);
                return 0;
            }
            return p;
        }
    }
}
