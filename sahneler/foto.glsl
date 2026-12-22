// @name Fotoğrafım
// @desc Kendi fotoğrafına derinlik, ışık ve hareket verir. Seçim yapmazsan Windows duvar kağıdını canlandırır.
// @order 90
// @tag kendi
// @uses photo
uniform float uDerin; // @slider "Derinlik" 0 2 1
uniform float uGez; // @slider "Kamera gezinmesi" 0 2 1
uniform float uToz; // @slider "Işık tozu" 0 1 0.5
uniform float uHava; // @select "Hava" "Yok|Kar|Sis" 0
uniform float uParlak; // @slider "Parlaklık" 0.4 1.4 1
uniform float uRenk; // @slider "Doygunluk" 0 2 1
float h1(float n){ return fract(sin(n*91.345)*47453.5453); }
float h(vec2 p){ vec3 q=fract(vec3(p.xyx)*.1031); q+=dot(q,q.yzx+33.33); return fract((q.x+q.y)*q.z); }
float n(vec2 p){ vec2 i=floor(p),f=fract(p); f=f*f*(3.-2.*f); return mix(mix(h(i),h(i+vec2(1,0)),f.x),mix(h(i+vec2(0,1)),h(i+vec2(1,1)),f.x),f.y); }
float fbm(vec2 p){ return n(p)*.55+n(p*2.1+3.)*.28+n(p*4.3+7.)*.17; }
void mainImage(out vec4 o,in vec2 fc){
  vec2 s=fc/iResolution.xy-.5; float A=iResolution.x/iResolution.y; if(iPhotoAspect<=0.){ o=vec4(vec3(.03),1.); return; }
  vec2 k=A/iPhotoAspect>1.?vec2(1.,iPhotoAspect/A):vec2(A/iPhotoAspect,1.); vec2 cam=vec2(sin(iTime*.11),cos(iTime*.083))*.55*uGez+(iCursor.xy-.5)*1.6*iCursor.w; vec2 b=s*k*(.93-.015*uGez*sin(iTime*.05));
  // derinlik tahmini: bulanık parlaklık + dikey konum
  vec2 u=b; for(int i=0;i<3;i++){ vec3 l=textureLod(iPhoto,u+.5,5.5).rgb; float dep=mix(1.-dot(l,vec3(.3,.5,.2)),.5-u.y,.6); u=b+cam*(dep-.45)*.026*uDerin; }
  vec3 c=texture(iPhoto,clamp(u+.5,.001,.999)).rgb; vec3 bl=textureLod(iPhoto,u+.5,5.).rgb; c+=bl*bl*bl*.22*(.6+.4*sin(iTime*.35)); float g=dot(c,vec3(.3,.59,.11)); c=mix(vec3(g),c,uRenk)*uParlak; vec2 p=s*vec2(A,1.);
  for(int i=0;i<26;i++){ float f=float(i), z=.35+.65*h1(f+3.); vec2 q=vec2(fract(h1(f)+iTime*.006*z*(h1(f+8.)-.3)+cam.x*.02*z)-.5,fract(h1(f+5.)+iTime*.009*z)-.5)*vec2(A,1.)*1.1; q.x+=.03*sin(iTime*.4*z+f); float r=.0035+.013*z*z*h1(f+2.), d=length(p-q); c+=uToz*mix(bl,vec3(1.,.90,.72),.6)*smoothstep(r,r*.35,d)*.32*(.4+.6*sin(iTime*(.3+z*.5)+f*3.))*step(0.,sin(iTime*(.3+z*.5)+f*3.)+.6); }
  if(uHava>.5&&uHava<1.5) for(int L=0;L<5;L++){ float f=float(L), sc=5.+f*4.5; vec2 q=p*sc+vec2(iTime*.25+sin(iTime*.3+f)*.6,iTime*(1.6-f*.10))+f*9.; vec2 i=floor(q); vec2 r=vec2(h(i+f),h(i+f+40.)); float d=length(fract(q)-.25-.5*r); c+=smoothstep(.13,.02,d)*step(.45,r.x)*(.75-f*.11); }
  if(uHava>1.5){ float fg=fbm(vec2(p.x*1.7-iTime*.035,p.y*3.+iTime*.01)+fbm(p*2.+iTime*.02)); c=mix(c,vec3(.80,.83,.87)*(.3+.7*dot(bl,vec3(.33))+.12),smoothstep(.28,.85,fg)*smoothstep(.42,-.42,p.y)*.78); }
  c*=1.-.45*dot(s,s); o=vec4(c,1.);
}
