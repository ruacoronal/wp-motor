// @name Kum Denizi
// @desc Rüzgârın sırtlarından kum savurduğu kum tepeleri. Saatine göre gün batımı ya da yıldızlı gece.
// @order 22
// @tag doga
uniform float uAn; // @select "Vakit" "Bulunduğun saat|Gün batımı|Gece" 0
uniform float uRuzgar; // @slider "Rüzgâr" 0 2 1
uniform vec3 uKum; // @color "Kum" #e0a060
float h1(float n){ return fract(sin(n*91.345)*47453.5453); }
float h(vec2 p){ vec3 q=fract(vec3(p.xyx)*.1031); q+=dot(q,q.yzx+33.33); return fract((q.x+q.y)*q.z); }
float n(vec2 p){ vec2 i=floor(p),f=fract(p); f=f*f*(3.-2.*f); return mix(mix(h(i),h(i+vec2(1,0)),f.x),mix(h(i+vec2(0,1)),h(i+vec2(1,1)),f.x),f.y); }
float fbm(vec2 p){ float s=0.,a=.5; for(int i=0;i<5;i++){ s+=a*n(p); p=mat2(1.6,1.2,-1.2,1.6)*p+3.7; a*=.5; } return s; }
// Tepenin sırt çizgisi: keskin doruklar için mutlak değerli gürültü.
float ridge(float x,float f){ float a=1.-abs(2.*n(vec2(x*1.05+f*5.3,f*3.1))-1.), b=1.-abs(2.*n(vec2(x*2.3+f*9.1,f*7.7))-1.); return a*a*.72+b*b*.20; }
void mainImage(out vec4 o,in vec2 fc){
  vec2 p=(fc-.5*iResolution.xy)/iResolution.y; float t=iTime, px=1.4/iResolution.y; float nt=uAn<.5?smoothstep(4.,-7.,iSun.x):uAn<1.5?0.:1.; vec2 par=(iCursor.xy-.5)*iCursor.w;
  vec3 zen=mix(vec3(.20,.22,.44),vec3(.012,.018,.052),nt), mid=mix(vec3(.86,.42,.34),vec3(.040,.058,.135),nt), hor=mix(vec3(1.,.70,.38),vec3(.115,.120,.21),nt); float y=p.y+.02;
  vec3 c=mix(hor,mid,smoothstep(-.02,.20,y)); c=mix(c,zen,smoothstep(.12,.58,y)); vec2 sp=mix(vec2(.34,.045),vec2(-.40,.31),nt); float sd=length(p-sp);
  if(nt>.01){ vec2 q=mat2(.86,.51,-.51,.86)*(p-vec2(.1,.2)); float mw=exp(-q.y*q.y*26.)*(.35+.9*fbm(q*5.+2.)); mw*=1.-.75*smoothstep(.45,.75,fbm(q*vec2(6.,14.)+9.))*exp(-q.y*q.y*160.); c+=nt*vec3(.30,.31,.44)*mw*.62*smoothstep(-.04,.22,p.y);
    for(int k=0;k<3;k++){ float f=float(k), s=46.+f*40.; vec2 g=p*s+f*11., i=floor(g); float r=h(i); vec2 e=fract(g)-.3-.4*vec2(h(i+3.),h(i+7.)); c+=nt*step(.90-.05*mw,r)*exp(-dot(e,e)*(60.+f*30.))*(.75-.18*f)*(.6+.4*sin(t*(.7+r)+r*60.))*mix(vec3(.75,.85,1.),vec3(1.,.86,.70),h(i+13.)); }
    c+=nt*vec3(.90,.92,1.)*(smoothstep(.034,.031,sd)*(.80+.25*fbm(p*42.))-smoothstep(.034,.031,length(p-sp-vec2(.015,.007)))*.78*smoothstep(.034,.031,sd)+.10*exp(-sd*13.)); }
  c+=(1.-nt)*(vec3(1.,.86,.58)*smoothstep(.058,.054,sd)*.9+vec3(1.,.55,.25)*(exp(-sd*4.6)*.42+exp(-sd*15.)*.35)); c+=(1.-nt)*vec3(.35,.12,.10)*smoothstep(.52,.78,fbm(vec2(p.x*2.2-t*.006,p.y*11.)))*smoothstep(.0,.10,p.y)*smoothstep(.34,.12,p.y)*.6;
  vec3 L=normalize(mix(vec3(.80,.34,.30),vec3(-.70,.62,.35),nt)); vec3 sun=mix(vec3(1.30,.84,.52),vec3(.34,.42,.66),nt), amb=mix(vec3(.30,.20,.30),vec3(.050,.062,.115),nt);
  for(int k=0;k<6;k++){ float f=float(k), z=f/5.; float s=mix(2.7,.62,z), X=(p.x+par.x*.035*z)*s+f*3.9; float base=mix(-.030,-.60,pow(z,1.25)), hgt=mix(.060,.34,z); float r=ridge(X,f), H=base+hgt*r+par.y*.01*z; float dy=p.y-H; float dd=max(-dy,0.), e=.006+dd*1.5, X2=X+dd*(1.7*sin(f*2.+X*.7)+.9)+.16*sin(dd*17.+f*3.)*smoothstep(0.,.10,dd), sl=(ridge(X2+e,f)-ridge(X2-e,f))/(2.*e)*hgt*s; // sırttan aşağı kıvrılan ve yumuşayan gölge sınırı
    // sırttan savrulan kum
    float sm=fbm(vec2(p.x*(5.-2.*z)-t*.42*uRuzgar,(p.y-H)*16.+f*4.)); float spin=exp(-max(dy,0.)*mix(70.,20.,z))*smoothstep(.35,.85,sm)*smoothstep(.42,.80,r)*step(0.,dy); c=mix(c,(sun*.75+amb)*mix(uKum,vec3(1.),.25),spin*.42*min(uRuzgar,1.5)*(1.-.4*nt));
    if(dy>px*2.) continue; float dep=-dy;
    float curve=sl*exp(-dep*2.0)+.42*(n(vec2(X*1.6+dep*2.2,dep*3.4+f))-.5); vec3 N=normalize(vec3(-curve*1.15*(nt>.5?-1.:1.)*(nt>.5?-1.:1.),.62,.55+dep)); float di=clamp(dot(N,L),0.,1.);
    float sc=mix(260.,58.,z); float wv=n(vec2(p.x*7.+f,dep*9.))*7.; float rp=sin((dep*1.6+.32*p.x)*sc+wv+t*.10*uRuzgar)*.5+.5; di*=1.-.20*rp*smoothstep(.0,.10,dep)*(.4+.6*z); float shd=smoothstep(-.10,.55,sl*(nt>.5?1.:-1.)+.15*n(vec2(X*2.,dep*6.)))*exp(-dep*3.4); di*=1.-.70*shd;
    vec3 k_=uKum*uKum*(sun*di*1.18+amb*(.55+.45*r)); k_+=uKum*sun*.35*exp(-dep*mix(210.,60.,z))*(1.-shd); k_+=sun*.10*step(.994,h(floor(fc*.5)+floor(t*2.)))*z*di; float fog=mix(.72,0.,sqrt(z)); k_=mix(k_,mix(hor,mid,.25)*mix(.86,.72,nt),fog); c=mix(c,k_,smoothstep(px,-px,dy)); }
  float veil=fbm(vec2(p.x*2.4-t*.22*uRuzgar,p.y*9.)); c=mix(c,(hor*.8+uKum*.12),smoothstep(.45,.85,veil)*smoothstep(.02,-.18,p.y)*.18*min(1.5,uRuzgar)*(1.-.5*nt));
  c=1.-exp(-c*1.45); o=vec4(c*(1.-.35*dot(p*.8,p*.8)),1.);
}
