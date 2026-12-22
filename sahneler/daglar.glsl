// @name Sisli Dağlar
// @desc Birbirinin ardında eriyen dağ sıraları ve ağır ağır akan sis.
// @order 11
// @tag doga
uniform float uRenk; // @select "Renk" "Şafak|Mavi saat|Gün batımı|Çam yeşili|Gece" 0
uniform float uSis; // @slider "Sis" 0 1 0.7
uniform float uHiz; // @slider "Hız" 0 3 1
float h1(float n){ return fract(sin(n*91.345)*47453.5453); }
float h(vec2 p){ vec3 q=fract(vec3(p.xyx)*.1031); q+=dot(q,q.yzx+33.33); return fract((q.x+q.y)*q.z); }
float n(vec2 p){ vec2 i=floor(p),f=fract(p); f=f*f*(3.-2.*f); return mix(mix(h(i),h(i+vec2(1,0)),f.x),mix(h(i+vec2(0,1)),h(i+vec2(1,1)),f.x),f.y); }
float fbm(vec2 p){ float s=0.,a=.5; for(int i=0;i<5;i++){ s+=a*n(p); p=mat2(1.6,1.2,-1.2,1.6)*p+3.7; a*=.5; } return s; }
float ridge(float x,float s){ float v=0.,a=.5; vec2 q=vec2(x,s); for(int i=0;i<6;i++){ float r=1.-abs(n(q)*2.-1.); v+=a*mix(r*r,r,.5); q=q*2.03+vec2(3.1,1.7); a*=.45; } return v; }
void mainImage(out vec4 o,in vec2 fc){
  vec2 p=(fc-.5*iResolution.xy)/iResolution.y; float t=iTime*uHiz, px=1.5/iResolution.y; int m=int(uRenk+.5); vec3 T,L,D,S; float ng=0.;
  if(m==0){T=vec3(.50,.58,.76);L=vec3(1.,.83,.72);D=vec3(.20,.19,.32);S=vec3(1.,.86,.66);} else if(m==1){T=vec3(.13,.24,.45);L=vec3(.60,.74,.88);D=vec3(.03,.08,.18);S=vec3(.86,.92,1.);} else if(m==2){T=vec3(.36,.25,.46);L=vec3(1.,.62,.38);D=vec3(.16,.07,.16);S=vec3(1.,.74,.42);} else if(m==3){T=vec3(.55,.68,.68);L=vec3(.90,.94,.86);D=vec3(.04,.13,.11);S=vec3(1.,.98,.86);} else {T=vec3(.012,.022,.060);L=vec3(.11,.16,.29);D=vec3(.006,.012,.028);S=vec3(.80,.87,1.);ng=1.;}
  vec2 par=(iCursor.xy-.5)*iCursor.w; vec3 c=mix(L,T,smoothstep(-.05,.62,p.y)); vec2 sp=vec2(-.30,.17); float d=length(p-sp); c+=S*(smoothstep(.049,.041,d)*(.55+ng*.25)+exp(-d*5.)*.30*(1.-ng*.5)); float cl=fbm(vec2(p.x*1.4+t*.008,p.y*5.5)); c=mix(c,mix(L,S,.4),smoothstep(.45,.85,cl)*.40*(1.-ng*.8));
  if(ng>.5){ vec2 g=p*80.; vec2 i=floor(g); float r=h(i); c+=step(.965,r)*exp(-dot(fract(g)-.5,fract(g)-.5)*30.)*.7*(.6+.4*sin(t*(1.+r)+r*80.))*smoothstep(0.,.25,p.y); }
  for(int i=0;i<8;i++){ float f=float(i), z=f/7.; vec2 q=p+par*vec2(-.020,-.007)*z*z; float s=mix(1.5,.85,z)*1.5; float H=.115-.082*f+mix(.20,.25,z)*(ridge(q.x*s+f*7.7+t*.0008*f,f*3.3)-.52); float y=q.y-H;
    if(z>.62){ float tx=q.x*mix(110.,52.,z); float id=floor(tx); float th=(.010+.026*h1(id+f*9.))*z; y-=th*max(0.,1.-abs(fract(tx)-.5)*2.4)*smoothstep(.35,.6,n(vec2(id*.09,f))+.15); }
    vec3 k=mix(mix(L,T,.38),D,pow(z,.85)); k=mix(k,k*1.35+S*.03,smoothstep(.0,-.09,y)*.35*fbm(q*vec2(16.,24.))); float a=smoothstep(px*(1.+3.*(1.-z)),-px,y); c=mix(c,k,a);
    float fg=fbm(vec2(q.x*1.7-t*.014*(1.+z),q.y*5.+f*2.7+t*.004)); float dn=smoothstep(.0,-.16,y)*a; c=mix(c,mix(L,S,.15),uSis*dn*mix(.72,.42,z)*smoothstep(.12,.78,fg)); }
  o=vec4(c*(1.-.25*dot(p,p)),1.);
}
