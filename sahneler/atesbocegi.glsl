// @name Ateş Böcekleri
// @desc Ay ışığında orman açıklığı. Ateş böcekleri imlece doğru toplanır.
// @order 13
// @tag doga etkilesimli
// @oyun isik
uniform float uSayi; // @slider "Ateş böceği" 5 60 38
uniform float uSis; // @slider "Sis" 0 1 0.6
uniform vec3 uIsik; // @color "Işık" #d8ff6a
uniform vec3 uGece; // @color "Gece rengi" #2b6a78
float h1(float n){ return fract(sin(n*91.345)*47453.5453); }
float h(vec2 p){ vec3 q=fract(vec3(p.xyx)*.1031); q+=dot(q,q.yzx+33.33); return fract((q.x+q.y)*q.z); }
float n(vec2 p){ vec2 i=floor(p),f=fract(p); f=f*f*(3.-2.*f); return mix(mix(h(i),h(i+vec2(1,0)),f.x),mix(h(i+vec2(0,1)),h(i+vec2(1,1)),f.x),f.y); }
float fbm(vec2 p){ float s=0.,a=.5; for(int i=0;i<5;i++){ s+=a*n(p); p=mat2(1.6,1.2,-1.2,1.6)*p+3.7; a*=.5; } return s; }
void mainImage(out vec4 o,in vec2 fc){
  vec2 p=(fc-.5*iResolution.xy)/iResolution.y; float A=iResolution.x/iResolution.y, px=1.5/iResolution.y, t=iTime; vec2 par=(iCursor.xy-.5)*iCursor.w; vec2 mo=vec2(.13,.17); float md=length(p-mo);
  vec3 c=uGece*(.12+.55*exp(-md*2.6)); c+=vec3(.85,.93,.90)*(smoothstep(.060,.050,md)*.62*(.75+.35*fbm(p*22.))+.14*exp(-md*9.)); 
  for(int i=0;i<6;i++){ float f=float(i), z=f/5.; vec2 q=p+par*vec2(-.03,-.008)*z*z; vec3 k=mix(uGece*.40,vec3(.004,.010,.014),pow(z,.6)); float s=mix(15.,4.2,z); float X=q.x*s+f*5.3; float id=floor(X), d=9.;
    for(int j=-1;j<=1;j++){ float g=id+float(j); if(h1(g+f*17.)<.28) continue; float cx=g+.5+(h1(g+f*3.)-.5)*.7; float w=(.055+.085*h1(g+f*5.))*(1.+.45*smoothstep(-.05,-.42,q.y)); float bend=.09*sin(q.y*(3.+2.*h1(g))+g); d=min(d,(abs(X-cx-bend)-w)/s); float by=.05+.30*h1(g+f*11.); vec2 b=vec2(X-cx-bend,q.y-by); float br=abs(b.y*s-abs(b.x)*(.7+.5*h1(g+2.)))-.030*(1.-abs(b.x)*.8); if(abs(b.x)<.55&&h1(g+f*23.)>.55) d=min(d,max(br,abs(b.x)-.55)/s); }
    float lf=q.y>.02?fbm(q*vec2(5.+f,6.)+f*9.)+.10*n(q*46.+f):0.; float can=(.74-lf*.62-(q.y-.20+.05*z)*1.2)*.10; d=min(d,can); float gr=-.235-.045*f+.035*fbm(vec2(q.x*3.+f*4.,f)); float bl=q.x*mix(150.,60.,z)+f; float gh=.008+.040*z*h1(floor(bl)+f*7.); gr+=gh*max(0.,1.-abs(fract(bl+.35*sin(t*.7+q.x*4.)*clamp((q.y-gr)/gh,0.,1.))-.5)*2.2); d=min(d,q.y-gr); c=mix(c,k,smoothstep(px*(2.5-z*1.5),-px,d));
    float fg=fbm(vec2(q.x*1.8-t*.018+f*3.,q.y*3.5+f)); float beam=exp(-abs(p.x-mo.x+(p.y-mo.y)*.35)*2.2); c+=uSis*uGece*(.05+.20*beam)*smoothstep(.25,.85,fg)*smoothstep(.40,-.32,p.y)*(1.-z*.65); }
  vec2 cp=(iCursor.xy-.5)*vec2(A,1.); for(int i=0;i<60;i++){ float f=float(i); if(f>=uSayi) break; float z=.3+.7*h1(f+.7); vec2 b=vec2((h1(f*1.3)-.5)*A*1.05,-.40+.52*pow(h1(f+9.),1.5)); b+=vec2(sin(t*(.13+.15*h1(f))+f*4.)+.4*sin(t*.41+f),cos(t*(.17+.12*h1(f+3.))+f*2.)*.7)*.085; b=mix(b,cp+.10*vec2(sin(t*.7+f*2.4),cos(t*.6+f*1.7)),iCursor.w*.75*smoothstep(.42,.05,length(b-cp))); float bk=pow(.5+.5*sin(t*(.6+.7*h1(f+4.))+f*5.),2.2), d=length(p-b); c+=uIsik*uIsik*bk*z*(exp(-d*d*90000.*(1.2-z))*1.5+.0011/(d*d*9.+.0032)*.55*smoothstep(.22,.0,d)); }
  c=1.-exp(-c*1.75); o=vec4(c*(1.-.45*dot(p*.8,p*.8)),1.);
}
