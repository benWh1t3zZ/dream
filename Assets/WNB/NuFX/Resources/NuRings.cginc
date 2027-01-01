struct NuRing {float offset;float glow;float core;float inner;};
NuRing NuWave(float x,float y,float tick){
 NuRing o;o.offset=0;o.glow=0;o.core=0;o.inner=0;
 float r=sqrt(x*x+y*y)*256;
 if(tick<45||tick>=115||r<1)return o;
 float angle=atan2(-y,x);
 for(int wave=0;wave<3;wave++){
    float u=saturate((tick-45-wave*11)/48.0);
    float a=sin(u*3.14159);
    float radius=32+818*u;
    if(a<.02||abs(r-radius)>75)continue;
    float d=r-radius-a*(16*sin(9*angle+wave)+9*sin(19*angle)+4*sin(51*angle+2));
    float v=saturate(1-abs(d)/43)*a;
    o.offset=-v*56/256.0;
    if(abs(d)<3.25)o.core=saturate(1.42*v);
    else if(d<0&&d>-12)o.inner=v;
    else o.glow=.72*v*v;
 }
 return o;
}
