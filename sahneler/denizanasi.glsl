// @name Denizanaları
// @desc Derin suda ağır ağır açılıp kapanan ışıklı denizanaları. İmleçten hafifçe kaçarlar.
// @order 16
// @tag doga etkilesimli
// @oyun isik
uniform float uSayi; // @slider "Sayı" 1 9 8
uniform float uHiz; // @slider "Hız" 0 3 1
uniform vec3 uR1; // @color "Işık 1" #ff7ac8
uniform vec3 uR2; // @color "Işık 2" #5ad1ff
uniform vec3 uSu; // @color "Su" #0b4a78
float h1(float n){ return fract(sin(n*91.345)*47453.5453); }
float h(vec2 p){ vec3 q=fract(vec3(p.xyx)*.1031); q+=dot(q,q.yzx+33.33); return fract((q.x+q.y)*q.z); }
float n(vec2 p){ vec2 i=floor(p),f=fract(p); f=f*f*(3.-2.*f); return mix(mix(h(i),h(i+vec2(1,0)),f.x),mix(h(i+vec2(0,1)),h(i+vec2(1,1)),f.x),f.y); }
float fbm(vec2 p){ float s=0.,a=.5; for(int i=0;i<5;i++){ s+=a*n(p); p=mat2(1.6,1.2,-1.2,1.6)*p+3.7; a*=.5; } return s; }
void mainImage(out vec4 o,in vec2 fc){
  vec2 p=(fc-.5*iResolution.xy)/iResolution.y; float A=iResolution.x/iResolution.y, t=iTime*uHiz; vec3 c=mix(uSu*.10,uSu*.95,pow(smoothstep(-.62,.62,p.y),1.7));
  // yukarıdan inen ışık
  vec2 s=p-vec2(.18,.95); float an=atan(s.x,-s.y); float ry=n(vec2(an*9.+t*.05,t*.09))*n(vec2(an*21.-t*.07,t*.12+5.)); c+=mix(uSu,vec3(.75,.95,1.),.45)*ry*1.0*smoothstep(-.55,.55,p.y)*exp(-abs(an)*1.1); c+=vec3(.7,.95,1.)*.16*exp(-length(s*vec2(.55,1.))*2.4);
  for(int i=0;i<50;i++){ float f=float(i), z=h1(f+2.); vec2 b=vec2(fract(h1(f)+t*.0022*(z-.4))-.5,fract(h1(f+5.)+t*.0035*(.4+z))-.5)*vec2(A*1.1,1.1); float d=length(p-b); c+=vec3(.6,.85,1.)*smoothstep(.0055*(.35+z),.0,d)*.20*(.5+.5*sin(t*.5+f)); }
  vec2 cp=(iCursor.xy-.5)*vec2(A,1.);
  for(int i=0;i<9;i++){ float f=float(i); if(f>=uSayi) break; float z=.30+.70*fract(f*.381+.25), S=mix(.030,.118,z*z), ph=t*(.95-.35*z)+f*2.2; float pu=pow(.5+.5*sin(ph),1.6);
    vec2 b=vec2((h1(f+1.3)-.5)*A*.86+.07*sin(t*.07+f*3.),fract(h1(f+4.)+t*.0060*(.6+z)+.0040*sin(ph-1.))*1.62-.70); float fd=fract(h1(f+4.)+t*.0060*(.6+z)); fd=smoothstep(0.,.05,fd)*smoothstep(1.,.88,fd); vec2 aw=b-cp; b+=normalize(aw+1e-4)*.05*iCursor.w*exp(-dot(aw,aw)*16.);
    float ti=.22*sin(t*.13+f*1.7); vec2 q=p-b; q=mat2(cos(ti),sin(ti),-sin(ti),cos(ti))*q/S; if(abs(q.x)>3.4||q.y<-7.5||q.y>2.6) continue; vec3 k=mix(uR1,uR2,step(.5,fract(f*.618+.2))); k*=k; vec3 g=vec3(0.);
    float wx=mix(1.10,.84,pu), hy=mix(.78,1.04,pu); vec2 e=q/vec2(wx,hy); float r=length(e), rim=-.10+.055*sin(atan(q.x,.8)*16.+f)-.10*(1.-e.x*e.x); float in_=smoothstep(1.03,.93,r)*smoothstep(rim-.06,rim+.05,e.y); 
    float ed=smoothstep(.45,1.,r); g+=k*in_*(.16+.62*ed*ed+.20*exp(-pow((e.y-rim)*7.,2.))); float rb=.5+.5*cos(atan(e.x,e.y+.35)*13.); g+=k*in_*rb*.13*smoothstep(.15,.8,r); g+=mix(k,vec3(1.),.30)*in_*.45*exp(-dot(q-vec2(0.,.22),q-vec2(0.,.22))*7.); 
    for(int j=0;j<7;j++){ float J=float(j)-3., y=-q.y; if(y<-.05||y>6.4) break; float x=J*.255*wx*(1.-.05*y)+.16*y*.6*sin(y*1.15-ph*.9+J*.7)*.55+.05*sin(y*3.1-t*1.2+J*2.); float w=.030+.012*y*.3; float a=exp(-pow((q.x-x)/w,2.))*smoothstep(6.2-abs(J)*.5,.4,y)*smoothstep(-.05,.12,y); g+=k*a*.40; }
    for(int j=0;j<3;j++){ float J=float(j)-1., y=-q.y; if(y<0.||y>3.6) break; float x=J*.20+.12*y*sin(y*1.7-ph*.9+J*1.9); float w=.085*(1.+.5*sin(y*9.+J*3.-t))*smoothstep(3.6,.2,y)+.01; g+=mix(k,vec3(1.),.30)*exp(-pow((q.x-x)/w,2.))*.30*smoothstep(3.5,.3,y); }
    g+=k*.085*exp(-dot(q,q)*.42); g*=(.80+.45*pu)*fd; c=c*(1.-in_*.30)+mix(g*(.75+.75*z),uSu*length(g)*.45,(1.-z)*.30); }
  c=1.-exp(-c*1.45); o=vec4(c*(1.-.35*dot(p*.8,p*.8)),1.);
}
