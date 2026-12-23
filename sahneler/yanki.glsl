// @name Yankı
// @desc Çalan müzik merkezden halka halka yayılır; her halka, o anın sesini taşır. Sessizlikte su gibi dalgalanır.
// @order 24
// @tag soyut muzik etkilesimli
uniform float uGuc; // @slider "Yükseklik" 0.2 2 1
uniform float uHalka; // @slider "Halka" 14 44 30
uniform vec3 uIc; // @color "İç" #ffd27a
uniform vec3 uOrta; // @color "Orta" #ff4d7d
uniform vec3 uDis; // @color "Dış" #3a4bff
float h(vec2 p){ vec3 q=fract(vec3(p.xyx)*.1031); q+=dot(q,q.yzx+33.33); return fract((q.x+q.y)*q.z); }
float n(vec2 p){ vec2 i=floor(p),f=fract(p); f=f*f*(3.-2.*f); return mix(mix(h(i),h(i+vec2(1,0)),f.x),mix(h(i+vec2(0,1)),h(i+vec2(1,1)),f.x),f.y); }
#pass A size=128x256
// ses geçmişi: alt satır şimdi, üst satırlar geçmiş
void mainImage(out vec4 o,in vec2 fc){ if(fc.y<1.){ o=vec4(spectrum(fc.x/iResolution.x),iBass,0.,1.); } else o=iFrame<2?vec4(0.):texelFetch(iChannel0,ivec2(fc)-ivec2(0,1),0); }
#pass image
void mainImage(out vec4 o,in vec2 fc){
  vec2 p=(fc-.5*iResolution.xy)/iResolution.y; float t=iTime, px=1.4/iResolution.y; p+=(iCursor.xy-.5)*.05*iCursor.w; float ta=.12*sin(t*.07); p=mat2(cos(ta),sin(ta),-sin(ta),cos(ta))*p;
  p.y+=.045; vec2 e=vec2(p.x,p.y*1.62); float a=atan(e.x,-e.y); float m=abs(a)/3.14159; // iki yana simetrik: alt tarafta bas, üstte tiz
  vec3 bg=mix(uDis*.10,vec3(.008,.007,.016),smoothstep(0.,.95,length(p))); vec3 c=bg+uOrta*.10*exp(-dot(p,p)*7.)*(.5+iBass); vec3 gl=vec3(0.); int N=int(uHalka);
  // Dıştan içe: içteki halka öndekidir ve arkasındakini örter.
  float rr=length(e); vec3 col=c;
  for(int i=0;i<44;i++){ if(i>=N) break; float z=1.-float(i)/float(N-1); float R0=.055+.98*pow(z,1.12); vec2 q=vec2(m*.86+.02,z*.70+.004);
    float s=texture(iChannel0,q).r*.68+texture(iChannel0,q+vec2(.02,.01)).r*.32; float calm=.5+.5*sin(m*9.+z*15.-t*1.2+2.*n(vec2(m*4.,z*5.-t*.2))); float amp=(s*1.05*uGuc*(1.-.45*z)+calm*.10*(1.-iLevel*.7)); 
    // yükseklik ekranda yukarı doğru kaydırır; halka elips olarak görünür
    float Hh=amp*min(.150*(1.-.35*z),R0*.42); vec2 w=vec2(p.x,(p.y-Hh)*1.62); float r=length(w), d=(r-R0)/1.25; float wd=(.0014+.0014*(1.-z)+.0010*s); vec3 k=mix(mix(uIc,uOrta,smoothstep(0.,.42,z)),uDis,smoothstep(.30,1.,z)); k*=(.40+1.15*s+.28*calm)*mix(1.25,.30,z);
    if(d<0.) col=mix(col,bg*.55+k*.035,.80*smoothstep(0.,-.004,d)); float ln=smoothstep(wd+px*.8,wd-px*.4,abs(d)); col=mix(col,k,ln*min(1.,.35+1.4*(1.-z)+s)); gl+=k*exp(-abs(d)*105.)*.10; }
  c=col+gl; float r=length(vec2(p.x,(p.y-.02-.05*iBass)*1.62)); c+=uIc*(exp(-r*r*900./(1.+2.*iBass))*1.3+exp(-r*17.)*.30*(.5+iBass)); vec2 u=fc/iResolution.xy-.5; c*=1.-.6*dot(u,u); o=vec4(1.-exp(-c*1.6),1.);
}
