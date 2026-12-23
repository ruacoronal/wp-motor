// @name Vitray
// @desc Güneşin arkadan vurduğu dönen bir gül pencere. Camlar müzikle parlar, sessizlikte bulutların gölgesi geçer.
// @order 25
// @tag soyut muzik
uniform float uKol; // @slider "Dilim" 6 20 12
uniform float uDon; // @slider "Dönüş" 0 2 1
uniform float uParlak; // @slider "Işık" 0.4 2 1
uniform float uPalet; // @select "Renkler" "Katedral|Gün batımı|Deniz" 0
float h1(float n){ return fract(sin(n*91.345)*47453.5453); }
float h(vec2 p){ vec3 q=fract(vec3(p.xyx)*.1031); q+=dot(q,q.yzx+33.33); return fract((q.x+q.y)*q.z); }
float n(vec2 p){ vec2 i=floor(p),f=fract(p); f=f*f*(3.-2.*f); return mix(mix(h(i),h(i+vec2(1,0)),f.x),mix(h(i+vec2(0,1)),h(i+vec2(1,1)),f.x),f.y); }
float fbm(vec2 p){ float s=0.,a=.5; for(int i=0;i<4;i++){ s+=a*n(p); p=mat2(1.6,1.2,-1.2,1.6)*p+3.7; a*=.5; } return s; }
vec3 pal(float a){ int m=int(uPalet+.5); if(m==1) return a<.25?vec3(1.,.30,.10):a<.5?vec3(1.,.62,.12):a<.72?vec3(.86,.12,.34):a<.88?vec3(.42,.10,.46):vec3(1.,.84,.46); if(m==2) return a<.25?vec3(.02,.30,.62):a<.5?vec3(.05,.62,.66):a<.72?vec3(.10,.72,.46):a<.88?vec3(.12,.16,.62):vec3(.78,.92,.72); return a<.25?vec3(.04,.14,.78):a<.45?vec3(.84,.06,.12):a<.62?vec3(1.,.66,.08):a<.78?vec3(.05,.52,.24):a<.90?vec3(.42,.08,.62):vec3(.55,.80,1.); }
void mainImage(out vec4 o,in vec2 fc){
  vec2 p=(fc-.5*iResolution.xy)/iResolution.y; p*=1.09; p+=(iCursor.xy-.5)*.02*iCursor.w; float t=iTime, r=length(p), a=atan(p.y,p.x), N=floor(uKol+.5), TAU=6.28319, px=1.3/iResolution.y;
  float R=.475, id=0., d=9.; // d: camın kenarına uzaklık (içeride artı)
  float rows[7]=float[7](0.,.070,.150,.225,.300,.385,.475); int k=6; for(int i=0;i<6;i++) if(r<rows[i+1]){ k=i; break; } float spin=t*.020*uDon*(k%2==0?1.:-1.)*(k<6?1.:0.);
  float bandId=float(k), lead=.0032; vec3 c; float lit=0.;
  if(k<6){ float n0=k==0?1.:k==1?N*.5:k==3?N*2.:k==5?N*2.:N; n0=max(1.,floor(n0+.5)); float w=TAU/n0, an=a+spin+(k==2||k==4?w*.5:0.), s=floor(an/w), la=(fract(an/w)-.5)*w; s=mod(s,n0); float x=la*r; d=min(r-rows[k],rows[k+1]-r); if(k==0) d=rows[1]-r; else d=min(d,(w*.5-abs(la))*r); id=s+bandId*37.;
    float mid=(rows[k]+rows[k+1])*.5, hw=(rows[k+1]-rows[k])*.5; vec2 q=vec2(x,r-mid);
    // her halkanın içinde ayrı bir motif
    float m=k==1?length(q*vec2(1.,.80))-hw*.62:k==2?max(length(q-vec2(hw*.95,-hw*.2))-hw*1.65,length(q+vec2(hw*.95,hw*.2))-hw*1.65):k==3?abs(q.x)+abs(q.y)-hw*.74:k==4?length(abs(q)-vec2(hw*.34))-hw*.36:k==5?max(abs(q.x)*1.35+q.y*.62-hw*.62,-q.y-hw*.72):r-.040;
    if(k==0){ float g=cos(floor(.5+a*8./TAU)*TAU/8.-a)*r; m=g-.040; } if(m<0.){ d=min(d,-m); id+=211.; } else d=min(d,m); }
  else { // pencerenin dışındaki duvar: taş ve sızan ışık
    float w=fbm(p*9.)*.5+fbm(p*31.)*.25; vec2 b=p*vec2(6.5,13.); b.x+=mod(floor(b.y),2.)*.5; vec2 f=abs(fract(b)-.5); float mort=smoothstep(.5,.455,f.x)*smoothstep(.5,.43,f.y); vec3 st=vec3(.050,.045,.052)*(.55+.9*w)*(.55+.45*mort)*(.85+.3*h(floor(b)));
    float l=r-R; float dl=max(dot(normalize(p),vec2(.35,-.94)),0.); vec3 gl=pal(fract(h1(floor((a+t*.01)*N/TAU*2.)+5.)))*.5+vec3(.45,.36,.25)*.5; c=st*(1.+4.*exp(-l*13.))+st*gl*(4.5+5.*iBass)*exp(-l*7.)*(.35+.9*dl); float rim=smoothstep(.036,.030,l); vec3 rs=vec3(.105,.095,.100)*(.7+.5*w)*(.55+.75*smoothstep(.036,.0,l)*smoothstep(-.6,.8,dot(normalize(p),vec2(-.4,.9)))+.35*sin(l*190.)); rs*=.8+.2*smoothstep(.0,.05,abs(fract(a*N/TAU*2.)-.5)-.02); c=mix(c,rs,rim); lead=0.; }
  if(k<6){ float band=clamp(bandId/6.+.08*h1(id+3.),0.,1.), sp=spectrum(clamp(band*.9,0.,1.)); bool in_=id>=211.; float s=in_?id-211.-bandId*37.:id-bandId*37., alt=mod(s,2.);
    // Renk rastgele değil: halkaya ve dilimin sırasına bağlı, pencere bu yüzden simetrik durur.
    float ci=k==0?(in_?.50:.10):k==1?(in_?.55:alt<.5?.10:.30):k==2?(in_?.30:alt<.5?.10:.82):k==3?(in_?.95:alt<.5?.30:.10):k==4?(in_?.55:alt<.5?.10:.68):(in_?(alt<.5?.55:.95):alt<.5?.30:.10); vec3 g=pal(ci)*(.80+.35*h1(id*1.7)); g=mix(g,vec3(dot(g,vec3(.33))),.10);
    
    float tex=fbm(p*vec2(26.,30.)+h1(id)*40.), bub=smoothstep(.80,.95,n(p*150.+id)); float cloud=fbm(p*1.7+vec2(t*.05,-t*.018)); float sunny=exp(-dot(p-vec2(.10+.12*sin(t*.03),.20),p-vec2(.10+.12*sin(t*.03),.20))*3.2);
    float li=(.34+.62*smoothstep(.28,.70,cloud)+.70*sunny)*(1.-.35*iLevel)+sp*1.55*(.7+.6*h1(id+11.))+iBass*.28*(k<2?1.6:.5); li*=uParlak*(.70+.55*tex)*(1.-.18*bub); li=li/(1.+.28*li); li*=.72+.28*smoothstep(0.,.016,d); c=g*g*li*1.35+g*li*.30+vec3(1.,.92,.75)*pow(max(li-.95,0.),1.6)*.16*g;
    float bev=smoothstep(lead+px,lead-px*.4,d); vec3 le=vec3(.022,.021,.026)+vec3(.16,.15,.14)*smoothstep(lead*.55,0.,abs(d-lead*.35))*(.25+.35*sunny); c=mix(c,le,bev); }
  // camdan içeri dökülen ışık tozu
  float bm=0.; for(int i=0;i<3;i++){ float f=float(i); vec2 q=p*(30.+f*22.)+vec2(t*.10,-t*.16)*(1.+f*.4)+f*9.; vec2 e=floor(q); float s=h(e); bm+=step(.90,s)*smoothstep(.10,.0,length(fract(q)-.2-.6*vec2(h(e+3.),h(e+5.))))*(.4+.6*sin(t*(.5+s)+s*50.)); } c+=vec3(1.,.86,.62)*max(bm,0.)*.16*smoothstep(.95,.2,r);
  vec2 u=fc/iResolution.xy-.5; c*=1.-.85*dot(u,u); o=vec4(1.-exp(-c*1.55),1.);
}
