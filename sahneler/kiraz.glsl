// @name Kiraz Çiçeği
// @desc Dallardan süzülen yapraklar, pastel bir gökyüzü. Tıklayınca rüzgâr çıkar.
// @order 15
// @tag doga etkilesimli
uniform float uYaprak; // @slider "Yaprak" 0 1 0.55
uniform float uHiz; // @slider "Hız" 0 3 1
uniform vec3 uPembe; // @color "Çiçek" #ff9fc0
uniform vec3 uGok1; // @color "Gökyüzü üst" #86a8e0
uniform vec3 uGok2; // @color "Gökyüzü alt" #ffe1d2
float h1(float n){ return fract(sin(n*91.345)*47453.5453); }
float h(vec2 p){ vec3 q=fract(vec3(p.xyx)*.1031); q+=dot(q,q.yzx+33.33); return fract((q.x+q.y)*q.z); }
float n(vec2 p){ vec2 i=floor(p),f=fract(p); f=f*f*(3.-2.*f); return mix(mix(h(i),h(i+vec2(1,0)),f.x),mix(h(i+vec2(0,1)),h(i+vec2(1,1)),f.x),f.y); }
float fbm(vec2 p){ float s=0.,a=.5; for(int i=0;i<5;i++){ s+=a*n(p); p=mat2(1.6,1.2,-1.2,1.6)*p+3.7; a*=.5; } return s; }
float seg(vec2 p,vec2 a,vec2 b,float r1,float r2){ vec2 d=b-a; float k=clamp(dot(p-a,d)/dot(d,d),0.,1.); return length(p-a-d*k)-mix(r1,r2,k); }
vec3 blossoms(vec3 c,vec2 p,float A,float t){ // küme küme çiçek
  if(min(length((p-vec2(A*.60,.56))*vec2(.62,1.12)),length((p-vec2(-A*.62,.60))*vec2(.80,1.30))*1.42)>.86) return c;
  for(int L=0;L<3;L++){ float f=float(L), s=9.+f*5.; vec2 q=p+vec2(.004*sin(t*.6+p.y*5.+f),.003*sin(t*.5+p.x*6.)); vec2 g=q*s+f*7.3; vec2 i=floor(g); for(int y=-1;y<=1;y++) for(int x=-1;x<=1;x++){ vec2 k=i+vec2(x,y); vec2 r=vec2(h(k+f*5.),h(k+f*5.+33.)); vec2 ce=(k+.2+.6*r-f*7.3)/s; float R=length((ce-vec2(A*.60,.56))*vec2(.62,1.12)), l=length((ce-vec2(-A*.62,.60))*vec2(.80,1.30)); float in_=smoothstep(.62,.36,min(R,l*1.42)+.30*(n(ce*8.)-.5)); if(r.x>in_) continue;
      vec2 e=(q-ce)*s; float a=atan(e.y,e.x)+r.y*6.28, rd=.50*(.72+.28*abs(cos(a*2.5)))*(.75+.5*r.x); float d=length(e); float m=smoothstep(rd,rd*.74,d); vec3 col=mix(uPembe*1.02,vec3(1.,.95,.96),smoothstep(.05,.9,d/rd)*.55+.30*r.y); col*=.80+.26*smoothstep(-.3,.4,e.y)+.05*f; col=mix(col,vec3(.86,.34,.46),smoothstep(.16,.04,d)*.65); c=mix(c,col,m*mix(.94,.85,f/2.)); } } return c; }
