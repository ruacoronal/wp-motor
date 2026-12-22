// @name Nabız
// @desc Bilgisayarda çalan sesi dağlara çevirir. Mikrofon kullanmaz; sessizlikte ağır ağır nefes alır.
// @order 8
// @tag soyut muzik
uniform float uYuk; // @slider "Yükseklik" 0.3 2 1
uniform float uCizgi; // @slider "Çizgi kalınlığı" 0.5 3 1.2
uniform vec3 uYakin; // @color "Yakın" #ff5a36
uniform vec3 uUzak; // @color "Uzak" #5b4bff
uniform vec3 uArkaP; // @color "Zemin" #08070d
float h(vec2 p){ vec3 q=fract(vec3(p.xyx)*.1031); q+=dot(q,q.yzx+33.33); return fract((q.x+q.y)*q.z); }
float n(vec2 p){ vec2 i=floor(p),f=fract(p); f=f*f*(3.-2.*f); return mix(mix(h(i),h(i+vec2(1,0)),f.x),mix(h(i+vec2(0,1)),h(i+vec2(1,1)),f.x),f.y); }
#pass A size=128x256
// ses geçmişi: alt satır şimdi, üst satırlar geçmiş
void mainImage(out vec4 o,in vec2 fc){ if(fc.y<1.){ float x=fc.x/iResolution.x; o=vec4(spectrum(x),iBass,0.,1.); } else o=iFrame<2?vec4(0.):texelFetch(iChannel0,ivec2(fc)-ivec2(0,1),0); }
#pass image
float land(float x,float z,float t){ float a=sqrt(x*x+.0009)-.012; float env=exp(-a*a*3.4); float s=texture(iChannel0,vec2(clamp(a*.95+.01,0.,.99),z*.80+.004)).r; float s2=texture(iChannel0,vec2(clamp(a*.95+.03,0.,.99),z*.80+.012)).r; float idle=pow(n(vec2(x*5.+z*2.,z*7.-t*.32)),2.2)*.42+.12*n(vec2(x*19.,z*21.-t*.5)); return (idle*.62*(1.-.45*iLevel)+(s*.72+s2*.28)*1.05*(.72+.45*n(vec2(x*34.,z*30.-t))))*env; }
void mainImage(out vec4 o,in vec2 fc){
  vec2 p=(fc-.5*iResolution.xy)/iResolution.y; float t=iTime, px=1./iResolution.y; vec3 c=uArkaP*(1.1-.5*length(p)); c+=uUzak*.10*exp(-pow((p.y-.10)*3.2,2.))*(.6+iBass*.9)*exp(-p.x*p.x*1.6);
  const int N=46; bool hit=false; vec3 gl=vec3(0.);
  for(int i=0;i<N;i++){ float z=float(i)/float(N-1), per=1./(1.+z*1.5); float y0=-.43+.62*(1.-per)/(1.-.4); float x=(p.x-(iCursor.x-.5)*.06*iCursor.w*z)/per/1.02; if(p.y-y0>.34*per*uYuk*1.75+.03) continue;
    float H=land(x,z,t)*.34*per*uYuk, e=.0035; float H2=land(x+e,z,t)*.34*per*uYuk; float sl=(H2-H)/(e*per*1.02); float d=(p.y-y0-H)/sqrt(1.+sl*sl); vec3 k=mix(uYakin,uUzak,pow(z,.75)); k=mix(k,vec3(1.,.93,.86),clamp(H/per*2.1-.25,0.,.75)); float br=mix(1.15,.35,z)*(1.-smoothstep(.72,1.10,abs(x)));
    float w=uCizgi*(.0011*per+.0002)+px*.35; float ln=smoothstep(w+px,w-px*.3,abs(d)); gl+=k*br*exp(-abs(d)*(170.))*.13; if(ln>0.) c=mix(c,k*br,ln*min(br*1.4,1.)); 
    if(d<0.){ vec3 body=mix(uArkaP*.75,k*.13,exp(d*26.)); if(ln<1.) c=mix(body,c,ln); hit=true; break; } }
  c+=gl; vec2 u=fc/iResolution.xy-.5; c*=1.-.65*dot(u,u); o=vec4(1.-exp(-c*1.55),1.);
}
