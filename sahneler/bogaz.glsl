// @name Boğaz
// @desc İstanbul'un gerçek saatine bağlı silüet. Güneş, alacakaranlık, ay evresi ve şehir ışıkları şu ana göre değişir.
// @order 1
// @tag sehir
uniform float uZaman; // @select "Zaman" "Gerçek saat|Şafak|Gündüz|Gün batımı|Gece|Hızlı döngü" 0
uniform float uBulut; // @slider "Bulut" 0 1 0.45
uniform float uDalga; // @slider "Dalga" 0 2 1
uniform float uIsik;  // @slider "Şehir ışıkları" 0 2 1
uniform vec3  uKopru; // @color "Köprü ışığı" #ff3b5c

const float HZ = -.17;
float h1(float n){ return fract(sin(n*127.1)*43758.5453); }
float h2(vec2 p){ vec3 q=fract(vec3(p.xyx)*.1031); q+=dot(q,q.yzx+33.33); return fract((q.x+q.y)*q.z); }
float vn(vec2 p){ vec2 i=floor(p),f=fract(p); f=f*f*(3.-2.*f); return mix(mix(h2(i),h2(i+vec2(1,0)),f.x),mix(h2(i+vec2(0,1)),h2(i+vec2(1,1)),f.x),f.y); }
float fbm(vec2 p){ float s=0.,a=.5; for(int i=0;i<5;i++){ s+=a*vn(p); p=mat2(1.6,1.2,-1.2,1.6)*p+7.3; a*=.5; } return s; }
float box(vec2 p, vec2 a, vec2 b){ vec2 c=(a+b)*.5, e=(b-a)*.5; vec2 d=abs(p-c)-e; return max(d.x,d.y); }
float dome(vec2 p, vec2 c, float r){ p-=c; return max(length(p*vec2(1.,1.08))-r, -p.y-.002); }
float minaret(vec2 p, float x, float h){
  p.x=abs(p.x-x); float w=.0105*(1.-.25*p.y/h); float d=max(p.x-w, max(p.y-h, -p.y));
  d=min(d, box(p,vec2(-.017,h*.60),vec2(.017,h*.60+.014))); d=min(d, box(p,vec2(-.0155,h*.80),vec2(.0155,h*.80+.012)));
  float k=(p.y-h)/(h*.24); d=min(d, max(p.x-w*(1.-k)*1.25, max(-k,k-1.)*h*.24)); return d; }
float mosque(vec2 p, float s, float many){
  p/=s; float d=box(p,vec2(-.40,0.),vec2(.40,.13)); d=min(d,box(p,vec2(-.25,0.),vec2(.25,.21)));
  d=min(d,box(p,vec2(-.155,.20),vec2(.155,.245))); d=min(d,dome(p,vec2(0.,.235),.150)); d=min(d,box(p,vec2(-.003,.36),vec2(.003,.43)));
  vec2 q=vec2(abs(p.x),p.y); d=min(d,dome(q,vec2(.185,.165),.088)); d=min(d,dome(q,vec2(.30,.115),.055)); d=min(d,dome(q,vec2(.37,.11),.035));
  d=min(d,minaret(q,.285,.60)); if(many>.5) d=min(d,minaret(q,.43,.47)); return d*s; }
float galata(vec2 p, float s){ p/=s; float d=box(p,vec2(-.05,0.),vec2(.05,.30)); d=min(d,box(p,vec2(-.060,.27),vec2(.060,.315)));
  float k=(p.y-.315)/.15; d=min(d,max(abs(p.x)-.053*(1.-k),max(-k,k-1.)*.15)); return d*s; }

void timeOf(out float alt, out float sx){
  int m=int(uZaman+.5); alt=iSun.x; sx=iSun.y*1.7;
  if(m==1){alt=1.2;sx=-.52;} else if(m==2){alt=30.;sx=.18;} else if(m==3){alt=1.4;sx=.30;} else if(m==4){alt=-28.;sx=1.5;}
  else if(m==5){ float d=fract(iTime/120.+.3); alt=36.*sin((d-.25)*6.2832); sx=(d-.5)*2.6; } }

