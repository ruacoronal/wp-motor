// @name Lav Lambası
// @desc Birleşip ayrılan ılık baloncuklar. İmleç onları ısıtıp yanına çeker.
// @order 19
// @tag soyut etkilesimli
uniform float uHiz; // @slider "Hız" 0 3 1
uniform float uBoy; // @slider "Baloncuk boyu" 0.5 1.6 1
uniform vec3 uR1; // @color "Alt" #ff5a3c
uniform vec3 uR2; // @color "Üst" #ffb04a
uniform vec3 uZemin; // @color "Zemin" #3a1050
float h1(float n){ return fract(sin(n*91.345)*47453.5453); }
float field(vec2 p,float A,float t,vec2 cp){ float s=0.; for(int i=0;i<13;i++){ float f=float(i), r=(.050+.075*h1(f+3.))*uBoy; float ph=t*(.050+.045*h1(f))+h1(f+7.)*6.283; vec2 b=vec2((h1(f+1.)-.5)*A*.92+.075*sin(t*.09+f*2.1),.50*sin(ph)+.05*sin(ph*2.3+f)); b=mix(b,cp,iCursor.w*.16*smoothstep(.45,.0,length(b-cp))); vec2 d=p-b; d.y*=1.-.22*cos(ph); s+=2.3*exp(-dot(d,d)/(r*r*1.75)); } s+=.030*exp(-(p.y+.5)*9.)*(1.+.45*sin(p.x*5.+t*.21)+.3*sin(p.x*9.-t*.17))*22.*.11+.020*exp((p.y-.5)*10.)*(1.+.5*sin(p.x*4.-t*.15))*22.*.11; return s; }
void mainImage(out vec4 o,in vec2 fc){
  vec2 p=(fc-.5*iResolution.xy)/iResolution.y; float A=iResolution.x/iResolution.y, t=iTime*uHiz; vec2 cp=(iCursor.xy-.5)*vec2(A,1.); float e=.004, s=field(p,A,t,cp); vec2 g=vec2(field(p+vec2(e,0.),A,t,cp)-s,field(p+vec2(0.,e),A,t,cp)-s)/e; 
  vec3 bg=mix(uZemin*1.15,uZemin*.42,smoothstep(-.5,.5,p.y)); bg+=uR1*.26*exp(-(p.y+.5)*3.2); vec3 k=mix(uR1,uR2,smoothstep(-.42,.46,p.y+.10*sin(p.x*3.+t*.1))); bg+=k*.30*smoothstep(.15,1.,s)*smoothstep(1.3,.8,s);
  float m=smoothstep(.94,1.06,s); float H=1.-exp(-(s-1.)*.85); vec3 N=normalize(vec3(-g*.050,.55+H*.9)); vec3 L=normalize(vec3(-.45,.72,.62)); float d=dot(N,L)*.5+.5; vec3 c=k*(.50+.62*d); c+=uR2*pow(1.-N.z,2.)*.42+vec3(1.,.90,.80)*pow(max(dot(N,normalize(L+vec3(0.,0.,1.))),0.),26.)*.30; c=mix(c,k*1.18,H*.30); c=mix(bg,c,m); vec2 u=fc/iResolution.xy-.5; o=vec4(c*(1.-.50*dot(u,u)),1.);
}
