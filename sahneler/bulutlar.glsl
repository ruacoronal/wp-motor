// @name Bulutların Üstü
// @desc Uçak penceresinden bakar gibi hacimsel bulut denizi.
// @order 12
// @tag doga
uniform float uVakit; // @select "Işık" "Gün batımı|Öğle|Ay ışığı|Gerçek saat" 0
uniform float uYog; // @slider "Bulut yoğunluğu" 0 1 0.5
uniform float uHiz; // @slider "Hız" 0 3 1
void light(out vec3 S,out vec3 T,out vec3 H,out vec3 G,out float al){ int m=int(uVakit+.5); al=m==0?6.:m==1?40.:m==2?-30.:iSun.x; float d=smoothstep(4.,26.,al), k=smoothstep(-2.,-11.,al), u=(1.-d)*(1.-k); S=vec3(1.,.95,.86)*d*1.15+vec3(1.18,.60,.32)*u+vec3(.42,.52,.78)*k*.62; T=vec3(.16,.38,.74)*d+vec3(.20,.24,.50)*u+vec3(.010,.018,.050)*k; H=vec3(.70,.84,.95)*d+vec3(1.,.60,.42)*u+vec3(.07,.10,.19)*k; G=vec3(.50,.62,.78)*d+vec3(.36,.29,.46)*u+vec3(.030,.042,.090)*k; }
#pass A scale=0.5
float n3(vec3 x){ vec3 i=floor(x),f=fract(x); f=f*f*(3.-2.*f); vec2 u=i.xy+vec2(37.,17.)*i.z+f.xy+.5; return mix(textureLod(iNoise,u/256.,0.).r,textureLod(iNoise,(u+vec2(37.,17.))/256.,0.).r,f.z); }
float den(vec3 p,int N){ vec3 q=p+vec3(0.,0.,iTime*.22*uHiz); float s=0.,a=.5; q*=.52; for(int i=0;i<N;i++){ s+=a*n3(q); q=q*2.03+vec3(1.7,iTime*.012*uHiz,3.1); a*=.5; } float top=mix(-.55,.95,smoothstep(.25,.85,n3(vec3(q.x*0.+p.x*.17,3.,(p.z+iTime*.22*uHiz)*.17)))); return clamp((s-.62+uYog*.26)*2.3-(p.y-top)*.50*step(top,p.y)-.10*p.y+.9*smoothstep(-.35,-1.5,p.y),0.,1.)*smoothstep(1.58,.95,p.y); }
void mainImage(out vec4 o,in vec2 fc){
  vec2 p=(fc-.5*iResolution.xy)/iResolution.y; vec3 S,T,H,G; float al; light(S,T,H,G,al); vec2 cu=(iCursor.xy-.5)*iCursor.w*.10; vec3 rd=normalize(vec3(p.x+cu.x,p.y-.20+cu.y*.4,1.15)), ro=vec3(0.,2.15,0.); vec3 L=normalize(vec3(.42,al<0.?.34:.10+.45*smoothstep(4.,40.,al),1.));
  vec3 bg=mix(H,T,smoothstep(-.02,.52,rd.y)); float sd=max(dot(rd,L),0.); bg+=S*(pow(sd,900.)*2.4+pow(sd,24.)*.34+pow(sd,5.)*.13); if(al<-3.){ vec2 g=rd.xy/rd.z*70.; vec2 i=floor(g); float r=fract(sin(dot(i,vec2(12.98,78.23)))*43758.5); bg+=step(.96,r)*exp(-dot(fract(g)-.5,fract(g)-.5)*26.)*.6*smoothstep(0.,.2,rd.y); }
  float jit=fract(52.9829*fract(dot(fc,vec2(.06711,.00584)))+float(iFrame%64)*.618); float t=min(.55/max(-rd.y,.0001),46.), t2=min(3.8/max(-rd.y,.0001),80.); vec3 c=vec3(0.); float tr=1.;
  if(rd.y<0.){ for(int i=0;i<52;i++){ if(tr<.02||t>t2) break; float st=.10+t*.030; vec3 q=ro+rd*(t+jit*st); float d=den(q,5); if(d>.01){ float lt=den(q+L*.42,3); float dif=clamp((d-lt)*2.6+.16,0.,1.15); vec3 k=mix(G*(.40+.60*smoothstep(-1.2,1.1,q.y)),S*1.12,dif)+S*pow(sd,8.)*.35*(1.-d); k=mix(k,H+S*pow(sd,8.)*.25,1.-exp(-t*.034)); float a=(1.-exp(-d*st*4.6)); c+=tr*a*k; tr*=1.-a; } t+=st; } }
  c+=tr*bg; c=mix(c,H+S*(pow(sd,8.)*.30+pow(sd,24.)*.30),smoothstep(-.075,.0,rd.y)*smoothstep(.10,.0,rd.y)); vec3 pr=textureLod(iChannel0,fc/iResolution.xy,0.).rgb; o=vec4(iFrame<3?c:mix(pr,c,.16),1.);
}
#pass image
void mainImage(out vec4 o,in vec2 fc){ vec2 u=fc/iResolution.xy; vec3 c=texture(iChannel0,u).rgb; c=c*(1.+c*.10)/(1.+c*.30)*1.16; vec2 q=u-.5; o=vec4(c*(1.-.35*dot(q,q)),1.); }
