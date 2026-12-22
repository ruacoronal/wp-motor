// @name Kapadokya
// @desc Şafakta peribacalarının üstünde süzülen balonlar. Alevleri ara ara yanar.
// @order 10
// @tag doga
uniform float uBalon; // @slider "Balon sayısı" 2 18 12
uniform float uHiz; // @slider "Hız" 0 3 1
uniform float uSis; // @slider "Sis" 0 1 0.6
uniform float uVakit; // @select "Işık" "Şafak|Sabah|Alacakaranlık" 0
float h1(float n){ return fract(sin(n*91.345)*47453.5453); }
float h(vec2 p){ vec3 q=fract(vec3(p.xyx)*.1031); q+=dot(q,q.yzx+33.33); return fract((q.x+q.y)*q.z); }
float n(vec2 p){ vec2 i=floor(p),f=fract(p); f=f*f*(3.-2.*f); return mix(mix(h(i),h(i+vec2(1,0)),f.x),mix(h(i+vec2(0,1)),h(i+vec2(1,1)),f.x),f.y); }
float fbm(vec2 p){ float s=0.,a=.5; for(int i=0;i<5;i++){ s+=a*n(p); p=mat2(1.6,1.2,-1.2,1.6)*p+3.7; a*=.5; } return s; }
vec3 pal(float i){ int k=int(mod(i,6.)); return k==0?vec3(.86,.22,.18):k==1?vec3(.95,.62,.16):k==2?vec3(.16,.42,.62):k==3?vec3(.80,.30,.46):k==4?vec3(.20,.55,.50):vec3(.93,.86,.74); }
void cols(out vec3 top,out vec3 mid,out vec3 low,out vec3 sun){ int m=int(uVakit+.5); if(m==0){top=vec3(.33,.42,.66);mid=vec3(.93,.66,.62);low=vec3(1.,.80,.56);sun=vec3(1.,.72,.42);} else if(m==1){top=vec3(.28,.53,.82);mid=vec3(.66,.80,.92);low=vec3(.95,.92,.84);sun=vec3(1.,.93,.78);} else {top=vec3(.07,.09,.23);mid=vec3(.32,.22,.42);low=vec3(.82,.42,.36);sun=vec3(1.,.50,.32);} }
// peribacası sırası: x mesafe (içeride negatif), y taş gölgesi
vec2 rocks(vec2 p,float s,float sd,float base){
  float g=base+.030/s*6.*(fbm(vec2(p.x*s*.35+sd,sd))-.5); float gd=p.y-g, dr=9., sh=.5; float c=floor(p.x*s);
  for(int k=-1;k<=1;k++){ float id=c+float(k), r=h1(id+sd*7.); if(r<.30) continue; float x=(p.x*s-id-.5-(h1(id+sd)-.5)*.5)/s, H=(.55+.95*h1(id+sd*3.))/s, y=(p.y-g+.06/s)/H, K=(.8+.5*r)/s, rg=1.+.10*(n(vec2(y*6.,id))-.5)+.05*(n(vec2(y*19.,id+x*s*3.))-.5); bool tac=h1(id+sd*5.)>.45;
    float w=(tac?mix(.40,.085,pow(clamp(y,0.,1.),.55)):.40*pow(max(1.-y/1.12,0.),.80))*K*rg; float b=max(abs(x)-w,(y-(tac?.88:1.12))*H)*.8; float cw=.150*K*(1.-clamp((y-.85)/.27,0.,1.))*rg; float cap=tac?max(abs(x)-cw,max((.85-y)*H,(y-1.12)*H))*.8:9.; float e=min(b,cap); if(e<dr){ sh=.5+.5*clamp(x/max(w,.001),-1.,1.); if(cap<b) sh-=.35; } dr=min(dr,e); }
  sh=mix(.5,sh,smoothstep(.012,-.004,dr)*smoothstep(-.075,.012,gd));
  return vec2(min(gd,dr),sh); }
