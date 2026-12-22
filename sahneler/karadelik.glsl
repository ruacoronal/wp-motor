// @name Kara Delik
// @desc Işığın bükülmesi gerçekten hesaplanıyor: her piksel için foton yolu izlenir. İmleç kamerayı hafifçe çevirir.
// @order 2
// @tag uzay etkilesimli
// @oyun goktasi
uniform float uEgim; // @slider "Bakış açısı" 0.02 0.9 0.16
uniform float uUzak; // @slider "Uzaklık" 9 26 15
uniform float uDonus; // @slider "Dönüş hızı" 0 3 1
uniform float uParlak; // @slider "Parlaklık" 0.3 2 1
uniform vec3 uSicak; // @color "Disk rengi" #ff8a3c
float h(vec2 p){ vec3 q=fract(vec3(p.xyx)*.1031); q+=dot(q,q.yzx+33.33); return fract((q.x+q.y)*q.z); }
float pn(vec2 p,float per){ vec2 i=floor(p),f=fract(p); f=f*f*(3.-2.*f); float a=mod(i.x,per),b=mod(i.x+1.,per); return mix(mix(h(vec2(a,i.y)),h(vec2(b,i.y)),f.x),mix(h(vec2(a,i.y+1.)),h(vec2(b,i.y+1.)),f.x),f.y); }
float streak(float r,float a){ float u=a/6.28318+.5; return pn(vec2(u*9.,r*2.6),9.)*.45+pn(vec2(u*22.,r*7.),22.)*.33+pn(vec2(u*54.,r*19.),54.)*.22; }
vec3 stars(vec3 d){ vec3 c=vec3(0.); vec2 u=vec2(atan(d.z,d.x)/6.28318+.5,asin(clamp(d.y,-1.,1.))/3.14159+.5);
  for(int k=0;k<2;k++){ float n=k==0?90.:210.; vec2 g=u*vec2(n*2.,n); vec2 i=floor(g); float r=h(i+float(k)*17.); vec2 o=.2+.6*vec2(h(i+5.),h(i+11.)); vec2 e=(fract(g)-o)*vec2(max(.15,cos((u.y-.5)*3.14159)),1.); float s=exp(-dot(e,e)*(k==0?160.:70.))*step(.93,r); c+=s*mix(vec3(.65,.78,1.),vec3(1.,.82,.62),h(i+2.))*(k==0?1.3:.5); }
  float b=exp(-pow((d.y+.35*d.x)*2.6,2.)); float f=pn(vec2(u.x*14.,u.y*7.),14.)*.6+pn(vec2(u.x*40.,u.y*20.),40.)*.4; c+=b*f*f*vec3(.075,.060,.105); return c; }
void mainImage(out vec4 o,in vec2 fc){
  vec2 p=(fc-.5*iResolution.xy)/iResolution.y; float t=iTime*uDonus;
  float az=iTime*.012+(iCursor.x-.5)*.25*iCursor.w, el=uEgim+(iCursor.y-.5)*.10*iCursor.w+.02*sin(iTime*.09);
  vec3 ro=uUzak*vec3(cos(az)*cos(el),sin(el),sin(az)*cos(el)), f=normalize(-ro), r=normalize(cross(f,vec3(.10,1.,0.))), u=cross(r,f);
  vec3 v=normalize(f*1.35+(p.x-.0)*r+(p.y+.0)*u), x=ro; vec3 L=cross(x,v); float h2=dot(L,L), tr=1.; vec3 col=vec3(0.); bool fell=false; float glow=0.;
  for(int i=0;i<170;i++){
    float R=length(x); if(R<1.){ fell=true; break; } if(R>uUzak*1.4&&dot(x,v)>0.) break;
    float dt=clamp((R-.85)*.16,.035,.9); vec3 a=-1.5*h2*x/pow(R,5.); vec3 v2=v+a*dt*.5; vec3 nx=x+v2*dt; v=v2+(-1.5*h2*nx/pow(length(nx),5.))*dt*.5;
    glow+=dt*exp(-abs(R-1.5)*5.);
    if(x.y*nx.y<0.&&tr>.02){
      vec3 q=mix(x,nx,x.y/(x.y-nx.y)); float rr=length(q.xz);
      if(rr>2.5&&rr<10.5){ float an=atan(q.z,q.x), w=2.6/pow(rr,1.5);
        // sarmalın sonsuza dek sıkışmaması için iki fazlı akış
        float T=t*.045, p1=fract(T), p2=fract(T+.5); float s1=streak(rr,an+w*p1/.045), s2=streak(rr+3.7,an+w*p2/.045); float s=mix(s1,s2,abs(p1*2.-1.));
        float inn=smoothstep(2.5,3.2,rr), out_=smoothstep(10.5,4.2,rr); float dens=inn*out_*smoothstep(.22,.78,s+.20*out_);
        vec3 vel=normalize(vec3(-q.z,0.,q.x)); float beta=.62/sqrt(rr*.5); float dop=1./(1.+beta*dot(vel,normalize(v))); dop=pow(dop,2.6);
        float temp=pow(3./rr,1.1)*sqrt(dop); vec3 hot=mix(uSicak*vec3(.75,.42,.30),uSicak,smoothstep(.15,.6,temp)); hot=mix(hot,vec3(1.,.90,.76),smoothstep(.55,1.5,temp));
        vec3 em=hot*dens*dop*pow(3.1/rr,1.7)*2.15*uParlak; col+=tr*em; tr*=1.-clamp(dens*.86,0.,1.); } }
    x=nx;
  }
  vec3 nv=normalize(v); float fw=length(fwidth(nv)); if(!fell) col+=tr*stars(nv)*pow(clamp(.0034*900./iResolution.y/fw,0.,1.),2.); col+=uSicak*glow*.010*uParlak*(fell?.2:1.);
  col=1.-exp(-col*1.15); col=pow(col,vec3(.92)); o=vec4(col*(1.-.25*dot(p,p)),1.);
}
