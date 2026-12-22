// @name Karlı Gece
// @desc Çamların arasında ışığı yanan bir kulübe ve lapa lapa kar.
// @order 14
// @tag doga
uniform float uKar; // @slider "Kar" 0 1 0.6
uniform float uRuzgar; // @slider "Rüzgâr" -1 1 0.25
uniform float uRenk; // @select "Gökyüzü" "Lacivert|Mor alacakaranlık|Kapalı gündüz" 0
float h1(float n){ return fract(sin(n*91.345)*47453.5453); }
float h(vec2 p){ vec3 q=fract(vec3(p.xyx)*.1031); q+=dot(q,q.yzx+33.33); return fract((q.x+q.y)*q.z); }
float n(vec2 p){ vec2 i=floor(p),f=fract(p); f=f*f*(3.-2.*f); return mix(mix(h(i),h(i+vec2(1,0)),f.x),mix(h(i+vec2(0,1)),h(i+vec2(1,1)),f.x),f.y); }
float fbm(vec2 p){ float s=0.,a=.5; for(int i=0;i<5;i++){ s+=a*n(p); p=mat2(1.6,1.2,-1.2,1.6)*p+3.7; a*=.5; } return s; }
// x: mesafe, y: kar payı
vec2 pines(vec2 q,float s,float sd,float g,float dens,float clr){ float X=q.x*s+sd*3.7, id=floor(X), d=9., sn=0.; for(int j=-1;j<=1;j++){ float k=id+float(j), r=h1(k+sd*13.); if(r>dens) continue; float cx=k+.5+(h1(k+sd)-.5)*.6; if(abs((cx-sd*3.7)/s+.34)<clr) continue; float H=(1.25+1.15*h1(k+sd*2.)); vec2 b=vec2(X-cx,(q.y-g)*s); float y=b.y/H; if(y>1.02) { d=min(d,length(vec2(b.x,b.y-H))/s); continue; } float L=y*6.; float fr=fract(L); float w=(1.-y)*.43*(1.06-.42*fr)+.012; w*=1.+.10*n(vec2(b.y*16.,k)); if(y<.02) w=.04; float e=(abs(b.x)-w)*.8; if(e/s<d){ d=e/s; sn=smoothstep(.52,.05,fr+.30*(n(b*13.)-.5)+.20*b.x/max(w,.05)); } } return vec2(d,sn); }
void mainImage(out vec4 o,in vec2 fc){
  vec2 p=(fc-.5*iResolution.xy)/iResolution.y; float t=iTime, px=1.5/iResolution.y; int m=int(uRenk+.5); vec3 T=m==0?vec3(.020,.045,.120):m==1?vec3(.13,.09,.27):vec3(.52,.60,.70), L=m==0?vec3(.13,.21,.38):m==1?vec3(.66,.36,.48):vec3(.80,.85,.90), W=m==0?vec3(.36,.47,.70):m==1?vec3(.62,.52,.78):vec3(.92,.95,1.), D=m==0?vec3(.014,.030,.062):m==1?vec3(.060,.045,.120):vec3(.17,.23,.29); vec2 par=(iCursor.xy-.5)*iCursor.w;
  vec3 c=mix(L,T,smoothstep(-.12,.45,p.y)); if(m<2){ vec2 g=p*72.; vec2 i=floor(g); float r=h(i); c+=step(.965,r)*exp(-dot(fract(g)-.5,fract(g)-.5)*30.)*.55*smoothstep(.05,.3,p.y); } c=mix(c,L*1.15,smoothstep(.48,.9,fbm(vec2(p.x*1.5+t*.006,p.y*4.)))*.35);
  float mt=.02+.24*(fbm(vec2(p.x*1.7+2.,3.))-.36)+.05*abs(n(vec2(p.x*9.,1.))-.5); c=mix(c,mix(L,mix(D,W,.5),.42+.25*smoothstep(.45,.6,fbm(p*vec2(9.,14.)))),smoothstep(px*2.,-px*2.,p.y-mt));
  vec2 cab=vec2(-.34,-.262);
  for(int i=0;i<4;i++){ float f=float(i), z=f/3.; vec2 q=p+par*vec2(-.018,-.006)*z; float g=-.085-.088*f+.035*sin(q.x*(2.4-f*.3)+f*2.1)+.018*n(vec2(q.x*5.,f)); vec2 r=pines(q,mix(22.,5.6,z),f+1.,g,i==2?.42:i==3?.40:.86,i==3?.34:i==2?.20:0.); vec3 k=mix(mix(D,L,.55*(1.-z)),mix(W,L,.45*(1.-z)),r.y*.62); c=mix(c,k,smoothstep(px,-px,r.x)); vec3 sn=mix(L,W,.45+.40*z)*(.70+.30*fbm(vec2(q.x*4.,q.y*22.+f)))*(1.-.55*smoothstep(0.,-.16,q.y-g)*.5); 
    if(i==2){ vec2 b=(p-cab)/.105; vec3 wd=mix(D,vec3(.20,.11,.07),.55); float wl=max(abs(b.x)-.80,abs(b.y-.32)-.42); wd*=.75+.35*step(.18,fract(b.y*7.)); c=mix(c,wd,smoothstep(px*9.,-px*9.,wl)); float rf=max(abs(b.x)-(1.25-b.y)*1.32-.0,max(.62-b.y,b.y-1.25)); c=mix(c,W*(.86+.14*n(b*5.)),smoothstep(px*9.,-px*9.,rf)); float ch=max(abs(b.x-.42)-.085,abs(b.y-1.13)-.24); c=mix(c,D*1.4,smoothstep(px*9.,-px*9.,ch)); 
      vec2 w=vec2(abs(b.x)-.42,b.y-.36); float wn=max(abs(w.x)-.17,abs(w.y)-.17); float cr=min(abs(w.x),abs(w.y)); float fl=.90+.10*sin(t*1.7)*sin(t*2.9); vec3 wm=vec3(1.,.66,.28)*fl; c=mix(c,wm*1.15,smoothstep(px*9.,-px*9.,wn)*smoothstep(.008,.026,cr)); float dr=max(abs(b.x)-.13,abs(b.y-.16)-.27); c=mix(c,vec3(.12,.065,.04),smoothstep(px*9.,-px*9.,dr)); c+=wm*(m==2?.10:.30)*exp(-max(wn,0.)*2.6);
      vec2 s=b-vec2(.42,1.40); float sw=s.y*(.18+uRuzgar*.45)+.14*sin(s.y*2.2-t*.7); float sm=smoothstep(.12+.17*s.y,.0,abs(s.x-sw))*smoothstep(0.,.25,s.y)*smoothstep(3.6,.4,s.y)*fbm(vec2(s.x*2.,s.y*1.5-t*.5)); c=mix(c,mix(L,W,.6),sm*.75); }
    c=mix(c,sn,smoothstep(px,-px,q.y-g)); if(i==2){ vec2 b=(p-cab)/.105; c+=vec3(1.,.60,.26)*(m==2?.05:.26)*exp(-length((b-vec2(0.,-.35))*vec2(.65,2.1))*1.3); } }
  for(int i=0;i<8;i++){ float f=float(i), z=f/7., s=mix(30.,4.2,pow(z,.7)); float sp=mix(.045,.17,z); vec2 q=p+par*.03*z; q.x-=uRuzgar*t*sp*.9+.020*sin(t*.5+f*2.+q.y*3.); q.y+=t*sp; q=q*s+f*13.7; vec2 id=floor(q); vec2 r=vec2(h(id+f*3.),h(id+f*3.+51.)); vec2 e=fract(q)-.28-.44*r; float R=.055+.085*h(id+9.); float a=smoothstep(R*(1.+.7*z),R*(.45-.45*z),length(e))*step(h(id+27.),.14+uKar*.62); c=mix(c,W*1.05+.05,a*mix(.45,.62,z)); }
  o=vec4(c*(1.-.35*dot(p*.8,p*.8)),1.);
}
