struct NuLip {float x,y,shade,red,green,blue;};
float nuEase(float x){x=saturate(x);return x*x*(3-2*x);}
float nuBell(float x){return exp(-x*x);}
NuLip NuSlit(float x,float y,float ax,float ay,float bx,float by,float f,float size){
  NuLip o;o.x=o.y=o.red=o.green=o.blue=0;o.shade=1;
  if(size<=0||f<36||f>=99)return o;
  float vx=bx-ax,vy=by-ay;
  float ll=vx*vx+vy*vy;
  if(ll<.0001)return o;
  float t=((x-ax)*vx+(y-ay)*vy)/ll;
  float tx=vx/sqrt(ll),ty=vy/sqrt(ll);
  float r=202*((x-ax)*(-ty)+(y-ay)*tx);
  if(t<=0||t>=1||abs(r)>255)return o;
  float hit=nuBell((f-69)/3.4f);
  float arrival=36.0f+13.5f*(.61f*t+.39f*acos(1-2*t)/3.14159265f);
  float age=f-arrival;
  if(age<0)return o;
  float taper=pow(sin(t*3.1415926f),.76f),start=nuEase(age/2.5f);
  float shut=1-nuEase((f-74-13*t)/12);
  float pulse=nuBell((f-46-20*t)/3.8f);
  float spread=nuEase((age-1.5f-7*t)/13.f)*shut;
  float e=spread*taper;
  float w=size*e*(22+2.6f*sin(10*t+.6f)+1.2f*sin(32*t)+7*hit+4*pulse);
  float h=r-e*(1.1f*sin(14*t+f*.048f)+.72f*sin(31*t)+.29f*sin(94*t));
  float edge=abs(h)-w;

  float pull=(spread+.31f*start*(1-spread)*shut)*taper;
  float lens=pull*min(1.0f,size)*nuBell(r/124.f)*(1.37f+.42f*pulse+.58f*hit);
  float wave=nuBell((f-71)/4.f)*e*nuBell((abs(r)-w-14*(f-68))/31);
  float normal=r*lens+wave*9*tanh(r/21);
  float tangent=lens*(16*sin(t*5.5f+age*.1f)+.24f*r);
  o.x=(-ty*normal+tx*tangent)/202;
  o.y=(tx*normal+ty*tangent)/202;
  float young=nuBell(age/3.8f)*nuEase(age/.32f);
  float cut=nuBell(r/1.15f)*(young+.32f*nuEase(age/2)*(1-nuEase(w/3))*shut*nuEase(taper*9)),after=nuBell(r/6)*young;
  float rim=nuBell(edge/1.18f)*(.53f+.25f*sin(t*34+h*.12f+f*.05f)+pulse*.8f+hit*.53f);
  float inner=nuBell((edge+4)/4.f)*(.36f+.18f*sin(t*26-h*.2f));
  float veil=nuBell(edge/11)*(.16f+.16f*pulse+.1f*hit);
  float core=nuEase(.5f-edge/2)*nuEase(w/2);
  float b=h/(w+1);
  float strand=nuBell((b-.41f*sin(12*t+.024f*f))/.052f)*.26f+nuBell((b+.54f*sin(10*t))/.063f)*.12f;
  float fibers=0;
  if(core>0){
   for(int m=0;m<13;m++){
    float at=.09f+.064f*m+.019f*sin(53*m);
    float snap=nuEase((f-49-18*at-(m%3)*1.6f)/3);
    float threadDist=(t-at)*610-b*(4+6*cos(m*3.5f))-(1-b*b)*sin(19*at+f*.18f)*(4-3*spread);
    fibers+=nuBell(threadDist/.85f)*nuEase((abs(b)-1.18f*snap+.15f)*7)*(.41f+.56f*pulse);
   }
  }
  float bright=(rim+inner+veil)*nuEase(w/3);

  o.shade=(1-core)*(1-.23f*e*nuBell(h/55));
  o.red=(core*(8+strand*74+fibers*122)+bright*132+cut*255+after*96)/255;
  o.green=(core*(4+strand*7+fibers*40)+bright*34+cut*137+after*14)/255;
  o.blue=(core*(10+strand*9+fibers*20)+bright*23+cut*74+after*14)/255;
  return o;
}
