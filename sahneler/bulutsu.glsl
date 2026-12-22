// @name Bulutsu
// @desc Yıldız tozundan bulutlar, derinlikte yavaşça süzülür.
// @order 17
// @tag uzay
// @oyun goktasi
uniform float uHiz; // @slider "Hız" 0 3 1
uniform float uYog; // @slider "Yoğunluk" 0.3 2 1
uniform vec3 uR1; // @color "Sıcak" #ff7a4d
uniform vec3 uR2; // @color "Orta" #d23f8f
uniform vec3 uR3; // @color "Soğuk" #2f8fe0
float h1(float n){ return fract(sin(n*91.345)*47453.5453); }
float h(vec2 p){ vec3 q=fract(vec3(p.xyx)*.1031); q+=dot(q,q.yzx+33.33); return fract((q.x+q.y)*q.z); }
float n(vec2 p){ vec2 i=floor(p),f=fract(p); f=f*f*(3.-2.*f); return mix(mix(h(i),h(i+vec2(1,0)),f.x),mix(h(i+vec2(0,1)),h(i+vec2(1,1)),f.x),f.y); }
float fbm(vec2 p){ float s=0.,a=.5; for(int i=0;i<4;i++){ s+=a*n(p); p=mat2(1.6,1.2,-1.2,1.6)*p+3.7; a*=.5; } return s; }
vec3 stars(vec2 p,float s,float th){ vec2 g=p*s, i=floor(g); float r=h(i); vec2 o=.25+.5*vec2(h(i+3.),h(i+8.)); float d=length(fract(g)-o); float b=step(th,r)*pow(h(i+5.),3.); return mix(vec3(.65,.80,1.),vec3(1.,.84,.66),h(i+1.))*b*(exp(-d*d*70.)+.10*exp(-d*7.))*(.75+.25*sin(iTime*(.5+r*2.)+r*60.)); }
void mainImage(out vec4 o,in vec2 fc){
  vec2 p=(fc-.5*iResolution.xy)/iResolution.y; float t=iTime*uHiz; vec2 par=(iCursor.xy-.5)*iCursor.w; float a=t*.004; p=mat2(cos(a),sin(a),-sin(a),cos(a))*p; vec3 c=vec3(.006,.007,.018); c+=stars(p+par*.006+t*.0004,46.,.80)*.85+stars(p+par*.012+7.+t*.0008,21.,.86)*1.4; vec3 gl=vec3(0.); float tr=1.;
  for(int i=0;i<5;i++){ float f=float(i), z=1.-f*.13; vec2 q=(p+par*.022*f)*z*1.55+vec2(f*4.7+t*.0035*(1.+f*.4),f*2.3); vec2 w=vec2(fbm(q*1.1+t*.004),fbm(q*1.1+vec2(5.2,1.3)-t*.003)); vec2 w2=vec2(fbm(q+w*2.2+1.7),fbm(q+w*2.2+vec2(8.3,2.8))); float d=fbm(q*1.25+w2*2.1); float e=fbm(q*1.25+w2*2.1+vec2(.055,.075)); 
    float m=smoothstep(.40,.86,d+.16*(1.-1.5*abs(p.y+.28*p.x+.05*sin(p.x*3.)))); vec3 k=mix(uR3,uR2,smoothstep(.30,.62,w.x)); k=mix(k,uR1,smoothstep(.46,.72,w2.y)); float li=clamp(.55+(d-e)*5.5,.12,1.7); gl+=tr*k*k*m*li*.62*uYog; float du=smoothstep(.50,.80,fbm(q*1.9+w*1.6+9.)); tr*=1.-du*.50*uYog*.8; tr=max(tr,0.); }
  c*=mix(1.,.25,clamp(dot(gl,vec3(.6)),0.,1.)); c+=gl; vec2 co=p-vec2(.16,.03); c+=mix(uR1,vec3(1.,.9,.8),.5)*.20*exp(-dot(co,co)*13.)*uYog; c+=stars(p+par*.035+3.,7.5,.90)*1.6; c=1.-exp(-c*1.6); o=vec4(c*(1.-.35*dot(p*.8,p*.8)),1.);
}
