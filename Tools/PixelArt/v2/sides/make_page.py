"""Writes ../EightSides.html: every enemy from eight sides in one page. Run with Blender's own python after render_all.sh; page_style.html holds the look.
Run pack_page.py first, plain and with "blood": the page loads one picture per move and one with its blood from out/page."""
import json, base64
from pathlib import Path
H = Path(__file__).resolve().parent; V = H.parent; F = V.parent.parent.parent / "Assets/020-Others/Font"
b = lambda p: base64.b64encode(Path(p).read_bytes()).decode()
src = (H / "page_style.html").read_text(encoding="utf-8")
css = src[src.index("<style>") + 7:src.index("</style>")].replace("@@KQ@@", b(F / "KnightQuest/KnightsQuest.ttf")).replace("@@EK@@", b(F / "Ekkamai/EkkamaiVibe-Bold.ttf")).replace("@@EB@@", b(F / "Ekkamai/EkkamaiVibe-Heavy.ttf"))
scene = src[src.index("function rnd"):src.index("const all=[]")]
WHO = dict(Soldier=("Soldier", "prison"), Thief=("Thief", "prison"), Archer=("Archer", "castle"), Brute=("Brute", "prison"), BigKnight=("Big Knight", "castle"), ShieldGuard=("Shield Guard", "castle"), PlagueDoctor=("Plague Doctor", "yard"),
           BellMonk=("Bell Monk", "yard"), Crossbowman=("Crossbowman", "castle"), TorchPeasant=("Torch Peasant", "prison"), Megaphone=("Megaphone", "yard"), StrayDog=("Stray Dog", "yard"))
data, img, blood = [], {}, {}
for name, (label, place) in WHO.items():
    m = json.loads((V / name / "motions.json").read_text(encoding="utf-8")); c = json.loads((V / name / f"{name}.json").read_text(encoding="utf-8")); anims = [a for a in m if a not in ("head", "cup")]; more = c.get("pictures", 1)
    data.append(dict(id=name, label=label, place=place, w=c["cell"][0], h=c["cell"][1], floor=c["bones"]["master"]["at"][1] + c.get("origin", [0, 0])[1], start=next(a for a in ("walk", "run") if a in m),
                     acts=[dict(id=a, label=a.replace("_", " ").capitalize(), n=m[a]["frames"] * more, fps=m[a]["fps"] * more, loop=m[a].get("loop", True)) for a in anims]))
    meta = json.loads((H / f"out/page/{name}.json").read_text())
    spots = json.loads((H / f"out/page/{name}_blood.json").read_text())
    for a in anims: img[f"{name}_{a}"] = [f"sides/out/page/{name}_{a}.png", meta[a]]; blood[f"{name}_{a}"] = [f"sides/out/page/{name}_{a}_blood.png", spots[a]]
