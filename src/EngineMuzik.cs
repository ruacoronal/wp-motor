using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;

namespace WpMotor
{
    /// <summary>"Şu an çalan" widget'ının ekran kartında çizilen, hareketli kısmı: kapak, plak, ses dalgası ve canlı video.</summary>
    public partial class Engine
    {
        uint artTex, artOld, vidTex;
        Bitmap artNow;
        int vidSeen, vidW, vidH;
        double songAt = -9, artAt = -9, spin;
        float songPlay, songLive, songBeat;

        static bool Lively(WidgetCfg c) { return c.Kind == "muzik"; }

        /// <summary>Çalan bir parça varken bu ekrandaki widget sese ihtiyaç duyar.</summary>
        bool SongNeedsAudio(string mon)
        {
            Music.Info i = Music.Now;
            return i != null && i.Playing && Shown(mon).Any(Lively);
        }

        /// <summary>Geçişleri ilerletir, yeni kapağı ve video karesini yükler. Kaç ekranda çizilirse çizilsin karede bir kez çalışır.</summary>
        void SyncSong(List<WidgetCfg> list, bool still)
        {
            if (now == songAt) return;
            float dt = (float)Math.Max(0, Math.Min(.1, now - songAt));
            songAt = now;
            Music.Info i = Music.Now;
            if (i == null)
            {
                songPlay = songLive = 0;
                return;
            }
            bool video = i.Playing && list.Any(delegate(WidgetCfg c) { return Lively(c) && c.On("video"); });
            if (video && !still) VideoGrab.Want();
            if (i.Art != artNow)
            {
                artNow = i.Art;
                GL.Del(ref artOld);
                artOld = artTex;
                artTex = i.Art != null ? UploadArt(i.Art) : 0;
                artAt = now;
            }
            if (artOld != 0 && now - artAt > 1.2) GL.Del(ref artOld);
            if (video) VideoGrab.Take(ref vidSeen, UploadVideo);

            float beat = still ? .5f : Math.Min(1, audio.Bass);
            songPlay = Ease(songPlay, i.Playing ? 1 : 0, dt, 5, still);
            songLive = Ease(songLive, video && vidTex != 0 && VideoGrab.Live ? 1 : 0, dt, 5, still);
            songBeat = Ease(songBeat, beat, dt, beat > songBeat ? 22 : 7, still);
            spin = (spin + dt * songPlay * 1.9) % (2 * Math.PI);
        }

        /// <summary>Dokular gitti; kapak ve video bir sonraki karede yeniden yüklenir.</summary>
        void ForgetSong()
        {
            artNow = null;
            vidSeen = vidW = vidH = 0;
            songAt = -9;
        }

        static float Ease(float v, float to, float dt, float speed, bool jump)
        {
            return jump ? to : v + (to - v) * (1 - (float)Math.Exp(-dt * speed));
        }

        static uint UploadArt(Bitmap b)
        {
            BitmapData l = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
            try { return GL.Tex(b.Width, b.Height, GL.RGBA8, GL.BGRA, GL.UBYTE, l.Scan0, true, false, true); }
            finally { b.UnlockBits(l); }
        }

        void UploadVideo(byte[] px, int w, int h)
        {
            GCHandle g = GCHandle.Alloc(px, GCHandleType.Pinned);
            try
            {
                if (vidTex == 0 || w != vidW || h != vidH)
                {
                    GL.Del(ref vidTex);
                    vidTex = GL.Tex(w, h, GL.RGBA8, GL.BGRA, GL.UBYTE, g.AddrOfPinnedObject(), true, false, true);
                    vidW = w;
                    vidH = h;
                    return;
                }
                GL.glBindTexture(GL.TEX2D, vidTex);
                GL.glTexSubImage2D(GL.TEX2D, 0, 0, 0, w, h, GL.BGRA, GL.UBYTE, g.AddrOfPinnedObject());
                GL.glGenerateMipmap(GL.TEX2D);
            }
            finally { g.Free(); }
        }

        void SongUniforms(Sheet s, float pad, float u, int sh)
        {
            Sheet.SongBox b = s.Song;
            Music.Info i = Music.Now;
            if (b == null || i == null)
            {
                GL.glUniform4f(Loc("uSong"), -1, 0, 0, 0);
                return;
            }
            float done = i.Length.TotalSeconds > 1 ? (float)(i.Now.TotalSeconds / i.Length.TotalSeconds) : 0;
            GL.Bind(4, artTex != 0 ? artTex : vidTex);
            GL.Bind(5, artOld != 0 ? artOld : artTex != 0 ? artTex : vidTex);
            GL.Bind(6, vidTex != 0 ? vidTex : artTex);
            GL.Bind(7, audioTex);
            GL.glUniform1i(Loc("uArt"), 4);
            GL.glUniform1i(Loc("uArtOld"), 5);
            GL.glUniform1i(Loc("uVid"), 6);
            GL.glUniform1i(Loc("uAud"), 7);
            GL.glUniform4f(Loc("uSong"), b.Style, songPlay, b.Video ? songLive : 0, artOld != 0 ? (float)Math.Min(1, (now - artAt) / 1.1) : 1);
            GL.glUniform4f(Loc("uSongT"), (float)(now % 3600), (float)spin, songBeat, done);
            GL.glUniform4f(Loc("uSongO"), b.Tint ? 1 : 0, b.Wave ? 1 : 0, vidH > 0 ? vidW / (float)vidH : 1, artTex != 0 ? 1 : 0);
            GL.glUniform4f(Loc("uArtR"), pad + b.Art.X * u, sh - pad - b.Art.Bottom * u, b.Art.Width * u, b.Art.Height * u);
            GL.glUniform4f(Loc("uBarR"), pad + b.Bar.X * u, sh - pad - b.Bar.Y * u, b.Bar.Width * u, vidH);
        }

