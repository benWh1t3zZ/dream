// Run from the project root with Node and Edge installed. Pass --apply to update Unity sprites.
const fs=require('fs'),path=require('path'),crypto=require('crypto'),{pathToFileURL}=require('url');
const dir='Logs/WeaponV3';
fs.mkdirSync(dir,{recursive:true});
const file=dir+'/render.html';
fs.writeFileSync(file,'<!doctype html><body><script>window.onerror=(msg,url,line)=>document.body.textContent=msg+" at "+line;'+fs.readFileSync('Tools/WeaponHitsV3.js','utf8')+'</script>');
const html=require('child_process').execFileSync(process.env.EDGE_PATH||'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe',['--headless','--disable-gpu','--no-first-run','--user-data-dir='+path.resolve(dir+'/profile'),'--dump-dom',pathToFileURL(file).href],{windowsHide:true,maxBuffer:64000000,encoding:'utf8',timeout:60000,stdio:['ignore','pipe','ignore']});
const data=html.match(/<body>(\{.+\})<\/body>/);
if(!data)console.log(html.slice(0,200),html.length);if(!data)throw Error('No frames. Check render.html in browser.');
const tracks=JSON.parse(data[1]);
const root='Assets/NightGallery/Resources/Gallery/WeaponHit/';
if(process.argv.includes('--apply')){
 for(let [name,frames] of Object.entries(tracks)){
 const folder=root+name+'/';
 const meta=fs.readFileSync(folder+'000.png.meta','utf8');
 frames.forEach((s,i)=>{
 const f=folder+String(i).padStart(3,'0')+'.png';
 fs.writeFileSync(f,Buffer.from(s,'base64'));
 if(!fs.existsSync(f+'.meta'))fs.writeFileSync(f+'.meta',meta.replace(/guid: [0-9a-f]{32}/,'guid: '+crypto.randomBytes(16).toString('hex')))
 })
 }
}
let cards='';
for(let [name,frames] of Object.entries(tracks)){
 console.log(name,frames.length);
 cards+='<section><img><b>'+name+'</b></section>';
}
fs.writeFileSync(dir+'/view.html',`<!doctype html><meta charset="utf-8"><title>武器命中 · 第三版</title>
<style>body{background:#151127;color:#ffeec8;margin:0;display:grid;grid-template-columns:repeat(4,1fr);font:16px system-ui}section{text-align:center;background:radial-gradient(#383455,#19172c);position:relative}img{width:100%;image-rendering:pixelated}b{position:absolute;bottom:5%;left:0;width:100%}footer{grid-column:1/-1;text-align:center;padding:12px}button{background:#574b88;color:white;padding:9px 15px;border:0;border-radius:6px;margin:4px}</style>${cards}
<footer>命中特效 · 第三版　<button onclick="speed=1">原速</button><button onclick="speed=.35">慢放</button><button onclick="speed=0;t=3;draw()">命中定格</button></footer>
<script>const tracks=Object.values(${JSON.stringify(tracks)}).map(a=>a.map(x=>{let i=new Image;i.src='data:image/png;base64,'+x;return i}));let t=3,last=0,speed=location.hash?0:.35;function draw(){document.querySelectorAll('section img').forEach((img,j)=>{const i=Math.floor(t);img.style.visibility=i<tracks[j].length?'visible':'hidden';if(i<tracks[j].length)img.src=tracks[j][i].src})}function tick(now){t=(t+Math.min(50,now-last)*.06*speed)%35;last=now;if(speed)draw();requestAnimationFrame(tick)}draw();requestAnimationFrame(tick)</script>`);


