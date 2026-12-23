// @name Karşı Apartman
// @desc Karşı binanın pencerelerinde süren hayatlar. Yanan ışıkların sayısı gerçek saate uyar; gece yarısından sonra söner.
// @order 28
// @tag sehir
uniform float uSaat; // @select "Işıklar" "Gerçek saat|Akşam|Gece yarısı" 0
uniform float uYag; // @toggle "Yağmur" 1
uniform vec3 uCephe; // @color "Cephe" #8a5a4c
float h1(float n){ return fract(sin(n*91.345)*47453.5453); }
float h(vec2 p){ vec3 q=fract(vec3(p.xyx)*.1031); q+=dot(q,q.yzx+33.33); return fract((q.x+q.y)*q.z); }
float n(vec2 p){ vec2 i=floor(p),f=fract(p); f=f*f*(3.-2.*f); return mix(mix(h(i),h(i+vec2(1,0)),f.x),mix(h(i+vec2(0,1)),h(i+vec2(1,1)),f.x),f.y); }
float fbm(vec2 p){ float s=0.,a=.5; for(int i=0;i<4;i++){ s+=a*n(p); p=mat2(1.6,1.2,-1.2,1.6)*p+3.7; a*=.5; } return s; }
float bx(vec2 p,vec2 b){ vec2 q=abs(p)-b; return max(q.x,q.y); }
float share(){ float s=iDate.w/3600.; if(uSaat>.5) s=uSaat>1.5?.8:20.5; return s<1.?mix(.40,.22,s):s<5.5?.14:s<8.?mix(.18,.50,(s-5.5)/2.5):s<16.?.24:s<19.5?mix(.24,.86,(s-16.)/3.5):s<22.5?.86:mix(.86,.40,(s-22.5)/1.5); }
// Odanın içi. u: -1..1, y yukarı artı; r: evin kimliği.
vec3 room(vec2 u,float r,float t,out float gl){
  float r2=h1(r*57.), r3=h1(r*91.+2.), kind=h1(r*131.+5.); vec3 wall=r2<.3?vec3(.96,.72,.42):r2<.55?vec3(.98,.82,.56):r2<.75?vec3(.86,.62,.46):r2<.9?vec3(.72,.76,.60):vec3(.66,.74,.86); vec2 L=vec2(r3*1.2-.6,.45); float li=.42+.85*exp(-length((u-L)*vec2(.8,1.))*1.25); vec3 c=wall*wall*li; gl=1.;
  float e=.030; c=mix(c,c*.42,smoothstep(e,-e,u.y+.86)); // süpürgelik
  if(kind<.24){ // televizyon: soğuk, titrek ışık
    float fl=.55+.45*n(vec2(t*2.3+r*90.,1.))*(.7+.3*n(vec2(t*9.,r*50.))); vec3 tv=mix(vec3(.20,.42,.95),vec3(.70,.55,.90),n(vec2(t*.5,r*30.))); c=wall*.050+tv*fl*.36*exp(-length(u-vec2(.55,-.45))*1.15); c=mix(c,tv*fl*1.2,smoothstep(e,-e,bx(u-vec2(.62,-.42),vec2(.26,.17)))); float s=length((u-vec2(-.35,-.42))*vec2(1.,.95))-.17; s=min(s,bx(u-vec2(-.35,-.85),vec2(.32,.27))-.05); c=mix(c,vec3(.012,.014,.026)+tv*fl*.10*smoothstep(-.5,-.1,u.x),smoothstep(e,-e,s)); gl=.45*fl; return c; }
  if(kind<.44){ // kitaplık
    vec2 b=vec2((u.x+.30)*8.,(u.y+1.)*2.6); vec2 i=floor(b), f=fract(b); float hh=.50+.38*h(i+r*70.); vec3 bk=mix(vec3(.45,.14,.10),vec3(.12,.24,.34),h(i+r*20.)); bk=mix(bk,vec3(.72,.58,.32),step(.7,h(i+r*40.))); float in_=step(abs(u.x+.30),.62)*step(u.y,.55); vec3 sh=vec3(.10,.055,.030)*li; sh=mix(sh,bk*li*1.05,step(.10,f.x)*step(f.y,hh)*step(.10,f.y)); c=mix(c,sh,in_); }
  else if(kind<.62){ // saksılar
    for(int k=0;k<3;k++){ float f=float(k), x=-.55+f*.52+(h1(r*7.+f)-.5)*.18; vec2 v=u-vec2(x,-.98); float pot=max(abs(v.x)-.115-.05*v.y,abs(v.y-.13)-.13); c=mix(c,vec3(.42,.17,.09)*li,smoothstep(e,-e,pot)); for(int m=0;m<5;m++){ float a=(float(m)-2.)*.42+.05*sin(t*.6+f+float(m)), H=.36+.26*h1(r*13.+f*5.+float(m)); vec2 w=vec2(sin(a),cos(a)); vec2 q=v-vec2(0.,.24); float s=clamp(dot(q,w),0.,H); float d=length(q-w*s)-.050*sin(s/H*3.1); c=mix(c,vec3(.10,.24,.09)*(.45+.6*li),smoothstep(e,-e,d)); } } }
  else if(kind<.76){ // cam kenarındaki kedi
    vec2 v=u-vec2(.28,-.98); v.x*=r2>.5?1.:-1.; float d=length((v-vec2(0.,.22))*vec2(1.18,.80))-.21; vec2 hd=v-vec2(-.11,.50); d=min(d,length(hd*vec2(.95,1.05))-.125); d=min(d,max(abs(abs(hd.x)-.075)*2.1+hd.y-.205,-hd.y+.04)); vec2 tl=v-vec2(.20,.10); tl.x-=.09*sin(tl.y*6.+t*1.4)*.8; d=min(d,max(abs(tl.x)-.035,abs(tl.y-.13)-.20)); c=mix(c,vec3(.020,.016,.022),smoothstep(e,-e,d)); vec2 ey=vec2(abs(hd.x)-.048,hd.y-.012); c=mix(c,vec3(.75,.85,.25),smoothstep(.022,.008,length(ey))*step(.06,fract(t*.17+r*9.))); }
  else if(kind<.90){ // odada gezinen biri
    float ph=t*.055+r*40., x=1.15*sin(ph)+.25*sin(ph*2.7), bob=.012*abs(sin(t*2.2))*smoothstep(.1,.6,abs(cos(ph))); vec2 v=u-vec2(x,-.98+bob); float d=length((v-vec2(0.,1.16))*vec2(1.12,.95))-.145; d=min(d,max(abs(v.x)-.235*smoothstep(1.10,.80,v.y)-.035,v.y-1.02)); c=mix(c,vec3(.050,.030,.030),smoothstep(e*1.6,-e*1.6,d)*.95); }
  // sarkıt lamba
  { vec2 v=u-vec2(L.x,.62); float d=max(abs(v.x)-.20+.42*v.y,abs(v.y)-.115); c=mix(c,vec3(.10,.06,.04)*li,smoothstep(e,-e,max(abs(v.x)-.008,-v.y))); c=mix(c,vec3(1.55,1.10,.62),smoothstep(e,-e,d)); }
  return c; }
