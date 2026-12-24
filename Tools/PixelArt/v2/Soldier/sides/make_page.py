import json,base64,re
from pathlib import Path
H=Path(__file__).resolve().parent; R=Path("D:/Game Project/theglorycastleraider"); V=R/"Tools/PixelArt/v2"; F=R/"Assets/020-Others/Font"
b=lambda p:base64.b64encode(Path(p).read_bytes()).decode()
src=(H/"page_style.html").read_text(encoding="utf-8")
css=src[src.index("<style>")+7:src.index("</style>")].replace("@@KQ@@",b(F/"KnightQuest/KnightsQuest.ttf")).replace("@@EK@@",b(F/"Ekkamai/EkkamaiVibe-Bold.ttf")).replace("@@EB@@",b(F/"Ekkamai/EkkamaiVibe-Heavy.ttf"))
scene=src[src.index("function rnd"):src.index("const all=[]")]
m=json.loads((V/"Soldier/motions.json").read_text(encoding="utf-8"))
L=dict(idle="Resting",walk="Walking",attack="Attack 1",attack2="Attack 2",block_left="Block left",block_right="Block right",hit_left="Hit left",hit_right="Hit right",kicked="Kicked",parried="Parried",stunned="Stunned",executed="Executed",death="Death")
acts=[dict(id=a,label=L[a],n=m[a]["frames"],fps=m[a]["fps"],loop=m[a].get("loop",True)) for a in L]
img={a:[b(V/f"Soldier/Soldier_{a}.png")]+[b(H/f"Soldier/Soldier_{a}@{v}.png") for v in (45,90,135,180)] for a in L}
html="""<!DOCTYPE html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>Soldier from eight sides</title><style>"""+css+"""
.stage{cursor:ew-resize;touch-action:pan-y;margin-top:28px}
.eight{display:grid;grid-template-columns:repeat(8,1fr);gap:6px;margin:12px 0 28px}
.eight button{padding:0 0 6px;font-size:15px;line-height:1.2;min-width:0}
.eight canvas{display:block;width:100%;image-rendering:pixelated;margin-bottom:4px}
@media(max-width:620px){.eight{grid-template-columns:repeat(4,1fr)}}
</style></head><body><main>
<header><h1>Soldier from eight sides</h1><p>Drag him left or right to walk around him, or pick a side.</p></header>
<div class="stage"><canvas id="big" width="472" height="300" role="img" aria-label="The Soldier, animated, seen from the chosen side"></canvas></div>
<div class="eight" id="eight"></div>
<div class="row" id="acts"><span>Action</span></div><div class="row" id="sp"><span>Speed</span></div><div class="row" id="tu"><span>Turning</span></div>
</main><script>const ACTS=@@A@@,IMG=@@I@@,W=472,H=372,VIEW=300,TOP=14;
"""+scene+"""
const NAMES=["Front","Front right","Right","Back right","Back","Back left","Left","Front left"];
const bg=scene("castle"),big=document.getElementById("big"),g=big.getContext("2d");
let dir=0,act=ACTS[1],t=0,speed=1,spin=true,turned=0,cache={};
const pic=(a,v)=>{const k=a+v;if(!cache[k]){const i=new Image;i.src="data:image/png;base64,"+IMG[a][v];cache[k]=i}return cache[k]};
ACTS.forEach(a=>{for(let v=0;v<5;v++)pic(a.id,v)});
function draw(g,d,f,x,y,crop){const v=d<=4?d:8-d,i=pic(act.id,v);if(!i.complete||!i.naturalWidth)return;const C=v?472:312,c=i.naturalWidth/C,[a0,b,w,h]=crop,a=a0+(v?80:0);
  g.save();if(d>4){g.translate(x*2+w,0);g.scale(-1,1)}g.drawImage(i,f%c*C+a,Math.floor(f/c)*312+b,w,h,x,y,w,h);g.restore()}
const small=NAMES.map((n,d)=>{const b=document.createElement("button");b.innerHTML='<canvas width="230" height="250"></canvas>'+n;b.onclick=()=>{setSpin(false);dir=d};document.getElementById("eight").append(b);return{b,g:b.firstChild.getContext("2d")}});
function group(id,items,on,pick){const box=document.getElementById(id);const bs=items.map(([v,l])=>{const b=document.createElement("button");b.textContent=l;b.onclick=()=>set(v);box.append(b);return[v,b]});
  const set=v=>{bs.forEach(([w,b])=>b.setAttribute("aria-pressed",w===v));pick(v)};set(on);return set}
group("acts",ACTS.map(a=>[a.id,a.label]),"walk",v=>{act=ACTS.find(a=>a.id===v);t=0});
group("sp",[[1,"Normal"],[.25,"Slow"],[0,"Stop"]],1,v=>speed=v);
const setSpin=group("tu",[[true,"By itself"],[false,"By hand"]],true,v=>{spin=v;turned=0});
let from=null;big.onpointerdown=e=>{setSpin(false);from=[e.clientX,dir];big.setPointerCapture(e.pointerId)};big.onpointerup=big.onpointercancel=()=>from=null;
big.onpointermove=e=>{if(from)dir=((from[1]+Math.round((e.clientX-from[0])/(big.clientWidth/8)))%8+8)%8};
let last=performance.now();
function frame(now){const dt=Math.max(0,Math.min(.1,(now-last)/1000));last=now;t+=dt*speed;
  if(spin){turned+=dt;if(turned>1.1){turned=0;dir=(dir+1)%8}}
  let f=Math.floor(t*act.fps);if(act.loop)f%=act.n;else if(f>=act.n+20){t=0;f=0}else f=Math.min(f,act.n-1);
  g.drawImage(bg,0,0);g.fillStyle="rgba(0,0,0,.35)";g.beginPath();g.ellipse(236,282,48,6,0,0,7);g.fill();draw(g,dir,f,0,0,[-80,-16,472,300]);
  small.forEach((s,d)=>{s.g.clearRect(0,0,230,250);draw(s.g,d,f,0,0,[41,28,230,250]);s.b.setAttribute("aria-pressed",d===dir)});
  requestAnimationFrame(frame)}
requestAnimationFrame(frame);
</script></body></html>"""
o=V/"Soldier/Soldier_8sides.html"; o.write_text(html.replace("@@A@@",json.dumps(acts)).replace("@@I@@",json.dumps(img)),encoding="utf-8",newline="\n"); print(o,round(o.stat().st_size/1e6,1),"MB")
