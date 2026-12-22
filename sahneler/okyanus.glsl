// @name Açık Deniz
// @desc Işın izlemeli dalgalar, güneş yolu ve dalga içinden geçen ışık.
// @order 5
// @tag doga
uniform float uVakit; // @select "Işık" "Gün batımı|Gündüz|Ay ışığı|Gerçek saat" 0
uniform float uDalga; // @slider "Dalga boyu" 0.2 2 1
uniform float uHiz; // @slider "Hız" 0.1 2 0.8
float h(vec2 p){ vec3 q=fract(vec3(p.xyx)*.1031); q+=dot(q,q.yzx+33.33); return fract((q.x+q.y)*q.z); }
float n(vec2 p){ vec2 i=floor(p),f=fract(p); f=f*f*(3.-2.*f); return mix(mix(h(i),h(i+vec2(1,0)),f.x),mix(h(i+vec2(0,1)),h(i+vec2(1,1)),f.x),f.y); }
float fbm(vec2 p){ float s=0.,a=.5; for(int i=0;i<5;i++){ s+=a*n(p); p=mat2(1.6,1.2,-1.2,1.6)*p+3.1; a*=.5; } return s; }
float sea(vec2 p,int N){ float s=0.,w=0.,a=1.,f=.42,sp=1.05,an=.35,T=iTime*uHiz+40.; for(int i=0;i<N;i++){ vec2 d=vec2(cos(an),sin(an)); float x=dot(d,p)*f+T*sp; float e=exp(sin(x)-1.); p+=d*e*cos(x)*a*-.55/f*.42; s+=e*a; w+=a; an+=2.39996; a*=.80; f*=1.21; sp*=1.085; } return (s/w)*1.9*uDalga; }
void light(out vec3 L,out vec3 sc,out float day,out float dusk,out float nt){ int m=int(uVakit+.5); float al=m==0?5.5:m==1?42.:m==2?-30.:iSun.x; day=smoothstep(4.,28.,al); nt=smoothstep(-2.,-11.,al); dusk=(1.-day)*(1.-nt); float ea=nt>.5?radians(13.):radians(max(al,1.2)); if(m==1||al>24.) ea=min(ea,radians(24.)); L=normalize(vec3(.16,sin(ea),cos(ea))); sc=mix(mix(vec3(1.,.45,.16),vec3(1.,.94,.82),day),vec3(.42,.52,.72),nt); }
vec3 sky(vec3 d,vec3 L,vec3 sc,float day,float dusk,float nt,bool cl){
  float y=max(d.y,0.); vec3 c=mix(vec3(.60,.76,.92),vec3(.10,.30,.66),pow(y,.5))*day; float g=max(dot(normalize(vec3(d.x,0.,d.z)),normalize(vec3(L.x,0.,L.z))),0.);
  c+=dusk*mix(mix(vec3(.62,.27,.26),vec3(1.15,.52,.19),pow(g,6.)),vec3(.13,.13,.31),pow(smoothstep(0.,.62,y),.62)); c+=nt*mix(vec3(.045,.065,.115),vec3(.008,.013,.034),pow(y,.45));
  float s=max(dot(d,L),0.); if(cl){ vec2 q=d.xz/(d.y+.10)*.62+iTime*.006; float f=fbm(q+fbm(q*.7)*.8), f2=fbm(q+L.xz*.18+fbm(q*.7)*.8), k=smoothstep(.46,.86,f)*smoothstep(.0,.12,d.y); vec3 cc=mix(vec3(.95,.97,1.)*(day)+dusk*mix(vec3(.34,.20,.30),vec3(1.25,.55,.28),clamp((f-f2)*2.4+.42*pow(g,3.),0.,1.))+nt*vec3(.040,.050,.080),c,.18); cc+=sc*pow(s,8.)*.35*(1.-k*.6); c=mix(c,cc,k*.85);
    if(nt>.1){ vec2 u=d.xy/d.z*95.; vec2 i=floor(u); c+=nt*step(.955,h(i))*exp(-dot(fract(u)-.5,fract(u)-.5)*42.)*(1.-k)*.7*smoothstep(.02,.2,d.y); } }
  c+=sc*(smoothstep(.99935,.99958,s)*mix(5.,1.6,nt)+pow(s,260.)*.55+pow(s,14.)*.22*(1.-nt*.6)); return c; }