void mainImage(out vec4 o,in vec2 fc){
  vec2 p=(fc-.5*iResolution.xy)/iResolution.y; float t=iTime, px=1.5/iResolution.y; p+=(iCursor.xy-.5)*.022*iCursor.w; vec2 S=vec2(.250,.262); vec2 g=p/S+vec2(.5,.62); vec2 i=floor(g), f=(fract(g)-.5)*S; float sh=share();
  // tuğla cephe
  vec2 b=p*vec2(34.,72.); b.x+=.5*mod(floor(b.y),2.); vec2 bf=abs(fract(b)-.5); float mo=smoothstep(.5,.44,bf.x)*smoothstep(.5,.38,bf.y); vec3 wall=uCephe*uCephe*(.60+.55*h(floor(b)))*(.42+.58*mo)*(.70+.6*fbm(p*4.)); vec3 night=vec3(.105,.130,.205); vec3 c=wall*night*(1.+.5*smoothstep(-.5,.5,p.y)); float sill_=0.;
  // komşu pencerelerden duvara vuran ışık
  vec3 sp=vec3(0.); for(int y=-1;y<=1;y++) for(int x=-1;x<=1;x++){ vec2 id=i+vec2(x,y); float r=h(id+3.), slot=floor(t/47.+r*9.); float on=step(h1(r*311.+slot*7.),sh); vec2 d=p-(id-vec2(0.,.12)+vec2(0.,-.0))*S; sp+=on*vec3(1.,.66,.36)*exp(-dot(d,d)*70.)*(h1(r*131.+5.)<.24?.30:1.); } c+=wall*sp*.62;
  float r=h(i+3.), T=t/47.+r*9., slot=floor(T), now_=step(h1(r*311.+slot*7.),sh), was=step(h1(r*311.+(slot-1.)*7.),sh), on=mix(was,now_,smoothstep(0.,.006,fract(T)));
  vec2 HW=vec2(.078,.092); vec2 v=f-vec2(0.,.004); float d=bx(v,HW); // söve, denizlik
  float fr=bx(v,HW+.010); c=mix(c,vec3(.62,.58,.54)*(night*1.15+sp*.34),smoothstep(px,-px,fr)); float si=bx(v+vec2(0.,HW.y+.014),vec2(HW.x+.017,.0065)); c=mix(c,vec3(.66,.62,.58)*(night*1.5+sp*.45),smoothstep(px,-px,si)); c*=1.-.40*smoothstep(.010,0.,abs(v.y+HW.y+.026))*step(abs(v.x),HW.x+.015);
  if(d<px){ float gl; vec2 u=v/HW; u.x+=(p.x)*.10; vec3 rm=room(u,r,t,gl); // karanlık camda gökyüzünün yansıması
    vec3 dark=vec3(.022,.030,.055)+vec3(.050,.066,.115)*smoothstep(-.2,1.,u.y+.5*u.x)*(.6+.5*fbm(v*9.+r*30.)); vec3 k=mix(dark,rm*.96+dark*.3,on);
    float cu=h1(r*17.+8.); vec2 q=v/HW; if(cu<.62){ float op=cu<.12?.10:.52+.34*h1(r*23.); float fo=.5+.5*sin(q.x*38.+2.*sin(q.y*2.+r*9.)); vec3 ck=mix(vec3(.86,.74,.60),vec3(.70,.36,.30),step(.7,h1(r*29.))); vec3 cl=ck*(on*vec3(1.,.70,.42)*(.30+.26*fo)*(gl<.9?.22:1.)+night*.24*(.6+.4*fo)); float edge=op-.06*sin(q.y*2.4+1.)*(1.-q.y)*.5; k=mix(k,cl,smoothstep(-.02,.02,abs(q.x)-edge)*.93); }
    k=mix(k,vec3(.60,.57,.54)*(night*.95+.10*on),smoothstep(px,-px,min(abs(v.x)-.0032,abs(v.y-.030)-.0032))); k*=1.-.35*smoothstep(.012,0.,HW.y-v.y); c=mix(c,k,smoothstep(px,-px,d)); }
  // balkon demirleri ve klima
  if(h1(r*43.)>.68){ float y=v.y+HW.y-.004; float bar=min(abs(fract((v.x+.5)*88.)-.5)/88.-.0009,1.); float rl=max(min(bar,min(abs(y-.040),abs(y+.012))-.0017),max(abs(v.x)-.098,abs(y-.014)-.028)); c=mix(c,vec3(.014,.015,.022)+sp*.022,smoothstep(px,-px,rl)); }
  else if(h1(r*61.)>.80){ vec2 q=v-vec2(HW.x+.027,-.070); float ac=bx(q,vec2(.0165,.021)); vec3 k=vec3(.50,.52,.54)*(night*1.2+sp*.25); k*=.62+.38*smoothstep(.0115,.0125,abs(length(q)-.0)); k*=.8+.2*step(.5,fract(q.y*260.)); c=mix(c,k,smoothstep(px,-px,ac)); }
  { float x=abs(fract(p.x/S.x*.3333+.26)-.5)*S.x*3.-.0042; vec3 k=vec3(.16,.16,.18)*(night*2.2+sp*.4); c=mix(c,k*(.6+.7*smoothstep(.004,-.004,x)),smoothstep(px,-px,x)*.92); } // yağmur borusu
  if(uYag>.5){ for(int L=0;L<3;L++){ float k=float(L), sc=34.+k*26.; vec2 q=vec2(p.x+p.y*.07,p.y*(1.3+.3*k)); q.x*=sc; float id=floor(q.x), rr=h1(id+k*37.); q.y+=t*(2.6-.4*k)+rr*9.; float w=smoothstep(.10,0.,abs(fract(q.x)-.5))*smoothstep(0.,.02,fract(q.y))*smoothstep(.16,.02,fract(q.y))*step(h(vec2(id,floor(q.y))),.42); c+=(vec3(.16,.19,.26)+sp*.42)*w*(.42-.10*k); } c*=1.04; c=mix(c,vec3(.060,.072,.110),.10); }
  c=1.-exp(-c*2.05); o=vec4(c*(1.-.50*dot(p*.72,p*.72)),1.);
}
