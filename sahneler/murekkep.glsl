// @name Mürekkep
// @desc Gerçek zamanlı akışkan simülasyonu. Masaüstünde imleci gezdir, suya mürekkep bırakırsın; tıklayınca patlar.
// @order 6
// @tag soyut etkilesimli
uniform float uKalici; // @slider "Kalıcılık" 0.2 1 0.7
uniform float uGirdap; // @slider "Girdap" 0 2 1
uniform float uKendi; // @toggle "Kendi kendine aksın" 1
uniform float uSes; // @slider "Sese tepki" 0 1 0.5
uniform vec3 uR1; // @color "Mürekkep 1" #ff3d6e
uniform vec3 uR2; // @color "Mürekkep 2" #2f7bff
uniform vec3 uR3; // @color "Mürekkep 3" #ffb03a
uniform vec3 uZemin; // @color "Zemin" #07080f
const float KIRP=.90; // simülasyon alanı ekrandan biraz geniştir, kenarları görünmez
vec2 ic(vec2 p){ return .5+(p-.5)*KIRP; }
vec2 emit(int i,float t){ float f=float(i); return .5+vec2(.34*sin(t*(.21+.05*f)+f*2.1)+.08*sin(t*.63+f),.30*cos(t*(.27-.04*f)+f*1.7)); }
#pass A size=h288 fmt=32
// Tek geçişli Navier-Stokes: xy hız, z yoğunluk/basınç, w girdap
void mainImage(out vec4 o,in vec2 fc){
  vec2 r=iResolution.xy,u=fc/r,e=1./r; if(iFrame<2){ o=vec4(0.,0.,1.,0.); return; } const float dt=.15;
  vec4 c=textureLod(iChannel0,u,0.),R=textureLod(iChannel0,u+vec2(e.x,0.),0.),L=textureLod(iChannel0,u-vec2(e.x,0.),0.),T=textureLod(iChannel0,u+vec2(0.,e.y),0.),B=textureLod(iChannel0,u-vec2(0.,e.y),0.);
  vec3 dx=(R-L).xyz*.5,dy=(T-B).xyz*.5; vec2 dr=vec2(dx.z,dy.z); c.z-=dt*dot(vec3(dr,dx.x+dy.y),c.xyz); vec2 lap=R.xy+L.xy+T.xy+B.xy-4.*c.xy;
  vec4 a=textureLod(iChannel0,u-dt*c.xy*e*1.0*3.,0.); vec2 v=a.xy; v+=dt*(lap*.35-dr*1.35);
  float w=R.y-L.y-T.x+B.x; vec2 g=vec2(abs(T.w)-abs(B.w),abs(L.w)-abs(R.w)); g=g/(length(g)+1e-4); v+=dt*g*w*.42*uGirdap;
  float A=r.x/r.y; vec2 q=u*vec2(A,1.); vec2 cd=q-ic(iCursor.xy)*vec2(A,1.); v+=iCursorVel*vec2(A,1.)*exp(-dot(cd,cd)*900.)*iCursor.w*2.6;
  if(uKendi>.5) for(int i=0;i<3;i++){ vec2 ep=emit(i,iTime),ev=(emit(i,iTime+.05)-ep)*20.; vec2 d=q-ep*vec2(A,1.); v+=(ev*2.4+.6*vec2(sin(iTime*1.3+float(i)*2.),cos(iTime*1.1+float(i))))*exp(-dot(d,d)*700.)*(.32+uSes*iBass*1.8); }
  vec2 kd=q-ic(iClick.xy)*vec2(A,1.); if(iClick.z<.25) v+=normalize(kd+1e-4)*exp(-dot(kd,kd)*260.)*2.2;
  v*=.9985; vec2 bd=smoothstep(vec2(0.),e*4.,u)*smoothstep(vec2(0.),e*4.,1.-u); v*=bd.x*bd.y; o=vec4(clamp(v,-9.,9.),clamp(mix(c.z,1.,.0015),.5,3.),w);
}
#pass B size=h864
void mainImage(out vec4 o,in vec2 fc){
  vec2 u=fc/iResolution.xy; vec2 v=textureLod(iChannel0,u,0.).xy, ae=1./iChannelResolution[0].xy; vec2 m=u-.5*.15*v*ae*3.; v=textureLod(iChannel0,m,0.).xy; vec3 c=textureLod(iChannel1,u-.15*v*ae*3.,0.).rgb;
  c*=exp(-min(iTimeDelta,.05)*mix(.8,.03,uKalici)); float A=iResolution.x/iResolution.y; vec2 q=u*vec2(A,1.);
  if(uKendi>.5) for(int i=0;i<3;i++){ vec2 d=q-emit(i,iTime)*vec2(A,1.); vec3 k=i==0?uR1:i==1?uR2:uR3; c+=k*k*exp(-dot(d,d)*1500.)*(.075+uSes*iBass*.16); }
  vec2 d=q-ic(iCursor.xy)*vec2(A,1.); float sp=length(iCursorVel); vec3 k=mix(mix(uR1,uR2,.5+.5*sin(iTime*.6)),uR3,.5+.5*sin(iTime*.43+2.)); c+=k*k*exp(-dot(d,d)*1300.)*min(sp*.22,.32)*iCursor.w;
  vec2 kd=q-ic(iClick.xy)*vec2(A,1.); c+=k*k*exp(-dot(kd,kd)*420.)*.16*step(iClick.z,.22); o=vec4(iFrame<2?vec3(0.):min(c,vec3(6.)),1.);
}
#pass image
void mainImage(out vec4 o,in vec2 fc){
  vec2 u=ic(fc/iResolution.xy),e=1.3/iChannelResolution[1].xy; vec3 c=texture(iChannel1,u).rgb; vec3 lw=vec3(.4,.4,.3); float a=dot(c,lw),x=dot(texture(iChannel1,u+vec2(e.x,0.)).rgb,lw)-dot(texture(iChannel1,u-vec2(e.x,0.)).rgb,lw),y=dot(texture(iChannel1,u+vec2(0.,e.y)).rgb,lw)-dot(texture(iChannel1,u-vec2(0.,e.y)).rgb,lw);
  vec3 n=normalize(vec3(-vec2(x,y)*1.9/(a+.12),1.)); float df=.72+.38*dot(n,normalize(vec3(-.5,.65,.6))), s=pow(max(dot(n,normalize(vec3(-.4,.55,1.1))),0.),50.);
  float den=1.-exp(-a*2.6); c=max(c-.30*min(c.r,min(c.g,c.b)),0.); vec3 hue=c/(max(c.r,max(c.g,c.b))+1e-4); hue=max(hue-.45*min(hue.r,min(hue.g,hue.b)),0.); vec3 col=1.-exp(-c*2.3); col=mix(col,sqrt(hue)*den,.45)*df; col+=s*den*.16; vec2 q=u-.5; vec3 bg=uZemin*(1.25-1.1*dot(q,q)); o=vec4(bg*(1.-den*.8)+col,1.);
}