void balloon(inout vec3 c,vec2 q,float id,float haze,vec3 hz,vec3 sun,float nt,float px){
  float y=q.y, w=y>-.35?sqrt(max(0.,1.-y*y)):mix(.937,.20,smoothstep(0.,1.,(-.35-y)/1.0)); float in_=smoothstep(px,-px,abs(q.x)-w)*step(-1.35,y)*step(y,1.);
  float u=asin(clamp(q.x/max(w,.01),-1.,1.)); vec3 a=pal(id), b=pal(id+2.+floor(h1(id)*3.)); float st=smoothstep(-.18,.18,sin(u*5.+h1(id)*3.)); vec3 k=mix(a,b,st); k=mix(k,a*.75,smoothstep(.06,.0,abs(y+.15+.1*h1(id+2.))-.10));
  float fl=smoothstep(.72,.95,sin(iTime*(.35+.2*h1(id))+id*2.3)); float li=.55+.45*dot(normalize(vec2(-.6,.5)),vec2(q.x,y)); k*=(.52+.62*li)*mix(1.,.40,nt); k+=sun*pow(max(li,0.),3.)*.22; k+=vec3(1.,.55,.20)*fl*(.20+.55*nt)*exp(-(y+1.35)*1.2);
  c=mix(c,mix(k,hz,haze),in_); float bk=max(abs(q.x)-.17,abs(y+1.80)-.13); vec3 bc=mix(vec3(.26,.16,.10),hz,haze); c=mix(c,bc,smoothstep(px,-px,bk)); float rp=abs(abs(q.x)-.16)-.012; c=mix(c,bc,smoothstep(px,-px,max(rp,abs(y+1.52)-.17))*.7); c+=vec3(1.,.62,.25)*fl*exp(-length(q-vec2(0.,-1.42))*9.)*1.1*(1.-haze*.5); }
void mainImage(out vec4 o,in vec2 fc){
  vec2 p=(fc-.5*iResolution.xy)/iResolution.y; float A=iResolution.x/iResolution.y, px=1.5/iResolution.y, t=iTime*uHiz; vec2 par=(iCursor.xy-.5)*iCursor.w; vec3 T,M,L,S; cols(T,M,L,S); float nt=uVakit>1.5?1.:0.;
  float y=p.y+.22; vec3 c=mix(L,M,smoothstep(0.,.26,y)); c=mix(c,T,smoothstep(.15,.85,y)); vec2 sp=vec2(.36,-.085); float d=length(p-sp); c+=S*(.55*exp(-d*4.5)+.9*smoothstep(.052,.040,d)*(1.-nt*.4)); float cl=fbm(vec2(p.x*1.6+t*.006,p.y*7.)); c=mix(c,mix(M,S,.55)*1.10,smoothstep(.48,.80,cl)*.42*smoothstep(-.12,.12,p.y));
  vec3 hz=mix(M,L,.6); float r0=-.155+.05*fbm(vec2(p.x*1.9+4.,1.)); c=mix(c,mix(hz,T,.32),smoothstep(px*2.,-px*2.,p.y-r0)*.75);
  for(int L_=0;L_<4;L_++){ float f=float(L_), z=f/3.; vec2 q=p+par*vec2(-.012,-.005)*(1.+f*1.4); float base=-.205-.082*f; 
    // bu katmanın arkasındaki balonlar
    for(int i=0;i<6;i++){ float id=f*6.+float(i); if(mod(id*7.,24.)>=uBalon*1.334) continue; float s=mix(.021,.072,z*z*.8+.2*h1(id+3.))*(1.-.25*h1(id)); vec2 b=vec2((fract(h1(id*1.7+.3)+t*.0011*(.6+z)*(1.+h1(id)))-.5)*(A+.35),mix(.02,.30,h1(id+5.))+.02*sin(t*.10+id*1.9)-.03*z); balloon(c,(q-b)/s,id,mix(.52,.04,z)*(.4+uSis),hz,S,nt,px/s); }
    vec2 r=rocks(q+vec2(f*3.1,0.),9.5-f*2.0,f+2.,base); vec3 st=mix(vec3(.80,.60,.46),vec3(.50,.31,.25),z)*mix(1.,.34,nt); float tx=fbm(vec2(q.x*18.,q.y*60.+q.x*4.)); st*=(.68+.55*r.y)*(.80+.40*tx); st+=S*.20*smoothstep(.45,1.,r.y)*(1.-z*.4); st=mix(st,hz*mix(1.,.8,nt),mix(.70,.02,z)*(.35+uSis*.65)); c=mix(c,st,smoothstep(px,-px,r.x));
    float fg=fbm(vec2(q.x*2.2-t*.018*(1.+f),q.y*7.+f*4.)); c=mix(c,hz*1.03,uSis*.62*smoothstep(.30,.78,fg)*exp(-pow((q.y-base-.012)/.055,2.))); }
  o=vec4(c*(1.-.22*dot(p,p)),1.);
}
