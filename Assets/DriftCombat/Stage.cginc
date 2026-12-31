// Shared pixel kernel. pos is top-left normalized, camera points along +X in UE.
float t=frac(clockSec/12.0)*12.0, a=t*0.523598776;
float pan=_Motion.y;
float2 uv=pos;
float beat=pow(saturate(.5+.5*cos(a-1.86)),6.);
float pull=pow(saturate(.5+.5*cos(a-4.58)),9.);
float2 d=pos-float2(.51+.084*sin(a-.76),.39+.053*sin(2*a));
float r=dot(d*d,float2(2.6,1));
float b=(.115+.155*beat+.06*sin(2*a-.3))*r;
float spin=(.30*beat-.27*pull+.065*sin(2*a))*exp(-3*r);
float wave=pos.y*14+pos.x*5-3*a+1.6*sin(pos.x*6+a);
float w=pos.y-.38-.18*sin(a+pos.x*3);
float ripple=exp(-42*w*w);
float2 shift=-d*b+float2(-.60*d.y,1.75*d.x)*spin;
shift+=float2((.007+.024*pull)*sin(wave)*ripple,.016*sin(8*pos.x+2*a+pos.y*3)+.026*beat*sin(wave+pos.x*4)*ripple);
uv+=Warp*(1-smoothstep(.558,.758,pos.y))*shift;
float2 p=uv*float2(1440,810)+float2(116+pan*Depth,94);
if(idx==1)p-=float2(5*sin(2*a),3*sin(a));
if(idx==2)p+=float2(5*sin(a),7*sin(2*a));
if(idx==3)p+=float2(-3*sin(2*a),4*sin(a));
if(idx==4)p.y-=2*sin(2*a);
// Ground is sampled from the actual world plane, independent of lens and travel.
if(idx>=5){
 float2 worldPx=(pos-float2(.5,_Stage.w))*_Stage.xy;
 p.y=742.+worldPx.y;
 if(p.y<742. || p.y>=941.)return float4(0,0,0,0);
 float across=836.+worldPx.x+_Stage.z;
 p.x=16.+1460.*(1.-abs(2.*frac((across-16.)/2920.)-1.));
 if(idx==6)p.x=clamp(836.+worldPx.x+.65*pan,15.,1656.);
}
if(idx==6 && p.y>754){
 float y=floor((p.y-755)/3)*3+755;
 p.x-=(1+6*(y-754)/151)*(sin(y*.43+2.3*sin(y*.12)+3*a)+.7*cos(y*.19-2*a));
}
float2 sampleP=p;
if(idx==2 || idx==3){
 float2 hub=idx==2?float2(902,365):float2(1315,434);
 float2 rad=p-hub;
 float theta=idx==2?2*a+.42*sin(3*a)-4*smoothstep(7.3,9.2,t)*(1-smoothstep(9.9,11.8,t)):5*a-1.7*sin(2*a)+.78*cos(4*a);
 float mask=1-smoothstep(.8,1.,length(rad)/(idx==2?26.:43.));
 float cs=cos(theta),sn=sin(theta);
 sampleP=hub+lerp(rad,float2(cs*rad.x+sn*rad.y,-sn*rad.x+cs*rad.y),mask*Activity);
}
float4 col=READ(saturate(sampleP/float2(1672,941)));
float3 light=0;
float bulb=(.47+.35*sin(2*a-.7)+.09+.09*sin(5*a+.3))*(1-.88*smoothstep(1.35,1.46,t)*(1-smoothstep(1.8,1.91,t)))*(1-.96*smoothstep(7.,7.14,t)*(1-smoothstep(8.11,8.25,t)));
float tv=(smoothstep(.95,1.2,t)*(1-smoothstep(4.65,4.9,t))+smoothstep(7.42,7.66,t)*(1-smoothstep(8.24,8.48,t))+smoothstep(9.25,9.6,t)*(1-smoothstep(10.55,10.9,t)))*(.76+.14*sin(6*a)+.10*cos(11*a));
if(idx==3){
 float2 q=p-float2(1114,550);
 float2 glass=float2(dot(q,float2(.923,-.34)),dot(q,float2(.436,.892)))/.971;
 float2 edge=abs(glass)-float2(66,63);
 float inside=1-smoothstep(9,12,length(max(edge,0)));
 float row=floor(glass.y*.5);
 float snow=frac(sin(dot(float2(row,floor(t*14)),float2(12.9898,78.233)))*43758.54);
 float bar=abs(glass.y+98-fmod(t*76,208.));
 float cut=saturate(1-abs(t-4.9)*4)+saturate(1-abs(t-8.5)*5)+saturate(1-abs(t-10.93)*4);
 light+=float3(.27,.59,.91)*(tv*(.13*exp(-length(q)/95.)+inside*(.25+.22*snow+.46*exp(-bar*.11)))+inside*cut*exp(-abs(glass.y)*.5));
 light+=float3(1,.47,.14)*(.45+.37*sin(3*a+1.52))*exp(-distance(p,float2(1490,558))/24.);
 light+=float3(1,.71,.32)*(.59+.41*sin(2*a+.7))*(1-smoothstep(2.15,2.33,t)*(1-smoothstep(2.94,3.12,t)))*exp(-distance(p,float2(1576,242))/31.);
}
if(idx==4){
 float D=distance(p,float2(345,512));
 light+=float3(1,.53,.16)*bulb*(.44*exp(-D/51.)+1.2*exp(-D/14.));
}
if(idx==2){
 light+=float3(.18,.85,.59)*smoothstep(.38,.56,t)*(1-smoothstep(4.8,4.98,t))*exp(-distance(p,float2(927,214))/12.);
 light+=float3(1,.11,.04)*smoothstep(6.1,6.28,t)*(1-smoothstep(9.64,9.82,t))*exp(-distance(p,float2(948,169))/12.);
}
if(idx==6 && p.y>754){
 float lineY=floor((p.y-754)/3.3);
 float z=p.x-17*sin(lineY*7+3*a);
 light+=(float3(.16,.42,.91)*tv*exp(-abs(z-1116+.09*pan)/36.)+float3(.9,.35,.09)*bulb*exp(-abs(z-345-.24*pan)/27.))*.24*exp(-(p.y-754)/82.)*(.5+.5*sin(lineY*3.93+3*a));
}
light*=Activity;
float alpha=max(col.a,saturate(max(light.x,max(light.y,light.z))));
#ifndef UNITY_COLORSPACE_GAMMA
 col.rgb=LinearToGammaSpace(col.rgb);
 #endif
 float3 rgb=(col.rgb*col.a+light)/max(.001,alpha);
float tight=.225*(1-cos(2*a+.23))+.55*pow(saturate(.5-.5*cos(a-.63)),5.);
float2 lens=pos*float2(1440,810)-float2(720+32*sin(a)+18*sin(2*a)-.16*pan,468+19*sin(a-.33));
lens.y/=.61-.09*tight;
float vign=smoothstep(.34,1.,(length(lens)-38)/(872-95*tight));
float topMask=1-smoothstep(0.,225+104*tight,pos.y*810);
float bottomMask=smoothstep(655-12*tight,810.,pos.y*810);
float3 grade=lerp(float3(1,1,1),float3(.451,.588,.682),.37+.14*tight)*(.865-.115*tight)*(1-vign)*(1-topMask)*(1-bottomMask);
rgb*=lerp(float3(1,1,1),grade,saturate(Shade))*saturate(1.-max(Shade-1.,0.));
#ifndef UNITY_COLORSPACE_GAMMA
 rgb=GammaToLinearSpace(rgb);
 #endif
 return float4(rgb,alpha);