void mainImage(out vec4 o,in vec2 fc){
  vec2 p=(fc-.5*iResolution.xy)/iResolution.y; float A=iResolution.x/iResolution.y*.5*1.78/1.78, t=iTime*uHiz, px=1.5/iResolution.y; vec2 par=(iCursor.xy-.5)*iCursor.w;
  vec3 c=mix(uGok2,uGok1,smoothstep(-.35,.55,p.y)); float sd=length(p-vec2(-.12,-.04)); c+=vec3(1.,.90,.74)*(.30*exp(-sd*3.5)+.42*smoothstep(.088,.070,sd)); c=mix(c,vec3(1.,.97,.96),smoothstep(.46,.86,fbm(vec2(p.x*1.4+t*.008,p.y*4.2)))*.50);
  float pk=-.02-.40*pow(abs(p.x-.16),.80)*1.05; pk=min(pk,-.055+.008*n(vec2(p.x*46.,1.))); vec3 mt=mix(uGok1*.74,uGok2,.42); float sn=smoothstep(-.115,-.095,p.y+.018*n(vec2(p.x*40.,4.))); c=mix(c,mix(mt,vec3(1.,.97,.98),sn*.80),smoothstep(px*2.,-px*2.,p.y-pk)*.72);
  for(int i=0;i<4;i++){ float f=float(i), z=f/3.; float g=-.225-.066*f+.035*sin(p.x*(2.+f*.6)+f*1.9+par.x*.1*z)+.026*fbm(vec2(p.x*(9.-f),f)); vec3 k=mix(mix(uGok1,uGok2,.55)*.90,mix(uPembe,vec3(.42,.60,.46),.74)*.86,.25+.6*z); k*=.92+.16*fbm(p*vec2(22.,34.)+f); c=mix(c,k,smoothstep(px*2.,-px,p.y-g)); c=mix(c,uGok2,.36*exp(-pow((p.y-g+.035)/.030,2.))*(1.-z*.6)); }
  vec2 q=p+par*vec2(-.02,-.01); q.y+=.003*sin(t*.5+q.x*3.); vec3 bk=vec3(.25,.16,.18); float d=seg(q,vec2(A*1.12,.10),vec2(A*.66,.27),.021,.013); d=min(d,seg(q,vec2(A*.66,.27),vec2(A*.22,.30),.013,.006)); d=min(d,seg(q,vec2(A*.22,.30),vec2(-.02,.245),.006,.002)); d=min(d,seg(q,vec2(A*.74,.24),vec2(A*.48,.43),.010,.004)); d=min(d,seg(q,vec2(A*.50,.285),vec2(A*.32,.20),.006,.002)); d=min(d,seg(q,vec2(-A*1.1,.42),vec2(-A*.62,.37),.014,.006)); d=min(d,seg(q,vec2(-A*.62,.37),vec2(-A*.40,.29),.006,.002)); d+=.004*(n(q*60.)-.5); c=mix(c,bk*(.85+.5*smoothstep(.0,-.012,d)),smoothstep(px,-px,d)); c=blossoms(c,q,A,t);
  float gust=exp(-iClick.z*.7)*.35*step(iClick.z,8.); for(int i=0;i<46;i++){ float f=float(i); if(f>uYaprak*46.) break; float z=h1(f+2.), sp=.020+.034*z; vec2 b=vec2(fract(h1(f)-t*sp*.75-gust*(.5+z)*.6)-.5,fract(h1(f+7.)-t*sp)-.5)*vec2(2.*A+.2,1.15); b+=vec2(.035*sin(t*.7+f*2.),.014*sin(t*1.1+f)); vec2 e=p+par*.03*z-b; float an=t*(.5+.6*h1(f+3.))+f; e=mat2(cos(an),sin(an),-sin(an),cos(an))*e; float s=.0068+.012*z*z; e/=s; e.y/=.42+.40*abs(sin(t*.8+f*1.7)); float pd=length(vec2(e.x,e.y*(1.25+.45*e.x)))-1.; float bl=.10+.55*smoothstep(.72,1.,z); c=mix(c,mix(uPembe,vec3(1.,.95,.96),.38+.25*e.x*.5)*(.92+.10*z),smoothstep(bl,-bl,pd)*mix(.92,.70,smoothstep(.72,1.,z))); }
  o=vec4(min(c,1.)*(1.-.16*dot(p,p)),1.);
}
