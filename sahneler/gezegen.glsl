// @name Halkalı Gezegen
// @desc Halkalarının gölgesi üstüne düşen dev bir gezegen ve uzakta uyduları.
// @order 18
// @tag uzay
// @oyun goktasi
uniform float uHiz; // @slider "Dönüş hızı" 0 4 1
uniform float uEgim; // @slider "Halka eğimi" 0.08 0.6 0.24
uniform vec3 uR1; // @color "Bant 1" #e8b98a
uniform vec3 uR2; // @color "Bant 2" #9a5b52
uniform vec3 uR3; // @color "Gökyüzü" #27356e
float h1(float n){ return fract(sin(n*91.345)*47453.5453); }
float h(vec2 p){ vec3 q=fract(vec3(p.xyx)*.1031); q+=dot(q,q.yzx+33.33); return fract((q.x+q.y)*q.z); }
float n(vec2 p){ vec2 i=floor(p),f=fract(p); f=f*f*(3.-2.*f); return mix(mix(h(i),h(i+vec2(1,0)),f.x),mix(h(i+vec2(0,1)),h(i+vec2(1,1)),f.x),f.y); }
float fbm(vec2 p){ float s=0.,a=.5; for(int i=0;i<5;i++){ s+=a*n(p); p=mat2(1.6,1.2,-1.2,1.6)*p+3.7; a*=.5; } return s; }
const float PI=3.14159265;
float rings(float r){ if(r<1.32||r>2.45) return 0.; float d=.62*n(vec2(r*46.,1.))+.38*n(vec2(r*150.,4.)); d=mix(d,1.,.28)*smoothstep(1.32,1.42,r)*smoothstep(2.45,2.36,r); d*=1.-.92*smoothstep(.030,.018,abs(r-2.02)); d*=mix(.45,1.,smoothstep(1.50,1.60,r)); return d; }
vec3 ball(vec2 q,vec3 L,vec3 k,out float a,float px){ float r=dot(q,q); a=smoothstep(1.+px,1.-px,sqrt(r)); vec3 N=vec3(q,sqrt(max(0.,1.-r))); return k*(.02+smoothstep(-.08,.9,dot(N,L)))*(.72+.45*fbm(q*3.+5.)); }
void mainImage(out vec4 o,in vec2 fc){
  vec2 p=(fc-.5*iResolution.xy)/iResolution.y; float t=iTime*uHiz, px=1.5/iResolution.y; vec2 par=(iCursor.xy-.5)*iCursor.w; vec3 c=mix(uR3*.10,vec3(.006,.007,.016),smoothstep(-.4,.6,p.y+.3*p.x)); float mw=fbm(p*2.2+3.)*fbm(p*4.6+9.); c+=uR3*mw*.62*exp(-pow((p.y-p.x*.42+.02)*2.7,2.));
  for(int L=0;L<2;L++){ float f=float(L); vec2 g=(p+par*.008*(1.+f))*(46.+f*52.), i=floor(g); float r=h(i+f*9.); vec2 ce=.25+.5*vec2(h(i+3.),h(i+8.)); float d=length(fract(g)-ce); c+=step(.89,r)*pow(h(i+5.),2.)*exp(-d*d*60.)*mix(vec3(.7,.84,1.),vec3(1.,.86,.7),h(i+1.))*(.75+.25*sin(iTime*(1.+r)+r*50.)); }
  vec3 L=normalize(vec3(-.78,.40,.50)); float a; vec2 m1=p-vec2(-.60,.27)+par*.012; vec3 k=ball(m1/.030,L,vec3(.78,.76,.74),a,px/.03); c=mix(c,k,a); vec2 m2=p-vec2(.66,-.31)+par*.03; k=ball(m2/.052,L,mix(uR3,vec3(.70,.78,.86),.6),a,px/.052); c=mix(c,k,a);
  // gezegen uzayı: halka düzlemi eğik
  vec2 q=p-vec2(.10,.0)+par*.02; float ro=-.30; q=mat2(cos(ro),-sin(ro),sin(ro),cos(ro))*q; float R=.265; q/=R; vec3 Lr=L; Lr.xy=mat2(cos(ro),-sin(ro),sin(ro),cos(ro))*L.xy; float el=uEgim+.015*sin(iTime*.05); float ce=cos(el), se=sin(el); vec3 up=vec3(0.,ce,se);
  float rr=length(vec2(q.x,q.y/se)), rd=rings(rr); vec3 P=vec3(q.x,q.y,-q.y*ce/se); float ds=dot(P,Lr); float sh=(ds<0.&&length(P-Lr*ds)<1.)?1.:0.; float soft=ds<0.?smoothstep(.96,1.05,length(P-Lr*ds)):1.; float ph=pow(max(0.,.5+.5*dot(normalize(vec3(P.xy,P.z)),Lr)),1.5); vec3 rc=mix(uR1,vec3(1.,.95,.88),.35)*(.42+.60*n(vec2(rr*28.,7.)))*(.55+.60*ph)*mix(.05,1.,soft);
  bool fr=q.y<0.; if(!fr) c=mix(c,rc,rd*.88);
  float r2=dot(q,q); float disc=smoothstep(1.+px/R,1.-px/R,sqrt(r2)); vec3 N=vec3(q,sqrt(max(0.,1.-r2))); float la=dot(N,up); vec3 ax=vec3(1.,0.,0.), az=cross(up,ax); float lo=atan(dot(N,ax),-dot(N,az))+t*.020; float wv=fbm(vec2(lo*2.2,la*7.))-.5; float w2=fbm(vec2(lo*5.+t*.01+wv*2.5,la*19.+wv*3.))-.5; float bd=.5+.5*sin(la*13.+wv*1.5+w2*1.3), b2=.5+.5*sin(la*31.+wv*3.+w2*2.); vec3 s=mix(uR2,uR1,bd*.75+b2*.22); s=mix(s,vec3(1.,.93,.84),smoothstep(.72,1.,bd)*b2*.40); vec2 sp=vec2(mod(lo+1.,2.*PI)-PI,(la+.36)*2.1); s=mix(s,uR2*vec3(1.25,.70,.60),smoothstep(.34,.20,length(sp+.05*w2))*.8);
  float di=dot(N,Lr); float lit=smoothstep(-.10,.85,di); float tq=-dot(N,up)/dot(Lr,up); if(tq>0.){ float sr=length(N+Lr*tq); lit*=1.-.72*rings(sr); } vec3 pc=s*(lit*1.12+.010)+uR3*.32*pow(1.-N.z,3.)*smoothstep(-.35,.5,di); c=mix(c,pc,disc); float hl=max(sqrt(r2)-1.,0.); c+=mix(uR1,uR3,.55)*.20*exp(-hl*11.)*(1.-disc)*smoothstep(-.4,.9,dot(normalize(vec3(q,.0001)),Lr));
  if(fr) c=mix(c,rc,rd*.90);
  c+=vec3(1.,.90,.76)*.13*exp(-length(p-vec2(-.95,.52))*2.3); c=c*1.12/(1.+c*.14); o=vec4(c*(1.-.28*dot(p*.8,p*.8)),1.);
}
