// @name Piksel Orman
// @desc İri piksellerden bir sonbahar ormanı: kat kat ağaçlar, süzülen yapraklar, akşam güneşi. Düğmeye basınca tilkiyle koşup palamut toplarsın.
// @order 31
// @tag doga
// @oyun tilki
// Öndeki katmanın akış hızı src/OyunTilki.cs içindeki Runner.SceneSpeed ile aynıdır; biri değişirse öteki de değişmeli.
uniform float uHiz; // @slider "Hız" 0 3 1
uniform float uPiksel; // @slider "Piksel boyu" 1 8 4
uniform float uRenkler; // @select "Renkler" "Sonbahar|İlkbahar|Kış gecesi" 0
float h1(float n){ return fract(sin(n*91.345)*47453.5453); }
float h(vec2 p){ vec3 q=fract(vec3(p.xyx)*.1031); q+=dot(q,q.yzx+33.33); return fract((q.x+q.y)*q.z); }
float n1(float x){ float i=floor(x),f=fract(x); f=f*f*(3.-2.*f); return mix(h1(i),h1(i+1.),f); }
float bay(vec2 a){ a=floor(a); vec2 b=mod(a,2.), c=mod(floor(a*.5),2.); return (mod(b.x*2.+b.y*3.,4.)*4.+mod(c.x*2.+c.y*3.,4.))/16.; }
vec3 sky(float y,int m){ vec3 a,b,c; if(m==0){ a=vec3(1.,.80,.50); b=vec3(.93,.50,.42); c=vec3(.40,.28,.48); } else if(m==1){ a=vec3(.99,.94,.80); b=vec3(.66,.86,.90); c=vec3(.38,.66,.86); } else { a=vec3(.30,.34,.60); b=vec3(.13,.16,.38); c=vec3(.05,.06,.18); } return y<.5?mix(a,b,y*2.):mix(b,c,y*2.-1.); }
void mainImage(out vec4 o,in vec2 fc){
  float R=floor(max(iResolution.y/1080.*uPiksel,1.)); vec2 cell=floor(fc/R), f0=(cell+.5)*R; vec2 p=(f0-.5*iResolution.xy)/iResolution.y; float u=R/iResolution.y, A=iResolution.x/iResolution.y; int m=int(uRenkler+.5); float t=iTime*uHiz*.12, par=(iCursor.x-.5)*iCursor.w; float dz=bay(cell);
  float yy=clamp((p.y+.22)/.72,0.,1.); yy=(floor(yy*11.+dz))/11.; vec3 c=sky(yy,m);
  if(m==2){ float r=h(floor(cell/3.)); vec2 e=mod(cell,3.); if(r>.990&&e.x<1.&&e.y<1.&&p.y>-.05) c=vec3(.95,.95,1.)*(.6+.4*sin(iTime*2.+r*900.)); }
  vec2 sp=vec2(A*.22,.13)-vec2(par*.006,0.); float sd=length(p-sp); if(sd<.105) c=m==2?vec3(.92,.93,.86)*(1.-.12*step(.6,h(floor((p-sp)*34.)))):m==0?vec3(1.,.93,.66):vec3(1.,.98,.88); else if(sd<.150+.030*dz) c=mix(c,m==2?vec3(.5,.55,.8):vec3(1.,.92,.70),.30);
  // yassı bulutlar
  for(int i=0;i<5;i++){ float f=float(i), W=A+.7; vec2 q=p-vec2(mod(h1(f*3.3)*W-iTime*.006*(1.+f*.3)-t*.05,W)-W*.5,.17+.26*h1(f+6.)); q.x/=1.5+h1(f); float d=min(max(abs(q.x)-.105,abs(q.y)-.010),min(max(abs(q.x+.02)-.060,abs(q.y-.016)-.012),max(abs(q.x-.035)-.030,abs(q.y-.030)-.012))); if(d<0.) c=mix(c,m==2?vec3(.26,.30,.52):vec3(1.,.95,.88),q.y<-.002?.45:.78); }
  vec3 A0=m==0?vec3(.72,.38,.42):m==1?vec3(.55,.76,.76):vec3(.17,.21,.43), B0=m==0?vec3(.30,.13,.20):m==1?vec3(.14,.36,.28):vec3(.035,.05,.13);
  { float X=floor((p.x+t*.10-par*.01)/u)*u; float y=.02+.13*n1(X*2.3+4.)+.05*n1(X*6.1); y=floor(y/u/2.)*u*2.; if(p.y<y) c=mix(A0,c,.42); if(p.y<y&&p.y>y-.022-.03*n1(X*21.)&&y>.115) c=mix(c,vec3(1.,.95,.92),.55); }
  // ağaç sıraları: yuvarlak tepeler ve çamlar
  for(int i=0;i<4;i++){ float f=float(i), z=(f+1.)/4., X=p.x+t*mix(.22,1.,z*z)+f*5.3-par*.035*z, base=mix(-.09,-.40,z); float gd=base+.030*n1(X*3.+f*7.)*(1.4-z); vec3 k=mix(A0,B0,z*z*.75+.12); float best=9.; vec3 kc=k; float gap=mix(.085,.25,z);
    for(int j=-1;j<=1;j++){ float id=floor(X/gap)+float(j), r=h1(id*1.7+f*19.); if(r<.12) continue; float cx=(id+.5+.5*(h1(id+3.)-.5))*gap, s=mix(.055,.150,z)*(.75+.5*h1(id+8.)); vec2 q=vec2(X-cx,p.y-base); bool pine=h1(id*2.9+f)>.62; float d; float tr=max(abs(q.x)-s*.075,max(-q.y,q.y-s*1.1));
      if(pine){ float v=clamp(q.y/s,0.,2.6); float w=(2.5-v)*.30*s*(1.-.40*fract(v*1.7)); d=max(abs(q.x)-w,max(.30*s-q.y,q.y-2.5*s)); }
      else { d=length(q-vec2(0.,1.45*s))-.62*s; d=min(d,length(q-vec2(-.46*s,1.12*s))-.45*s); d=min(d,length(q-vec2(.48*s,1.16*s))-.43*s); d+=s*.09*(h(floor(vec2(X,p.y)/u/2.))-.5); }
      if(tr<0.&&d>0.){ best=-1.; kc=mix(k,vec3(.16,.08,.08),.55*z); }
      if(d<0.){ best=-1.; vec3 lf=m==0?mix(vec3(.93,.56,.22),vec3(.76,.24,.20),step(.5,h1(id+f*2.))):m==1?mix(vec3(.46,.72,.36),vec3(.95,.66,.74),step(.66,h1(id+f*2.))):vec3(.20,.34,.46); if(pine) lf=m==0?vec3(.42,.36,.28):m==1?vec3(.22,.50,.38):vec3(.15,.27,.38); float li=(q.y/s-1.2)*.5-(q.x/s)*.55+.5; li=floor(li*3.+dz)/3.; kc=mix(k,lf*(.55+.60*clamp(li,0.,1.)),.30+.50*z); if(m==2&&li>.75) kc=mix(kc,vec3(.82,.88,1.),.55); } }
    if(best<0.) c=kc; if(p.y<gd) c=k*.92; if(p.y<gd&&p.y>gd-u*2.) c=mix(k,m==2?vec3(.75,.82,1.):vec3(1.,.85,.50),.28); }
  // öndeki çalılar ve zemin
  { float X=p.x+t; float e=-.405+.022*floor(n1(X*9.)*4.)/4.+.030*step(.62,n1(X*3.1+2.))*n1(X*24.); if(p.y<e){ float d=(e-p.y); vec3 k=d<u*3.?(m==0?vec3(.80,.52,.24):m==1?vec3(.50,.74,.34):vec3(.74,.82,.98)):mix(B0*1.25,B0*.62,floor(clamp(d*9.,0.,1.)*4.+dz)/4.); if(h(floor(vec2(X,p.y)/u/2.))>.955) k*=1.5; c=k; } }
  for(int i=0;i<22;i++){ float f=float(i), W=A+.2, T=iTime*(.05+.05*h1(f+1.)); vec2 q=vec2(mod(h1(f*5.1)*W-T*.8-t*.7+.03*sin(iTime+f),W)-W*.5,.55-1.1*fract(T+h1(f*9.))); vec2 g=abs(floor(p/u)-floor(q/u)); if(max(g.x,g.y)<(m==2?1.:1.+step(.5,h1(f)))) c=m==0?mix(vec3(1.,.72,.26),vec3(.90,.32,.20),h1(f+2.)):m==1?vec3(1.,.82,.88):vec3(1.); }
  o=vec4(c,1.);
}
