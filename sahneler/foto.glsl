// @name Fotoğrafım
// @desc Kendi fotoğrafına derinlik, ışık ve hava verir. Seçim yapmazsan Windows duvar kağıdını canlandırır.
// @order 90
// @tag kendi
// @uses photo
uniform float uHava; // @select "Efekt" "Yok|Kar|Sis|Yağmur|Yaprak" 0
uniform float uYogun; // @slider "Efekt yoğunluğu" 0 2 1
uniform float uToz; // @slider "Işık tozu" 0 1 0.5
uniform float uIsin; // @slider "Işık huzmesi" 0 1 0
uniform float uDerin; // @slider "Derinlik" 0 2 1
uniform float uFare; // @slider "Fareyle derinlik" 0 2 1
uniform float uGez; // @slider "Kamera gezinmesi" 0 2 1
uniform float uParlak; // @slider "Parlaklık" 0.4 1.4 1
uniform float uRenk; // @slider "Doygunluk" 0 2 1
float h1(float n){ return fract(sin(n*91.345)*47453.5453); }
float h(vec2 p){ vec3 q=fract(vec3(p.xyx)*.1031); q+=dot(q,q.yzx+33.33); return fract((q.x+q.y)*q.z); }
float n(vec2 p){ vec2 i=floor(p),f=fract(p); f=f*f*(3.-2.*f); return mix(mix(h(i),h(i+vec2(1,0)),f.x),mix(h(i+vec2(0,1)),h(i+vec2(1,1)),f.x),f.y); }
float fbm(vec2 p){ return n(p)*.55+n(p*2.1+3.)*.28+n(p*4.3+7.)*.17; }
// Camdaki damlalar: xy fotoğrafı büken eğim, z damlanın kapladığı yer.
vec3 bead(vec2 p,float s,float sd){
  vec2 g=p*s, i=floor(g); float r=h(i+sd), a=h(i+sd+17.), life=fract(iTime*(.03+.05*a)+r); vec2 c=.3+.4*vec2(a,h(i+sd+31.)), e=fract(g)-c;
  e.y-=life*life*.12; float R=(.07+.17*r)*smoothstep(0.,.05,life)*smoothstep(1.,.75,life)*step(r,.10+.40*uYogun); if(R<.004) return vec3(0.); float d=length(e*vec2(1.,.86));
  float m=smoothstep(R,R*.72,d); return vec3(-e/max(R,.01)*m,m); }
// Düşen yaprak: xyz renk, w kapladığı yer.
vec4 leaf(vec2 p,float s,float sd,float t){
  vec2 g=p*s; g.x+=t*.22+.55*sin(t*.45+sd*3.); g.y+=t*(.42+.06*sd); vec2 i=floor(g); float r=h(i+sd*7.); if(r>.16+.26*uYogun) return vec4(0.);
  float a=h(i+sd*7.+11.), b=h(i+sd*7.+23.); vec2 e=fract(g)-vec2(.36+.28*a,.36+.28*b)-vec2(.10*sin(t*(.8+a)+b*6.),0.);
  float w=t*(.5+a)*(b>.5?1.:-1.)+a*6.; e=mat2(cos(w),sin(w),-sin(w),cos(w))*e; float tilt=.35+.65*abs(cos(t*(.7+.8*b)+a*9.)); e.x/=tilt;
  float L=.13+.06*b, y=e.y/L, half_=.46*L*sqrt(max(0.,1.-y*y))*(1.-.42*y)*(1.+.10*sin(y*26.)); float d=abs(e.x)-half_; float px=s*1.6/iResolution.y;
  float m=smoothstep(px,-px,d)*step(abs(y),1.); m=max(m,smoothstep(px*1.3,0.,abs(e.x)-.006)*step(-1.55,y)*step(y,-.9));
  vec3 k=a<.34?vec3(.86,.36,.08):a<.62?vec3(.93,.62,.12):a<.84?vec3(.66,.16,.07):vec3(.62,.52,.14); k*=.62+.5*tilt; k*=1.-.32*smoothstep(px+.006,0.,abs(e.x)); k*=1.-.16*smoothstep(.12,0.,abs(fract((y+abs(e.x)/L*1.1)*3.2)-.5));
  return vec4(k,m); }
