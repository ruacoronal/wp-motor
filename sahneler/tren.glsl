// @name Gece Treni
// @desc Kompartıman camından akan tepeler, uyuyan köyler ve ay. Camın kenarında dumanı tüten bir çay.
// @order 27
// @tag sehir
uniform float uHiz; // @slider "Trenin hızı" 0 2 1
uniform float uKar; // @toggle "Kar yağsın" 0
uniform float uSallan; // @slider "Sallantı" 0 1 0.5
uniform vec3 uLamba; // @color "Lamba" #ffb066
float h1(float n){ return fract(sin(n*91.345)*47453.5453); }
float h(vec2 p){ vec3 q=fract(vec3(p.xyx)*.1031); q+=dot(q,q.yzx+33.33); return fract((q.x+q.y)*q.z); }
float n(vec2 p){ vec2 i=floor(p),f=fract(p); f=f*f*(3.-2.*f); return mix(mix(h(i),h(i+vec2(1,0)),f.x),mix(h(i+vec2(0,1)),h(i+vec2(1,1)),f.x),f.y); }
float fbm(vec2 p){ float s=0.,a=.5; for(int i=0;i<4;i++){ s+=a*n(p); p=mat2(1.6,1.2,-1.2,1.6)*p+3.7; a*=.5; } return s; }
float rb(vec2 p,vec2 b,float r){ vec2 q=abs(p)-b+r; return length(max(q,0.))+min(max(q.x,q.y),0.)-r; }
vec3 outside(vec2 p,float t,float px){
  vec3 c=mix(vec3(.105,.150,.285),vec3(.018,.028,.080),smoothstep(-.10,.45,p.y)); vec2 mp=vec2(.36,.235); float md=length(p-mp); vec2 g=p*66., i=floor(g); float r=h(i); c+=step(.955,r)*exp(-dot(fract(g)-.5,fract(g)-.5)*34.)*.6*smoothstep(.02,.3,p.y);
  float cl=fbm(vec2(p.x*1.8+t*.010,p.y*6.)); c+=vec3(.90,.92,.98)*(smoothstep(.040,.037,md)*(.72+.30*fbm(p*36.))+.16*exp(-md*8.)); c=mix(c,vec3(.17,.21,.34)+vec3(.30,.32,.38)*exp(-md*5.),smoothstep(.48,.80,cl)*.55*smoothstep(-.1,.15,p.y));
  for(int k=0;k<5;k++){ float f=float(k), z=f/4., sp=mix(.010,.36,z*z), X=p.x+t*sp+f*11.; float fr=mix(1.3,.85,z), H=mix(.045,-.215,z)+mix(.13,.07,z)*(fbm(vec2(X*fr,f*3.))-.45)*1.6; if(k==0) H+=.05*abs(n(vec2(X*4.6,2.))-.5);
    vec3 k_=mix(vec3(.080,.115,.215),vec3(.012,.019,.036),pow(z,.6)); float d=p.y-H;
    if(k==2||k==3){ float s=k==2?30.:17., T=X*s, id=floor(T); float r1=h1(id+f*31.); float w=n(vec2(X*2.2,f+5.)); if(w>.46){ float th=(.018+.022*r1)*(k==2?.8:1.5); float x=(fract(T)-.5)/s; float cone=abs(x)*3.4+(d-th)*.62; d=min(d,max(cone*.6,d-th)); } }
    c=mix(c,k_*(1.+.35*fbm(vec2(X*9.,p.y*24.))),smoothstep(px*(1.+z*5.),-px*(1.+z*5.),d));
    if(k==1||k==2){ // köyler: evlerin ışıklı pencereleri kümelenir
      float s=k==1?58.:34.; vec2 q=vec2(X,p.y-H+(k==1?.012:.020))*s; vec2 id=floor(q); float vil=smoothstep(.56,.66,n(vec2(X*.85+f*7.,f*9.))); float on=step(h(id+f*13.),.36)*vil*step(-2.,id.y)*step(id.y,-.5); vec2 e=fract(q)-.5; vec3 lk=mix(vec3(1.,.66,.28),vec3(1.,.88,.62),h(id+3.)); float l=length(e*vec2(1.2,1.)); c+=lk*on*(smoothstep(.26,.12,max(abs(e.x),abs(e.y)))*1.1+exp(-l*l*9.)*.22)*(.8+.2*sin(iTime*1.3+id.x)); } }
  // direkler ve teller
  { float X=p.x+t*1.35, s=.55, id=floor(X*s), x=(fract(X*s)-.5)/s, bl=px*(2.+uHiz*7.); float pl=max(abs(x)-.0045,p.y-.215); pl=min(pl,max(abs(p.y-.175)-.004,abs(x)-.040)); float u=fract(X*s+.5)*2.-1.; float sag=.176-.050*(1.-u*u); float w=min(abs(p.y-sag),abs(p.y-sag+.018)); c=mix(c,vec3(.008,.012,.022),smoothstep(px*1.3,0.,w)*.75); c=mix(c,vec3(.007,.010,.018),smoothstep(bl,-bl,pl)); }
  { float X=p.x+t*2.1; float g=-.300+.018*fbm(vec2(X*6.,1.)); c=mix(c,vec3(.006,.009,.016)*(.7+.6*n(vec2(X*4.,p.y*70.))),smoothstep(.012,-.012,p.y-g)); }
  if(uKar>.5) for(int L=0;L<4;L++){ float f=float(L), s=22.-f*4.6; vec2 q=vec2(p.x+t*(.28+.24*f)+.02*sin(iTime+f),p.y+iTime*(.05+.03*f)+p.x*.12)*vec2(s*.62,s)+f*7.; vec2 id=floor(q), r2=vec2(h(id),h(id+9.)); vec2 e=fract(q)-.25-.5*r2; e.x*=.55; c+=vec3(.70,.78,.95)*smoothstep(.075,.01,length(e))*step(.62,r2.x)*(.34+.10*f); }
  return c; }