vec3 sky(vec2 p, float alt, vec2 sun, float asp){
  float e=clamp((p.y-HZ)/.67,0.,1.), day=smoothstep(-5.,14.,alt), tw=exp(-pow((alt-.5)/7.5,2.)), nt=smoothstep(-3.,-13.,alt);
  vec3 c=mix(vec3(.62,.77,.90),vec3(.13,.33,.66),pow(e,.62))*day;
  vec3 dusk=mix(vec3(1.05,.50,.20),vec3(.74,.31,.36),smoothstep(0.,.30,e)); dusk=mix(dusk,vec3(.24,.19,.42),smoothstep(.16,.62,e)); dusk=mix(dusk,vec3(.08,.10,.27),smoothstep(.5,1.,e));
  float side=exp(-abs(p.x-sun.x)*1.1); dusk*=.62+.55*side;
  c=mix(c,dusk,clamp(tw*1.05,0.,1.));
  vec3 night=mix(vec3(.050,.062,.125),vec3(.008,.013,.040),pow(e,.55)); night+=vec3(.16,.085,.035)*exp(-e*9.)*uIsik; c=mix(c,night,nt);
  // yıldızlar
  if(nt>.01){ vec2 g=p*95.; vec2 i=floor(g); float r=h2(i); vec2 o=vec2(h2(i+3.1),h2(i+9.7))*.7+.15; float s=smoothstep(.16*(.5+r),0.,length(fract(g)-o))*step(.955,r); c+=s*nt*smoothstep(.12,.5,e)*(.55+.45*sin(iTime*(1.+r*3.)+r*90.))*vec3(.85,.92,1.); }
  // güneş
  float d=length(p-sun); vec3 sc=mix(vec3(1.,.50,.20),vec3(1.,.93,.80),smoothstep(0.,18.,alt)); float vis=smoothstep(-7.,1.,alt);
  c+=sc*vis*(smoothstep(.0385,.0365,d)*1.6+.36*exp(-d*7.)+.16*exp(-d*2.4));
  // ay: gerçek evre
  vec2 mp=vec2(asp*.40,.30); vec2 q=(p-mp)/.034; float mr=dot(q,q);
  if(nt>.01){ if(mr<1.){ vec3 n=vec3(q,sqrt(1.-mr)); float ph=iSun.z*6.2832; float lit=smoothstep(-.05,.18,dot(n,vec3(sin(ph),0.,-cos(ph)))); float cr=fbm(q*2.1+4.); c=mix(c,vec3(.93,.91,.84)*(.62+.55*cr)*(.035+lit),nt*smoothstep(1.,.93,mr)); }
    c+=vec3(.35,.42,.60)*nt*.14*exp(-length(p-mp)*8.)*(.5-.5*cos(iSun.z*6.2832)); }
  // bulutlar
  float z=1./(max(p.y-HZ,.0)+.16); vec2 cu=vec2(p.x*z*.85+iTime*.006,z*1.5); float f=fbm(cu*1.35+fbm(cu*.8+3.)*.9); float cov=smoothstep(.80-uBulut*.55,1.08-uBulut*.42,f+.12)*smoothstep(.0,.10,e);
  float sh=fbm(cu*1.35+vec2(.16,.10)+fbm(cu*.8+3.)*.9);
  vec3 cl=vec3(.97,.98,1.)*day*(.76+.5*(f-sh)*2.); cl=mix(cl,mix(vec3(1.15,.50,.30),vec3(.45,.26,.42),smoothstep(.1,.6,e))*(.65+.7*side+(f-sh)*1.6),clamp(tw*1.05,0.,1.)); cl=mix(cl,vec3(.035,.042,.078)+vec3(.05,.03,.015)*exp(-e*4.),nt);
  return mix(c,cl,cov*.82);
}