        // uSong: görünüm, çalma, canlı video, kapak geçişi (0-1)   uSongT: süre, plak açısı, bas, ilerleme
        // uSongO: kapak rengi, ses dalgası, videonun en/boy oranı, kapak var mı   uBarR.w: video karesinin yüksekliği
        const string SongFs = @"
uniform sampler2D uArt,uArtOld,uVid,uAud; uniform vec4 uSong,uSongT,uSongO,uArtR,uBarR;
float edge(float d){ return smoothstep(.8,-.8,d); }
float rbox(vec2 p,vec2 h,float r){ vec2 q=abs(p)-h+r; return length(max(q,0.))+min(max(q.x,q.y),0.)-r; }
float seg(vec2 p,vec2 a,vec2 b){ vec2 d=b-a; return length(p-a-d*clamp(dot(p-a,d)/dot(d,d),0.,1.)); }
float band(float x){ return texture(uAud,vec2(clamp(x,0.,1.)*.984+.008,.5)).r; }
float sweep(vec2 c){ return uSong.w*1.3-(c.x*.7+c.y*.3); }
vec3 cover(vec2 c,float lod){ c=clamp(c,0.,1.); if(uSongO.w<.5) return mix(uAcc*.62,uAcc*.22,c.y);
  vec3 a=textureLod(uArt,c,lod).rgb; if(uSong.w<1.) a=mix(textureLod(uArtOld,c,lod).rgb,a,clamp(sweep(c)/.3,0.,1.)); return a; }
vec3 video(vec2 c,float lod,float asp){ float v=uSongO.z; c-=.5; if(v>asp) c.x*=asp/v; else c.y*=v/asp; return textureLod(uVid,clamp(c+.5,0.,1.),lod).rgb; }
vec3 haze(vec2 c){ vec3 s=vec3(0.); for(int i=0;i<4;i++){ vec2 o=vec2(i&1,i>>1)*.16-.08; vec3 a=cover(c+o,5.6); if(uSong.z>.01) a=mix(a,video(c+o,6.,1.),uSong.z); s+=a; } return s*.25; }
void song(vec2 px){
  float u=uUnit, tm=uSongT.x, play=uSong.y, live=uSong.z, beat=uSongT.z*play; bool lit=uTheme>.5&&uTheme<1.5&&uPanel>.5; vec2 pn=(px-uPan.xy)/uPan.zw;
  float in1=edge(box(px)), clip=uPanel>.5?in1:1.;
  vec3 key=haze(vec2(.5)); { float m=max(key.r,max(key.g,key.b)), n=min(key.r,min(key.g,key.b)); key=mix(uAcc,mix(vec3(1.),pow(key/max(m,.01),vec3(1.7)),.78),smoothstep(.18,.42,(m-n)/max(m,.01))); } key=mix(uAcc,key,uSongO.x); if(lit) key*=.72;
  if(uPanel>.5&&uSongO.x>.5){ vec2 w=vec2(pn.x,1.-pn.y)*.64+.18+.17*vec2(sin(tm*.31+pn.y*3.1),cos(tm*.26+pn.x*2.7)); vec3 k=haze(w); float l=dot(k,vec3(.3,.59,.11));
    k=lit?mix(vec3(.97),k,.34):k*min(1.,.22/max(l,.001))*(1.+.18*beat); over(k,in1*(uTheme>1.5?.55:.74)); }
  if(uPanel>.5&&uSongO.y>.5&&play>.01){ float cw=uPan.z/max(1.,floor(uPan.z/(7.*u))), x=px.x-uPan.x, y=px.y-uPan.y, i=floor(x/cw), s=band(abs((i+.5)*cw/uPan.z-.5)*1.7);
    float hh=(3.*u+s*uPan.w*.36)*play; float d=rbox(vec2(x-(i+.5)*cw,y),vec2(cw*.33,hh),cw*.33); over(key,edge(d)*in1*(lit?.30:.34)*play*mix(1.,.35,y/max(hh,1.))); }
  vec2 mid=uArtR.xy+uArtR.zw*.5, p=px-mid; float R=min(uArtR.z,uArtR.w)*.5; vec2 hf=vec2(mix(R,uArtR.z*.5,live),uArtR.w*.5); float flat1=uSong.x<.5?1.:live, spun=1.-flat1;
  if(spun>.01&&uSong.x<1.5){ float r=R*.985, l=length(p), a=atan(p.y,p.x); over(vec3(0.),.42*spun*clip*exp(-max(length(p+vec2(0.,3.*u))-r,0.)/(6.*u)));
    float gr=.5+.5*sin(l/u*2.9); vec3 k=vec3(.045+.022*gr*smoothstep(r,r*.95,l)); k+=(pow(abs(cos(a-.75)),26.)*.17+pow(abs(cos(a+.55)),60.)*.08)*(.75+.25*gr); k+=.012*sin(a*5.+uSongT.y*5.);
    float rl=r*.54; vec2 q=mat2(cos(uSongT.y),-sin(uSongT.y),sin(uSongT.y),cos(uSongT.y))*p; vec2 c=q/(2.*rl)+.5; c.y=1.-c.y; k=mix(k,cover(c,max(0.,log2(180./rl))),edge(l-rl)); k=mix(k,vec3(.03),edge(abs(l-rl)-.8*u)*.7); k=mix(k,vec3(.55),edge(l-r*.045));
    over(k,edge(l-r)*spun);
    vec2 pv=vec2(r*.93,r*.88), tip=mix(vec2(r*1.02,-r*.42),vec2(r*.66,-r*.36),smoothstep(0.,1.,play)), el=mix(pv,tip,.72)+vec2(r*.05,0.); float arm=min(seg(p,pv,el),seg(p,el,tip))-1.5*u, sd=min(seg(p+vec2(-2.,3.)*u,pv,el),seg(p+vec2(-2.,3.)*u,el,tip))-1.8*u;
    over(vec3(0.),.35*edge(sd)*spun); over(vec3(.86),edge(arm)*spun); over(vec3(.93),edge(seg(p,tip,tip+(tip-el)*.18)-3.2*u)*spun); over(vec3(.80),edge(length(p-pv)-6.*u)*spun); over(vec3(.30),edge(length(p-pv)-2.4*u)*spun); }
  if(spun>.01&&uSong.x>1.5){ float r=R*.66*mix(.94,1.,play)*(1.+.035*beat), l=length(p), a=atan(p.x,p.y)/6.2831853+.5, n=52., i=floor(a*n), s=band(abs((i+.5)/n-.5)*1.7)*play;
    float r0=R*.75, len=1.2*u+s*R*.24, ang=(fract(a*n)-.5)/n*6.2831853*l; over(key,edge(max(abs(ang)-R*.026,abs(l-r0-len*.5)-len*.5-.6*u))*spun*mix(.45,1.,play));
    over(vec3(0.),.38*spun*clip*exp(-max(length(p+vec2(0.,3.*u))-r,0.)/(5.*u))*step(l,r0)); vec2 c=p/(2.*r)+.5; c.y=1.-c.y; over(cover(c,max(0.,log2(180./r))),edge(l-r)*spun); over(vec3(1.),edge(abs(l-r+.6*u)-.5*u)*.22*spun); }
  if(flat1>.01){ vec2 h=hf*mix(.91,1.,play)*(1.+.018*beat*(1.-live)); float r=min(11.*u,h.y), d=rbox(p,h,r); over(vec3(0.),.40*flat1*clip*exp(-max(rbox(p+vec2(0.,4.*u),h,r),0.)/(7.*u))); over(key,(.10+.42*beat)*play*flat1*clip*exp(-max(d,0.)/(8.*u)));
    vec2 c=p/h*.5+.5; c.y=1.-c.y; vec3 k=cover(c,max(0.,log2(180./h.y))); if(live>.01) k=mix(k,video(c,max(0.,log2(uBarR.w*.5/h.y)),h.x/h.y),live); if(uSong.w<1.) k+=.35*exp(-pow((sweep(c)-.15)/.07,2.)); over(k,edge(d)*flat1); over(vec3(1.),edge(abs(d+.6*u)-.5*u)*.20*flat1); }
  if(uBarR.z>0.){ vec2 b=px-uBarR.xy; float w=uBarR.z, at=clamp(uSongT.w,0.,1.)*w, f=1./(6.2*u), g=smoothstep(0.,9.*u,b.x)*smoothstep(0.,13.*u,at-b.x)*2.6*u*play, y=sin(b.x*f-tm*3.4)*g, sl=cos(b.x*f-tm*3.4)*g*f;
    vec3 ink=vec3(lit?.10:1.); over(ink,edge(max(abs(b.y)-1.5*u,max(at-b.x,b.x-w)))*.24); over(key,edge(max(abs(b.y-y)/sqrt(1.+sl*sl)-1.9*u,max(-b.x,b.x-at)))); over(ink,edge(length(b-vec2(at,0.))-(4.6+1.1*beat)*u)); }
}
";
    }
}
