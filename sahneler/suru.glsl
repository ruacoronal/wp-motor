// @name Sürü
// @desc 262.144 parçacık, tamamı ekran kartında. İmleç onları savurur, müzik dalgalandırır.
// @order 7
// @tag soyut etkilesimli muzik
uniform float uHiz; // @slider "Akış hızı" 0.1 3 1
uniform float uIz; // @slider "İz uzunluğu" 0 1 0.6
uniform float uEtki; // @slider "İmleç etkisi" -2 2 1
uniform float uSes; // @slider "Sese tepki" 0 1 0.6
uniform vec3 uR1; // @color "Yavaş" #1d4bff
uniform vec3 uR2; // @color "Hızlı" #ff5e8a
uniform vec3 uR3; // @color "Parıltı" #ffd9a0
vec4 h4(vec2 p){ vec4 q=fract(vec4(p.xyxy)*vec4(.1031,.1030,.0973,.1099)); q+=dot(q,q.wzxy+33.33); return fract((q.xxyz+q.yzzw)*q.zywx); }
float n3(vec3 p){ vec3 i=floor(p),f=fract(p); f=f*f*f*(f*(f*6.-15.)+10.); vec2 u=(i.xy+vec2(37.,17.)*i.z); vec4 a=vec4(h4(u).x,h4(u+vec2(1,0)).x,h4(u+vec2(0,1)).x,h4(u+vec2(1,1)).x); u+=vec2(37.,17.); vec4 b=vec4(h4(u).x,h4(u+vec2(1,0)).x,h4(u+vec2(0,1)).x,h4(u+vec2(1,1)).x); a=mix(a,b,f.z); return mix(mix(a.x,a.y,f.x),mix(a.z,a.w,f.x),f.y); }
#pass A size=512x512 fmt=32
// xy konum (0..1), zw hız
float psi(vec2 p,float t){ return n3(vec3(p*1.7,t*.05))+.42*n3(vec3(p*4.3+9.,t*.08))+.13*n3(vec3(p*10.+3.,t*.13)); }
void mainImage(out vec4 o,in vec2 fc){
  vec4 r=h4(fc+.5), s=texelFetch(iChannel0,ivec2(fc),0); float A=1.7778, dt=min(iTimeDelta,.033);
  float life=7.+9.*r.w, k=floor(iTime/life+r.z), k0=floor((iTime-iTimeDelta)/life+r.z);
  if(iFrame<2||k!=k0){ vec4 q=h4(fc+k*13.7+1.); o=vec4(q.xy*1.1-.05,0.,0.); return; }
  vec2 p=s.xy*vec2(A,1.); float e=.012; float a=psi(p+vec2(0.,e),iTime),b=psi(p-vec2(0.,e),iTime),c=psi(p+vec2(e,0.),iTime),d=psi(p-vec2(e,0.),iTime); vec2 f=vec2(a-b,d-c)/(2.*e)*.052*uHiz; f+=vec2(.012,0.)*uHiz;
  f*=1.+uSes*iBass*2.2; vec2 m=p-iCursor.xy*vec2(A,1.); float md=dot(m,m); f+=uEtki*iCursor.w*(normalize(m+1e-4)*.30+vec2(-m.y,m.x)/(sqrt(md)+.02)*.34)*exp(-md*42.); f+=normalize(p-iClick.xy*vec2(A,1.)+1e-4)*1.5*exp(-dot(p-iClick.xy*vec2(A,1.),p-iClick.xy*vec2(A,1.))*22.)*exp(-iClick.z*3.5);
  vec2 v=mix(s.zw,f,1.-exp(-dt*5.)); o=vec4(s.xy+v*dt/vec2(A,1.),v);
}
#pass points count=262144
void mainPoint(int id,out vec2 pos,out float size,out vec4 col){
  ivec2 c=ivec2(id&511,id>>9); vec4 s=texelFetch(iChannel0,c,0), r=h4(vec2(c)+.5); pos=s.xy; float v=length(s.zw), life=7.+9.*r.w, a=fract(iTime/life+r.z); a=smoothstep(0.,.12,a)*smoothstep(1.,.75,a);
  float k=smoothstep(.02,.19,v/max(uHiz,.3)+(r.x-.5)*.05); vec3 q=mix(uR1,uR2,k); float g=step(.994,r.y); q=mix(q,uR3,max(g,smoothstep(.75,1.4,k))); float px=iResolution.y/1080.; size=max(1.,(1.35+g*2.1)*max(px,.55)); col=vec4(q*q,1.)*a*(.105+g*.55)*mix(1.,.62,step(px,.4))/max(1.,1.);
}
#pass B
void mainImage(out vec4 o,in vec2 fc){ vec2 u=fc/iResolution.xy; vec3 p=textureLod(iChannel1,u,0.).rgb; float k=exp(-iTimeDelta*mix(22.,1.9,uIz)); o=vec4(iFrame<2?vec3(0.):p*k+texelFetch(iPoints,ivec2(fc),0).rgb*(1.-k)*mix(1.6,5.2,uIz),1.); }
#pass image
void mainImage(out vec4 o,in vec2 fc){
  vec2 u=fc/iResolution.xy; vec3 c=texture(iChannel1,u).rgb; vec3 b=vec3(0.); vec2 e=3.5/iResolution.xy; for(int i=0;i<10;i++){ float a=float(i)*2.399; b+=texture(iChannel1,u+vec2(cos(a),sin(a))*sqrt(float(i)+1.)*e).rgb; } c=c*1.5+b*.075; vec2 q=u-.5;
  c=1.-exp(-c*2.4); o=vec4(pow(c,vec3(.70))*(1.-.7*dot(q,q))+vec3(.010,.011,.022),1.);
}
