// @name Dilek Fenerleri
// @desc Göl kıyısından bırakılan kâğıt fenerler, sudaki yansımalarıyla ağır ağır yükselir.
// @order 21
// @tag doga etkilesimli
uniform float uSayi; // @slider "Fener" 8 60 40
uniform float uHiz; // @slider "Hız" 0 2 1
uniform vec3 uAlev; // @color "Fener ışığı" #ff9a3c
uniform vec3 uGok; // @color "Gökyüzü" #1b2a5e
float h1(float n){ return fract(sin(n*91.345)*47453.5453); }
float h(vec2 p){ vec3 q=fract(vec3(p.xyx)*.1031); q+=dot(q,q.yzx+33.33); return fract((q.x+q.y)*q.z); }
float n(vec2 p){ vec2 i=floor(p),f=fract(p); f=f*f*(3.-2.*f); return mix(mix(h(i),h(i+vec2(1,0)),f.x),mix(h(i+vec2(0,1)),h(i+vec2(1,1)),f.x),f.y); }
const float SU=-.205;
// Göğün, dağların ve fenerlerin bir noktadaki rengi; su yüzeyi aynı işlevi ters çevrilmiş noktayla çağırır.
vec3 world(vec2 p,float A,vec2 cp,float soft){
  float y=p.y-SU, t=iTime*uHiz; vec3 c=mix(uGok*.95+vec3(.10,.045,.06),uGok*.16,smoothstep(0.,.62,y)); c+=vec3(.42,.17,.10)*exp(-y*9.)*.42;
  if(soft<.5){ vec2 g=p*62., i=floor(g); float r=h(i); c+=step(.962,r)*exp(-dot(fract(g)-.5,fract(g)-.5)*36.)*.7*smoothstep(.10,.45,y)*(.55+.45*sin(iTime*(.6+r)+r*90.)); }
  for(int k=0;k<3;k++){ float f=float(k); float m=.155-.045*f+.10*(n(vec2(p.x*(1.7+f*.8)+f*7.,2.))-.5)*(1.6-f*.3)+.018*n(vec2(p.x*(9.+4.*f),f)); c=mix(c,mix(uGok*.52+vec3(.05,.02,.03),uGok*.10,f*.5),smoothstep(.003+soft*.004,-.003-soft*.004,y-m)); }
  for(int k=0;k<60;k++){ float f=float(k); if(f>=uSayi) break; float z=.16+.84*pow(h1(f+3.),1.6), sp=(.016+.020*h1(f+9.))*(.5+.5*z), ph=fract(h1(f+21.)+t*sp); float S=.0075+.036*z;
    vec2 q=vec2((h1(f*1.7+.3)-.5)*A*1.12+.035*sin(t*.21+f*2.)+.05*ph*sin(f),SU-.01+ph*(.80+.1*z)); vec2 w=q-cp; q+=w*iCursor.w*.05*exp(-dot(w,w)*22.);
    vec2 e=p-q; float R=S*9.; if(dot(e,e)>R*R) continue; float tilt=.10*sin(t*.5+f*1.3); e.x+=e.y*tilt; vec2 v=e/S; float fade=smoothstep(0.,.05,ph)*smoothstep(1.,.80,ph), fl=.88+.12*sin(iTime*(5.+3.*h1(f))+f*7.);
    float hw=.60+.13*v.y-.16*smoothstep(.55,1.,v.y); float d=max(abs(v.x)-hw,abs(v.y)-.96); float body=smoothstep(.05+soft*.5,-.05-soft*.5,d);
    vec3 paper=mix(uAlev*1.25+vec3(.25,.20,.08),uAlev*vec3(.80,.52,.40),smoothstep(-.9,.95,v.y)); paper*=.80+.20*smoothstep(.0,.12,abs(fract(v.x*1.6+.5)-.5)); paper+=vec3(1.,.82,.45)*exp(-dot(v-vec2(0.,-.75),v-vec2(0.,-.75))*2.2)*.9;
    c=mix(c,paper*fl*(.55+.45*z),body*fade); float l=length(v*vec2(1.,.85)); c+=uAlev*fl*fade*(exp(-l*1.05)*.34+exp(-l*.55)*.055)*(1.-body)*smoothstep(1.,.6,length(e)/R); }
  return c; }
void mainImage(out vec4 o,in vec2 fc){
  vec2 p=(fc-.5*iResolution.xy)/iResolution.y; float A=iResolution.x/iResolution.y; vec2 cp=(iCursor.xy-.5)*vec2(A,1.); vec3 c;
  if(p.y>SU) c=world(p,A,cp,0.);
  else { float d=SU-p.y, z=.05/(d+.012); vec2 q=vec2(p.x,SU+d*1.04); float w1=n(vec2(p.x*z*9.,z*20.+iTime*.55))-.5, w2=n(vec2(p.x*z*24.+4.,z*46.-iTime*.8))-.5; vec2 m=p-cp; float rp=sin(length(m*vec2(1.,2.6))*70.-iTime*5.)*exp(-dot(m,m)*60.)*iCursor.w; q.x+=(w1*.050+w2*.022)*(.25+d*3.)+rp*.006; q.y+=(w1*.09+w2*.04)*(.15+d*3.2)+rp*.02;
    q.y=max(q.y,SU+.001); c=world(q,A,cp,1.)*mix(.86,.42,smoothstep(0.,.32,d)); c+=uGok*.10*smoothstep(.12,.46,w1+w2*.6)*(1.-d*2.); c+=vec3(.35,.16,.10)*exp(-d*60.)*.25; }
  c=1.-exp(-c*1.35); o=vec4(c*(1.-.40*dot(p*.75,p*.75)),1.);
}
