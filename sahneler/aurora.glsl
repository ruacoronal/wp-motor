// @name Kuzey Işıkları
// @desc Donmuş bir gölün üstünde hacimsel aurora. Yükseklikle yeşilden mora döner, suya yansır.
// @order 3
// @tag doga
uniform float uGuc; // @slider "Güç" 0.2 2 1
uniform float uHiz; // @slider "Hız" 0 3 1
uniform vec3 uAlt; // @color "Alt renk" #2bff9a
uniform vec3 uUst; // @color "Üst renk" #a24dff
float h(vec2 p){ vec3 q=fract(vec3(p.xyx)*.1031); q+=dot(q,q.yzx+33.33); return fract((q.x+q.y)*q.z); }
float n(vec2 p){ vec2 i=floor(p),f=fract(p); f=f*f*(3.-2.*f); return mix(mix(h(i),h(i+vec2(1,0)),f.x),mix(h(i+vec2(0,1)),h(i+vec2(1,1)),f.x),f.y); }
float fbm(vec2 p){ float s=0.,a=.5; for(int i=0;i<5;i++){ s+=a*n(p); p=mat2(1.6,1.2,-1.2,1.6)*p; a*=.5; } return s; }
float g(vec2 p){ vec2 i=floor(p),f=fract(p); f=f*f*f*(f*(f*6.-15.)+10.); return textureLod(iNoise,(i+f+.5)/256.,0.).r; }
float s2(vec2 p){ return g(p)*.62+g(mat2(.8,.6,-.6,.8)*p*1.93+17.3)*.38; }
float curtain(vec2 p,float t){ // kıvrılan perde: bükülmüş uzayda ince sırtlar
  p+=vec2(s2(p*.55+t*.10),s2(p*.55+vec2(5.,2.)-t*.08))*2.6; float a=1.-abs(s2(p*.80+vec2(t*.05,0.))*2.-1.), b=1.-abs(s2(p*1.5+vec2(3.,t*.09))*2.-1.);
  return pow(a,11.)*1.30+pow(b,14.)*.42; }
vec3 aurora(vec3 rd,vec2 fc){
  float t=iTime*uHiz, jit=h(fc+fract(iTime)*61.); vec3 c=vec3(0.); float ray=0.;
  for(int i=0;i<36;i++){ float k=(float(i)+jit)/36., H=1.+k*k*1.9; vec2 q=rd.xz*(H/(rd.y*1.0+.14)); float d=curtain(q*.62+vec2(0.,t*.03),t); float fine=.45+.75*g(vec2(q.x*9.+q.y*4.,t*.7))*g(vec2(q.x*3.7-q.y*8.,t*.4+9.))*1.6; 
    vec3 col=mix(uAlt,uUst,smoothstep(.12,.72,k)); col=mix(col,vec3(1.,.35,.55),smoothstep(.0,.07,.07-k)*.55); float fall=smoothstep(0.,.05,k)*exp(-k*3.1); c+=col*d*fine*fall; }
  return c*.170*uGuc*smoothstep(.0,.22,rd.y);
}
vec3 sky(vec3 rd,vec2 fc,float st){
  vec3 c=mix(vec3(.018,.045,.070),vec3(.004,.007,.022),smoothstep(0.,.6,rd.y)); vec2 g=rd.xy/(rd.z+.001)*105.; vec2 i=floor(g); float r=h(i); float s=exp(-dot(fract(g)-.5-(h(i+4.)-.5)*.5,fract(g)-.5-(h(i+4.)-.5)*.5)*38.)*step(.955,r)*pow(h(i+8.),2.2);
  c+=s*st*(.5+.5*sin(iTime*(1.+r*2.)+r*70.))*vec3(.8,.9,1.)*(.3+r*.7); return c+aurora(rd,fc); }
float ridge(float x,float s,float a){ float v=0.,w=.55; vec2 q=vec2(x*s,s*3.1); for(int i=0;i<6;i++){ float r=1.-abs(n(q)*2.-1.); v+=w*r*r; q=q*2.07+vec2(1.7,5.3); w*=.46; } return a*(v-.30); }
void mainImage(out vec4 o,in vec2 fc){
  vec2 p=(fc-.5*iResolution.xy)/iResolution.y; p.x+=(iCursor.x-.5)*.03*iCursor.w; float hz=-.20, y=p.y-hz; bool w=y<0.; float dy=-y; vec2 q=p; float rip=0.;
  if(w){ float z=1./(dy+.03); rip=(n(vec2(p.x*z*2.2,z*5.+iTime*.35))-.5)+.5*(n(vec2(p.x*z*6.,z*13.+iTime*.7))-.5); q.x+=rip*dy*.10; y=dy*1.08+rip*dy*.34; y=max(y,.0005); }
  vec3 rd=normalize(vec3(q.x,y*1.05+.012,1.05)); float px=1.4/iResolution.y+(w?dy*.02:0.);
  float m1=.062+ridge(q.x+3.,1.7,.30), m2=.030+ridge(q.x+9.,2.9,.17), m3=.012+.030*n(vec2(q.x*5.,8.));
  float tree=m3; { float tx=q.x*46.; float id=floor(tx); for(int k=-1;k<=1;k++){ float j=id+float(k), hh=(.022+.040*h(vec2(j,3.)))*smoothstep(.30,.55,n(vec2(j*.13,2.))+.12); float d=abs(tx-j-.5-(h(vec2(j,7.))-.5)*.5); float saw=.82+.18*abs(fract(y*170.)*2.-1.); tree=max(tree,m3*.6+hh*(1.-d*2.1/saw)); } }
  vec3 c; if(y<max(m1,tree)-px) c=vec3(0.); else c=sky(rd,fc,w?.25:1.);
  vec3 amb=(uAlt*.7+uUst*.3)*uGuc; float sn=smoothstep(-.10,.16,fbm(vec2(q.x*26.+y*20.,y*13.-q.x*9.))-.54+(y-.045)*1.5+(ridge(q.x+3.004,1.7,.30)-ridge(q.x+2.996,1.7,.30))*7.);
  c=mix(c,vec3(.008,.014,.028)+amb*.010+sn*(vec3(.022,.040,.062)+amb*.040),smoothstep(px,-px,y-m1)); c=mix(c,vec3(.006,.012,.022)+amb*.006+sn*amb*.008,smoothstep(px,-px,y-m2)); c=mix(c,vec3(.002,.004,.008),smoothstep(px,-px,y-tree));
  c+=amb*.020*exp(-abs(y)*22.)*(.6+.6*fbm(vec2(p.x*3.+iTime*.03,y*9.)));
  if(w){ float fr=mix(.88,.42,smoothstep(0.,.30,dy)); c=c*fr+vec3(.002,.006,.012); c+=amb*smoothstep(.40,.72,rip+.22)*.030; vec2 cp=(iClick.xy-.5)*vec2(iResolution.x/iResolution.y,1.); float cd=length((p-cp)*vec2(1.,3.4)), rg=cd-iClick.z*.17; c*=1.+.9*sin(rg*120.)*exp(-abs(rg)*34.)*exp(-iClick.z*1.4)*step(cp.y,hz); }
  c=1.-exp(-c*1.7); c=pow(c,vec3(.90)); o=vec4(c*(1.-.35*dot(p*.8,p*.8)),1.);
}
