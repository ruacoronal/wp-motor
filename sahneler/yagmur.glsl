// @name Camda Yağmur
// @desc Buğulu camın ardında gece şehri. Arkaya kendi fotoğrafını da koyabilirsin.
// @order 4
// @tag sehir
// @uses photo
uniform float uArka; // @select "Arka plan" "Gece şehri|Fotoğrafım" 0
uniform float uYag; // @slider "Yağmur" 0 1 0.6
uniform float uBugu; // @slider "Buğu" 0 1 0.65
uniform float uSimsek; // @toggle "Şimşek" 1
float h1(float n){ return fract(sin(n*91.345)*47453.5453); }
vec3 h3(vec2 p){ vec3 q=fract(vec3(p.xyx)*vec3(.1031,.1030,.0973)); q+=dot(q,q.yxz+33.33); return fract((q.xxy+q.yzz)*q.zyx); }
vec3 city(vec2 p,float b){ // b: odak dışılık
  vec3 c=mix(vec3(.055,.040,.060),vec3(.012,.018,.040),smoothstep(-.45,.45,p.y)); c+=vec3(.10,.045,.02)*exp(-abs(p.y+.10)*6.);
  for(int L=0;L<4;L++){ float fl=float(L), s=3.2+fl*1.9; vec2 u=p*s+vec2(fl*7.3+iTime*(L==0?.05:.012)*(fl-1.),fl*3.1); vec2 i=floor(u);
    for(int y=-1;y<=1;y++) for(int x=-1;x<=1;x++){ vec2 g=i+vec2(x,y); vec3 r=h3(g+fl*31.); vec2 ce=g+.2+.6*r.xy; float yy=(ce.y-fl*3.1)/s; float on=step(.44,r.z)*smoothstep(.30,.02,yy)*smoothstep(-.52,-.25,yy);
      if(on<.01) continue; float R=mix(.035,.42,b)*(.55+.6*r.x), d=length(u-ce); float e=mix(.02,.075,b); float a=smoothstep(R,R-e-.01,d); float rim=.72+.42*smoothstep(R*.55,R*.95,d);
      vec3 k=r.y<.42?vec3(1.,.56,.20):r.y<.60?vec3(1.,.16,.12):r.y<.76?vec3(.22,.78,1.):r.y<.86?vec3(.25,1.,.55):vec3(1.,.90,.74); k*=.75+.25*sin(iTime*(.4+r.x)+r.y*40.); c+=k*a*rim*on*mix(2.1,.36,sqrt(b)); } }
  return c; }
vec3 photo(vec2 p,float b){ float A=iResolution.x/iResolution.y; vec2 u=p/vec2(A,1.); float k=A/max(iPhotoAspect,.01); u*=k>1.?vec2(1.,1./k):vec2(k,1.); u=u*.94+.5; vec3 c=vec3(0.); float l=b*5.2; float r=.010*b; for(int i=0;i<8;i++){ float a=float(i)*2.399; c+=textureLod(iPhoto,u+vec2(cos(a),sin(a))*r*sqrt(float(i)+.5)*.6,l).rgb; } c/=8.; return c*c*.95; }
vec3 bg(vec2 p,float b){ return uArka>.5&&iPhotoAspect>0.?photo(p,b):city(p,b); }
vec2 slide(vec2 p,float s,float t,float sd){ // x: kabarıklık, y: silinen iz
  vec2 g=p*s*vec2(1.,.30); float col=floor(g.x), hc=h1(col+sd); g.y+=t*(.035+.03*hc)+hc*13.; vec2 id=vec2(col,floor(g.y)), f=fract(g); vec3 r=h3(id+sd*7.); if(r.z>uYag*.95+.03) return vec2(0.);
  float ph=fract(t*(.09+.10*r.x)+r.y); float fall=ph+.045*sin(ph*31.+r.x*6.)*(1.-ph); float py=mix(.93,.07,smoothstep(0.,1.,fall)); float wob=.10*sin(f.y*9.+r.x*20.)*sin(f.y*4.+r.y*9.), wd=.10*sin(py*9.+r.x*20.)*sin(py*4.+r.y*9.); float cx=.5+(r.x-.5)*.45;
  float life=smoothstep(0.,.08,ph)*smoothstep(1.,.93,ph); vec2 e=vec2(f.x-cx-wd,(f.y-py)/.30); e.y*=e.y>0.?.72:1.; float R=.105+.075*r.y; float m=smoothstep(R,0.,length(e))*life;
  float up=smoothstep(py,py+.03,f.y), wx=abs(f.x-cx-wob), tl=up*smoothstep(1.,.35,(f.y-py)/(.98-py+.02)); float trail=smoothstep(R*.80,R*.45,wx)*tl*life;
  float n=f.y*17.; vec2 de=vec2((f.x-cx-wob*1.0)*1.,(fract(n)-.5)/17./.30); float dr=smoothstep(.040*(.5+h1(floor(n)+id.x*7.)),0.,length(de))*tl*life; return vec2(max(m,dr*.75),trail); }
