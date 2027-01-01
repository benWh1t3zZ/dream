struct NuOffset {float x;float y;float shade;};
NuOffset NuField(float x,float y,float f,float drift,float trail,float slant,float collapse,float pressure,float gap){
    float edge=saturate((4.7-abs(x))*1.9)*saturate((2.5-abs(y))*1.8);
    float m=drift*exp(-4.5*x*x-.86*y*y);
    float u=m*(.32*x+.045*sin(y*5+f*.062));
    float v=m*(.16*x+.051*sin(y*3.1-f*.053));
    float dark=.13*m;
    if(abs(trail)>.001){
        float h=y-.06*sin(2*x);
        float q=abs(trail)*exp(-3.4*h*h-.19*(x+sign(trail)*1.58)*(x+sign(trail)*1.58));
        u+=.28*sign(trail)*q;v+=.68*h*q;dark+=.19*q;
    }
    if(slant>.001){
        float z=.785*y-.62*x+1.045;
        float a=.785*x+.62*y-1.4;
        float q=slant*exp(-3.15*z*z-.33*a*a);
        u+=q*(-.79*z+.105*a);v+=q*(.97*z+.07*a);dark+=.26*q;
    }
    if(collapse>.001){
        float q=collapse*exp(-.72*(x*x+y*y));
        u+=q*(1.02*x+.32*y);v+=q*(1.02*y-.32*x);
        dark+=.53*q;
    }
    if(pressure>.001){
        float d=x-1.08;
        float q=pressure*exp(-1.1*d*d-.65*y*y);
        u+=q*.31*d;v-=q*.11*y;dark+=.23*q;
    }
    NuOffset o;o.x=u*edge;o.y=v*edge;o.shade=1-saturate(dark)*edge;return o;
}
