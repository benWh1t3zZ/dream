const clip=x=>Math.max(0,Math.min(1,x)),ease=x=>clip(x)**2*(3-2*clip(x));
const out=document.createElement('canvas'),c=out.getContext('2d');
out.width=out.height=448;
const layer=document.createElement('canvas'),p=layer.getContext('2d');
layer.width=layer.height=448;
const violet=['#341450','#6027a8','#9440eb','#cf83ff','#ffb580','#ffe4a8','#ffffef','#bdfaff'];
function dot(x,y,col,w=1,h=w){p.fillStyle=pal[col];p.fillRect(Math.round(x),Math.round(y),w,h)}
function gleam(x,y,r){
 for(let j=-r;j<=r;j++){let w=Math.floor(3*(1-Math.abs(j/r))**5*r/10);dot(x-w,y+j,5,2*w+1,1);if(Math.abs(j)<r*.7)dot(x+j,y,6)}
 dot(x-1,y-1,6,3)
}
let pal;
const amber=['#45132f','#862044','#d34839','#ff9151','#ffb648','#ffe997','#ffffee','#ffd6ab'];
const gold=['#41204a','#913963','#da6a46','#ffc34d','#fff093','#fff8b2','#ffffff','#acfaff'];
function hit(id,frame,count){
 pal=id<3?violet:id<5?gold:amber;
 const k=frame*23/count;
 const bow=id===3||id===4,hammer=id>=5;
 const axis=[-1.02,.78,-.14,0,0,.15,-.97,1.57][id];
 p.setTransform(1,0,0,1,224,224);p.clearRect(-224,-224,448,448);
 const b=1-Math.pow(1-k/23,4),hot=1-ease((k-2)/8);
 let seed=301+id*31;function rand(){seed=seed*16807%2147483647;return seed/2147483647}
 function stroke(x,y,a,len,width,bend,color,offset=0){
 let co=Math.cos(a),si=Math.sin(a);
 for(let i=0;i<len;i+=.52){
 let u=i/len,d=bend*u*u+offset,w=width*Math.pow(1-u,.88)*(1+.14*Math.sin(i*.47));
 for(let j=-Math.floor(w);j<=w;j++)dot(x+co*i-si*(d+j),y+si*i+co*(d+j),color,1+(w>1?1:0))
 }}
 if(hot>0){
 function slash(a,len,w,bend){
 for(let [factor,color] of [[1,1],[.76,2],[.49,3],[.21,6]])stroke(0,0,a,len,w*factor*hot,bend,color);
}
let grow=.46+.54*ease(k/3);
p.globalAlpha=hot;
if(id===1){
 slash(-1.12,109*grow,6,12);slash(2.02,78*grow,5,-6)
}
if(id===2){
 for(let s of [-1,1])for(let j of [-1,1])slash((s===1?0:Math.PI)+.48*j,106*grow,5,j*27)
}
if(bow){
 for(let s of [-1,1]){
 let a=s>0?0:Math.PI;
 slash(a,(s>0?(id===3?120:193):84)*grow, id===3?5:8,0);
 for(let j of [-1,1])stroke(0,j*4,a,87*grow,1,j*7,5);
 }
 for(let j=0;j<(id===3?1:3);j++){
 let x=j*38*grow-8;
 for(let i=0;i<300;i++){
 let a=i*.021,r=(14+b*58)*(1-.21*j);
 dot(x+Math.cos(a)*r*.26,Math.sin(a)*r,i%100<44?6:3,1+(i%100<18))
 }}
}else if(hammer){
 let r=24+b*108;
 for(let j=0;j<4;j++){
 for(let i=-92;i<=92;i++){
 let a=axis+i*.014,rad=r*(1-j*.104)+Math.sin(i*.17)*j;
 if(j===3&&i%12>5)continue;
 let x=Math.cos(a)*rad,y=Math.sin(a)*rad;
 dot(x,y*.63,[2,3,6,5][j],1+Math.floor((1-Math.abs(i)/93)*(j===1?8:3)))
 }}
 if(id===7){
 slash(-1.57,149*grow,14,0);slash(1.57,83*grow,16,0);
 for(let s of [-1,1])stroke(0,25,s<0?Math.PI:0,145*grow,8,-s*49,5);
 }else{
 slash(axis,121*grow,12,-26);slash(axis+Math.PI,67*grow,9,-7)
 }
}else{
 for(let side of [-1,1]){
 let a=axis+(side===1?0:Math.PI),l=(side===1?(id===1?116:175):(id===1?148:91))*(.46+.54*ease(k/3)),q=side===1?23:-6;
 p.globalAlpha=.72*hot;stroke(0,0,a,l,9*hot,q,1,3);
 p.globalAlpha=hot;stroke(0,0,a,l,6*hot,q,2);stroke(0,0,a,l*.95,5*hot,q*.9,3);stroke(0,0,a,l*.94,3*hot,q*.88,6);
 stroke(0,0,a,l*.83,1,q*.62,5,-9*side);stroke(0,0,a,l*.74,1,q*.5,7,12*side)
 }
 for(let j=0;j<3;j++){
 let rad=(18+b*86)*(1+j*.12);
 for(let i=0;i<160;i++){
 let a=(j===1?2.45:-1.2)+i*.013;
 if(i>120&&i%9>4)continue;
 let x=Math.cos(a)*rad,y=Math.sin(a)*rad*.65;
 dot(x+y*.34,y-j*2,j===0?5:3,i<100&&j===0?2:1)
 }}
 }
 } 
 for(let i=0;i<[76,82,108,47,72,80,87,116][id];i++){
 let a=rand()*6.28,dist=54+rand()*132,size=rand(),life=8+rand()*15,spin=rand(),shade=rand();
 if(i<34)a=-.53+(a-3.14)*.29;
 if(id===1&&i<34)a=.65+(spin-.5)*1.9;
 if(id===2&&i<48)a=(i%2?0:Math.PI)+(spin-.5)*1.6;
 if(bow){a=(i%6===0?Math.PI:0)+(spin-.5)*(id===3?1.28:.85);dist*=id===3?.73:1;}
 if(hammer)a=(id===7?-1.57:axis)+(spin-.5)*3.7;
 if(i===0)life=23;
 if(k>=life)continue;
 let t=k/life,d=(1-(1-t)**4)*dist+9,x=Math.cos(a)*d,y=Math.sin(a)*d*.78+(hammer?119:bow?13:45)*t*t;
 if(y>102)continue;
 p.globalAlpha=1-ease((t-.52)/.48);
 let len=(1-t)**3*(10+size*54)+1;
 if(i<(hammer?16:25)){
 stroke(x,y,a+Math.PI,len,1+size,0,shade>.45?2:4);stroke(x,y,a+Math.PI,len*.86,.8,0,shade>.45?7:6)
 }else if(i<(hammer?52:40)){
 let r=(2+size*5)*(1-t*.7),s=Math.sin(spin*6+k*.4);
 for(let j=-Math.floor(r);j<=r;j++){
 let w=Math.floor((r-Math.abs(j))*.6);
 dot(x+j*s-w-1,y+j,1,2*w+3,1);dot(x+j*s-w,y+j,shade>.5?2:4,2*w+1,1);dot(x+j*s-w,y+j,j<0?6:3,w+1,1)
 }
 }else if(i%8===0)gleam(x,y,Math.ceil(8*Math.sin(Math.PI*t)));
 else dot(x,y,shade>.5?5:3,size>.65?2:1)
 }
 if(k>10){for(let j=0;j<4;j++){let u=(k-10)/13; p.globalAlpha=Math.sin(u*Math.PI);gleam(42+j*24+u*19,-27-j%2*42-32*u+52*u*u,Math.ceil(5*Math.sin(u*Math.PI)))}} p.globalAlpha=hot; if(hot>0){
 stroke(0,0,.04,64*hot,2,0,5);stroke(0,0,3.18,56*hot,2,0,6);gleam(0,0,Math.ceil(26*hot))
 }
 p.globalAlpha=1;
 c.save();c.translate(224,224);
 c.globalCompositeOperation='lighter';c.globalAlpha=.73*hot;c.filter='blur(9px)';c.drawImage(layer,-224,-224);c.restore();
 c.drawImage(layer,0,0)
}

const counts=[23,23,26,16,21,22,24,28];
const names=['PrismCut','PrismCross','PrismBreak','BowPierce','BowThrough','HammerSweep','HammerReverse','HammerCrush'];
const frames={};
counts.forEach((n,id)=>{
 frames[names[id]]=[];
 for(let i=0;i<n;i++){
 c.clearRect(0,0,448,448);hit(id,i,n);
 const rgba=c.getImageData(0,0,448,448).data;
 let max=0;
 for(let j=3;j<rgba.length;j+=4)max=Math.max(max,rgba[j]);
 if(!max)throw Error(names[id]+i);
 frames[names[id]].push(out.toDataURL().split(',')[1])
 }
});
document.body.textContent=JSON.stringify(frames);


