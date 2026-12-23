// @name Yayla
// @desc Eski bilgisayar günlerini andıran sakin bir yayla: ahşap ev, papatyalar, uçurtma ve yamaçlardan geçen bulut gölgeleri. Üstünde iki klasik tür var: köstebek bulmaca ve tilt.
// @order 32
// @tag doga
// @oyun kostebek tilt
uniform float uHiz; // @slider "Rüzgâr" 0 3 1
uniform float uBulut; // @slider "Bulut" 0 1 0.5
uniform float uVakit; // @select "Vakit" "Öğle|Gün batımı|Gece" 0
float h1(float n){ return fract(sin(n*91.345)*47453.5453); }
float h(vec2 p){ vec3 q=fract(vec3(p.xyx)*.1031); q+=dot(q,q.yzx+33.33); return fract((q.x+q.y)*q.z); }
float n(vec2 p){ vec2 i=floor(p),f=fract(p); f=f*f*(3.-2.*f); return mix(mix(h(i),h(i+vec2(1,0)),f.x),mix(h(i+vec2(0,1)),h(i+vec2(1,1)),f.x),f.y); }
float fb(vec2 p){ float a=.5,s=0.; mat2 r=mat2(.8,.6,-.6,.8); for(int i=0;i<5;i++){ s+=a*n(p); p=r*p*2.03+3.1; a*=.5; } return s; }
float box(vec2 p,vec2 b){ vec2 q=abs(p)-b; return max(q.x,q.y); }
void mainImage(out vec4 o,in vec2 fc){
  vec2 p=(fc-.5*iResolution.xy)/iResolution.y; float px=1.3/iResolution.y, A=iResolution.x/iResolution.y, t=iTime*uHiz; vec2 par=(iCursor.xy-.5)*iCursor.w; int m=int(uVakit+.5);
  vec3 zen=m==0?vec3(.16,.42,.76):m==1?vec3(.30,.28,.52):vec3(.020,.035,.10), hor=m==0?vec3(.74,.90,.96):m==1?vec3(1.,.66,.40):vec3(.10,.17,.32), sun=m==0?vec3(1.,.97,.86):m==1?vec3(1.,.70,.42):vec3(.42,.54,.82); float lum=m==0?1.:m==1?.80:.26;
  vec3 c=mix(hor,zen,pow(clamp((p.y+.06)/.56,0.,1.),.75)); vec2 sp=vec2(-A*.36,m==1?.06:.36); c+=sun*exp(-length(p-sp)*(m==1?3.2:5.))*(m==2?.10:.34);
  if(m==2){ vec2 g=p*46.; float r=h(floor(g)); c+=vec3(.9,.95,1.)*smoothstep(.16,.0,length(fract(g)-.5))*step(.93,r)*(.5+.5*sin(iTime*1.4+r*80.))*step(0.,p.y); c=mix(c,vec3(.95,.95,.88),smoothstep(px,-px,length(p-sp)-.036)); }
  // bulutlar: ufka doğru sıkışan bir düzlem
  { float y=max(p.y+.10,.02); vec2 q=vec2(p.x/(y+.35)*1.3+t*.010,1.6/(y+.30)); float d=fb(q*1.25+2.), e=fb(q*1.25+2.+vec2(-.10,-.07)), th=.66-.26*uBulut; float a=smoothstep(th,th+.20,d); vec3 k=mix(vec3(1.),mix(zen,hor,.55),clamp((e-d)*3.+.24+.5*smoothstep(th+.1,th+.4,d),0.,1.)); if(m==1) k=mix(k,vec3(1.,.62,.46),.55); if(m==2) k*=vec3(.17,.22,.38); c=mix(c,k,a*.92*smoothstep(-.03,.14,p.y)); }
  // uzak sıradağlar
  for(int i=0;i<2;i++){ float f=float(i), X=p.x+f*4.7-par.x*.006*(f+1.); float y=.10-.055*f+.17*(fb(vec2(X*1.7+f*3.,f*9.))-.42)+.05*abs(sin(X*2.6+f)); vec3 k=mix(hor,m==2?vec3(.04,.07,.15):vec3(.30,.44,.60),.42+.24*f); float sn=smoothstep(.10,.15,p.y+.03*n(vec2(X*30.,p.y*30.))); k=mix(k,mix(hor,vec3(1.)*lum,.6),sn*(1.-f)*.8); c=mix(c,k,smoothstep(px,-px,p.y-y)); }
  float shade=smoothstep(.40,.66,fb(vec2(p.x*1.1-t*.022,p.y*2.6+5.)));
  // çam sırtı
  { float X=p.x-par.x*.014, y=-.005+.035*sin(X*2.1+1.)+.02*sin(X*5.3); float g=.016, id=floor(X/g), hh=.020+.030*h1(id); float w=abs(fract(X/g)-.5)*2.; float top=y+hh*(1.-w); vec3 k=mix(vec3(.13,.31,.26),hor,.22)*lum; c=mix(c,k,smoothstep(px,-px,p.y-top)); }
  vec3 g1=vec3(.45,.66,.24), g2=vec3(.20,.44,.16); float hy=0.;
  for(int i=0;i<3;i++){ float f=float(i), X=p.x-par.x*(.018+.012*f); float y=i==0?-.045+.055*sin(X*1.9+2.6)+.018*sin(X*4.7):i==1?-.150+.060*sin(X*1.45-.5)+.015*sin(X*5.1+1.):-.300+.050*sin(X*1.2+2.)+.012*sin(X*4.+2.);
    float d=p.y-y; if(d<px){ float dep=clamp(-d/.22,0.,1.); vec3 k=mix(g1,g2,dep*.8+.10*f); float st=n(vec2(X*(90.-22.*f),(p.y+X*.25)*(190.-50.*f))); k*=.86+.26*st; k*=.90+.20*fb(vec2(X*6.,p.y*14.+f*3.)); k*=1.-.34*shade; k=mix(k,hor,.20*(1.-f*.5)); if(m==1) k*=vec3(1.12,.80,.62); if(m==2) k*=vec3(.16,.24,.40); k+=sun*.10*lum*smoothstep(-.03,0.,d);
      // çit ve patika orta yamaçta
      if(i==1){ float pw=.010+.10*dep*dep, cx=.34+.16*sin(p.y*9.)-.5*(p.y+.15); k=mix(k,vec3(.74,.60,.40)*lum*(1.-.25*shade),smoothstep(.004,-.004,abs(X-cx)-pw*.5)*.75*step(-.4,p.y)); }
      c=mix(c,k,smoothstep(px,-px,d)); }
    if(i==0){ // ahşap ev
      vec2 q=(p-vec2(A*.20-par.x*.024,-.012))/.066; if(max(abs(q.x),abs(q.y))<2.4){ float L=lum*(1.-.25*shade); float bd=box(q-vec2(0.,.0),vec2(1.,.62)); vec3 w=vec3(.56,.35,.21)*(.82+.25*step(.16,fract(q.y*5.)))*L; float pe=px/.066; c=mix(c,vec3(.50,.48,.46)*L,smoothstep(pe,-pe,box(q+vec2(0.,.62),vec2(1.02,.16)))); c=mix(c,w,smoothstep(pe,-pe,bd)); float rf=max(abs(q.x)*.62+q.y-1.36,.50-q.y); c=mix(c,vec3(.58,.24,.18)*L*(.85+.25*step(.2,fract(q.y*6.))),smoothstep(pe,-pe,rf)); c=mix(c,vec3(.42,.36,.34)*L,smoothstep(pe,-pe,box(q-vec2(.55,1.24),vec2(.12,.26))));
        for(int j=0;j<2;j++){ vec2 e=q-vec2(j==0?-.55:.55,.08); c=mix(c,vec3(.95,.90,.80)*L,smoothstep(pe,-pe,box(e,vec2(.23,.25)))); c=mix(c,m==0?vec3(.34,.52,.62):vec3(1.,.78,.38),smoothstep(pe,-pe,max(box(e,vec2(.18,.20)),.025-min(abs(e.x),abs(e.y))))); } c=mix(c,vec3(.32,.19,.13)*L,smoothstep(pe,-pe,box(q-vec2(0.,-.14),vec2(.17,.36)))); }
      vec2 s=p-vec2(A*.20-par.x*.024+.036,.088); if(s.y>0.&&s.y<.20){ float v=s.y; float X2=s.x-v*.35-.012*sin(v*40.-iTime*1.3); float a=exp(-pow(X2/(.006+v*.10),2.))*smoothstep(.20,.0,v)*smoothstep(0.,.01,v)*.50*n(vec2(s.x*50.,v*40.-iTime*.8)); c=mix(c,mix(vec3(.95),hor,.4)*max(lum,.4),a); } }
    if(i==1){ // otlayan kuzular
      for(int j=0;j<6;j++){ float g=float(j), z=.6+.4*h1(g+2.); vec2 q=(p-vec2((h1(g*3.7)-.62)*A*.80+.012*sin(iTime*.07+g*4.)-par.x*.03,-.215-.05*h1(g+5.)))/(.017*z); float s=h1(g)>.5?1.:-1.; q.x*=s; if(abs(q.x)<3.&&abs(q.y)<3.){ float pe=px/.017; float lg=min(box(q-vec2(-.55,-.85),vec2(.10,.35)),box(q-vec2(.45,-.85),vec2(.10,.35))); c=mix(c,vec3(.14,.12,.12)*max(lum,.3),smoothstep(pe,-pe,lg)); float d=length(q/vec2(1.15,.78))-1.+.10*sin(atan(q.y,q.x)*9.); c=mix(c,vec3(.97,.95,.90)*lum*(.78+.22*smoothstep(-.7,.5,q.y)),smoothstep(pe,-pe,d*.8)); vec2 hd=q-vec2(1.12,-.10+.22*sin(iTime*.6+g*2.)); c=mix(c,vec3(.16,.13,.13)*max(lum,.3),smoothstep(pe,-pe,length(hd/vec2(.40,.32))-1.)); } } } }
  // papatyalar ve otlar
  for(int i=0;i<3;i++){ float f=float(i), s=mix(26.,11.,f/2.); vec2 g=vec2(p.x-par.x*.05,p.y)*s+f*vec2(3.7,1.3); vec2 id=floor(g); float r=h(id+f*17.), lim=-.30-.055*f; if(r<.40) continue; vec2 q=fract(g)-.5-.26*(vec2(h(id+5.),h(id+8.))*2.-1.); q.x-=.06*sin(iTime*1.1*max(uHiz,.2)+id.x*.9)*uHiz; float wy=(id.y+.5-f*1.3)/s; if(wy>lim) continue; float L=lum*(1.-.22*shade), a=atan(q.y,q.x), l=length(q*vec2(1.,1.25)), R=.17*(.75+.25*cos(a*9.)); float pe=px*s; c=mix(c,vec3(.24,.46,.16)*L,smoothstep(pe,-pe,max(abs(q.x)-.016,max(q.y,-.42-q.y)))); vec3 pt=r>.86?vec3(.94,.36,.32):r>.74?vec3(.66,.52,.92):vec3(1.,.99,.95); c=mix(c,pt*max(L,.32),smoothstep(pe,-pe,l-R)); c=mix(c,vec3(1.,.78,.20)*max(L,.32),smoothstep(pe,-pe,l-.062)); }
  // uçurtma
  { vec2 k=vec2(-A*.17+.035*sin(t*.41),.235+.028*sin(t*.63+1.))-par*.03; float a=.35+.16*sin(t*.8); vec2 q=p-k, r=vec2(q.x*cos(a)+q.y*sin(a),-q.x*sin(a)+q.y*cos(a))/.040; float d=(abs(r.x)*1.25+abs(r.y+.12*step(r.y,0.)*-r.y)-1.)*.6, pe=px/.040; vec2 an=vec2(-A*.31,-.15), v=k-an; float T=clamp((p.x-an.x)/v.x,0.,1.); float ly=mix(an.y,k.y,T)-.10*T*(1.-T)*4.*.7; c=mix(c,vec3(1.)*max(lum,.4),smoothstep(px,0.,abs(p.y-ly)*.8)*.45*step(an.x,p.x)*step(p.x,k.x)*step(-.15,p.y));
    for(int j=1;j<6;j++){ float g=float(j); vec2 e=q-vec2(.012*g*.6+.010*sin(t*2.2-g*.8),-.030-.021*g); c=mix(c,(j%2==0?vec3(.98,.80,.26):vec3(.20,.62,.72))*lum,smoothstep(px,-px,(abs(e.x)*.8+abs(e.y)*1.6-.0085)*.7)); }
    vec3 kk=r.x*r.y>0.?vec3(.92,.30,.26):vec3(.98,.80,.26); c=mix(c,kk*max(lum,.35),smoothstep(pe,-pe,d)); c=mix(c,vec3(.36,.20,.16)*lum,smoothstep(pe,-pe,d)*smoothstep(.07,.03,min(abs(r.x),abs(r.y)))); }
  vec2 u=fc/iResolution.xy-.5; o=vec4(c*(1.-.26*dot(u,u)),1.);
}