void mainImage(out vec4 o,in vec2 fc){
  vec2 p=(fc-.5*iResolution.xy)/iResolution.y; float A=iResolution.x/iResolution.y, px=1.4/iResolution.y, t=iTime*uHiz; vec2 par=(iCursor.xy-.5)*iCursor.w; float jolt=uSallan*uHiz*(.0016*sin(iTime*7.3)+.0010*sin(iTime*11.9)+.0035*exp(-fract(iTime*.45)*9.)*sin(iTime*38.));
  vec2 q=p-par*.018; q.y+=jolt; float W=A*.5-.105; vec2 wc=vec2(0.,.060); float win=rb(q-wc,vec2(W,.375),.055); float lamp=.94+.06*sin(iTime*1.1)*sin(iTime*.73);
  vec3 c; vec3 warm=uLamba*uLamba;
  if(win<px){ c=outside(p+par*.03+vec2(0.,-jolt*.6),t,px); vec2 v=q-wc; c+=warm*lamp*(.030+.085*exp(-length((v-vec2(-W*.72,.12))*vec2(1.,.8))*3.6)); { vec2 e=v-vec2(-W*.70,.13); float sh=max(abs(e.x)-.045+.020*smoothstep(-.03,.03,e.y),abs(e.y)-.030); c+=warm*.36*smoothstep(.010,-.010,sh)+warm*.10*exp(-max(sh,0.)*22.); }
    float mist=smoothstep(-.375,-.20,v.y); c=mix(vec3(.10,.115,.150)+warm*.05,c,.80+.20*mist); float dg=v.x*.8+v.y; c+=vec3(.55,.62,.80)*.018*(smoothstep(.02,0.,abs(dg-.18)-.06)+smoothstep(.02,0.,abs(dg-.36)-.02)); float in_=smoothstep(.030,0.,-win); c*=1.-.45*in_; }
  else { // ahşap kaplama
    float gr=fbm(vec2(q.x*2.2,q.y*38.)+fbm(q*vec2(1.5,7.))*2.6); vec3 wd=mix(vec3(.120,.052,.026),vec3(.225,.105,.050),gr); float pn=smoothstep(.0,.004,abs(abs(q.x)-W-.052)-.0015); wd*=.55+.45*pn; float ll=exp(-length((q-vec2(-W*.98,.20))*vec2(1.25,.75))*2.1), lr=exp(-length((q-vec2(W*1.0,.20))*vec2(1.25,.75))*2.1)*.55; c=wd*(.16+warm*lamp*(ll*2.2+lr*1.8)+.10*vec3(.5,.6,.9)*exp(-win*26.));
    float fr=win-.020; vec3 br=vec3(.50,.36,.20)*(.10+warm*lamp*(ll*1.9+lr*1.5))*(.65+.6*smoothstep(-.012,.012,fr)); c=mix(c,br*(1.+.5*sin(win*420.)*.3),smoothstep(px,-px,fr)); c=mix(c,c*.25,smoothstep(px*2.,0.,abs(fr))); }
  // pervaz ve bardak
  float sy=-.352+jolt*.5; vec2 s=p-par*.030; float sill=s.y-sy; if(sill<px){ float dp=-sill; float gr=fbm(vec2(s.x*1.6,dp*60.)+fbm(s*vec2(2.,9.))*2.); vec3 w=mix(vec3(.150,.066,.032),vec3(.265,.128,.062),gr)*(.20+warm*lamp*1.5*exp(-abs(s.x+W*.72)*1.15)+vec3(.10,.13,.22)*exp(-dp*14.)*1.4); w+=vec3(.55,.62,.80)*.05*exp(-pow((s.x-.36)*3.2,2.))*exp(-dp*9.); w*=1.-.45*smoothstep(.004,0.,abs(dp-.030)); w=mix(w*1.35,w,smoothstep(0.,.006,dp)); c=mix(c,w,smoothstep(px,-px,sill)); }
  vec2 b=s-vec2(-W*.50,sy-.018); c*=1.-.55*exp(-dot(b*vec2(9.,34.),b*vec2(9.,34.)));
  { // ince belli bardak, tabak ve kaşık
    float y=b.y/.118; float hw=y<.0?.0:.0285+.0085*cos(y*5.6+.25)+.006*smoothstep(.75,1.,y); float gl=max(abs(b.x)-hw,max(-b.y,b.y-.118)); float pl=length(vec2(b.x,(b.y+.001)*5.2))-.062; vec3 pc=vec3(.72,.70,.68)*(.10+warm*lamp*.75)*(.75+.35*smoothstep(-.06,.06,-b.x)); c=mix(c,pc,smoothstep(px*2.,-px*2.,pl)); c=mix(c,vec3(.55,.10,.06)*(.12+warm*lamp*.8),smoothstep(px*1.5,0.,abs(pl+.012)-.0012));
    if(gl<px){ float tea=smoothstep(.090,.086,b.y)*smoothstep(.006,.010,b.y); vec3 back=c*.86+.012; vec3 tc=vec3(.62,.13,.022)*(.22+warm*lamp*1.35)*(.70+.60*smoothstep(-.03,.03,b.x))+vec3(1.,.36,.06)*.20*exp(-pow((b.x-.010)*70.,2.)); vec3 g=mix(back,tc,tea*.94); g+=vec3(.95,.90,.85)*(.36*smoothstep(.0035,.0,abs(b.x+hw*.62)-.0010)+.16*smoothstep(.003,0.,abs(gl+.0015)-.0006))*lamp; g+=vec3(1.,.62,.32)*.45*smoothstep(.0022,0.,abs(b.y-.0885)-.0004)*step(abs(b.x),hw); c=mix(c,g,smoothstep(px,-px,gl)); }
    vec2 v=b-vec2(0.,.125); if(v.y>0.){ float sw=.016*sin(v.y*24.-iTime*1.5)*smoothstep(0.,.10,v.y)+.010*sin(v.y*51.-iTime*2.1); float st=exp(-pow((v.x-sw)/(.010+.075*v.y),2.))*smoothstep(0.,.03,v.y)*exp(-v.y*8.5)*fbm(vec2(v.x*32.-sw*9.,v.y*15.-iTime*1.0)); c+=vec3(.90,.88,.86)*st*.62; } }
  c+=warm*lamp*.055*exp(-length(p-vec2(-W*1.0,.25))*1.7); c=1.-exp(-c*1.55); o=vec4(c*(1.-.42*dot(p*.72,p*.72)),1.);
}