void mainImage(out vec4 o,in vec2 fc){
  vec2 p=(fc-.5*iResolution.xy)/iResolution.y; vec3 L,sc; float day,dusk,nt; light(L,sc,day,dusk,nt);
  vec3 ro=vec3(iTime*.10,3.0+.10*sin(iTime*.45*uHiz),iTime*.32*uHiz); float pit=-.075+(iCursor.y-.5)*.03*iCursor.w, ya=(iCursor.x-.5)*.08*iCursor.w; vec3 d=normalize(vec3(p.x,p.y,1.25)); d.yz=mat2(cos(pit),-sin(pit),sin(pit),cos(pit))*d.yz; d.xz=mat2(cos(ya),sin(ya),-sin(ya),cos(ya))*d.xz;
  float top=1.9*uDalga; vec3 c;
  if(d.y>=-.0015) c=sky(d,L,sc,day,dusk,nt,true);
  else { float t0=max((ro.y-top)/-d.y,0.), t1=ro.y/-d.y, t=t0; float pd=0.,pt=t0; for(int i=0;i<34;i++){ vec3 q=ro+d*t; float dh=q.y-sea(q.xz,11); if(dh<.004*t*.15+.004||t>t1) break; pt=t; t+=max(dh*.62,.012*t*.35); } t=min(t,t1);
    vec3 q=ro+d*t; int N=t<22.?17:t<60.?13:10; float e=.022+t*.0042; float H=sea(q.xz,N); vec3 nn=normalize(vec3(H-sea(q.xz+vec2(e,0.),N),e,H-sea(q.xz+vec2(0.,e),N))); nn=normalize(mix(nn,vec3(0.,1.,0.),smoothstep(6.,130.,t)*.88));
    float fr=.02+.98*pow(1.-max(dot(nn,-d),0.),5.); vec3 r=reflect(d,nn); r.y=abs(r.y)+.015; r=normalize(r); vec3 rc=sky(r,L,sc,day,dusk,nt,false)*mix(1.,.92,dusk);
    vec3 deep=mix(mix(vec3(.010,.050,.075),vec3(.006,.075,.130),day),vec3(.002,.006,.014),nt), sss=mix(mix(vec3(.05,.26,.24),vec3(.04,.36,.38),day),vec3(.006,.030,.045),nt); float cr=clamp(H/top,0.,1.); float back=pow(max(dot(d,normalize(vec3(L.x,0.,L.z))),0.),3.);
    c=mix(deep+sss*pow(cr,2.2)*(.30+.95*back)*(1.-nt*.5),rc,fr); float sp=pow(max(dot(r,L),0.),mix(420.,120.,smoothstep(20.,200.,t))); c+=sc*sp*mix(3.2,.9,nt)*(1.-.4*day);
    float fo=smoothstep(.70,.95,cr+.12*fbm(q.xz*2.))*smoothstep(.35,.75,fbm(q.xz*1.7+iTime*.12)*1.05); c=mix(c,(vec3(.85)*day+vec3(.62,.42,.38)*dusk+vec3(.07,.09,.13)*nt),fo*.38*exp(-t*.03));
    vec3 hz=sky(normalize(vec3(d.x,.012,d.z)),L,sc,day,dusk,nt,false); c=mix(c,hz,1.-exp(-pow(t*.0042,1.5))); }
  c=c*(1.+c*.12)/(1.+c*.52)*1.22; c=pow(c,vec3(.96)); o=vec4(c*(1.-.30*dot(p*.8,p*.8)),1.);
}