// ufuk çizgisinin üstündeki her şey
vec3 scene(vec2 p, float px, float asp, bool refl){
  float alt,sx; timeOf(alt,sx); vec2 sun=vec2(sx,HZ+alt*.0125+.012); vec3 c=sky(p,alt,sun,asp);
  float day=smoothstep(-5.,14.,alt), tw=exp(-pow((alt-.5)/7.5,2.)), nt=smoothstep(1.,-9.,alt), y=p.y-HZ;
  vec3 haze=mix(mix(vec3(.60,.72,.83)*day,vec3(.80,.40,.30),tw*.9),vec3(.055,.060,.105),smoothstep(-3.,-13.,alt));
  // uzak tepeler
  float r1=.050+.030*sin(p.x*2.3+1.)+.022*vn(vec2(p.x*7.,1.)); c=mix(c,mix(haze,vec3(.10,.13,.22)*(.25+day*1.6),.30),smoothstep(px,-px,y-r1));
  float r2=.034+.022*sin(p.x*3.1+4.)+.012*vn(vec2(p.x*22.,5.)); vec3 k2=mix(haze,vec3(.06,.08,.14)*(.3+day*1.4),.55); float a2=smoothstep(px,-px,y-r2); c=mix(c,k2,a2);
  { vec2 g=vec2(p.x*190.,y*210.); float r=h2(floor(g)+41.); vec2 f=fract(g)-.5; c+=a2*step(.83,r)*smoothstep(.45,.05,length(f))*nt*uIsik*mix(vec3(1.,.62,.28),vec3(.8,.9,1.),step(.965,r))*.55; }
  // köprü (sağda, uzakta)
  { float bx=asp*.50, w=.30; vec2 q=vec2(p.x-bx,y); float deck=.088-.020*q.x*q.x/(w*w); float d=abs(y-deck)-.0022; d=max(d,abs(q.x)-.62);
    vec2 t=vec2(abs(abs(q.x)-w),y); float tower=max(abs(t.x-.0065)-.0026,y-.215); tower=min(tower,box(t,vec2(-.001,.150),vec2(.009,.155))); tower=min(tower,box(t,vec2(-.001,.205),vec2(.009,.212))); d=min(d,tower);
    float u=q.x/w; float cab=abs(u)<1.?.098+.112*u*u:mix(.210,.080,clamp((abs(u)-1.)/.95,0.,1.)); float cd=abs(y-cab); float sag=cd/sqrt(1.+(abs(u)<1.?.56*u*u:.02)); 
    float ropes=(y<cab&&y>deck)?smoothstep(.0013+px*.6,.0,abs(fract(q.x*62.)-.5)/62.-.0002)*.45:0.;
    vec3 bc=mix(haze*.62,vec3(.045,.05,.085),nt*.7+.2); float lim=step(abs(q.x),.62);
    c=mix(c,bc,smoothstep(px,-px,d)); c=mix(c,bc,(smoothstep(.0016+px,.0006,sag)+ropes*.6)*lim);
    vec3 led=mix(uKopru,uKopru.zxy,.5+.5*sin(iTime*.11)); float run=.72+.28*sin(q.x*26.-iTime*1.2);
    c+=lim*nt*uIsik*led*run*(exp(-sag*430.)*1.1+exp(-sag*60.)*.16+ropes*.55); c+=nt*uIsik*lim*vec3(1.,.72,.38)*exp(-abs(y-deck-.004)*520.)*step(.5,fract(q.x*75.))*.9; 
    vec2 cr=vec2(fract(q.x*9.-iTime*.10)-.5,y-deck-.003); c+=nt*lim*vec3(1.,.95,.85)*exp(-length(cr*vec2(.11,1.))*900.)*1.6; }
  // tarihi yarımada
  float hill=.030+.055*exp(-pow((p.x+asp*.46)/.34,2.))+.030*exp(-pow((p.x+.02)/.16,2.)); hill*=smoothstep(.27,.06,p.x);
  float bl=0.; for(int i=0;i<3;i++){ float fi=float(i), n=58.+fi*31.; float id=floor(p.x*n+fi*.37); bl=max(bl,(.012+.030*h1(id+fi*71.))*(1.-.2*fi)); }
  float city=y-hill-bl*smoothstep(.25,.10,p.x); city=max(city,p.x-.262);
  float d=min(city,mosque(vec2(p.x+asp*.50,y-.068),.36,1.)); d=min(d,mosque(vec2(p.x+asp*.215,y-.052),.27,1.)); d=min(d,mosque(vec2(p.x+asp*.78,y-.050),.20,0.)); d=min(d,galata(vec2(p.x-.045,y-.050),.42)); d=min(d,mosque(vec2(p.x-.165,y-.012),.15,0.));
  vec3 kc=mix(mix(vec3(.17,.20,.27)*day+vec3(.02),vec3(.115,.065,.10),tw),vec3(.013,.016,.033),nt); kc=mix(kc,haze,.16*exp(-y*14.)+.05); float m=smoothstep(px,-px,d);
  c=mix(c,kc,m);
  { vec2 g=vec2(p.x*230.,y*200.); vec2 id=floor(g); float r=h2(id); vec2 f=fract(g)-.5; float on=step(.76,r)*step(.12,h2(id+floor(iTime*.02+r*20.))); float w=smoothstep(.42,.12,max(abs(f.x),abs(f.y)*.8)); c+=smoothstep(px,-px,city+.004)*on*w*nt*uIsik*mix(vec3(1.,.66,.30),vec3(1.,.88,.66),h2(id+7.))*.85; }
  // camilerin alttan aydınlatması
  { float md=min(mosque(vec2(p.x+asp*.50,y-.068),.36,1.),mosque(vec2(p.x+asp*.215,y-.052),.27,1.)); float g2=galata(vec2(p.x-.045,y-.050),.42); float yy=clamp((y-.07)/.20,0.,1.);
    c+=smoothstep(px,-px,min(md,g2))*nt*uIsik*vec3(1.,.70,.36)*(.40*exp(-yy*2.2)+.05)*(.75+.35*vn(p*160.)); c+=nt*uIsik*vec3(1.,.55,.22)*.050*exp(-max(min(md,g2),0.)*26.); }
  // Kız Kulesi
  { vec2 q=vec2(p.x-asp*.375,y)/.62; float t=box(q,vec2(-.085,-.01),vec2(.085,.012)); t=min(t,box(q,vec2(-.060,.0),vec2(.045,.045))); t=min(t,box(q,vec2(-.021,.0),vec2(.021,.115))); t=min(t,box(q,vec2(-.027,.108),vec2(.027,.116))); t=min(t,box(q,vec2(-.014,.11),vec2(.014,.142))); t=min(t,dome(q,vec2(0.,.142),.0165)); t=min(t,box(q,vec2(-.0012,.15),vec2(.0012,.200))); t*=.62;
    vec3 tc=mix(mix((q.y>.11?vec3(.30,.33,.40):q.y<.012?vec3(.22,.23,.27):vec3(.80,.76,.70)*(.80+.30*smoothstep(-.03,.03,q.x)))*day+vec3(.02),vec3(.15,.085,.11),tw),vec3(.020,.020,.034),nt); c=mix(c,tc,smoothstep(px,-px,t)); c+=smoothstep(px,-px,t)*nt*uIsik*vec3(1.,.74,.42)*(.55*exp(-q.y*9.)+.08); c+=nt*uIsik*vec3(1.,.62,.28)*.10*exp(-max(t,0.)*34.);
    c+=nt*vec3(1.,.25,.15)*exp(-length(q-vec2(0.,.202))*260.)*(.5+.5*sin(iTime*2.2)); }
  // vapur
  { float L=2.*asp+.6; for(int i=0;i<2;i++){ float fi=float(i), dir=1.-2.*fi, X=(fract(iTime*(.0042+fi*.0015)+.42+fi*.33)-.5)*L*dir, s=.115-.035*fi; vec2 q=vec2((p.x-X)*dir,y+.004*fi-.001*sin(iTime*.9+fi))/s;
      float t=max(box(q,vec2(-.50,-.05),vec2(.50,.085)),dot(q-vec2(.47,.0),normalize(vec2(1.,-.55)))); t=min(t,box(q,vec2(-.42,.08),vec2(.36,.155))); t=min(t,box(q,vec2(-.34,.15),vec2(.27,.215))); t=min(t,box(q,vec2(.12,.21),vec2(.22,.262))); t=min(t,box(q,vec2(-.12,.21),vec2(-.045,.350))); t*=s;
      vec3 b=mix(mix(vec3(.90,.90,.88)*day+.02,vec3(.20,.12,.14),tw),vec3(.030,.032,.048),nt); if(q.y<.075) b*=vec3(.32,.34,.42); if(q.y>.27) b=mix(b,vec3(.75,.42,.10)*(day+.05),.7);
      c=mix(c,b,smoothstep(px,-px,t)); float win=step(.09,q.y)*step(q.y,.205)*step(abs(fract(q.y*14.2-.32)-.5),.27)*step(abs(fract(q.x*17.)-.5),.32)*step(-.40,q.x)*step(q.x,.33); c+=smoothstep(px,-px,t)*win*(nt*uIsik*vec3(1.,.80,.48)*1.05-.35*day*b);
      vec2 sm=q-vec2(-.08,.36); float sw=-sm.x*.35; float pl=smoothstep(.10+sw*.5,.0,abs(sm.y-sw*.38-.05*sin(sm.x*5.+iTime)))*smoothstep(-2.2,-.1,sm.x)*smoothstep(.05,-.05,sm.x)*fbm(sm*4.+vec2(iTime*.5,0.)); c=mix(c,haze*.8,pl*.30); } }
  // martılar
  if(!refl) for(int i=0;i<7;i++){ float fi=float(i), T=iTime*(.018+.006*h1(fi))+h1(fi+4.); vec2 b=vec2((fract(T)-.5)*2.6*asp*(mod(fi,2.)<.5?1.:-1.),.03+.20*h1(fi+9.)+.03*sin(T*31.)); vec2 q=(p-b)/(.013+.009*h1(fi+2.)); float a=abs(q.x), fl=.35+.40*sin(iTime*(4.+2.*h1(fi))+fi*2.)*smoothstep(-.2,.6,sin(iTime*.5+fi)); float w=abs(q.y-a*fl+a*a*.42)-.085*(1.-a); c=mix(c,mix(vec3(.93),vec3(.14,.09,.13),tw)*(1.-nt*.9),smoothstep(.10,-.02,w)*step(a,1.)*(1.-nt*.75)); }
  return c;
}

