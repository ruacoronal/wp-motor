// @name Neon Yol
// @desc Seksenlerden kalma bir gün batımına doğru sonsuz yol. Müzikle nabız gibi atar.
// @order 20
// @tag soyut muzik
// @oyun surus
// Yolun perspektifi src/Oyun.cs içindeki Drive ile aynıdır; biri değişirse öteki de değişmeli.
uniform float uHiz; // @slider "Hız" 0 3 1
uniform float uParla; // @slider "Işıma" 0 2 1
uniform vec3 uR1; // @color "Çizgi" #ff3fb4
uniform vec3 uR2; // @color "Ufuk" #3fc6ff
uniform vec3 uGun; // @color "Güneş" #ffb347
float h1(float n){ return fract(sin(n*91.345)*47453.5453); }
float h(vec2 p){ vec3 q=fract(vec3(p.xyx)*.1031); q+=dot(q,q.yzx+33.33); return fract((q.x+q.y)*q.z); }
float n(vec2 p){ vec2 i=floor(p),f=fract(p); f=f*f*(3.-2.*f); return mix(mix(h(i),h(i+vec2(1,0)),f.x),mix(h(i+vec2(0,1)),h(i+vec2(1,1)),f.x),f.y); }
float fbm(vec2 p){ float s=0.,a=.5; for(int i=0;i<5;i++){ s+=a*n(p); p=mat2(1.6,1.2,-1.2,1.6)*p+3.7; a*=.5; } return s; }
float line(float x,float w){ float f=abs(fract(x-.5)-.5), a=fwidth(x); return smoothstep(w+a*1.3,w-a*.2,f)*min(1.,w*2.5/max(a,.0001)); }
float hill(vec2 q){ float s=smoothstep(.55,2.6,abs(q.x)); return s*(.30+1.25*n(q*.62))*(.45+.55*n(q*1.7+4.)); }
void mainImage(out vec4 o,in vec2 fc){
  vec2 p=(fc-.5*iResolution.xy)/iResolution.y; float hz=-.075, y=p.y-hz, t=iTime*uHiz; p.x+=(iCursor.x-.5)*.05*iCursor.w; vec3 T=vec3(.030,.014,.085), M=vec3(.30,.07,.34); vec3 c=mix(mix(uR1,uGun,.35)*.62,M,smoothstep(0.,.20,y)); c=mix(c,T,smoothstep(.10,.56,y));
  { vec2 g=p*64., i=floor(g); float r=h(i); c+=step(.955,r)*exp(-dot(fract(g)-.5,fract(g)-.5)*34.)*.75*smoothstep(.12,.42,y)*(.6+.4*sin(iTime*(1.+r)+r*70.)); }
  vec2 s=p-vec2(0.,hz+.165); float R=.200*(1.+.035*iBass), d=length(s); vec3 sc=mix(uR1,uGun,smoothstep(-.16,.17,s.y)); float cut=smoothstep(.0,.012,abs(fract(s.y*17.+t*.06)-.5)-.5*clamp(-s.y*3.6+.10,0.,.62)); cut=mix(cut,1.,step(.03,s.y)); c=mix(c,sc*1.10,smoothstep(R+.002,R-.002,d)*cut); c+=sc*uParla*(.30+.25*iBass)*exp(-max(d-R,0.)*6.5)*step(0.,y);
  float mt=.018+.105*smoothstep(.10,.85,abs(p.x))*(.35+n(vec2(p.x*5.5,2.)))+.022*abs(n(vec2(p.x*21.,6.))-.5); if(y>0.){ float a=smoothstep(.002,-.002,y-mt); vec3 k=mix(vec3(.045,.012,.10),uR2*.20,smoothstep(.09,.0,y)); c=mix(c,k,a); c+=uR2*uParla*(exp(-abs(y-mt)*230.)*.55+exp(-abs(y-mt)*40.)*.12)*smoothstep(.06,.20,abs(p.x)); }
  else { float z=.34/(-y+.0012); vec2 q=vec2(p.x*z*1.55,z+t*1.15); float fd=exp(-z*.055); vec3 k=mix(vec3(.030,.010,.070),vec3(.085,.018,.130),fd); float rd=smoothstep(.98,.93,abs(q.x)); k=mix(k,vec3(.016,.010,.034),rd); float g=max(line(q.x*.5+.5,.014),line(q.y*.55,.016)); float pul=.72+.75*iBass+.22*sin(q.y*.25-iTime); vec3 gc=mix(uR2,uR1,fd); k+=gc*g*(1.-rd)*pul*fd*1.05*uParla; k+=gc*(1.-rd)*uParla*fd*.10*(exp(-abs(fract(q.y*.55-.5)-.5)*9.)+exp(-abs(fract(q.x*.5)-.5)*9.)); 
    float ed=abs(abs(q.x)-.96); k+=uR1*uParla*(smoothstep(.030+z*.0045,.0,ed)*1.15+.20*exp(-ed*7.))*exp(-z*.025); float ds=smoothstep(.022+z*.004,.0,abs(q.x))*step(.5,fract(q.y*.5)); k+=vec3(1.,.90,.80)*ds*.75*exp(-z*.04); vec3 rf=mix(uR1,uGun,smoothstep(-.02,-.3,y)*.3+.3); k+=rf*exp(-abs(p.x)*(5.5+y*4.))*.36*exp(y*3.2)*(.70+.3*n(vec2(p.x*9.,q.y*2.))); c=mix(k,mix(uR1,uGun,.35)*.70,exp(y*42.)*.8); }
  c+=mix(uR1,uGun,.3)*uParla*.20*exp(-abs(y)*17.); c=1.-exp(-c*1.42); o=vec4(c*(1.-.35*dot(p*.8,p*.8)),1.);
}
