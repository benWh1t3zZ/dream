// Run from project root. Export only the approved animation; retain original textures.
const fs=require("fs"),path=require("path"),{pathToFileURL}=require("url"),crypto=require("crypto");
const src=fs.readFileSync('Docs/武器命中第三版/重锤环震.html','utf8');
const root="Assets/NightGallery/Resources/Gallery/",folder='Logs/RingBake';
fs.mkdirSync(folder,{recursive:true});
const file=folder+"/bake.html";
let renderer=src.split("<script>")[1].split("function draw(){")[0];
renderer=renderer.replace(/if\(bounds\)\{[\s\S]*?\n if\(n<14&&/,"if(bounds){\n const [,hx,hy,sx,sy,bx,by]=bounds,rx=u-(anchors[n-19]??414),ry=h-im.height*(1-a.y);\n const x0=Math.max(0,u-4),x1=Math.min(im.width,u+5),y0=Math.max(0,h-4),y1=Math.min(im.height,h+5);\n const weight=ii[y1*stride+x1]+ii[y0*stride+x0]-ii[y0*stride+x1]-ii[y1*stride+x0];\n const head=rx>sx-35&&rx<sx+116&&ry<sy-18&&ry>sy-130;\n if(head&&ry<-110&&rx>sx-12&&!(v[i+2]>235&&v[i+1]<125&&v[i]<151)&&v[i+3]>4)continue;\n if(Math.abs(rx-hx)<33&&Math.abs(ry-hy)<24&&v[i+3]>242)continue; if(n<32&&rx<sx-10&&ry<hy-84&&weight<44){v[i+3]=0;continue} if(ry>-5||weight<14||v[i+3]<222||(rx< -62&&n<36))v[i+3]=0;\n continue;\n }\n if(n<14&&");
renderer=renderer.replace('for(let i=0;i<v.length;i+=4){',"const stride=im.width+1,ii=new Uint32Array(stride*(im.height+1));\n if(bounds)for(let y=0;y<im.height;y++){\n   let sum=0;for(let x=0;x<im.width;x++){\n    let j=(y*im.width+x)*4;\n    if(v[j+3]>=248&&palette.has((v[j]<<16)+(v[j+1]<<8)+v[j+2])&&(v[j+1]<215||v[j+2]<205||v[j+0]<165))sum++;\n    ii[(y+1)*stride+x+1]=ii[y*stride+x+1]+sum\n   }\n }\n for(let i=0;i<v.length;i+=4){");
renderer=renderer.replace('if(n<14&&u<im.width*.48', 'if(n<19&&Math.hypot(u-[83,101,112,114,119,123,124,124,121,115,111,110,107,105,92,127,204,243,260][n],h-[49,47,51,50,51,56,54,51,76,100,129,159,198,206,208,218,243,276,316][n])<63)continue; if(n<14&&u<im.width*.48');
const run=`
let ready=0;
function bake(){
 window.palette=new Set();
for(let id of [0,1,2,3,4,5,6,8,9,11,13,15,16,17,18,60,61,62,63,65,67,69,72,73,75,76]){
 const im=img[id];m.clearRect(0,0,1000,750);m.drawImage(im,0,0);
 let v=m.getImageData(0,0,im.width,im.height).data;
 for(let i=0;i<v.length;i+=4)if(v[i+3]===255)palette.add((v[i]<<16)+(v[i+1]<<8)+v[i+2])
}
const output={},canvas=c.canvas;
 canvas.width=1120;canvas.height=850;
 const tile=document.createElement('canvas'),ctx=tile.getContext('2d');
 function save(name,i,X,Y){
  const buf=c.getImageData(0,0,1120,850).data;
  let l=X-2,r=X+2,u=Y-2,d=Y+2;
  for(let y=0;y<850;y++)for(let x=0;x<1120;x++){
   if(!buf[(y*1120+x)*4+3])continue;
   l=Math.min(l,x);r=Math.max(r,x);u=Math.min(u,y);d=Math.max(d,y)
  }
  l-=3;u-=3;r+=4;d+=4;
  if(l<0||r>=1120||u<0||d>=850)throw Error(name+i+' clipped '+[l,u,r,d]);
  tile.width=r-l;tile.height=d-u;ctx.drawImage(canvas,-l,-u);
  output[name+'/'+String(i).padStart(3,'0')]=[(X-l)/tile.width,(d-Y)/tile.height,tile.toDataURL().split(',')[1]]
 }
 function start(x){
  c.resetTransform();c.clearRect(0,0,1120,850);c.setTransform(-1,0,0,1,560+x,145)
 }
 for(let i=0;i<60;i++){
  let n=i;
  if(i>=19&&i<30)n=25+Math.floor(5*clip((i-19)/11));
  let off=i<19?250:data[i].x*img[i].width-(anchors[i]??414);
  start(i<19?295:545);
  if(i<19)trail(n,-1);
  pose(n,i-19);
  // Align the striking face with the fixed pit; ease back to the recovery pivot.
  let contact=i<19?0:1-ease((i-25)/19);
  let advance=contact*(i<26?66:66-24*ease((i-25)/5));
  save('Actor',i,560+(i<19?0:Math.round(off+advance)),630-Math.round(26*contact))
 }
 for(let k=0;k<60;k++){
  for(let back of [false,true]){
   if(back&&k>5&&k<43)continue;
   c.resetTransform();c.clearRect(0,0,1120,850);c.translate(15,145);
   shock(k,back);
   save(back?'Pit':'Wave',k,560,630)
  }
 }
 document.body.textContent=JSON.stringify(output)
}
for(const id of Object.keys(data)){
 let im=img[id]=new Image;im.onload=()=>{if(++ready===Object.keys(data).length)bake()};im.src='data:image/png;base64,'+data[id].png
}`;
fs.writeFileSync(file,'<!doctype html><body><canvas></canvas><script>window.onerror=(s,u,n)=>document.body.textContent=s+" at "+n;'+renderer+run+'</script>');
const html=require('child_process').execFileSync(process.env.EDGE_PATH||'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe',['--headless','--disable-gpu','--no-first-run','--user-data-dir='+path.resolve(folder+'/profile'),'--dump-dom',pathToFileURL(file).href],{windowsHide:true,maxBuffer:80000000,encoding:'utf8',timeout:150000,stdio:['ignore','pipe','ignore']});
const result=html.match(/<body>(\{.+\})<\/body>/);
if(!result)throw Error(html.slice(0,160));
const frames=JSON.parse(result[1]);
const meta=fs.readFileSync(root+'Slam/000.png.meta','utf8');
function writeMeta(file,s){
 if(!fs.existsSync(file))fs.writeFileSync(file,s.replace(/guid: [a-f0-9]{32}/,'guid: '+crypto.randomBytes(16).toString('hex')));
 else if(file.endsWith('.png.meta'))fs.writeFileSync(file,s.replace(/guid: [a-f0-9]{32}/,fs.readFileSync(file,'utf8').match(/guid: [a-f0-9]{32}/)[0]));
}
for(let sub of ['HammerRing','HammerRing/Actor','HammerRing/Wave','HammerRing/Pit']){
 fs.mkdirSync(root+sub,{recursive:true});
 writeMeta(root+sub+'.meta',fs.readFileSync(root+'Slam.meta','utf8'))
}
for(let [key,[x,y,bytes]] of Object.entries(frames)){
 let f=root+'HammerRing/'+key+'.png';
 fs.writeFileSync(f,Buffer.from(bytes,'base64'));
 writeMeta(f+'.meta',meta.replace(/spritePivot: .+/, 'spritePivot: {x: '+x.toFixed(9)+', y: '+y.toFixed(9)+'}'))
}
console.log('Baked',Object.keys(frames).length)

