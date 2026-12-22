// @name İpek
// @desc Sakin, neredeyse bedava çalışan kumaş kıvrımları. Çalışırken dikkat dağıtmaz.
// @order 9
// @tag soyut
uniform float uHiz; // @slider "Hız" 0 3 1
uniform float uKat; // @slider "Kıvrım" 0.4 2 1
uniform float uParlak; // @slider "Parlaklık" 0 2 1
uniform vec3 uA; // @color "Gölge" #0a1330
uniform vec3 uB; // @color "Kumaş" #2e5bd7
uniform vec3 uC; // @color "Işık" #ffb7a1
float f(vec2 p,float t){ p*=uKat; for(int i=0;i<4;i++){ float k=float(i); p+=.62*vec2(sin(p.y*1.35+t*1.1+k*1.9),cos(p.x*1.20-t*.9+k*2.7)); p=mat2(.88,.47,-.47,.88)*p*1.08; } return sin(p.x*1.25+p.y*.55)*.55+.22*sin(p.y*2.1-p.x*.7+t); }
void mainImage(out vec4 o,in vec2 fc){
  vec2 p=(fc-.5*iResolution.xy)/iResolution.y; float t=iTime*.085*uHiz+3.; vec2 cp=(iCursor.xy-.5)*vec2(iResolution.x/iResolution.y,1.); vec2 m=p-cp; p-=m*.10*iCursor.w*exp(-dot(m,m)*9.); p*=2.35; float e=.004,h=f(p,t); vec2 g=vec2(f(p+vec2(e,0.),t)-h,f(p+vec2(0.,e),t)-h)/e;
  vec3 n=normalize(vec3(-g*.62,1.)), L=normalize(vec3(-.55,.75,.62)); float d=dot(n,L)*.5+.5, s=pow(max(dot(n,normalize(L+vec3(0.,0.,1.))),0.),38.), r=pow(1.-n.z,1.9);
  vec3 c=mix(uA,uB,smoothstep(.12,.92,d)*(.55+.45*smoothstep(-.8,.8,h))); c=mix(c,uC,smoothstep(.62,1.05,d+h*.20)*.62*uParlak); c+=uC*s*.42*uParlak+uB*r*.26; c*=.62+.55*smoothstep(-.75,.55,h); vec2 u=fc/iResolution.xy-.5; c*=1.-.6*dot(u,u); o=vec4(c,1.);
}
