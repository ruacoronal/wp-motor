using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace WpMotor
{
    /// <summary>Widget'ların ekran kartında birleştirilmesi, uygulamadaki canlı yerleşim önizlemesi ve masaüstü tıklamaları.</summary>
    public partial class Engine
    {
        class Overlay
        {
            public uint Tex, Mask;
            public Sheet Cur;
            public int Rev = -1;
            public double Checked = -9;
            public volatile Sheet Ready;
            public volatile bool Busy;
            public string Asked;
            public double Used;
        }

        readonly Dictionary<string, Overlay> overlays = new Dictionary<string, Overlay>();
        uint glassProg, widProg;
        const int GlW = 160, GlH = 90;
        double pruned;
        readonly Dictionary<string, int> wl = new Dictionary<string, int>();
        int Loc(string n)
        {
            int l;
            if (!wl.TryGetValue(n, out l))
            {
                l = GL.glGetUniformLocation(widProg, n);
                wl[n] = l;
            }
            return l;
        }
        const string FullVs = "#version 330 core\nvoid main(){ vec2 p=vec2((gl_VertexID<<1)&2, gl_VertexID&2); gl_Position=vec4(p*2.-1.,0,1); }";

        /// <summary>Çizim arka iş parçacığında yapılır; yenisi hazır olana dek eskisi ekranda kalır, kare düşmez.</summary>
        Overlay Block(WidgetCfg c, float u, bool wait)
        {
            string id = c.Id + "|" + u;
            Overlay o;
            if (!overlays.TryGetValue(id, out o))
            {
                o = new Overlay();
                overlays[id] = o; // boyut değişirken eski çizim gösterilir, boş kare görünmez
            }
            o.Used = now;
            // İçerik anahtarı saniyede on kez, ayar değişince hemen yoklanır.
            DateTime d = DateTime.MinValue;
            string key = o.Asked;
            if (!o.Busy && (now - o.Checked > .1 || o.Rev != Widgets.Rev))
            {
                o.Checked = now;
                o.Rev = Widgets.Rev;
                d = DateTime.Now;
                key = Sheet.KeyOf(c, d);
            }
            if (key != o.Asked)
            {
                o.Asked = key;
                o.Busy = true;
                Overlay t = o;
                WaitCallback job = delegate
                {
                    try { t.Ready = Sheet.Draw(c, set, d, u); }
                    catch (Exception e) { SheetError = c.Kind + ": " + e.Message; }
                    finally { t.Busy = false; }
                };
                if (wait) job(null);
                else ThreadPool.QueueUserWorkItem(job);
            }
            Sheet s = o.Ready;
            if (s != null)
            {
                o.Ready = null;
                Free(o);
                o.Tex = Upload(s.Color);
                if (s.HasMask)
                {
                    o.Mask = Upload(s.Mask);
                    s.Mask.Dispose();
                }
                s.Color.Dispose();
                o.Cur = s;
                hits[c.Id] = s.Hits;
            }
            return o;
        }

        public static volatile string SheetError;
        static void Free(Overlay o)
        {
            GL.Del(ref o.Tex);
            GL.Del(ref o.Mask);
        }

        void Prune()
        {
            if (now - pruned < 3) return;
            pruned = now;
            foreach (string k in overlays.Keys.Where(delegate(string q) { return now - overlays[q].Used > 2 && !overlays[q].Busy; }).ToList())
            {
                Free(overlays[k]);
                overlays.Remove(k);
            }
        }

        static uint Upload(Bitmap b)
        {
            var l = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, b.PixelFormat);
            try { return GL.Tex(b.Width, b.Height, GL.RGBA8, GL.BGRA, GL.UBYTE, l.Scan0, true, false, true); }
            finally { b.UnlockBits(l); }
        }

        const string GlassFs = @"#version 330 core
uniform sampler2D uA,uB; uniform float uMix; uniform vec2 uDir; out vec4 o;
void main(){ vec2 s=vec2(160.,90.), uv=gl_FragCoord.xy/s; vec3 c=vec3(0.);
  if(uDir.x+uDir.y<.5){ for(int y=0;y<4;y++) for(int x=0;x<4;x++){ vec2 q=uv+(vec2(x,y)-1.5)/(4.*s); c+=min(mix(texture(uB,q).rgb,texture(uA,q).rgb,uMix),1.5); } o=vec4(c/16.,1.); return; }
  float w=0.; for(int i=-9;i<=9;i++){ float k=exp(-float(i*i)/34.); c+=texture(uA,uv+uDir*float(i)/s).rgb*k; w+=k; } o=vec4(c/w,1.); }";

        static readonly string[] DialNames = { "uDial[0]", "uDial[1]", "uDial[2]", "uDial[3]" }, HmsNames =
        {
            "uHms[0]", "uHms[1]", "uHms[2]", "uHms[3]"
        };

        class ShownList
        {
            public int Rev;
            public bool Hide;
            public List<WidgetCfg> From, List;
        }

        readonly Dictionary<string, ShownList> shown = new Dictionary<string, ShownList>();
        /// <summary>Ekranda görünecek widget'lar; liste yalnızca ayar değişince yeniden kurulur.</summary>
        List<WidgetCfg> Shown(string mon)
        {
            string k = mon ?? "";
            int rev = Widgets.Rev;
            ShownList l;
            if (shown.TryGetValue(k, out l) && l.Rev == rev && l.From == set.Widgets && l.Hide == !set.WidgetsOn(k))
                return l.List;
            l = new ShownList { Rev = rev, From = set.Widgets, Hide = !set.WidgetsOn(k) };
            l.List = l.Hide ? new List<WidgetCfg>() : Widgets.For(set, mon);
            shown[k] = l;
            return l.List;
        }

        class Frost
        {
            public readonly uint[] Tex = new uint[2];
            public uint Fbo;
            public double At = -9;
        }

        readonly Dictionary<string, Frost> frosts = new Dictionary<string, Frost>();
        int uGa, uGb, uGmix, uGdir;

        /// <summary>Buzlu cam için sahnenin küçük ve bulanık kopyası. Bulanık olduğu için saniyede 30 kez yenilenmesi yeter.</summary>
        uint Glass(string key, uint a, uint b, float mix)
        {
            string err;
            if (glassProg == 0)
            {
                glassProg = GL.Program(FullVs, GlassFs, out err);
                if (glassProg == 0) throw new Exception(L.T("Cam derlenemedi: ") + err);
                widProg = GL.Program(FullVs, WidgetFs, out err);
                if (widProg == 0) throw new Exception(L.T("Widget çizimi derlenemedi: ") + err);
                uGa = GL.glGetUniformLocation(glassProg, "uA");
                uGb = GL.glGetUniformLocation(glassProg, "uB");
                uGmix = GL.glGetUniformLocation(glassProg, "uMix");
                uGdir = GL.glGetUniformLocation(glassProg, "uDir");
            }
            Frost f;
            if (!frosts.TryGetValue(key, out f))
            {
                f = new Frost();
                frosts[key] = f;
                for (int i = 0; i < 2; i++)
                    f.Tex[i] = GL.Tex(GlW, GlH, GL.RGBA8, GL.RGBA, GL.UBYTE, IntPtr.Zero, true, false, false);
                GL.glGenFramebuffers(1, out f.Fbo);
            }
            if (now - f.At < 1 / 31.0 && now >= f.At) return f.Tex[0];
            f.At = now;
            GL.glBindFramebuffer(GL.FB, f.Fbo);
            GL.glViewport(0, 0, GlW, GlH);
            GL.glUseProgram(glassProg);
            GL.glUniform1i(uGa, 0);
            GL.glUniform1i(uGb, 1);
            GL.glUniform1f(uGmix, mix);
            for (int i = 0; i < 3; i++)
            {
                GL.glFramebufferTexture2D(GL.FB, 0x8CE0, GL.TEX2D, f.Tex[i & 1], 0);
                GL.Bind(0, i == 0 ? a : f.Tex[(i + 1) & 1]);
                GL.Bind(1, i == 0 ? b : f.Tex[(i + 1) & 1]);
                GL.glUniform2f(uGdir, i == 1 ? 1 : 0, i == 2 ? 1 : 0);
                GL.glDrawArrays(4, 0, 3);
            }
            return f.Tex[0];
        }

        void DropFrost(string key)
        {
            Frost f;
            if (!frosts.TryGetValue(key, out f)) return;
            for (int i = 0; i < 2; i++) GL.Del(ref f.Tex[i]);
            GL.glDeleteFramebuffers(1, ref f.Fbo);
            frosts.Remove(key);
        }

        void DrawWidgets(uint fbo, string mon, SceneInst a, SceneInst old, float fade, int W, int H, bool flip, bool wait)
        {
            List<WidgetCfg> list = Shown(mon);
            Prune();
            if (list.Count == 0) return;
            uint glass = Glass(flip ? "\u0001" : mon ?? "", a.Output, old != null ? old.Output : a.Output, old != null ? fade : 1);
            GL.glBindFramebuffer(GL.FB, fbo);
            GL.glUseProgram(widProg);
            GL.glEnable(0x0BE2);
            GL.glBlendFunc(1, 0x0303);
            float u0 = Widgets.Unit(W, H);
            Color ac = Sheet.Accent(set);
            bool lit = set.WTheme == 1;
            GL.Bind(3, glass);
            GL.Bind(0, a.Output);
            GL.glUniform1i(Loc("uSrc"), 0);
            GL.glUniform1i(Loc("uOv"), 1);
            GL.glUniform1i(Loc("uMask"), 2);
            GL.glUniform1i(Loc("uGlass"), 3);
            GL.glUniform1f(Loc("uFlip"), flip ? 1 : 0);
            GL.glUniform1f(Loc("uTheme"), set.WTheme);
            GL.glUniform1f(Loc("uOp"), set.WOpacity);
            GL.glUniform3f(Loc("uAcc"), ac.R / 255f, ac.G / 255f, ac.B / 255f);
            double sec = DateTime.Now.TimeOfDay.TotalSeconds;
            if (list.Any(Lively)) SyncSong(list, wait);
            foreach (WidgetCfg c in list)
            {
                float u = u0 * c.Scale;
                Overlay v = Block(c, u, wait);
                Sheet s = v.Cur;
                RectangleF r = Widgets.Place(c, W, H);
                float pad = Sheet.P * u, asp = r.Width / r.Height;
                if (s == null)
                {
                    v = overlays.Where(delegate(KeyValuePair<string, Overlay> q)
                    {
                        return q.Key.StartsWith(c.Id + "|") && q.Value.Cur != null;
                    }).OrderByDescending(delegate(KeyValuePair<string, Overlay> q) { return q.Value.Used; }).Select(delegate(KeyValuePair<string,
                        Overlay> q)
                    {
                        return q.Value;
                    }).FirstOrDefault();
                    if (v == null) continue;
                    s = v.Cur;
                    float sp = Sheet.P * s.U;
                    if (Math.Abs((s.W - 2 * sp) / (s.H - 2 * sp) / asp - 1) > .03) continue;
                    v.Used = now;
                }
                float k = u / s.U;
                int sw = (int)Math.Round(s.W * k), sh = (int)Math.Round(s.H * k);
                int x = (int)Math.Round(r.X - pad), y = (int)Math.Round(H - r.Bottom - pad);
                int vy = flip ? H - y - sh : y;
                GL.glViewport(x, vy, sw, sh);
                GL.glUniform2f(Loc("uView"), x, vy);
                GL.glUniform2f(Loc("uBlk"), sw, sh);
                GL.glUniform4f(Loc("uRect"), x / (float)W, y / (float)H, sw / (float)W, sh / (float)H);
                GL.glUniform4f(Loc("uPan"), pad, sh - pad - r.Height, r.Width, r.Height);
                GL.glUniform1f(Loc("uPanel"), s.Panel ? 1 : 0);
                GL.glUniform1f(Loc("uUnit"), u);
                GL.glUniform1f(Loc("uRad"), Math.Min(set.WRadius * u, Math.Min(r.Width, r.Height) / 2));
                GL.glUniform1f(Loc("uGlyph"), s.HasMask ? s.Glyph : -1);
                GL.glUniform1f(Loc("uInk"), s.Panel && lit ? .10f : 1);
                for (int i = 0; i < 4; i++)
                {
                    Dial d = i < s.Dials.Count ? s.Dials[i] : new Dial();
                    double t = sec + d.Shift + 86400;
                    GL.glUniform4f(Loc(DialNames[i]), d.X * k, d.Y * k, d.R * k, d.Dark);
                    GL.glUniform4f(Loc(HmsNames[i]), (float)(t / 43200 % 1), (float)(t / 3600 % 1), (float)(t / 60 % 1), d.Sec ? 1 : 0);
                }
                DesktopInput.Hot hot = flip || input == null ? null : input.Hover;
                if (hot != null && hot.Id == c.Id && hot.Mon == mon)
                    GL.glUniform4f(Loc("uHot"), pad + hot.R.X * u, sh - pad - hot.R.Bottom * u, hot.R.Width * u, hot.R.Height * u);
                else GL.glUniform4f(Loc("uHot"), 0, 0, 0, 0);
                SongUniforms(s, pad, u, sh);
                GL.Bind(1, v.Tex);
                GL.Bind(2, s.HasMask ? v.Mask : v.Tex);
                GL.glDrawArrays(4, 0, 3);
            }
            GL.glDisable(0x0BE2);
            GL.glViewport(0, 0, W, H);
        }

        const string WidgetFs = @"#version 330 core
uniform sampler2D uSrc,uOv,uMask,uGlass; uniform vec2 uView,uBlk; uniform vec4 uRect,uPan,uHot,uDial[4],uHms[4]; uniform vec3 uAcc; uniform float uFlip,uPanel,uTheme,uOp,uUnit,uRad,uGlyph,uInk; out vec4 o;
vec4 C=vec4(0.); void over(vec3 c,float a){ C=vec4(C.rgb*(1.-a)+c*a, C.a*(1.-a)+a); }
float box(vec2 p){ vec2 h=uPan.zw*.5, q=abs(p-uPan.xy-h)-h+uRad; return length(max(q,0.))+min(max(q.x,q.y),0.)-uRad; }
float hand(vec2 p,float a,float b,float e,float w){ vec2 d=vec2(sin(a*6.2831853),cos(a*6.2831853)); float t=clamp(dot(p,d),b,e); return smoothstep(.8,-.8,length(p-d*t)-w); }" + SongFs + @"
void main(){
  vec2 q=(gl_FragCoord.xy-uView)/uBlk; if(uFlip>.5) q.y=1.-q.y; vec2 uv=uRect.xy+q*uRect.zw, px=q*uBlk, t=vec2(q.x,1.-q.y), up=vec2(0.,1.5*uUnit)/uBlk; vec3 gl=texture(uGlass,uv).rgb; float lum=dot(gl,vec3(.3,.59,.11)); bool gm=uGlyph>-.5;
  float edg=smoothstep(0.,.07,min(min(q.x,1.-q.x),min(q.y,1.-q.y)));
  if(uPanel>.5){
    float d=box(px), a=smoothstep(.8,-.8,d); over(vec3(0.),.24*exp(-max(box(px+vec2(0.,3.*uUnit)),0.)/(8.*uUnit))*edg);
    vec3 s=max(mix(vec3(lum),gl,1.25),0.), k;
    if(uTheme<.5) k=s*mix(1.02,.26,uOp)/(1.+.6*lum)+mix(.02,.045,uOp); else if(uTheme<1.5) k=mix(min(s*.9+.16,1.),vec3(.965,.965,.975),mix(.42,.95,uOp)); else k=vec3(.085,.085,.10);
    float v=(px.y-uPan.y)/uPan.w, e=smoothstep(-1.7*max(uUnit,.7),-.2,d)*(uTheme>.5&&uTheme<1.5?.30:.10+.22*v*v); over(k+e,a*(uTheme>1.5?mix(.72,1.,uOp):1.));
  } else { float sh=textureLod(uOv,t-up,2.6).a*.42; if(gm) sh+=textureLod(uMask,t-up,4.).r*.34+textureLod(uMask,t-up,2.).r*.16; over(vec3(0.),min(sh,.5)*edg); }
  if(uSong.x>-.5) song(px);
  if(gm){ float m=texture(uMask,t).r; vec3 k=vec3(uInk);
    if(uGlyph>2.5) k=uAcc;
    else if(uGlyph>1.5){ vec2 e=2.2*uUnit/uBlk; vec2 g=vec2(textureLod(uMask,t+vec2(e.x,0.),1.5).r-textureLod(uMask,t-vec2(e.x,0.),1.5).r,textureLod(uMask,t-vec2(0.,e.y),1.5).r-textureLod(uMask,t+vec2(0.,e.y),1.5).r);
      vec3 r=mix(texture(uGlass,uv-g*.03).rgb,texture(uSrc,uv-g*.035).rgb,.35); float l=length(g), li=dot(g,normalize(vec2(.45,-.9))); k=min(r*1.05+.20+smoothstep(.15,1.,l)*(.22+.55*max(li,0.)+.28*max(-li,0.)),1.); }
    else if(uGlyph>.5) k=mix(min(gl*1.25+.38,1.),vec3(1.),.52);
    over(k,m*.97); }
  if(uHot.z>0.){ float r=8.*uUnit; vec2 h=uHot.zw*.5, e=abs(px-uHot.xy-h)-h+r; float d=length(max(e,0.))+min(max(e.x,e.y),0.)-r; over(uTheme>.5&&uTheme<1.5&&uPanel>.5?vec3(0.):vec3(1.),smoothstep(.8,-.8,d)*.11*smoothstep(.8,-.8,uPanel>.5?box(px):-1.)); }
  vec4 f=texture(uOv,t); C=vec4(C.rgb*(1.-f.a)+f.rgb,C.a*(1.-f.a)+f.a);
  for(int i=0;i<4;i++) if(uDial[i].z>0.){ vec2 p=px-uDial[i].xy; float r=uDial[i].z; if(length(p)>r) continue; vec3 h=uHms[i].xyz; float w=r<40.*uUnit?1.35:r>100.*uUnit?.68:1.; vec3 ink=uDial[i].w>.5?vec3(.96):vec3(.09,.09,.10);
    over(vec3(0.),.16*min(hand(p-vec2(1.,-2.)*uUnit,h.x,0.,r*.50,r*.045*w)+hand(p-vec2(1.,-2.)*uUnit,h.y,0.,r*.80,r*.036*w),1.));
    over(ink,hand(p,h.x,0.,r*.50,r*.038*w)); over(ink,hand(p,h.y,0.,r*.78,r*.030*w));
    if(uHms[i].w>.5){ over(uAcc,max(hand(p,h.z,-r*.16,r*.86,r*.011),smoothstep(.8,-.8,length(p)-r*.045))); over(vec3(.97),smoothstep(.8,-.8,length(p)-r*.018)); } else over(ink,smoothstep(.8,-.8,length(p)-r*.055*w)); }
  o=C; }";

        // ---- yerleşim önizlemesi ----
        public volatile string Preview;
        public volatile int PreviewHeight = 540; // arayüzdeki alanın gerçek piksel yüksekliği
        public event Action<PixelFrame> PreviewFrame;
        Slot pv;
        int pvW, pvH;
        double pvHot;
        int pvRev;
        volatile bool nudged;

        /// <summary>Bir şey sürüklenirken ya da tıklanınca çağrılır; masaüstü ve önizleme kısa süre tam hızda akar.</summary>
        public void Nudge() { nudged = true; }

        void DrawPreview()
        {
            if (pvRev != Widgets.Rev)
            {
                pvRev = Widgets.Rev;
                pvHot = now;
            }
            double every = now - pvHot < 1.2 ? 1 / 30.0 : 1 / 12.0;
            if (pv != null && now - pv.Last < every - .002) return;
            MonitorInfo m = MonitorInfo.All().FirstOrDefault(delegate(MonitorInfo q) { return q.Id == Preview; });
            if (m == null) return;
            GL.Use(baseDc, rc);
            SceneDef d = Find(set.SceneFor(set.SameOnAll ? "*" : m.Id)) ?? scenes.FirstOrDefault();
            if (d == null) return;
            SceneProgram p = Program(d);
            if (p.Error != null) return;
            p.Used = now;
            int h = Math.Max(180, Math.Min(1080, PreviewHeight)), w = Math.Max(256, h * m.R.W / m.R.H / 4 * 4);
            if (pv != null && (pvW != w || pvH != h)) FreePreview();
            if (pv == null)
            {
                pv = new Slot();
                pvW = w;
                pvH = h;
                pv.Tex = GL.Tex(w, h, GL.RGBA8, GL.RGBA, GL.UBYTE, IntPtr.Zero, true, false, false);
                GL.glGenFramebuffers(1, out pv.Fbo);
                GL.glBindFramebuffer(GL.FB, pv.Fbo);
                GL.glFramebufferTexture2D(GL.FB, 0x8CE0, GL.TEX2D, pv.Tex, 0);
                GL.glGenBuffers(1, out pv.Pbo);
                GL.glBindBuffer(0x88EB, pv.Pbo);
                GL.glBufferData(0x88EB, new IntPtr(w * h * 4), IntPtr.Zero, 0x88E1);
                GL.glBindBuffer(0x88EB, 0);
            }
            if (pv.Inst != null && pv.Inst.P != p)
            {
                pv.Inst.Dispose();
                pv.Inst = null;
            }
            double dt = pv.Last < 0 ? .016 : Math.Min(.1, now - pv.Last);
            pv.Last = now;
            if (pv.Pending && pv.Frame.TryTake())
            {
                Action<PixelFrame> e = PreviewFrame;
                if (e != null && ReadBack(pv.Pbo, w, h, pv.Frame)) e(pv.Frame);
                else pv.Frame.Release();
            }
            bool fresh = pv.Inst == null;
            if (fresh)
            {
                Target live = targets.FirstOrDefault(delegate(Target q) { return q.M.Id == m.Id; });
                pv.Inst = new SceneInst(p) { Time = live != null && live.Inst != null ? live.Inst.Time : 20 };
            }
            SyncMedia(pv.Inst, !resting, false); // masaüstü hangi nedenle durduysa (duraklatma, kural, kilit, pil) önizleme de durur
            FrameInput f = BaseInput();
            if (fresh && resting && d.Passes.Count > 1) // geçmişe dayanan sahne boş görünmesin
                for (int i = 0; i < 30; i++) pv.Inst.Render(w, h, 1 / 30.0, ref f, Values(d.Id));
            pv.Inst.Render(w, h, resting ? 0 : dt, ref f, Values(d.Id));
            Composite(pv.Fbo, pv.Inst, null, 1, w, h, true);
            DrawWidgets(pv.Fbo, m.Id, pv.Inst, null, 1, w, h, true, false);
            GL.glBindFramebuffer(GL.FB, pv.Fbo);
            GL.glBindBuffer(0x88EB, pv.Pbo);
            GL.glReadPixels(0, 0, w, h, GL.BGRA, GL.UBYTE, IntPtr.Zero);
            GL.glBindBuffer(0x88EB, 0);
            pv.Pending = true;
        }

        void FreePreview()
        {
            if (pv != null)
            {
                FreeSlot(pv);
                DropFrost("\u0001");
                pv = null;
            }
        }
    }
}