void mainImage(out vec4 o,in vec2 fc){
  vec2 s=fc/iResolution.xy-.5; float A=iResolution.x/iResolution.y; if(iPhotoAspect<=0.){ o=vec4(vec3(.03),1.); return; }
  vec2 k=A/iPhotoAspect>1.?vec2(1.,iPhotoAspect/A):vec2(A/iPhotoAspect,1.); vec2 cam=vec2(sin(iTime*.11),cos(iTime*.083))*.55*uGez+(iCursor.xy-.5)*1.6*iCursor.w*uFare; vec2 b=s*k*(.93-.015*uGez*sin(iTime*.05)); vec2 p=s*vec2(A,1.);
  bool kar=uHava>.5&&uHava<1.5, sis=uHava>1.5&&uHava<2.5, yag=uHava>2.5&&uHava<3.5, yap=uHava>3.5; vec3 cam_=vec3(0.); if(yag){ cam_=bead(p,8.,1.); vec3 q=bead(p+.37,19.,5.); if(q.z>cam_.z) cam_=q; b+=cam_.xy*vec2(1./A,1.)*.045*k; }
  // derinlik tahmini: bulanık parlaklık + dikey konum
  vec2 u=b; for(int i=0;i<3;i++){ vec3 l=textureLod(iPhoto,u+.5,5.5).rgb; float dep=mix(1.-dot(l,vec3(.3,.5,.2)),.5-u.y,.6); u=b+cam*(dep-.45)*.026*uDerin; }
  vec3 c=texture(iPhoto,clamp(u+.5,.001,.999)).rgb; vec3 bl=textureLod(iPhoto,u+.5,5.).rgb; c+=bl*bl*bl*.22*(.6+.4*sin(iTime*.35)); float g=dot(c,vec3(.3,.59,.11)); c=mix(vec3(g),c,uRenk)*uParlak;
  if(yag){ float wet=min(1.,uYogun); c=mix(c,mix(vec3(dot(c,vec3(.33))),c,.72)*vec3(.74,.80,.88),.75*wet); c+=cam_.z*(.05+.55*pow(max(0.,dot(cam_.xy,vec2(.55,-.75))),3.)); }
  if(uIsin>.001){ vec2 q=p-vec2(-A*.42,.72); float a=atan(q.x,-q.y), l=length(q); float r=n(vec2(a*7.+iTime*.05,1.))*.6+n(vec2(a*17.-iTime*.07,5.))*.4; r=smoothstep(.36,.85,r)*exp(-l*.95)*smoothstep(1.35,.2,abs(a-.55)); c+=vec3(1.,.86,.62)*(.35+.65*dot(bl,vec3(.33)))*r*uIsin*1.55; }
  for(int i=0;i<26;i++){ float f=float(i), z=.35+.65*h1(f+3.); vec2 q=vec2(fract(h1(f)+iTime*.006*z*(h1(f+8.)-.3)+cam.x*.02*z)-.5,fract(h1(f+5.)+iTime*.009*z)-.5)*vec2(A,1.)*1.1; q.x+=.03*sin(iTime*.4*z+f); float r=.0035+.013*z*z*h1(f+2.), d=length(p-q); c+=uToz*mix(bl,vec3(1.,.90,.72),.6)*smoothstep(r,r*.35,d)*.32*(.4+.6*sin(iTime*(.3+z*.5)+f*3.))*step(0.,sin(iTime*(.3+z*.5)+f*3.)+.6); }
  if(kar) for(int L=0;L<5;L++){ float f=float(L), sc=5.+f*4.5; vec2 q=(p-cam*.010*(5.-f))*sc+vec2(iTime*.25+sin(iTime*.3+f)*.6,iTime*(1.6-f*.10))+f*9.; vec2 i=floor(q); vec2 r=vec2(h(i+f),h(i+f+40.)); float d=length(fract(q)-.25-.5*r); c+=smoothstep(.13,.02,d)*step(1.-.55*uYogun,r.x)*(.75-f*.11); }
  if(sis){ float fg=fbm(vec2(p.x*1.7-iTime*.035,p.y*3.+iTime*.01)+fbm(p*2.+iTime*.02)); c=mix(c,vec3(.80,.83,.87)*(.3+.7*dot(bl,vec3(.33))+.12),min(.94,smoothstep(.28,.85,fg)*smoothstep(.42,-.42,p.y)*.78*uYogun)); }
  if(yag) for(int L=0;L<5;L++){ float f=float(L), sc=11.+f*9.; vec2 q=(p-cam*.008*(5.-f)); q.x+=q.y*.10; q*=vec2(sc,1.15+.22*f); float id=floor(q.x), r=h1(id+f*37.); q.y+=iTime*(2.9-.30*f)*(.85+.3*r)+r*9.; float iy=floor(q.y), fy=fract(q.y), on=step(h(vec2(id,iy)+f*5.),.18+.36*uYogun); float x=abs(fract(q.x)-.25-.5*r), len=.16+.14*r; float d=smoothstep(.034+.010*f,0.,x)*smoothstep(0.,.02,fy)*smoothstep(len,.02,fy)*on; c+=(bl*.55+vec3(.20,.23,.27))*d*(.62-.09*f); }
  if(yap) for(int L=2;L>=0;L--){ float f=float(L); vec4 l=leaf(p-cam*.012*(3.-f),1.9+f*1.7,f+1.,iTime*.62); c=mix(c,l.rgb*(.30+.95*dot(bl,vec3(.33)))*uParlak*(1.-.12*f),l.a*(1.-.10*f)); }
  c*=1.-.45*dot(s,s); o=vec4(c,1.);
}
