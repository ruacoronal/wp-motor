// @name Bambu Ormanı
// @desc Sisli sabah ışığında bambular, dağlar ve süzülen yapraklar. Düğmeye basınca küçük kuşu bambuların arasından sen uçurursun.
// @order 30
// @tag doga
// @oyun kus
// Ön zeminin akış hızı src/OyunKus.cs içindeki Flap.SceneSpeed ile aynıdır; biri değişirse öteki de değişmeli.
uniform float uHiz; // @slider "Hız" 0 3 1
uniform float uSis; // @slider "Sis" 0 1 0.6
uniform float uVakit; // @select "Vakit" "Sabah|Akşamüstü|Gece" 0
float h1(float n){ return fract(sin(n*91.345)*47453.5453); }
float h(vec2 p){ vec3 q=fract(vec3(p.xyx)*.1031); q+=dot(q,q.yzx+33.33); return fract((q.x+q.y)*q.z); }
float n(vec2 p){ vec2 i=floor(p),f=fract(p); f=f*f*(3.-2.*f); return mix(mix(h(i),h(i+vec2(1,0)),f.x),mix(h(i+vec2(0,1)),h(i+vec2(1,1)),f.x),f.y); }
float fb(vec2 p){ return n(p)*.55+n(p*2.1+7.)*.28+n(p*4.3+3.)*.17; }
void mainImage(out vec4 o,in vec2 fc){
  vec2 p=(fc-.5*iResolution.xy)/iResolution.y; float px=1.3/iResolution.y, A=iResolution.x/iResolution.y, t=iTime*uHiz*.10; vec2 par=(iCursor.xy-.5)*iCursor.w; int m=int(uVakit+.5);
  vec3 up=m==0?vec3(.55,.80,.80):m==1?vec3(.93,.60,.46):vec3(.05,.10,.20), lo=m==0?vec3(.98,.95,.80):m==1?vec3(1.,.84,.56):vec3(.16,.30,.38), far=m==0?vec3(.52,.74,.70):m==1?vec3(.80,.48,.44):vec3(.10,.20,.28), dk=m==0?vec3(.10,.30,.22):m==1?vec3(.26,.14,.16):vec3(.012,.04,.06);
  vec3 c=mix(lo,up,smoothstep(-.25,.5,p.y)); vec2 sp=vec2(-.30*A*.6,.20)-par*.01; float sd=length(p-sp); c+=lo*exp(-sd*4.)*.32; c=mix(c,m==2?vec3(.94,.96,.88):vec3(1.,.99,.93),smoothstep(px,-px,sd-.062));
  for(int i=0;i<3;i++){ float f=float(i), X=p.x+t*(.05+.05*f)+f*9.-par.x*.012*(f+1.); float y=.10-.11*f+.20*(fb(vec2(X*(1.1+f*.5),f*5.))-.45); vec3 k=mix(far,up,.45-.18*f); c=mix(c,k,smoothstep(px,-px,p.y-y)); c=mix(c,lo,uSis*.55*exp(-pow((p.y-y+.11)/.07,2.))*step(p.y,y)); }
  // bambu sıraları; öndeki daha kalın, koyu ve hızlı
  for(int i=0;i<4;i++){ float f=float(i), z=(f+1.)/4., gap=mix(.075,.21,z), X=p.x+t*mix(.16,.62,z)+f*3.7-par.x*.05*z, id=floor(X/gap), r=h1(id+f*31.); if(r<.30) continue;
    float sway=.010*z*sin(iTime*.5+id*1.7)*(p.y+.5), w=mix(.0045,.0150,z)*(.7+.6*h1(id+9.)), x=X-(id+.3+.4*h1(id+4.))*gap-sway-(h1(id+2.)-.5)*.05*p.y;
    float seg=mix(.10,.21,z), e=(p.y+r)/seg, nd=min(fract(e),1.-fract(e))*seg; vec3 k=mix(mix(far,lo,.15),dk,z*z*.92+.04); k*=.72+.55*smoothstep(w,-w,x)*(1.-.5*z)+.12; k=mix(k,k*1.6+.03,smoothstep(.0035,.0010,abs(nd-.004)));
    c=mix(c,k,smoothstep(px,-px,abs(x)-w));
    for(int j=0;j<3;j++){ float g=float(j), yy=.46-.30*h1(id*3.+g+f)-.12*g, s=h1(id+g*5.)>.5?1.:-1.; vec2 q=vec2((x)*s-w,p.y-yy); float a=-.45-.30*h1(id+g); q=vec2(q.x*cos(a)-q.y*sin(a),q.x*sin(a)+q.y*cos(a))*vec2(1.,1.); q.y+=.02*sin(iTime*.9+id+g)*q.x*8.*z; float l=mix(.05,.115,z); float d=abs(q.y)-l*.115*sin(clamp(q.x/l,0.,1.)*3.1416); d=max(d,max(-q.x,q.x-l)); c=mix(c,k*1.1,smoothstep(px,-px,d)); } }
  c=mix(c,lo,uSis*.34*fb(vec2(p.x*1.3+iTime*.02,p.y*3.))*smoothstep(.25,-.42,p.y));
  // savrulan yapraklar
  for(int i=0;i<9;i++){ float f=float(i), T=iTime*(.045+.03*h1(f))+h1(f*2.3); float W=A+.3; vec2 q=p-vec2(mod(h1(f*7.)*W-iTime*.05-t*.5+.08*sin(T*19.),W)-W*.5,.6-1.2*fract(T)); float a=T*21.+f; q=vec2(q.x*cos(a)-q.y*sin(a),q.x*sin(a)+q.y*cos(a)); float d=length(q/vec2(.013,.0036))-1.; c=mix(c,m==2?vec3(.22,.42,.32):mix(vec3(.55,.70,.26),vec3(.90,.74,.30),h1(f+3.)),smoothstep(.3,-.1,d)*.9); }
  // yosunlu ön zemin
  float X=p.x+t, g=-.405; if(p.y<g+.03){ float bl=.016*pow(n(vec2(X*62.,1.)),1.6); vec3 k=mix(vec3(.36,.56,.24),vec3(.20,.36,.17),smoothstep(0.,-.03,p.y-g)); k=mix(k,vec3(.24,.17,.13),smoothstep(-.020,-.034,p.y-g+.006*sin(X*40.))); k*=.86+.22*n(vec2(X,p.y)*vec2(70.,90.)); vec2 st=vec2(X*9.,(p.y-g)*13.); vec2 ci=floor(st); float r=h(ci); float e=length((fract(st)-.5)/vec2(.32,.20)*(1.+r))-1.; if(p.y<g-.034) k=mix(k,vec3(.38,.33,.28)*(.8+.4*r),smoothstep(.1,-.1,e)*step(.55,r)); if(m==1) k*=vec3(1.05,.80,.74); if(m==2) k*=vec3(.26,.40,.48); c=mix(c,k,smoothstep(px,-px,p.y-g-bl*step(-.001,p.y-g)-px)); }
  vec2 u=fc/iResolution.xy-.5; o=vec4(c*(1.-.34*dot(u,u)),1.);
}
