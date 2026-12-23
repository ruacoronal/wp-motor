// @name Mercan Resifi
// @desc Güneşin suya süzüldüğü sığ bir resif. Balık sürüleri imleçten kaçışır.
// @order 23
// @tag doga etkilesimli
uniform float uBalik; // @slider "Balık" 4 40 26
uniform float uIsik; // @slider "Işık huzmesi" 0 2 1
uniform float uAkin; // @slider "Akıntı" 0 2 1
uniform vec3 uSu; // @color "Su" #0a6fa0
float h1(float n){ return fract(sin(n*91.345)*47453.5453); }
float h(vec2 p){ vec3 q=fract(vec3(p.xyx)*.1031); q+=dot(q,q.yzx+33.33); return fract((q.x+q.y)*q.z); }
float n(vec2 p){ vec2 i=floor(p),f=fract(p); f=f*f*(3.-2.*f); return mix(mix(h(i),h(i+vec2(1,0)),f.x),mix(h(i+vec2(0,1)),h(i+vec2(1,1)),f.x),f.y); }
float fbm(vec2 p){ float s=0.,a=.5; for(int i=0;i<4;i++){ s+=a*n(p); p=mat2(1.6,1.2,-1.2,1.6)*p+3.7; a*=.5; } return s; }
float caus(vec2 p,float t){ float a=0.; for(int i=0;i<3;i++){ float f=float(i); p+=vec2(sin(p.y*1.7+t*.7+f),cos(p.x*1.5-t*.6+f*2.))*.55; a+=abs(sin(p.x*1.6+f)*cos(p.y*1.6-f)); } return pow(clamp(1.-a*.62,0.,1.),2.2); }
vec3 pal(float a){ return a<.2?vec3(1.,.36,.30):a<.4?vec3(1.,.60,.22):a<.58?vec3(.86,.30,.62):a<.76?vec3(.55,.36,.86):vec3(.98,.80,.38); }
// Mercanlar: x uzaklık, y gövde içindeki yükseklik, z renk seçimi.
vec3 coral(vec2 q,float s,float sd,float g,float t){
  float X=q.x*s+sd*5.7, id=floor(X); vec3 b=vec3(9.,0.,0.);
  for(int j=-1;j<=1;j++){ float k=id+float(j), r=h1(k+sd*13.), r2=h1(k+sd*29.+4.); if(r>.86) continue; vec2 e=vec2(X-k-.5-(r-.4)*.5,(q.y-g)*s); float H=.45+.75*r2, y=e.y/H; if(y>1.5||y<-.3) continue; float d=9.;
    if(r<.30){ // dallı
      e.x+=.05*sin(t*.8+k)*max(y,0.); for(int m=0;m<5;m++){ float a=(float(m)-2.)*.30+(h1(k+float(m)*3.)-.5)*.18, L=H*(.72+.38*h1(k+float(m)*5.)); vec2 w=vec2(sin(a),cos(a)); float u=clamp(dot(e,w),0.,L); float c=length(e-w*u-vec2(w.y,-w.x)*.05*sin(u*9.+k))-.050*(1.15-u/L*.35); d=min(d,c); vec2 e2=e-w*L*.6; float a2=a+(h1(k+float(m))>.5?.62:-.62); vec2 w2=vec2(sin(a2),cos(a2)); float u2=clamp(dot(e2,w2),0.,L*.42); d=min(d,length(e2-w2*u2)-.038); } }
    else if(r<.52){ // yelpaze
      e.x+=.07*sin(t*.7+k)*max(y,0.); float l=length(e-vec2(0.,H*.52))-H*.52; float a=atan(e.x,e.y+.05); float vein=abs(fract(a*7.+.4*sin(length(e)*13.))-.5); d=max(l,(.17-vein)*.20*smoothstep(.12,.5,y)); d=min(d,length(vec2(e.x,min(0.,H*.4-e.y)+max(0.,-e.y)))-.035); }
    else if(r<.70){ // boru sünger
      for(int m=0;m<4;m++){ float x=(float(m)-1.5)*.17, L=H*(.55+.5*h1(k+float(m)*7.)); vec2 w=vec2(e.x-x-.05*e.y*(float(m)-1.5),e.y); float c=max(abs(w.x)-.066-.022*smoothstep(L-.12,L,w.y),w.y-L); c=max(c,-(length((w-vec2(0.,L))/vec2(1.,.45))-.052)); d=min(d,c); } }
    else { float R=H*.46; d=length((e-vec2(0.,R*.45))*vec2(.80,1.))-R; d+=.022*sin(e.x*30.+sin(e.y*22.)*2.); } // beyin mercanı
    if(d<b.x*s) b=vec3(d/s,clamp(y,0.,1.),h1(k+sd*41.)); }
  return b; }