void mainImage(out vec4 o, in vec2 fc){
  float asp=.5*iResolution.x/iResolution.y, px=1./iResolution.y; vec2 p=(fc-.5*iResolution.xy)/iResolution.y; p.x+=(iCursor.x-.5)*.012*iCursor.w; vec3 c;
  if(p.y>HZ) c=scene(p,px,asp,false);
  else {
    float dy=HZ-p.y, z=1./(dy+.022), t=iTime*.55; float amp=uDalga*(.0025+dy*.085);
    float a=vn(vec2(p.x*z*1.6+t*.35,z*3.2+t))-.5, b=vn(vec2(p.x*z*3.7-t*.5,z*7.5+t*1.6))-.5, e=vn(vec2(p.x*z*9.,z*17.+t*2.6))-.5; float w=a+b*.6+e*.35;
    vec2 q=vec2(p.x+w*amp*.42,HZ+dy*1.12+w*amp*1.25); q.y=max(q.y,HZ+.0008); c=scene(q,px*2.+dy*.022,asp,true);
    float alt,sx; timeOf(alt,sx); float day=smoothstep(-5.,14.,alt), tw=exp(-pow((alt-.5)/7.5,2.)), nt=smoothstep(1.,-9.,alt);
    vec3 deep=mix(vec3(.035,.17,.24)*day,vec3(.13,.085,.14),tw); deep=mix(deep,vec3(.006,.011,.026),nt); float fr=mix(.80,.36,smoothstep(0.,.36,dy)); c=mix(deep,c,clamp(fr-w*.22,0.,1.));
    float gl=smoothstep(.34,.62,w+.15*vn(p*vec2(300.,500.)+t*3.)); vec3 sc=mix(vec3(1.,.55,.25),vec3(1.,.95,.85),smoothstep(0.,18.,alt)); c+=gl*sc*smoothstep(-4.,2.,alt)*exp(-abs(p.x-sx)*(7.-dy*8.))*.85;
    c+=smoothstep(.30,.60,w)*nt*vec3(.30,.36,.50)*exp(-abs(p.x-asp*.40)*9.)*(.5-.5*cos(iSun.z*6.2832))*.35;
    // tıklayınca halka
    vec2 cp=(iClick.xy-.5)*vec2(2.*asp,1.); float cd=length((p-cp)*vec2(1.,3.2)); float rg=cd-iClick.z*.16; c*=1.+.5*sin(rg*130.)*exp(-abs(rg)*38.)*exp(-iClick.z*1.5)*step(cp.y,HZ);
  }
  c*=1.-.22*dot(p/vec2(asp,.5),p/vec2(asp,.5))*.5; c=c/(1.+max(max(c.r,max(c.g,c.b))-.85,0.)*.6); o=vec4(c,1.);
}