float still(vec2 p,float t){ vec2 g=p*34.; vec2 i=floor(g); vec3 r=h3(i); vec2 c=.25+.5*r.xy; float ph=fract(t*.045*(.5+r.x)+r.z); float a=smoothstep(0.,.03,ph)*smoothstep(1.,.25,ph); return smoothstep(.34*(.35+r.y*.65),0.,length(fract(g)-c))*a*step(r.z,.25+uYag*.6)*.62; }
vec2 drops(vec2 p,float t){ vec2 a=slide(p,7.,t,1.), b=slide(p*1.0+3.3,12.,t*1.15,5.), c=slide(p+1.7,19.,t*1.3,9.); float s=still(p,t); float w=max(max(a.y,b.y),c.y*.7); return vec2(max(max(a.x,b.x*.8),max(c.x*.55,s*(1.-w))),w); }
void mainImage(out vec4 o,in vec2 fc){
  vec2 p=(fc-.5*iResolution.xy)/iResolution.y; float t=iTime; float e=1.6/iResolution.y; vec2 d=drops(p,t); vec2 n=vec2(drops(p+vec2(e,0.),t).x-d.x,drops(p+vec2(0.,e),t).x-d.x)/e; float nl=length(n); n*=1./(1.+nl*.045);
  // imleçle camı sil
  vec2 cp=(iCursor.xy-.5)*vec2(iResolution.x/iResolution.y,1.); float wipe=iCursor.w*smoothstep(.16,.03,length(p-cp));
  float clear=clamp(max(smoothstep(.02,.16,d.x),d.y*.80),0.,1.); clear=max(clear,wipe*.75); float blur=mix(mix(.25,1.,uBugu),.17,clear); vec2 q=p+(iCursor.xy-.5)*.02*iCursor.w-n*.0135; if(d.x>.02) q.y=mix(q.y,clamp(q.y,-.36,.12),.75);
  vec3 c=bg(q,blur); float fog=(1.-clear)*uBugu; c=mix(c,vec3(.115,.125,.165)*.62+c*.60,fog*.62);
  float l=dot(normalize(vec3(-n*.13,1.)),normalize(vec3(-.45,.75,.65))); c*=1.+smoothstep(.02,.2,d.x)*.9; c+=smoothstep(.02,.2,d.x)*(pow(max(l,0.),18.)*.55+vec3(.030,.034,.050)*(1.-n.y*.03)); c*=1.-smoothstep(.0,.10,d.x)*smoothstep(.40,.12,d.x)*.22;
  float ft=floor(t/11.), fr=h1(ft), fp=fract(t/11.)*11.-fr*7.; float fl=fp>0.?exp(-fp*7.)+.7*exp(-abs(fp-.22)*22.):0.; c+=uSimsek*step(.45,fr)*fl*vec3(.30,.36,.52)*(.35+.4*smoothstep(-.4,.5,p.y)+clear*.4);
  c=1.-exp(-c*1.35); o=vec4(c*(1.-.45*dot(p*.75,p*.75)),1.);
}
