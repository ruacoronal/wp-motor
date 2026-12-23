// @name Videom
// @desc Kendi videon, kesintisiz döngüde (MP4, MOV, MKV, WMV).
// @order 91
// @tag kendi
// @uses video
uniform float uSes; // @slider "Ses" 0 1 0
uniform float uHiz; // @slider "Oynatma hızı" 0.25 2 1
uniform float uParlak; // @slider "Parlaklık" 0.2 1.5 1
uniform float uRenk; // @slider "Doygunluk" 0 2 1
uniform float uSigdir; // @select "Yerleşim" "Ekranı doldur|Tamamını göster" 0
uniform float uVin; // @slider "Kenar karartma" 0 1 0
void mainImage(out vec4 o,in vec2 fc){
  vec2 u=fc/iResolution.xy, s=u-.5; if(iVideo.w<.5){ float a=.5+.5*sin(iTime*2.); vec2 p=s*vec2(iResolution.x/iResolution.y,1.); float r=abs(length(p)-.09); float tri=max(abs(p.y)*1.1+(p.x-.012)*.62,-p.x-.022); o=vec4(vec3(.035,.038,.048)+vec3(.16,.17,.21)*(smoothstep(.004,.002,r)+smoothstep(.026,.023,tri)),1.); return; }
  float k=iResolution.x/iResolution.y/iPhotoAspect; bool fit=uSigdir>.5; vec2 q=s*((k>1.)!=fit?vec2(1.,1./k):vec2(k,1.)); if(fit&&(abs(q.x)>.5||abs(q.y)>.5)){ o=vec4(0.,0.,0.,1.); return; }
  q+=.5; q.y=1.-q.y; q=clamp(q,.0008,.9992)*iVideo.xy; float y=(texture(iVideoY,q).r-.0627)*1.1644; vec2 c=texture(iVideoUV,q).rg-.5020;
  vec3 r=iVideo.z>.5?vec3(y+1.7927*c.y,y-.2132*c.x-.5329*c.y,y+2.1124*c.x):vec3(y+1.5960*c.y,y-.3918*c.x-.8130*c.y,y+2.0172*c.x); float g=dot(r,vec3(.3,.59,.11)); r=mix(vec3(g),r,uRenk)*uParlak; o=vec4(clamp(r,0.,1.)*(1.-uVin*1.6*dot(s,s)),1.);
}
