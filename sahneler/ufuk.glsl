// @name Sade Ufuk
// @desc En az güç harcayan sahne: bulunduğun yerdeki güneşi ve ayı izleyen, saniyede 12 kez çizilen sakin bir gökyüzü.
// @order 26
// @tag doga
// @kare 12
uniform float uVakit; // @select "Vakit" "Bulunduğun saat|Şafak|Gündüz|Akşam|Gece" 0
uniform float uDeniz; // @toggle "Deniz" 1
float h(vec2 p){ vec3 q=fract(vec3(p.xyx)*.1031); q+=dot(q,q.yzx+33.33); return fract((q.x+q.y)*q.z); }
float n(vec2 p){ vec2 i=floor(p),f=fract(p); f=f*f*(3.-2.*f); return mix(mix(h(i),h(i+vec2(1,0)),f.x),mix(h(i+vec2(0,1)),h(i+vec2(1,1)),f.x),f.y); }
// Güneşin yüksekliğine göre göğün rengi; v ufuktan tepeye 0..1.
vec3 sky(float v,float al){
  vec3 n0=vec3(.120,.150,.270), n1=vec3(.022,.032,.085), w0=vec3(.98,.50,.27), w1=vec3(.20,.20,.42), d0=vec3(.74,.86,.94), d1=vec3(.16,.42,.76); float a=smoothstep(-14.,-2.,al), b=smoothstep(-1.,16.,al);
  vec3 lo=mix(mix(n0,w0,a),d0,b), hi=mix(mix(n1,w1,a),d1,b); vec3 c=mix(lo,hi,pow(v,.62)); return mix(c,vec3(.80,.36,.42),.55*a*(1.-b)*exp(-pow((v-.26)*4.2,2.))); }
void mainImage(out vec4 o,in vec2 fc){
  vec2 p=(fc-.5*iResolution.xy)/iResolution.y; float A=iResolution.x/iResolution.y; int m=int(uVakit+.5); float al=m==0?iSun.x:m==1?1.5:m==2?42.:m==3?.5:-30., ha=m==0?iSun.y:m==1?-.5:m==2?.05:.5; if(m==4) ha=.9;
  float hz=-.17, y=p.y-hz; bool sea=uDeniz>.5&&y<0.; float ry=sea?-y*(1.+.5*-y):abs(y); vec3 c=sky(clamp(ry/.67,0.,1.),al);
  vec2 sp=vec2(clamp(ha*1.5,-.80,.80)*A*.5,hz+clamp(al*.0088,-.12,.48)); float d=length(p-sp), day=smoothstep(-6.,2.,al), low=1.-smoothstep(0.,24.,al); vec3 sc=mix(vec3(1.,.97,.88),vec3(1.,.60,.30),low);
  if(!sea){ c+=sc*day*(exp(-d*mix(9.,4.5,low))*.42*step(-.5,y)); c=mix(c,sc*1.15,smoothstep(.0365,.0345,d)*day*step(0.,y)); float ng=1.-smoothstep(-9.,-3.,al);
    if(ng>0.){ vec2 g=p*54., i=floor(g); float r=h(i); vec2 e=fract(g)-.3-.4*vec2(h(i+3.),h(i+7.)); c+=ng*step(.955,r)*exp(-dot(e,e)*60.)*.75*smoothstep(.04,.30,y)*(.7+.3*sin(iTime*(.4+r)+r*60.)); vec2 mp=vec2(.34*A*.5*2.*(-.5),.24); float md=length(p-mp), ph=iSun.z*6.28319; vec2 q=(p-mp)/.036; float lit=smoothstep(-.05,.05,q.x*sign(sin(ph))+cos(ph)*sqrt(max(0.,1.-q.y*q.y))); c+=ng*vec3(.86,.89,.98)*(smoothstep(.0365,.0345,md)*(.05+.85*lit)+.10*exp(-md*11.)*(.5-.5*cos(ph))); }
    // tek katman uzak tepe
    float hl=.020+.016*sin(p.x*3.1+1.)+.010*sin(p.x*7.3)+.004*sin(p.x*17.); if(uDeniz>.5) hl*=smoothstep(.15,.75,abs(p.x+.1)); c=mix(c,mix(sky(.05,al)*.62,sky(.9,al)*.55,.35),smoothstep(.0012,-.0012,y-hl)); }
  else { float dp=-y; c*=mix(.86,.50,smoothstep(0.,.34,dp)); float z=.10/(dp+.012); vec2 q=vec2(p.x*z*2.6,z*13.); float w=n(q+vec2(iTime*.10,-iTime*.35))*.62+n(q*vec2(2.3,1.9)+vec2(-iTime*.22,-iTime*.5)+7.)*.38; w=(w-.5)*2.*min(1.,dp*26.); vec3 lc=day>.01?sc*day*(.35+.65*low):vec3(.55,.62,.80); float lx=day>.01?sp.x:-.34*A*.5; float path=exp(-abs(p.x-lx)*(9.-14.*min(dp,.35))); c+=lc*path*(.10+smoothstep(-.02,.42,w))*(day>.01?.62:.30*(.5-.5*cos(iSun.z*6.28319)))*exp(-dp*2.2); c*=1.+.16*w; }
  if(uDeniz<.5&&y<0.) c=mix(sky(.05,al)*.62,sky(.9,al)*.55,.35)*mix(1.,.45,smoothstep(0.,-.33,y));
  o=vec4(c*(1.-.28*dot(p*.7,p*.7)),1.);
}
