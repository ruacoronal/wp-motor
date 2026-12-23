// @name Kâğıt Uçak
// @desc Kat kat kesilmiş kâğıttan bir gökyüzü. Düğmeye basınca kâğıt uçağı fırtına bulutlarının arasından sen uçurursun.
// @order 29
// @tag soyut
// @oyun ucak
// Bulutların akış hızı src/Oyun.cs içindeki Flight.SceneSpeed ile aynıdır; biri değişirse öteki de değişmeli.
uniform float uHiz; // @slider "Hız" 0 3 1
uniform float uGolge; // @slider "Kâğıt gölgesi" 0 1 0.7
uniform float uRenkler; // @select "Renkler" "Gün doğumu|Mint|Gece" 0
float h1(float n){ return fract(sin(n*91.345)*47453.5453); }
float h(vec2 p){ vec3 q=fract(vec3(p.xyx)*.1031); q+=dot(q,q.yzx+33.33); return fract((q.x+q.y)*q.z); }
float n(vec2 p){ vec2 i=floor(p),f=fract(p); f=f*f*(3.-2.*f); return mix(mix(h(i),h(i+vec2(1,0)),f.x),mix(h(i+vec2(0,1)),h(i+vec2(1,1)),f.x),f.y); }
vec3 pal(float z){ int m=int(uRenkler+.5); vec3 a,b,c,d; if(m==0){ a=vec3(1.,.86,.66); b=vec3(.98,.63,.50); c=vec3(.80,.36,.48); d=vec3(.33,.18,.42); } else if(m==1){ a=vec3(.93,.96,.86); b=vec3(.62,.85,.76); c=vec3(.22,.60,.62); d=vec3(.07,.29,.40); } else { a=vec3(.42,.45,.74); b=vec3(.27,.29,.58); c=vec3(.15,.16,.40); d=vec3(.050,.055,.19); } return z<.33?mix(a,b,z*3.):z<.66?mix(b,c,(z-.33)*3.):mix(c,d,(z-.66)*3.); }
// Kabarık kenarlı kâğıt bulut: her birim boyda bir yarım daire.
float puff(vec2 q,float s,float sd){ float X=q.x*s, i=floor(X), d=9.; for(int k=-1;k<=1;k++){ float j=i+float(k), r=h1(j+sd*17.); d=min(d,length(vec2(X-j-.5-(r-.5)*.3,q.y*s))-(.46+.34*r)); } return d/s; }
void mainImage(out vec4 o,in vec2 fc){
  vec2 p=(fc-.5*iResolution.xy)/iResolution.y; float A=iResolution.x/iResolution.y, px=1.4/iResolution.y, t=iTime*uHiz*.42; vec2 par=(iCursor.xy-.5)*iCursor.w; bool nt=uRenkler>1.5;
  vec3 c=mix(pal(.10),pal(0.)*1.03,smoothstep(-.3,.5,p.y)); if(nt) c=mix(pal(.36),pal(.86),smoothstep(-.2,.5,p.y));
  // iç içe halkalar: güneş ya da ay
  vec2 sp=vec2(.30*A*.55,.12)-par*.006; for(int i=3;i>=0;i--){ float f=float(i), R=.085+.060*f, l=length(p-sp)-R; vec3 k=nt?mix(vec3(.96,.93,.80),pal(.52),min(1.,f*.32+.0)):mix(vec3(1.,.97,.86),pal(.10),f*.27); if(nt&&i>0) k=mix(pal(.62),pal(.40),1.-f*.25); c*=1.-uGolge*.20*exp(-max(length(p-sp-vec2(.004,-.009))-R,0.)*70.); c=mix(c,k,smoothstep(px,-px,l)); }
  if(nt){ vec2 g=p*17.,i=floor(g); float r=h(i); vec2 e=abs(fract(g)-.25-.5*vec2(h(i+3.),h(i+7.))); float st=e.x+e.y+3.*e.x*e.y-.10*r; c=mix(c,vec3(1.,.95,.74),smoothstep(.02,-.02,st)*step(.70,r)*smoothstep(.02,.12,p.y)); }
  // ipe asılı küçük bulutlar
  for(int i=0;i<5;i++){ float f=float(i), z=.3+.7*h1(f+4.), W=A+.8; vec2 e=p-par*.02*z-vec2(fract(h1(f*3.1)-t*.055*z)*W-W*.5,.20+.19*h1(f+8.)+.006*sin(iTime*.6+f*2.)); float s=.055+.050*z; vec2 v=e/s; float d=min(min(length(v)-.62,length(v-vec2(.72,-.16))-.44),length(v+vec2(.72,.18))-.42); d=max(d,-v.y-.42); vec2 w=v-vec2(.09,-.17); float sh=min(min(length(w)-.62,length(w-vec2(.72,-.16))-.44),length(w+vec2(.72,.18))-.42); sh=max(sh,-w.y-.42);
    c=mix(c,mix(c,pal(.5),.35),smoothstep(px,0.,abs(e.x)-.0006)*step(0.,e.y)); c*=1.-uGolge*.26*smoothstep(.28,-.12,sh); vec3 k=nt?pal(.18+.2*z):mix(vec3(1.),pal(.08),.30*(1.-z)); c=mix(c,k*(.955+.045*smoothstep(-.4,.5,v.y)),smoothstep(px/s,-px/s,d)); }
  // kat kat tepeler ve bulutlar; öndeki daha hızlı akar
  for(int i=0;i<7;i++){ float f=float(i), z=f/6., sp_=mix(.06,1.,z*z), X=p.x+t*sp_+f*13.7-par.x*.05*z; float base=mix(-.035,-.47,z)-par.y*.012*z; bool cl=i%2==1; float d,ds; vec2 so=vec2(-.007,.013)*(.6+z);
    if(cl){ float s=mix(9.,4.2,z); float w=.050*sin(X*1.3+f)+.02*sin(X*3.1); d=puff(vec2(X,p.y-base-w),s,f); d=min(d,p.y-base-w); ds=puff(vec2(X,p.y-base-w)-so,s,f); ds=min(ds,p.y-base-w-so.y); }
    else { float a=mix(.115,.085,z); float H=base+a*(n(vec2(X*1.5,f*5.))*1.35-.35)+a*.42*n(vec2(X*4.1,f+9.)), x2=X-so.x; float H2=base+a*(n(vec2(x2*1.5,f*5.))*1.35-.35)+a*.42*n(vec2(x2*4.1,f+9.)); d=(p.y-H)*.8; ds=(p.y-H2-so.y)*.8; }
    vec3 k=pal(.16+.84*z); if(cl) k=mix(k,nt?pal(.12):vec3(1.,.97,.93),nt?.30:.46*(1.-z*.35)); k*=.97+.05*n(fc*.55)+.03*n(fc*.13); c*=1.-uGolge*.40*smoothstep(.024+.012*z,-.004,ds); k=mix(k*1.10,k,smoothstep(0.,.0035,-d)); c=mix(c,k,smoothstep(px,-px,d)); }
  vec2 u=fc/iResolution.xy-.5; o=vec4(c*(1.-.30*dot(u,u)),1.);
}