missing = [p for p, _ in [*img.values(), *blood.values()] if not (V / p).exists()]; print("missing:", missing)
html = """<!DOCTYPE html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>Every enemy, every version</title><style>""" + css + """
main{max-width:1080px}
.stage{cursor:ew-resize;touch-action:pan-y;margin-top:16px}
.stage canvas{image-rendering:auto}
.names{display:grid;grid-template-columns:repeat(3,1fr);text-align:center;font-weight:700;margin:8px 0 0}
.names[hidden]{display:none}
.controls{margin-top:16px}
.row>span{min-width:76px}
.look{margin-top:36px}
.look[hidden]{display:none}
.look h2{font-size:30px}
.eight{display:grid;grid-template-columns:repeat(4,1fr);gap:6px;margin:12px 0 0}
.eight button{padding:0 0 6px;font-size:15px;line-height:1.2}
.eight canvas{display:block;width:100%;margin-bottom:4px}
@media(max-width:480px){.eight{grid-template-columns:repeat(2,1fr)}.names{font-size:15px}}
</style></head><body><main>
<header><h1>Every enemy, every version</h1><p>Pick an enemy, then drag left or right to walk around him. Blood shows from 67% health, and more from 34%.</p></header>
<div class="row" id="who" style="margin-top:20px"></div>
<div class="stage"><canvas id="big" role="img" aria-label="The enemy, animated, seen from the chosen side"></canvas></div>
<div class="names" id="names"><span>Unhurt</span><span>Below 67%</span><span>Below 34%</span></div>
<div class="controls"><div class="row" id="lo"><span>Version</span></div><div class="row" id="acts"><span>Move</span></div><div class="row" id="sp"><span>Speed</span></div><div class="row" id="tu"><span>Turning</span></div></div>
<div id="looks"></div>
</main><script>const WHO=@@A@@,IMG=@@I@@,BLOOD=@@B@@,VIEW=340,ALL=930,ONE=520;let W=ALL;
""" + scene.replace("h=236;", "h=270;") + """
const NAMES=["Front","Front right","Right","Back right","Back","Back left","Left","Front left"],LOOKS=["Unhurt","Below 67% health","Below 34% health"],FLOOR=318,S=2; // S: the stage is drawn twice as large, so it stays sharp at any width
const big=document.getElementById("big"),g=big.getContext("2d"),bgs={};
let who=WHO[0],act=who.acts[0],look="all",dir=0,t=0,speed=1,spin=true,turned=0,cache={};
const pic=src=>{if(!cache[src]){const i=new Image;i.src=src;cache[src]=i}return cache[src]},ready=i=>i.complete&&i.naturalWidth;
function draw(g,d,f,mid,floor,k,level){const v=d<=4?d:8-d,key=who.id+"_"+act.id,i=pic(IMG[key][0]),b=pic(BLOOD[key][0]);if(!ready(i)||!ready(b))return;const[x,y,w,h,c,top]=IMG[key][1][v];
  g.save();g.translate(mid,floor-who.floor*k);g.scale(d>4?-k:k,k);g.drawImage(i,f%c*w,top+Math.floor(f/c)*h,w,h,x,y,w,h);
  if(level){const[w,h,c,top,at]=BLOOD[key][1][v],n=f+(level-1)*act.n;g.drawImage(b,n%c*w,top+Math.floor(n/c)*h,w,h,at[2*f],at[2*f+1],w,h)}
  g.restore()}
const groups=LOOKS.map((title,level)=>{const el=document.createElement("section");el.className="look";el.innerHTML="<h2>"+title+'</h2><div class="eight"></div>';document.getElementById("looks").append(el);
  const s={el,level,seen:true,small:NAMES.map((n,d)=>{const b=document.createElement("button");b.innerHTML='<canvas width="460" height="500"></canvas>'+n;b.onclick=()=>{setSpin(false);dir=d};el.lastChild.append(b);return{b,g:b.firstChild.getContext("2d")}})};
  new IntersectionObserver(x=>s.seen=x[x.length-1].isIntersecting).observe(el);return s});
function group(id,items,on,pick){const box=document.getElementById(id);[...box.querySelectorAll("button")].forEach(b=>b.remove());const bs=items.map(([v,l])=>{const b=document.createElement("button");b.textContent=l;b.onclick=()=>set(v);box.append(b);return[v,b]});
  const set=v=>{bs.forEach(([w,b])=>b.setAttribute("aria-pressed",w===v));pick(v)};set(on);return set}
const place=()=>{W=look==="all"?ALL:ONE;if(big.width!==W*S){big.width=W*S;big.height=VIEW*S}return bgs[who.id+W]??=scene(who.place)};
group("who",WHO.map(w=>[w.id,w.label]),"Soldier",v=>{who=WHO.find(w=>w.id===v);group("acts",who.acts.map(a=>[a.id,a.label]),who.start,x=>{act=who.acts.find(a=>a.id===x);t=0;cache={}})});
group("lo",[["all","All three"],[0,"Unhurt"],[1,"Below 67%"],[2,"Below 34%"]],"all",v=>{look=v;document.getElementById("names").hidden=v!=="all";groups.forEach(s=>s.el.hidden=v!=="all"&&v!==s.level)});
group("sp",[[1,"Normal"],[.25,"Slow"],[0,"Stop"]],1,v=>speed=v);
const setSpin=group("tu",[[true,"By itself"],[false,"By hand"]],true,v=>{spin=v;turned=0});
let from=null;big.onpointerdown=e=>{setSpin(false);from=[e.clientX,dir];big.setPointerCapture(e.pointerId)};big.onpointerup=big.onpointercancel=()=>from=null;
big.onpointermove=e=>{if(from)dir=((from[1]+Math.round((e.clientX-from[0])/(big.clientWidth/8)))%8+8)%8};
let last=performance.now();
function frame(now){const dt=Math.max(0,Math.min(.1,(now-last)/1000));last=now;t+=dt*speed;
  if(spin){turned+=dt;if(turned>1.1){turned=0;dir=(dir+1)%8}}
  let f=Math.floor(t*act.fps);if(act.loop)f%=act.n;else if(f>=act.n+act.fps*.7){t=0;f=0}else f=Math.min(f,act.n-1);
  const K=who.id==="Megaphone"?(look==="all"?.72:.85):1,bg=place();g.setTransform(S,0,0,S,0,0);g.imageSmoothingEnabled=false;g.drawImage(bg,0,0);
  for(const[level,mid]of look==="all"?[[0,W/6],[1,W/2],[2,W*5/6]]:[[look,W/2]]){g.fillStyle="rgba(0,0,0,.35)";g.beginPath();g.ellipse(mid,FLOOR-2,48,6,0,0,7);g.fill();draw(g,dir,f,mid,FLOOR,K,level)}
  const k=who.id==="Megaphone"?.65:who.w>312?.85:1;
  for(const s of groups){if(s.el.hidden||!s.seen)continue;s.small.forEach((c,d)=>{c.g.setTransform(2,0,0,2,0,0);c.g.imageSmoothingEnabled=false;c.g.clearRect(0,0,230,250);draw(c.g,d,f,115,238,k,s.level);c.b.setAttribute("aria-pressed",d===dir)})}
  requestAnimationFrame(frame)}
requestAnimationFrame(frame);
</script></body></html>"""
o = V / "EightSides.html"; o.write_text(html.replace("@@A@@", json.dumps(data)).replace("@@I@@", json.dumps(img)).replace("@@B@@", json.dumps(blood, separators=(",", ":"))), encoding="utf-8", newline="\n"); print(o, round(o.stat().st_size / 1e6, 1), "MB")