void mainImage(out vec4 o,in vec2 fc){
  vec2 p=(fc-.5*iResolution.xy)/iResolution.y; float A=iResolution.x/iResolution.y, t=iTime*uAkin, px=1.5/iResolution.y; vec2 cp=(iCursor.xy-.5)*vec2(A,1.), par=(iCursor.xy-.5)*iCursor.w;
  vec3 deep=uSu*uSu*.50+vec3(0.,.010,.030), top=uSu*1.25+vec3(.10,.22,.20); vec3 c=mix(deep,top,smoothstep(-.42,.56,p.y+.10*(1.-abs(p.x-.2)))); c+=vec3(.45,.75,.72)*exp(-length((p-vec2(.22,.62))*vec2(.55,1.))*4.2)*.75;
  { vec2 q=p-vec2(.24,.95); float a=atan(q.x,-q.y); float r=n(vec2(a*11.+t*.10,t*.05))*.6+n(vec2(a*27.-t*.13,3.))*.4; c+=uIsik*vec3(.42,.72,.70)*smoothstep(.42,.86,r)*smoothstep(-.42,.52,p.y)*.36; }
  for(int k=0;k<4;k++){ float f=float(k), z=f/3.; vec2 q=p+par*vec2(-.05,-.012)*z; float g=-.215-.085*f+.055*sin(q.x*(2.1-f*.25)+f*2.4)+.020*n(vec2(q.x*7.,f)); vec3 r=coral(q,mix(9.5,3.9,z),f+1.,g-.012,iTime);
    float cs=caus(vec2(q.x*(9.-4.*z),(q.y-g)*(16.-7.*z))+f*3.,iTime*.9); float li=.50+.75*r.y+uIsik*.65*cs; vec3 k_=pal(r.z)*li*(.80+.35*fbm(q*(46.-14.*z))); k_=mix(k_,k_*uSu*2.1+uSu*.14,.34); vec3 water=mix(deep,top,.42); float fog=mix(.80,.05,pow(z,.75)); c=mix(c,mix(k_,water,fog),smoothstep(px,-px,r.x));
    float dy=q.y-g; vec3 sand=mix(vec3(.60,.56,.42),uSu*1.5,.42)*(.52+.30*fbm(q*vec2(11.,34.))+uIsik*.62*cs); sand*=1.-.45*smoothstep(0.,-.22,dy); c=mix(c,mix(sand,water,fog),smoothstep(px,-px,dy));
    // bu katmandaki balıklar
    for(int i=0;i<40;i++){ float b=float(i); if(b>=uBalik) break; if(int(mod(b,4.))!=k) continue; float sc=floor(b/8.), dir=h1(sc+2.)>.5?1.:-1., sp=.030+.030*h1(sc+5.); vec2 o_=vec2(h1(b+.5)-.5,h1(b+9.)-.5); float W=A+.5; vec2 e=vec2((fract(h1(sc)+iTime*sp*dir*(.6+.4*max(uAkin,.2))+o_.x*.26)-.5)*W,.06+(h1(sc+7.)-.5)*.42+o_.y*.17+.014*sin(iTime*.9+b*2.)); vec2 w=e-cp; e+=w*iCursor.w*.22*exp(-dot(w,w)*26.)/(length(w)+.12);
      vec2 v=(q-e)*vec2(dir,1.); float S=mix(.013,.030,z)*(.8+.5*h1(sc+11.)); v/=S; if(abs(v.x)>2.4||abs(v.y)>1.7) continue; v.y+=.16*sin(iTime*9.+b*3.+v.x*1.6)*smoothstep(.4,-1.6,v.x); float bd=length(v/vec2(1.12,.56+.06*v.x))-1.; float tl=max(abs(v.y)-(-.98-v.x)*.78-.07,max(v.x+.92,-1.62-v.x+.22*(1.-abs(v.y)*1.7))); float fn=max(abs(v.x+.05)-.52+.55*max(v.y-.45,0.),max(.34-v.y,v.y-.80)); float d=min(min(bd*.55,tl),fn); float a=smoothstep(px/S,-px/S,d);
      vec3 fk=pal(h1(sc+17.)); fk=mix(fk,vec3(1.),.10)*(.55+.55*smoothstep(-.6,.6,v.y)); float st=smoothstep(.10,.05,abs(fract(v.x*.85+.12)-.5)-.10); if(h1(sc+23.)>.5) fk=mix(fk,vec3(.96,.97,.95),st*.9); else fk=mix(fk,vec3(.05,.06,.13),smoothstep(.12,.04,abs(v.y-.05))*.85); fk=mix(fk,vec3(.97),smoothstep(.17,.13,length(v-vec2(.68,.12)))); fk=mix(fk,vec3(.02),smoothstep(.09,.06,length(v-vec2(.70,.12)))); c=mix(c,mix(fk,water,fog*.75),a); } }
  for(int i=0;i<22;i++){ float f=float(i), cl=floor(f/6.); float ph=fract(h1(f+2.)+iTime*(.045+.03*h1(f))); vec2 e=vec2((h1(cl+31.)-.5)*A+.022*sin(iTime*1.7+f*2.+ph*14.)+(h1(f+1.)-.5)*.05,-.36+ph*.98); float R=.0025+.0065*h1(f+6.)*(.5+ph), d=length(p-e); c+=vec3(.55,.85,.90)*(smoothstep(px*1.2,0.,abs(d-R))*.42+smoothstep(R*.45,0.,length(p-e-R*vec2(-.35,.4)))*.6)*smoothstep(1.,.85,ph); }
  for(int k=0;k<2;k++){ float f=float(k), s=17.+f*15.; vec2 q=p*s+vec2(-t*.22,t*.05)+f*7.; vec2 i=floor(q); float r=h(i); c+=vec3(.55,.75,.75)*smoothstep(.09,.0,length(fract(q)-.2-.6*vec2(r,h(i+9.))))*step(.62,r)*.15; }
  c=1.-exp(-c*1.40); o=vec4(c*(1.-.40*dot(p*.75,p*.75)),1.);
}
