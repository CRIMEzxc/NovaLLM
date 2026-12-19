/* ==================== landing page: animations, videos, blog, download ==================== */
/* The addresses of the two installers. Can be your own hosting (downloads/...), GitHub Releases, or a Google Drive share link:
   the page turns a Drive link into a direct download address by itself, so clicking the button downloads the file right away without opening Drive. */
const DOWNLOADS=window.NOVA_DOWNLOADS||{
 win:'downloads/NovaLLM-Setup.msi',
 mac:'downloads/NovaLLM-Mac.zip'
};
(()=>{
const G=$('#gate'),APP=!!window.NOVA_APP,bare=LAN||LOCAL||APP,html=String.raw;
if(bare)document.body.classList.add('bare');
if(APP){$('#get').hidden=true;document.body.classList.add('app');const k=$('.keep span');if(k)k.textContent=hu?'Emlékezzen erre a gépre az app':'Remember this PC in the app'}
/* The Android app's back button: first closes whatever is open. True if it closed something. */
window.novaBack=()=>{
 if($('#reader')?.classList.contains('open')){closePost();return true}
 if(G.classList.contains('menu-open')){menu(false);return true}
 if(!$('#panel').hidden&&typeof shut==='function'){try{shut()}catch(e){}return true}
 if(!$('#app').classList.contains('away')&&!$('#app').classList.contains('noside')&&innerWidth<=820){$('#app').classList.add('noside');return true}
 return false};
const cl=(x,a=0,b=1)=>Math.max(a,Math.min(b,x)),seg=(t,a,b)=>cl((t-a)/(b-a)),eo=k=>1-(1-k)**3,eio=k=>k<.5?4*k*k*k:1-(-2*k+2)**3/2,back=k=>{const c=1.7;return 1+(c+1)*(k-1)**3+c*(k-1)**2};

/* ---------- texts ---------- */
const L={
 nHome:['Kezdőlap','Home'],nDemo:['Videó','Video'],nHow:['Működés','How it works'],nFeat:['Funkciók','Features'],nGet:['Letöltés','Download'],nBlog:['Blog','Blog'],nDl:['Letöltés','Download'],
 chip:['Ingyenes · a saját gépeden · titkosítva','Free · on your own PC · encrypted'],cue:['Nézd meg működés közben','See it in action'],
 kDemo:['Videó','Video'],hDemo:['Nézd meg működés közben','See it in action'],pDemo:['Kérdezz a gépeden, aztán folytasd a telefonodon. Ugyanaz a beszélgetés, élőben, végig titkosítva.','Ask on your PC, then carry on from your phone. The same chat, live, encrypted all the way.'],
 kHow:['Három lépés','Three steps'],
 kFeat:['Funkciók','Features'],hFeat:['Minden, ami egy jó MI-csevegőhöz kell','Everything a good AI chat needs'],pFeat:['A modellek a te gépeden futnak. A NovaLLM ad hozzájuk szép felületet és néhány okos extrát.','The models run on your own computer. NovaLLM gives them a beautiful home and a few clever extras.'],
 f1:['Saját gépen fut','Runs on your PC'],f1p:['Ollama, LM Studio vagy bármilyen OpenAI-kompatibilis szerver. Nincs előfizetés, nincs felhő.','Ollama, LM Studio or any OpenAI-compatible server. No subscription, no cloud.'],
 f2:['Telefonról is','From your phone too'],f2p:['Egy nyolckarakteres kóddal bármelyik böngészőből eléred a gépedet. Telepíteni semmit sem kell.','An eight-character code opens your PC from any browser. Nothing to install.'],
 f3:['Végig titkosítva','Encrypted end to end'],f3p:['ECDH P-256 és AES-256-GCM. A közvetítő szerver nem tudja elolvasni az üzeneteidet.','ECDH P-256 and AES-256-GCM. The relay cannot read your messages.'],
 f4:['Memória','Memory'],f4p:['Írd be: „Jegyezd meg, hogy...”, és minden beszélgetésben tudni fogja. Csak a gépeden tárolja.','Say “Remember that...” and it knows it in every chat. Stored only on your PC.'],
 f5:['Gépfigyelő','This PC'],f5p:['Processzor, memória, tárhely és NVIDIA videokártya élőben (Ctrl+P). Windowson.','CPU, memory, storage and NVIDIA GPU, live (Ctrl+P). On Windows.'],
 f6:['Felolvasás','Read aloud'],f6p:['A hangszóró gombbal felolvassa a választ, magyarul is, ha a gépeden van magyar hang.','The speaker button reads answers aloud, in Hungarian too if your PC has the voice.'],
 kGet:['Letöltés','Download'],
 hTut:['Így telepítsd, lépésről lépésre','How to install it, step by step'],pTut:['Válaszd ki a gépedet, és nézd végig a rövid videót. A lépésekre kattintva oda is ugorhatsz.','Pick your computer and watch the short video. Click a step to jump to it.'],
 kBlog:['Blog','Blog'],hBlog:['Tippek, útmutatók, újdonságok','Tips, guides and news'],pBlog:['Minden, amit a helyi MI-ről tudni érdemes, érthetően.','Everything worth knowing about local AI, in plain words.'],
 read:['Elolvasom','Read'],min:['perc olvasás','min read'],
 dlStart:['A letöltés elindult. Lent megnézheted, hogyan telepítsd.','Your download has started. Scroll down to see how to install it.'],
 dlMissing:['A telepítő még nincs feltöltve erre a tárhelyre. Tedd a website/downloads mappába, vagy add meg a linkjét a landing.js elején.','The installer is not on this server yet. Put it in website/downloads or set its link at the top of landing.js.']
};
const tx=k=>{const v=L[k];return v?v[hu?0:1]:k},H=(a,b)=>hu?a:b;
document.querySelectorAll('[data-l]').forEach(e=>e.textContent=tx(e.dataset.l));
const ICON=$('.brand img').src;document.querySelectorAll('img[data-icon]').forEach(i=>i.src=ICON);

/* ---------- word-by-word animation ---------- */
function split(el,grad){const w=el.textContent.trim().split(/\s+/);el.innerHTML=w.map((x,k)=>`<span class="w"><i style="--k:${k}"${grad&&k>=w.length-grad?' class="grad"':''}>${esc(x)}</i></span>`).join(' ')}
split($('#gate h1'),hu?2:2);
document.querySelectorAll('.split').forEach(e=>split(e,1));

/* ---------- elements that slide in on scroll ---------- */
const noIO=calm||!('IntersectionObserver'in window);
if(noIO)document.body.classList.add('noanim');
else{const io=new IntersectionObserver(es=>{for(const e of es)if(e.isIntersecting){const t=e.target;t.classList.add('in');io.unobserve(t);setTimeout(()=>t.classList.add('rd'),1900)}},{root:G,threshold:.14,rootMargin:'0px 0px -5% 0px'});
 document.querySelectorAll('.rv').forEach(e=>io.observe(e))}

/* ---------- header, menu, smooth scrolling ---------- */
const top=$('#top'),bar=$('#bar2'),links=[...document.querySelectorAll('#links a')],secs=['#demo','#how','#feat','#get','#blog'].map(s=>$(s));
let raf=0;G.addEventListener('scroll',()=>{if(!raf)raf=requestAnimationFrame(()=>{raf=0;const y=G.scrollTop,max=G.scrollHeight-G.clientHeight;top.classList.toggle('stuck',y>8);bar.style.transform=`scaleX(${max>0?y/max:0})`;
 let on=-1;secs.forEach((s,i)=>{if(s&&s.getBoundingClientRect().top<innerHeight*.45)on=i});links.forEach((a,i)=>a.classList.toggle('on',i===on))})},{passive:true});
let glideId=0;
function glide(to,ms){cancelAnimationFrame(glideId);const from=G.scrollTop,d=to-from;if(calm||Math.abs(d)<2){G.scrollTop=to;return}const t0=performance.now();
 const step=n=>{const k=Math.min(1,(n-t0)/ms);G.scrollTop=from+d*eio(k);if(k<1)glideId=requestAnimationFrame(step)};glideId=requestAnimationFrame(step)}
['wheel','touchstart'].forEach(e=>G.addEventListener(e,()=>cancelAnimationFrame(glideId),{passive:true}));
function goTo(id){const el=$(id);if(!el)return;const y=id==='#hero'?0:Math.max(0,el.getBoundingClientRect().top+G.scrollTop-top.offsetHeight+2);glide(y,Math.min(1700,650+Math.abs(y-G.scrollTop)*.3))}
const menu=v=>{G.classList.toggle('menu-open',v);$('#burger').setAttribute('aria-expanded',v);$('#sheet').setAttribute('aria-hidden',!v)};
$('#burger').onclick=()=>menu(!G.classList.contains('menu-open'));
addEventListener('keydown',e=>{if(e.key==='Escape'){menu(false);closePost()}});
G.addEventListener('click',e=>{const a=e.target.closest('a[href^="#"]');if(!a||a.matches('.dlb'))return;e.preventDefault();menu(false);goTo(a.getAttribute('href'))});

/* card glow under the mouse */
G.addEventListener('pointermove',e=>{const c=e.target.closest('.card');if(!c)return;const r=c.getBoundingClientRect();c.style.setProperty('--mx',e.clientX-r.left+'px');c.style.setProperty('--my',e.clientY-r.top+'px')},{passive:true});

/* ---------- video player: every frame is computed from the time, so seeking works ---------- */
const PLAY='<svg viewBox="0 0 24 24"><path d="M7 4.5v15l12.5-7.5z"/></svg>',PAUSE='<svg viewBox="0 0 24 24"><rect x="6" y="5" width="4" height="14" rx="1"/><rect x="14" y="5" width="4" height="14" rx="1"/></svg>';
const mmss=s=>Math.floor(s/60)+':'+String(Math.floor(s%60)).padStart(2,'0');
function path(pts,t){if(t<=pts[0][0])return pts[0].slice(1);for(let i=1;i<pts.length;i++){const a=pts[i-1],b=pts[i];if(t<=b[0]){const k=eio(seg(t,a[0],b[0]));return a.slice(1).map((v,j)=>v+(b[j+1]-v)*k)}}return pts[pts.length-1].slice(1)}
class Player{
 constructor(root,stage){this.root=root;this.stage=stage;this.screen=root.querySelector('.screen');this.t=0;this.on=false;this.held=false;this.vis=false;this.ci=-1;
  const q=s=>root.querySelector(s);this.pp=q('.pp');this.fill=q('.fill');this.knob=q('.knob');this.chapEl=q('.chap');this.timeEl=q('.time');this.track=q('.track');
  this.pp.onclick=()=>this.toggle();this.screen.onclick=()=>this.toggle();
  const seek=e=>{const r=this.track.firstElementChild.getBoundingClientRect();this.seek(cl((e.clientX-r.left)/r.width)*this.dur)};
  this.track.addEventListener('pointerdown',e=>{this.drag=true;try{this.track.setPointerCapture(e.pointerId)}catch(x){}seek(e)});
  this.track.addEventListener('pointermove',e=>{if(this.drag)seek(e)});this.track.addEventListener('pointerup',()=>this.drag=false);this.track.addEventListener('pointercancel',()=>this.drag=false);
  new ResizeObserver(()=>this.fit()).observe(this.screen);
  if(!noIO)new IntersectionObserver(([e])=>{this.vis=e.isIntersecting;if(this.vis&&!this.held)this.play();else if(!this.vis)this.stop()},{root:G,threshold:.3}).observe(this.screen);
  addEventListener('visibilitychange',()=>{if(document.hidden)this.stop();else if(this.vis&&!this.held)this.play()});
  this.loop=this.loop.bind(this)}
 load(scene){this.stop();Object.assign(this,scene);this.stage.innerHTML=scene.html;this.k={};this.stage.querySelectorAll('[k]').forEach(e=>this.k[e.getAttribute('k')]=e);this.pos={};
  this.track.firstElementChild.querySelectorAll('.mk').forEach(m=>m.remove());for(const c of this.chapters.slice(1)){const m=document.createElement('i');m.className='mk';m.style.left=c[0]/this.dur*100+'%';this.track.firstElementChild.append(m)}
  for(const w of this.cursor)if(typeof w[1]==='string'){this.frame(w[0]);this.at(w[1])}  // remember the target positions in advance
  this.ci=-1;this.t=0;this.fit();this.frame(0);this.ui();if(this.vis&&!this.held)this.play();else this.paused()}
 at(key){const el=this.k[key];if(el&&el.offsetParent){let x=el.offsetWidth/2,y=el.offsetHeight/2;for(let e=el;e&&e!==this.stage;e=e.offsetParent){x+=e.offsetLeft;y+=e.offsetTop}this.pos[key]=[x,y]}return this.pos[key]||[480,270]}
 fit(){const w=this.screen.clientWidth,h=this.screen.clientHeight;if(!w)return;this.s=w/960;this.zb=Math.max(1,h/w*960/540);this.zmax=w<520?1.75:w<780?1.35:1;this.frame(this.t)}
 frame(t){if(!this.k)return;this.render(t,this.k);
  // mouse
  const c=this.cursor,P=c.map(w=>[w[0],...(typeof w[1]==='string'?this.at(w[1]):w[1])]),[x,y]=path(P,t);let press=0;
  for(const ck of this.clicks){const d=t-ck;if(d>=0&&d<.55){const k=d/.55;this.k.rip.style.cssText=`left:${x}px;top:${y}px;opacity:${1-k};transform:scale(${.3+k*1.1})`;press=1-k}}
  if(!this.clicks.some(ck=>t-ck>=0&&t-ck<.55))this.k.rip.style.opacity=0;
  this.k.cur.style.transform=`translate(${x-3}px,${y-2}px) scale(${1-press*.15})`;this.k.cur.style.opacity=this.curOn?this.curOn(t):1;this.cx=x;this.cy=y;
  // camera (on small screens it zooms in where something happens)
  const[fx,fy,fz]=path(this.cam,t),z=Math.max(this.zb,1+(this.zmax-1)*fz),vw=960/z,vh=this.screen.clientHeight/this.s/z,lx=cl(fx-vw/2,0,960-vw),ly=cl(fy-vh/2,0,540-vh);
  this.stage.style.transform=`scale(${this.s*z}) translate(${-lx}px,${-ly}px)`}
 ui(){const p=this.t/this.dur*100;this.fill.style.width=p+'%';this.knob.style.left=p+'%';const tt=mmss(this.t)+' / '+mmss(this.dur);if(this.timeEl.textContent!==tt)this.timeEl.textContent=tt;
  let ci=0;this.chapters.forEach((c,i)=>{if(this.t>=c[0])ci=i});if(ci!==this.ci){this.ci=ci;this.chapEl.innerHTML='<b>'+(ci+1)+'.</b> '+esc(this.chapters[ci][1]);this.onChap?.(ci)}}
 play(){if(this.on)return;this.on=true;this.root.classList.remove('paused');this.pp.innerHTML=PAUSE;this.pp.setAttribute('aria-label','Pause');this.last=performance.now();requestAnimationFrame(this.loop)}
 stop(){this.on=false}
 paused(){this.on=false;this.root.classList.add('paused');this.pp.innerHTML=PLAY;this.pp.setAttribute('aria-label','Play')}
 toggle(){if(this.on){this.held=true;this.paused()}else{this.held=false;if(this.t>=this.dur-.05)this.t=0;this.play()}}
 seek(t){this.t=cl(t,0,this.dur);this.frame(this.t);this.ui()}
 loop(n){if(!this.on)return;if(G.classList.contains('away')){this.on=false;return}
  const dt=Math.min(.1,(n-this.last)/1000);this.last=n;this.t+=dt;if(this.t>=this.dur){this.t=0;this.onLoop?.()}this.frame(this.t);this.ui();requestAnimationFrame(this.loop)}
}
const vis=(el,p,dy=14,sc=0,dx=0)=>{if(p<=.001){if(el.style.display!=='none')el.style.display='none';return}if(el.style.display==='none')el.style.display='';el.style.opacity=p;el.style.transform=`translate(${(1-p)*dx}px,${(1-p)*dy}px) scale(${1-(1-p)*sc})`};
const typed=(el,s,p,caret)=>{const v=s.slice(0,Math.round(s.length*cl(p)));if(el._v!==v){el.textContent=v;el._v=v}el.classList.toggle('caret',!!caret)};
const CUR='<div class="ripple" k="rip"></div><div class="cur" k="cur"><svg viewBox="0 0 22 28"><path d="M2 2v21l5.500-5 3.600 8 3.400-1.500-3.500-7.800H18z"/></svg></div>';

/* ---------- 1. demo video ---------- */
const DQ1=H('Magyarázd el röviden: mi az a fekete lyuk?','Explain briefly: what is a black hole?'),
 DA1=H('A fekete lyuk olyan sűrű térrész, ahonnan a gravitáció miatt még a fény sem tud kijutni. Általában akkor jön létre, amikor egy nagy tömegű csillag élete végén összeomlik.','A black hole is a region so dense that not even light can escape its gravity. It usually forms when a massive star collapses at the end of its life.'),
 DQ2=H('És ezt telefonról is folytathatom?','Can I continue this from my phone?'),
 DA2=H('Igen! A telefonod titkosítva kapcsolódik a gépedhez, a modell továbbra is ott fut. Mindkét képernyőn ugyanazt látod.','Yes! Your phone connects to your PC encrypted, and the model keeps running there. Both screens show the same chat.'),
 CODE='K7QM2XPA';
const demo={dur:27,
 chapters:[[0,H('Kérdezz a saját gépeden','Ask on your own PC')],[8.4,H('Csatlakozz telefonról','Connect from your phone')],[15.2,H('Élő szinkron, titkosítva','Live sync, encrypted')],[23,'NovaLLM']],
 html:html`<div class="d-bg"></div>
 <div class="win" k="pc" style="left:30px;top:70px;width:640px;height:440px"><div class="tb"><i></i><i></i><i></i>NovaLLM</div>
  <div class="d-side"><div class="nb">+ ${H('Új beszélgetés','New chat')}</div><div class="ch on">${H('Fekete lyukak','Black holes')}</div><div class="ch">${H('Receptötletek','Recipe ideas')}</div><div class="ch">${H('Python segítség','Python help')}</div><div class="ch">${H('Nyaralási terv','Holiday plan')}</div><div class="ch">${H('Levél a főnöknek','Email to my boss')}</div></div>
  <div class="d-main"><div class="d-bar"><span class="d-sel">llama3.1:8b ▾</span><span class="d-sel">${H('Gondolkodjon','Think first')}</span><span class="d-con" k="con">Connect</span></div>
   <div class="d-msgs"><div k="hello" style="margin:auto;text-align:center;font:600 20px var(--title);color:#a99ebc">${H('Min jár az eszed?',"What's on your mind?")}</div>
    <div class="u" k="u1">${DQ1}</div><div class="a" k="a1"><i class="st"></i><div><span k="a1t"></span><small k="a1s">llama3.1:8b · ${H('helyben, a gépeden','locally, on your PC')}</small></div></div>
    <div class="u" k="u2">${DQ2}</div><div class="a" k="a2"><i class="st"></i><div><span k="a2t"></span></div></div></div>
   <div class="d-comp"><span k="pcIn" data-ph="${H('Üzenet','Message')}"></span><i class="d-go" k="send"></i></div></div>
  <div class="modal" k="modal"><div k="mCode"><h4>${H('Csatlakozás másik eszközről','Connect another device')}</h4><p>${H('Írd be ezt a kódot a telefonodon','Type this code on your phone')}</p><div class="cd">K7QM 2XPA</div><p>${H('Egyszer használható · 10 percig él','Works once · lasts 10 minutes')}</p></div>
   <div k="mAsk"><h4>${H('Beengeded ezt az eszközt?','Let this device in?')}</h4><p>Chrome, Android</p><div class="bt"><span>${H('Nem','No')}</span><span class="y" k="allow">Allow</span></div></div></div></div>
 <div class="phone" k="ph" style="left:724px;top:74px"><div class="scr"><div class="notch"></div>
  <div class="p-gate" k="pg"><h5>${H('Írd be a kódot','Type the code')}</h5><p>${H('a gépedről','from your PC')}</p><div class="p-code" k="pcode">${'<b></b>'.repeat(8)}</div><p k="pmsg" style="margin:14px 0 0;color:#f8f1e7;min-height:30px"></p></div>
  <div class="p-chat" k="pch"><div class="u">${DQ1}</div><div class="a"><i class="st"></i><div>${DA1}</div></div><div class="u" k="pu2">${DQ2}</div><div class="a" k="pa2"><i class="st"></i><div k="pa2t"></div></div><div class="p-comp"><span k="phIn"></span><i></i></div></div>
  <div class="p-flash" k="pf"></div></div></div>
 <div class="tag" k="tag"><b k="tagN">1</b><span k="tagT"></span></div>
 <div class="endcard" k="end"><img src="${ICON}" alt=""><h3>NovaLLM</h3><p>${H('A te géped. A te MI-d. Bárhonnan.','Your PC. Your AI. From anywhere.')}</p></div>${CUR}`,
 cursor:[[0,[560,530]],[1,[560,530]],[3,'send'],[3.7,'send'],[8.2,[520,330]],[8.9,'con'],[13.9,'con'],[14.6,'allow'],[15.6,'allow'],[16.4,[600,440]],[27,[600,440]]],
 clicks:[3.15,9,14.75],
 cam:[[0,330,300,.9],[3.2,520,420,1],[4,420,380,.9],[8.2,420,330,.8],[8.9,600,170,1],[9.6,350,290,.8],[10.4,350,290,.8],[11,830,290,.35],[13.7,830,290,.35],[14.2,350,290,.8],[15.3,350,290,.8],[15.8,830,290,.35],[18.2,830,290,.35],[18.8,480,290,.2],[22.6,480,290,.2],[23,480,270,0]],
 curOn:t=>1-seg(t,22.6,23),
 render(t,k){
  vis(k.pc,eo(seg(t,0,.8)),30,.04);
  vis(k.hello,t<3.4?1:0,0);
  if(t<3.4)typed(k.pcIn,DQ1,seg(t,.9,3),t>.6);else typed(k.pcIn,'',0);
  vis(k.u1,t>=3.4?eo(seg(t,3.4,3.8)):0);vis(k.a1,t>=3.7?eo(seg(t,3.7,4.1)):0);k.a1.classList.toggle('live',t<8.2);
  typed(k.a1t,DA1,seg(t,4.6,8.2),t>4.6&&t<8.2);vis(k.a1s,t>=8.2?seg(t,8.2,8.6):0,4);
  k.con.classList.toggle('hit',t>=9&&t<9.5);
  vis(k.modal,t>=9.2&&t<15.3?Math.min(eo(seg(t,9.2,9.6)),1-seg(t,14.95,15.3)):0,0);vis(k.mCode,t<13.8?1:0,0);vis(k.mAsk,t>=13.8?eo(seg(t,13.8,14.1)):0,8,.05);
  const ph=eo(seg(t,10,11));k.ph.style.opacity=ph;k.ph.style.transform=`translateX(${(1-ph)*280}px) rotate(${(1-ph)*8}deg)`;
  vis(k.pg,t<15.3?1:0,0);vis(k.pch,t>=15.3?1:0,0);
  const n=Math.floor(seg(t,11.3,13.5)*8.999);[...k.pcode.children].forEach((b,i)=>{b.textContent=i<n?CODE[i]:'';b.className=i<n?'f':''});
  k.pmsg.textContent=t>=13.7?H('Megvan! Most nyomd meg az Allow gombot a gépen.','Found it! Now press Allow on your PC.'):'';
  k.pf.style.opacity=t>=15.2?1-seg(t,15.2,16.1):0;
  if(t>=16.2&&t<18.2)typed(k.phIn,DQ2,seg(t,16.3,18),true);else typed(k.phIn,'',0);
  vis(k.pu2,t>=18.2?eo(seg(t,18.2,18.6)):0);vis(k.u2,t>=18.4?eo(seg(t,18.4,18.8)):0);
  vis(k.pa2,t>=18.6?eo(seg(t,18.6,19)):0);vis(k.a2,t>=18.7?eo(seg(t,18.7,19.1)):0);k.a2.classList.toggle('live',t<22.4);k.pa2.classList.toggle('live',t<22.4);
  const p2=seg(t,19.2,22.4);typed(k.a2t,DA2,p2,p2>0&&p2<1);typed(k.pa2t,DA2,p2);
  const ci=t>=23?3:t>=15.2?2:t>=8.4?1:0,cs=[0,8.4,15.2,23][ci];k.tagN.textContent=ci<3?ci+1:'★';k.tagT.textContent=this.chapters[ci][1];vis(k.tag,ci<3?eo(seg(t,cs,cs+.5)):0,-10);
  const e=Math.min(eo(seg(t,23,23.8)),1-seg(t,26.4,27));vis(k.end,e,0,-.08)}
};

/* ---------- 2. install guide ---------- */
const STAR='radial-gradient(circle,#fff8ea 0 14%,#ffae57 34%,#ff5277 58%,#1d1530 60%)';
const SITE=(w,m)=>`<div class="site"><h6>NovaLLM</h6><p>${H('Helyi MI-csevegő a saját gépeden','Local AI chat on your own PC')}</p><div class="sb"><span${w}>${H('Letöltés Windowsra','Download for Windows')}</span><span${m}>${H('Letöltés Macre','Download for Mac')}</span></div></div>`;
const WIN={dur:31,
 steps:[[0,H('Kattints a „Letöltés Windowsra” gombra','Click “Download for Windows”'),H('A telepítő azonnal letöltődik, nem nyílik meg Drive vagy más oldal.','The installer downloads right away. No Drive or other page opens.')],
  [6.5,H('Nyisd meg a letöltött fájlt','Open the downloaded file'),H('A böngésző letöltései között: Fájl megnyitása. Vagy dupla kattintás rá a Letöltések mappában.','In your browser’s downloads: Open file. Or double-click it in your Downloads folder.')],
  [10,H('SmartScreen: További információ','SmartScreen: More info'),H('A telepítő nincs fizetős tanúsítvánnyal aláírva, ezért a Windows rákérdez. Ez normális.','The installer isn’t signed with a paid certificate, so Windows asks first. That’s normal.')],
  [14,H('Futtatás mindenképpen','Run anyway'),H('Ezzel engeded elindulni a telepítőt.','This lets the installer start.')],
  [18,H('Magától települ','It installs itself'),H('Nem kell hozzá rendszergazda és .NET sem. Parancsikont tesz az asztalra.','No admin rights or .NET needed. It puts a shortcut on your desktop.')],
  [24.5,H('Válaszd ki a motort','Pick your engine'),H('Első indításkor: Ollama, LM Studio vagy saját szerver. Kész is!','On first start: Ollama, LM Studio or your own server. Done!')]],
 html:html`<div class="os-bg w11"><div class="bloom"></div></div>
 <div class="dicon" style="left:18px;top:18px"><i style="background:linear-gradient(160deg,#e9f4ff,#a9cdf5)"></i>${H('Lomtár','Recycle Bin')}</div>
 <div class="dicon" k="dnova" style="left:18px;top:100px"><i style="background:${STAR}"></i>NovaLLM</div>
 <div class="ww" k="edge" style="left:120px;top:34px;width:720px;height:420px"><div class="wt"><span class="url">novallm.netlify.app</span><em>– ▢ ✕</em></div>${SITE(' class="g" k="bwin"','')}</div>
 <div class="flyout" k="fly" style="left:526px;top:70px"><div class="fl"><i class="fi"></i><div style="flex:1;min-width:0"><b>NovaLLM-Setup.msi</b><small k="flys"></small><div class="pb"><i k="flyb"></i></div><span class="op" k="fopen">${H('Fájl megnyitása','Open file')}</span></div></div></div>
 <div class="ss" k="ss" style="left:200px;top:62px;width:560px;height:360px"><h6>${H('A Windows megvédte a számítógépet','Windows protected your PC')}</h6><p>${H('A Microsoft Defender SmartScreen megakadályozta egy ismeretlen alkalmazás elindítását. Az alkalmazás futtatása kockázatot jelenthet a számítógépre.','Microsoft Defender SmartScreen prevented an unrecognized app from starting. Running this app might put your PC at risk.')}</p>
  <p k="more"><u>${H('További információ','More info')}</u></p><div k="det"><p>${H('Alkalmazás','App')}: NovaLLM-Setup.msi<br>${H('Kiadó: Ismeretlen kiadó','Publisher: Unknown publisher')}</p></div>
  <div class="sbar"><span k="run">${H('Futtatás mindenképpen','Run anyway')}</span><span>${H('Nem futtatom',"Don't run")}</span></div></div>
 <div class="ww inst" k="inst" style="left:290px;top:150px;width:380px;height:180px"><div class="wt">${H('NovaLLM telepítése','Installing NovaLLM')}<em>✕</em></div><div style="padding:16px 22px"><b k="instT"></b><div class="bar"><i k="instB"></i></div><small k="instS" style="color:#555"></small></div></div>
 <div class="ww dark" k="app" style="left:150px;top:40px;width:660px;height:400px"><div class="wt">NovaLLM<em>– ▢ ✕</em></div><div class="app0"><div class="sun"></div><h6>${H('Válaszd ki a motort','Pick your engine')}</h6><div class="opts"><span k="oll">Ollama</span><span>LM Studio</span><span>${H('Saját szerver','Own server')}</span></div></div></div>
 <div class="taskbar"><i class="win"></i><i></i><i class="edge"></i><i class="fold"></i><i class="nova" k="tnova"></i></div>${CUR}`,
 cursor:[[0,[700,470]],[.8,[700,470]],[2.2,'bwin'],[3.2,'bwin'],[6.9,'fopen'],[8.4,'fopen'],[11.4,'more'],[12.6,'more'],[14.8,'run'],[16,'run'],[17,[640,420]],[25.6,[640,420]],[27,'oll'],[31,'oll']],
 clicks:[2.4,7.7,12,15.2],
 cam:[[0,480,250,.3],[2,480,280,.6],[3,640,150,.9],[6.9,640,150,.9],[8.5,480,240,.3],[11,400,240,.7],[15,560,390,.8],[16.2,480,240,.4],[22.5,480,240,.4],[23,120,140,.6],[24,480,240,.3],[31,480,240,.3]],
 render(t,k){
  vis(k.edge,eo(seg(t,0,.6)),20);
  vis(k.fly,t>=2.6&&t<8.1?Math.min(eo(seg(t,2.6,2.9)),1-seg(t,7.8,8.1)):0,-10);
  const d=seg(t,2.9,5.6);k.flyb.style.width=d*100+'%';k.flys.textContent=d<1?Math.round(97*d)+' MB / 97 MB':H('Kész · 97 MB','Done · 97 MB');vis(k.fopen,t>=5.6?seg(t,5.6,5.9):0,4);
  vis(k.ss,t>=8.6&&t<15.7?Math.min(eo(seg(t,8.6,9)),1-seg(t,15.4,15.7)):0,30);vis(k.more,t<12.1?1:0,0);vis(k.det,t>=12.1?eo(seg(t,12.1,12.4)):0,6);vis(k.run,t>=12.1?eo(seg(t,12.1,12.4)):0,0);
  k.run.style.background=t>=15.2&&t<15.5?'#fff':'';k.run.style.color=t>=15.2&&t<15.5?'#0063b1':'';
  vis(k.inst,t>=16.2&&t<23.3?Math.min(eo(seg(t,16.2,16.6)),1-seg(t,23,23.3)):0,16,.05);
  const ip=seg(t,16.8,22.2);k.instB.style.width=ip*100+'%';k.instT.textContent=ip<1?H('Telepítés...','Installing...'):H('Kész!','Done!');k.instS.textContent=ip<.45?H('Fájlok másolása','Copying files'):ip<1?H('Parancsikon létrehozása','Creating shortcut'):H('A NovaLLM elindul','Starting NovaLLM');
  const dn=seg(t,22.4,23);k.dnova.style.opacity=dn;k.dnova.style.transform=`scale(${dn?back(dn):0})`;k.tnova.style.opacity=seg(t,23.4,23.8);
  vis(k.app,t>=23.6?eo(seg(t,23.6,24.2)):0,10,.08)}
};
const MAC={dur:32,
 steps:[[0,H('Kattints a „Letöltés Macre” gombra','Click “Download for Mac”'),H('A zip azonnal a Letöltések mappába kerül, nem nyílik meg Drive vagy más oldal.','The zip goes straight to your Downloads. No Drive or other page opens.')],
  [5.4,H('Csomagold ki','Unzip it'),H('Dupla kattintás a NovaLLM-Mac.zip fájlra a Letöltések mappában.','Double-click NovaLLM-Mac.zip in your Downloads folder.')],
  [9,H('Húzd az Alkalmazások közé','Drag it to Applications'),H('Fogd meg a NovaLLM.app-ot, és engedd el az Alkalmazások mappán.','Drag NovaLLM.app onto the Applications folder.')],
  [13.6,H('Első indítás: Kész','First start: Done'),H('Az app nincs fizetős tanúsítvánnyal aláírva, ezért a macOS elsőre letiltja. Kattints a Kész gombra.','The app isn’t signed with a paid certificate, so macOS blocks it the first time. Click Done.')],
  [18,H('Megnyitás mindenképpen','Open Anyway'),H('Rendszerbeállítások, Adatvédelem és biztonság, lent: Megnyitás mindenképpen. Ha kéri, add meg a jelszavad.','System Settings, Privacy & Security, at the bottom: Open Anyway. Enter your password if asked.')],
  [23.6,H('Kész, indul!','Done, it starts!'),H('A NovaLLM a háttérben fut (csillag a menüsorban), a felülete a böngészőben nyílik meg.','NovaLLM runs in the background (a star in the menu bar) and opens in your browser.')]],
 html:html`<div class="os-bg mac"></div>
 <div class="mbar"><svg viewBox="0 0 24 24" style="width:13px;height:13px;fill:#fff;stroke:none"><path d="M16.400 12.600c0-2.300 1.900-3.400 2-3.500-1.100-1.600-2.800-1.800-3.400-1.800-1.400-.1-2.800.9-3.500.9s-1.800-.9-3-.8C7 7.400 5.600 8.300 4.800 9.700c-1.700 2.900-.4 7.200 1.200 9.600.8 1.100 1.700 2.400 3 2.300 1.200 0 1.600-.8 3.100-.8s1.900.8 3.100.8c1.300 0 2.100-1.200 2.900-2.300.9-1.300 1.300-2.600 1.300-2.700 0 0-2.500-1-2.500-3.900zM14.100 5.800c.6-.8 1.100-1.900 1-3-.9 0-2.100.6-2.700 1.400-.6.700-1.100 1.800-1 2.800 1 .1 2.100-.5 2.700-1.200z"/></svg><b k="mApp">Safari</b><span>${H('Fájl','File')}</span><span>${H('Szerkesztés','Edit')}</span><span>${H('Nézet','View')}</span><div class="r"><i class="tray" k="tray"></i><span>14:55</span></div></div>
 <div class="mw" k="saf" style="left:110px;top:40px;width:740px;height:400px"><div class="mt"><i></i><i></i><i></i><span class="url">novallm.netlify.app</span></div>${SITE('',' class="g" k="bmac"').replace('class="site"','class="site" style="inset:30px 0 0"')}</div>
 <div class="mw" k="fin" style="left:150px;top:66px;width:620px;height:330px"><div class="mt"><i></i><i></i><i></i><span k="finT">${H('Letöltések','Downloads')}</span></div>
  <div class="fside"><div>AirDrop</div><div k="fApps">${H('Alkalmazások','Applications')}</div><div k="fDl" class="on">${H('Letöltések','Downloads')}</div><div>${H('Dokumentumok','Documents')}</div><div>${H('Asztal','Desktop')}</div></div>
  <div class="fmain" k="dlL"><div class="ficon" k="zip"><i class="zip"></i><span>NovaLLM-Mac.zip</span></div><div class="ficon" k="appf"><i class="appi"></i><span>NovaLLM.app</span></div></div>
  <div class="fmain" k="apL"><div class="ficon"><i style="background:radial-gradient(circle,#fff 0 30%,#2f9bff 32%)"></i><span>Safari</span></div><div class="ficon"><i style="background:linear-gradient(135deg,#ff5f6d,#ffc371)"></i><span>${H('Zene','Music')}</span></div><div class="ficon"><i style="background:linear-gradient(#8e8e93,#636366)"></i><span>${H('Rendszerbeállítások','System Settings')}</span></div><div class="ficon" k="appA"><i class="appi"></i><span>NovaLLM</span></div></div></div>
 <div class="dragi" k="drag"><i></i></div>
 <div class="alert" k="alert" style="left:345px;top:110px"><div class="ai2"></div><b>${H('A(z) „NovaLLM” nem lett megnyitva','“NovaLLM” Not Opened')}</b><p>${H('Az Apple nem tudta ellenőrizni, hogy a(z) „NovaLLM” mentes-e a rosszindulatú kódoktól.','Apple could not verify “NovaLLM” is free of malware that may harm your Mac.')}</p><div class="ab"><span class="k" k="done">${H('Kész','Done')}</span><span>${H('Áthelyezés a Kukába','Move to Trash')}</span></div></div>
 <div class="mw sset" k="set" style="left:110px;top:40px;width:740px;height:400px"><div class="mt"><i></i><i></i><i></i>${H('Rendszerbeállítások','System Settings')}</div>
  <div class="ssd"><div><i></i>${H('Általános','General')}</div><div><i></i>${H('Megjelenés','Appearance')}</div><div><i></i>${H('Értesítések','Notifications')}</div><div class="on"><i></i>${H('Adatvédelem és biztonság','Privacy & Security')}</div><div><i></i>${H('Asztal és Dock','Desktop & Dock')}</div></div>
  <div class="ssm"><h6>${H('Adatvédelem és biztonság','Privacy & Security')}</h6><div class="gl" style="width:62%"></div><div class="gl" style="width:84%"></div><div class="gl" style="width:48%"></div><p style="margin:22px 0 8px;font-weight:600">${H('Biztonság','Security')}</p>
   <div class="box"><div>${H('A(z) „NovaLLM” le lett tiltva a Mac védelme érdekében.','“NovaLLM” was blocked to protect your Mac.')}</div><span k="openAny">${H('Megnyitás mindenképpen','Open Anyway')}</span></div></div></div>
 <div class="mw dark" k="app" style="left:150px;top:52px;width:660px;height:380px"><div class="mt"><i></i><i></i><i></i><span class="url">NovaLLM</span></div><div class="app0" style="inset:30px 0 0"><div class="sun"></div><h6>${H('Válaszd ki a motort','Pick your engine')}</h6><div class="opts"><span k="oll">Ollama</span><span>LM Studio</span><span>${H('Saját szerver','Own server')}</span></div></div></div>
 <div class="dock"><i class="fd"></i><i class="sf"></i><i class="st" k="dset"></i><i class="bn" k="dnova"></i><i class="dl" k="ddl"></i></div>${CUR}`,
 cursor:[[0,[700,470]],[.8,[700,470]],[2.1,'bmac'],[3,'bmac'],[5.8,[500,300]],[7,'zip'],[8.4,'zip'],[10,'appf'],[10.5,'appf'],[12.4,'fApps'],[13,'fApps'],[14.4,'appA'],[15.2,'appA'],[17.1,'done'],[17.8,'done'],[18.6,[600,470]],[21.3,'openAny'],[22.6,'openAny'],[24,[600,470]],[27,'oll'],[32,'oll']],
 clicks:[2.3,7.35,7.6,10.4,12.6,14.6,14.85,17.4,22],
 cam:[[0,480,250,.3],[2,560,260,.8],[3,480,260,.4],[6.4,420,230,.6],[9.4,330,190,.7],[12.8,330,190,.7],[13.6,480,230,.5],[15.5,480,230,.5],[17,480,260,.7],[18.6,480,240,.3],[21,640,300,.8],[22.8,640,300,.8],[23.5,480,240,.3],[32,480,240,.3]],
 render(t,k){
  vis(k.saf,t<5.4?Math.min(eo(seg(t,0,.6)),1-seg(t,5,5.4)):0,20);
  const b=t>2.5&&t<4.6?Math.abs(Math.sin((t-2.5)*7))*(1-seg(t,2.5,4.6)):0;k.ddl.style.transform=`translateY(${-b*16}px)`;
  vis(k.fin,t>=5.4&&t<18.3?Math.min(eo(seg(t,5.6,6.1)),1-seg(t,18,18.3)):0,20,.05);
  const apps=t>=12.9;vis(k.dlL,apps?0:1,0);vis(k.apL,apps?eo(seg(t,12.9,13.3)):0,8);k.finT.textContent=apps?H('Alkalmazások','Applications'):H('Letöltések','Downloads');
  k.fApps.className=t>=12&&t<12.9?'hot':apps?'on':'';k.fDl.className=apps?'':'on';
  vis(k.zip,1,0);const ap=seg(t,7.9,8.4);k.appf.style.opacity=ap;k.appf.style.transform=`scale(${ap?back(ap):0})`;k.appf.style.visibility=t>=10.4&&t<12.9?'hidden':'visible';
  k.zip.classList.toggle('sel',t>=7.35&&t<8.4);k.appA.classList.toggle('sel',t>=14.6&&t<15.5);
  if(t>=10.4&&t<12.7){k.drag.style.opacity=1;k.drag.style.transform=`translate(${this.cx-28}px,${this.cy-28}px)`}else k.drag.style.opacity=0;
  vis(k.alert,t>=15.2&&t<17.8?Math.min(eo(seg(t,15.2,15.5)),1-seg(t,17.5,17.8)):0,-6,.12);
  k.dset.style.transform=`translateY(${t>18.1&&t<19.1?-Math.abs(Math.sin((t-18.1)*6.2))*14:0}px)`;
  vis(k.set,t>=18.6&&t<23.4?Math.min(eo(seg(t,18.6,19.2)),1-seg(t,23,23.4)):0,20,.04);k.openAny.className=t>=22?'k':'';
  k.mApp.textContent=t>=18.6&&t<23.4?H('Rendszerbeállítások','System Settings'):t>=5.4&&t<18.6?'Finder':t>=23.6?'NovaLLM':'Safari';
  const dn=seg(t,23.6,24.1);k.dnova.style.opacity=dn;k.dnova.style.transform=`translateY(${dn<1?-Math.sin(dn*Math.PI)*16:0}px)`;k.tray.style.opacity=seg(t,24,24.4);
  vis(k.app,t>=24.2?eo(seg(t,24.2,24.8)):0,10,.08)}
};
for(const s of[WIN,MAC])s.chapters=s.steps.map(x=>[x[0],x[1]]);

/* ---------- 3. blog ---------- */
const cover=(i,big)=>{const C=[['#ffae57','#ff5277','#8e5cff'],['#8e5cff','#4cc2ff','#ff5277'],['#ff5277','#ffae57','#6ee7a0'],['#6ee7a0','#8e5cff','#ffae57']][i%4],G2=[
 '<path d="M50 14l9 27h28l-23 17 9 27-23-17-23 17 9-27-23-17h28z"/>',
 '<rect x="18" y="30" width="64" height="40" rx="8"/><path d="M34 46h32M34 56h20"/>',
 '<rect x="22" y="22" width="56" height="56" rx="8"/><rect x="38" y="38" width="24" height="24"/><path d="M38 12v10M62 12v10M38 78v10M62 78v10M12 38h10M12 62h10M78 38h10M78 62h10"/>',
 '<rect x="32" y="12" width="36" height="76" rx="9"/><path d="M45 78h10"/><path d="M50 30v22M42 44l8 8 8-8"/>'][i%4];
 return`<div class="cv" style="background:radial-gradient(55% 75% at 12% 10%,${C[0]}cc,transparent 70%),radial-gradient(50% 70% at 95% 100%,${C[1]}bb,transparent 70%),radial-gradient(35% 50% at 55% 55%,${C[2]}77,transparent 75%),#140e22">
 <svg viewBox="0 0 100 100" style="position:absolute;left:50%;top:50%;width:${big?'34%':'30%'};transform:translate(-50%,-50%);fill:none;stroke:#fff8ea;stroke-width:3.2;opacity:.92;filter:drop-shadow(0 6px 18px rgba(0,0,0,.35))">${G2}</svg></div>`};
const POSTS=[
 {d:'2026-12-18',m:5,tag:H('Alapok','Basics'),t:H('Mi az a helyi MI, és miért jó, ha a saját gépeden fut?','What is local AI, and why run it on your own PC?'),
  x:H('A kérdéseid nem mennek fel a felhőbe, nincs előfizetés, és internet nélkül is működik. Mutatjuk, mi az ára.','Your questions never go to the cloud, there is no subscription, and it works offline. Here is the catch.'),
  b:H(`<p>Amikor egy online MI-csevegőt használsz, minden kérdésed egy távoli szerverre megy, és ott születik meg a válasz. A helyi MI ezt megfordítja: a nyelvi modell a <strong>te gépeden</strong> fut, és a válasz is ott készül.</p>
<h2>Mit jelent az, hogy „helyi”?</h2><p>Egy nyelvi modell (LLM) lényegében egy nagy fájl, néhány gigabájtnyi „tudással”. Egy futtatómotor, például az Ollama vagy az LM Studio, betölti a memóriába, és a videokártyád vagy a processzorod számolja ki a válaszokat. A NovaLLM ehhez ad szép felületet, memóriát, felolvasást, és azt, hogy a telefonodról is elérd.</p>
<h2>Miért jó?</h2><ul><li><strong>Adatvédelem:</strong> a beszélgetéseid a gépeden maradnak.</li><li><strong>Nincs előfizetés:</strong> a modell letöltése után nem fizetsz kérdésenként.</li><li><strong>Internet nélkül is megy:</strong> a modellnek nem kell net. Azonos Wi-Fin a telefonos eléréshez sem.</li><li><strong>Te választasz:</strong> több modellt is kipróbálhatsz, és bármikor válthatsz.</li></ul>
<h2>Mi a hátránya?</h2><p>A helyi modellek általában kisebbek, mint a nagy felhős szolgáltatások mögöttiek, így a nagyon bonyolult feladatoknál gyengébbek lehetnek. Kell hozzá elég memória, és az első modell letöltése több gigabájt.</p>
<blockquote>Ökölszabály: hétköznapi kérdésekre, szövegírásra, összefoglalásra és kódolási segítségre egy 7–8 milliárd paraméteres modell már jól használható.</blockquote>
<p>Hogy melyik modell fér el a gépeden, arról külön cikkben írunk.</p>`,
`<p>When you use an online AI chat, every question goes to a remote server and the answer is made there. Local AI turns this around: the language model runs on <strong>your own computer</strong>, and the answer is made there too.</p>
<h2>What does “local” mean?</h2><p>A language model (LLM) is basically a big file holding a few gigabytes of “knowledge”. An engine such as Ollama or LM Studio loads it into memory, and your graphics card or processor works out the answers. NovaLLM gives it a beautiful interface, memory, read-aloud, and lets you reach it from your phone.</p>
<h2>Why is it good?</h2><ul><li><strong>Privacy:</strong> your chats stay on your PC.</li><li><strong>No subscription:</strong> once the model is downloaded, you don’t pay per question.</li><li><strong>Works offline:</strong> the model needs no internet. On the same Wi-Fi, neither does your phone.</li><li><strong>Your choice:</strong> try several models and switch any time.</li></ul>
<h2>What’s the catch?</h2><p>Local models are usually smaller than the ones behind big cloud services, so they can be weaker at very hard tasks. You need enough memory, and the first model download is several gigabytes.</p>
<blockquote>Rule of thumb: for everyday questions, writing, summaries and coding help, a 7–8 billion parameter model is already very usable.</blockquote>
<p>Which model fits your PC? That has its own article.</p>`)},
 {d:'2026-12-16',m:4,tag:H('Útmutató','Guide'),t:H('Ollama vagy LM Studio: melyiket válaszd?','Ollama or LM Studio: which one?'),
  x:H('A NovaLLM mindkettővel működik. Megmutatjuk a különbséget, és hogy melyik kinek való.','NovaLLM works with both. Here is the difference and who each one suits.'),
  b:H(`<p>A NovaLLM nem maga futtatja a modelleket, hanem egy <strong>motorhoz</strong> kapcsolódik. Kettőt ismer beépítve, és ezeken kívül bármilyen OpenAI-kompatibilis szerverhez is tud csatlakozni.</p>
<h2>Ollama</h2><ul><li>Kicsi program, a háttérben fut, nincs nagy saját felülete.</li><li>Modellt letölthetsz egy paranccsal, például <code>ollama pull llama3.1</code>, vagy egyszerűen a NovaLLM modellkönyvtárából.</li><li>Alapértelmezett címe: <code>http://localhost:11434</code>.</li><li>Windowsra, Macre és Linuxra is van.</li></ul>
<h2>LM Studio</h2><ul><li>Grafikus alkalmazás, saját modellböngészővel.</li><li>A beépített helyi szervert be kell kapcsolni a fejlesztői (Developer) lapon. Alapértelmezett címe: <code>http://localhost:1234</code>.</li><li>Macen M-sorozatú (Apple Silicon) gép kell hozzá.</li></ul>
<h2>Melyiket?</h2><div class="tw"><table><tr><th>Ha ez a fontos</th><th>Válaszd</th></tr><tr><td>Legyen egyszerű, és fusson csendben a háttérben</td><td>Ollama</td></tr><tr><td>Szeretnél böngészni a modellek között egy felületen</td><td>LM Studio</td></tr><tr><td>Már van saját szervered</td><td>Saját szerver (OpenAI-kompatibilis)</td></tr></table></div>
<p>Az első indításkor a NovaLLM megkérdezi, melyiket használod, és ha még nincs fent egyik sem, megmutatja, honnan töltheted le.</p>`,
`<p>NovaLLM doesn’t run models itself. It connects to an <strong>engine</strong>. It knows two out of the box, and it can also connect to any OpenAI-compatible server.</p>
<h2>Ollama</h2><ul><li>A small program that runs in the background, with no big interface of its own.</li><li>Download a model with one command, for example <code>ollama pull llama3.1</code>, or straight from NovaLLM’s model library.</li><li>Default address: <code>http://localhost:11434</code>.</li><li>Available for Windows, Mac and Linux.</li></ul>
<h2>LM Studio</h2><ul><li>A desktop app with its own model browser.</li><li>Turn on its local server on the Developer tab. Default address: <code>http://localhost:1234</code>.</li><li>On a Mac it needs Apple Silicon (an M-series chip).</li></ul>
<h2>Which one?</h2><div class="tw"><table><tr><th>If this matters most</th><th>Pick</th></tr><tr><td>Keep it simple and quiet in the background</td><td>Ollama</td></tr><tr><td>Browse models in a visual app</td><td>LM Studio</td></tr><tr><td>You already run your own server</td><td>Own server (OpenAI-compatible)</td></tr></table></div>
<p>On first start NovaLLM asks which one you use, and if you have neither yet, it shows you where to get them.</p>`)},
 {d:'2026-12-12',m:6,tag:H('Hardver','Hardware'),t:H('Melyik modell fut el a gépemen?','Which model will run on my PC?'),
  x:H('Egy egyszerű táblázat videokártya- és memóriaméret szerint, meg néhány jó kezdő modell.','A simple table by graphics card and memory size, plus a few good starter models.'),
  b:H(`<p>A legfontosabb szabály: a modellnek <strong>bele kell férnie a memóriába</strong>. Windowson ez általában a videokártya saját memóriája (VRAM), M-sorozatú Macen a közös (unified) memória.</p>
<h2>Gyors számolás</h2><p>A legtöbben 4 bitesre tömörített (kvantált) modelleket használnak. Ezeknél nagyjából <strong>milliárd paraméterenként 0,6 GB</strong> kell, plusz 1–2 GB a beszélgetésnek. Ez ökölszabály, modellenként kicsit eltér.</p>
<div class="tw"><table><tr><th>Modellméret</th><th>Kb. memória</th><th>Kinek való</th></tr><tr><td>3–4 milliárd</td><td>3 GB</td><td>Gyengébb laptop, gyors válaszok</td></tr><tr><td>7–8 milliárd</td><td>5–6 GB</td><td>8 GB-os videokártya, 16 GB-os Mac</td></tr><tr><td>12–14 milliárd</td><td>9–10 GB</td><td>12 GB-os videokártya, 16–24 GB-os Mac</td></tr><tr><td>27–32 milliárd</td><td>17–20 GB</td><td>24 GB-os videokártya, 32 GB-os Mac</td></tr><tr><td>70 milliárd</td><td>40 GB felett</td><td>Csak nagyon erős gépen</td></tr></table></div>
<h2>Mi van, ha nem fér bele?</h2><p>Akkor a motor a modell egy részét a processzorra és a rendes memóriára teszi. Működik, csak jóval lassabb. Tipp: a NovaLLM <strong>This PC</strong> lapján (Ctrl+P) élőben látod a memóriát és az NVIDIA videokártya terhelését, így rögtön kiderül, mennyi a szabad hely.</p>
<h2>Jó kezdő modellek</h2><ul><li><strong>Általános csevegésre:</strong> Llama 3.1 8B, Qwen 2.5 7B vagy Gemma 3 4B/12B.</li><li><strong>Kódoláshoz:</strong> Qwen 2.5 Coder 7B.</li><li><strong>Gyenge gépre:</strong> egy 3–4 milliárdos modell.</li></ul>
<p>Új modellek folyamatosan jelennek meg. A NovaLLM modellkönyvtárában a beépített listából választhatsz, vagy beírhatod bármelyik modell nevét.</p>`,
`<p>The golden rule: the model has to <strong>fit in memory</strong>. On Windows that is usually your graphics card’s own memory (VRAM). On an Apple Silicon Mac it is the shared (unified) memory.</p>
<h2>Quick maths</h2><p>Most people use models compressed (quantized) to 4 bits. These need roughly <strong>0.6 GB per billion parameters</strong>, plus 1–2 GB for the conversation. It’s a rule of thumb and varies a little by model.</p>
<div class="tw"><table><tr><th>Model size</th><th>Approx. memory</th><th>Good for</th></tr><tr><td>3–4 billion</td><td>3 GB</td><td>Lighter laptops, fast answers</td></tr><tr><td>7–8 billion</td><td>5–6 GB</td><td>8 GB GPU, 16 GB Mac</td></tr><tr><td>12–14 billion</td><td>9–10 GB</td><td>12 GB GPU, 16–24 GB Mac</td></tr><tr><td>27–32 billion</td><td>17–20 GB</td><td>24 GB GPU, 32 GB Mac</td></tr><tr><td>70 billion</td><td>over 40 GB</td><td>Only very powerful machines</td></tr></table></div>
<h2>What if it doesn’t fit?</h2><p>Then the engine puts part of the model on the processor and normal memory. It works, just much slower. Tip: NovaLLM’s <strong>This PC</strong> page (Ctrl+P) shows memory and NVIDIA GPU load live, so you see how much room is left.</p>
<h2>Good starter models</h2><ul><li><strong>General chat:</strong> Llama 3.1 8B, Qwen 2.5 7B or Gemma 3 4B/12B.</li><li><strong>Coding:</strong> Qwen 2.5 Coder 7B.</li><li><strong>Weaker PCs:</strong> a 3–4 billion parameter model.</li></ul>
<p>New models come out all the time. In NovaLLM’s model library you can pick from the built-in list or type any model’s name.</p>`)},
 {d:'2026-12-09',m:4,tag:H('Funkció','Feature'),t:H('Így éred el a gépedet telefonról, biztonságosan','Reach your PC from your phone, safely'),
  x:H('Egy nyolckarakteres kód, egy kattintás a gépen, és kész. Elmondjuk azt is, mi történik a háttérben.','An eight-character code, one click on your PC, done. And what happens behind the scenes.'),
  b:H(`<p>A NovaLLM-mel a telefonodról, tabletedről vagy egy másik gépről is beszélgethetsz a saját gépeden futó modellekkel. Ehhez semmit sem kell telepíteni, elég egy böngésző.</p>
<h2>Három lépés</h2><ol><li>A NovaLLM-ben nyomd meg a <strong>Connect</strong> gombot, és kapcsold be az <strong>Allow connections</strong> kapcsolót. Megjelenik egy 8 karakteres kód.</li><li>A másik eszközön nyisd meg ezt a weboldalt, és írd be a kódot.</li><li>A gépeden nyomd meg az <strong>Allow</strong> gombot. Kész.</li></ol>
<p>A kód egyszer használható, és 10 percig él. Ha bepipálod, hogy a böngésző emlékezzen a gépre, legközelebb egy gombnyomással csatlakozol.</p>
<h2>Mennyire biztonságos?</h2><ul><li>Interneten át az üzenetek ingyenes nyilvános közvetítőkön mennek át, de <strong>végponttól végpontig titkosítva</strong> (ECDH P-256, AES-256-GCM). A közvetítő nem tudja elolvasni őket, csak azt látja, mikor és milyen IP-címekről beszél egymással két eszköz.</li><li>Azonos Wi-Fin közvetlenül a gépedhez kapcsolódsz. Ez sima http, nincs titkosítva: otthoni hálózaton rendben van, nyilvános Wi-Fin ne használd.</li><li>Aki csatlakozott, minden beszélgetésedet látja. A Connect lapon bármikor eltávolíthatod.</li></ul>
<blockquote>Ha a Windows tűzfala rákérdez, a „Magánhálózatok” lehetőséget engedélyezd.</blockquote>`,
`<p>With NovaLLM you can chat with the models on your own PC from your phone, tablet or another computer. Nothing to install, just a browser.</p>
<h2>Three steps</h2><ol><li>In NovaLLM, press <strong>Connect</strong> and turn on <strong>Allow connections</strong>. An 8-character code appears.</li><li>On the other device, open this website and type the code.</li><li>On your PC, press <strong>Allow</strong>. Done.</li></ol>
<p>The code works once and lasts 10 minutes. Tick “remember this PC” and next time you connect with one tap.</p>
<h2>How safe is it?</h2><ul><li>Over the internet, messages pass through free public relays, but <strong>encrypted end to end</strong> (ECDH P-256, AES-256-GCM). The relay can’t read them. It only sees when two devices talk, and from which IP addresses.</li><li>On the same Wi-Fi you connect straight to your PC. That is plain http without encryption: fine at home, avoid it on public Wi-Fi.</li><li>Anyone connected sees all your chats. You can remove devices on the Connect page any time.</li></ul>
<blockquote>If Windows Firewall asks, allow “Private networks”.</blockquote>`)}
];
const fmtD=d=>new Date(d+'T12:00:00').toLocaleDateString(hu?'hu-HU':'en-GB',{year:'numeric',month:'long',day:'numeric'});
const ARW='<svg viewBox="0 0 24 24"><path d="M5 12h14M13 6l6 6-6 6"/></svg>';
$('#posts').innerHTML=POSTS.map((p,i)=>`<button class="post rv${i===0||i===3?' wide':''}" style="--d:${(i%2)*.12}s" data-p="${i}"><div class="cov">${cover(i,i===0||i===3)}</div><div class="bd"><div class="meta"><em>${esc(p.tag)}</em><span>${p.m} ${tx('min')}</span></div><h3>${esc(p.t)}</h3><p>${esc(p.x)}</p><span class="more">${tx('read')} ${ARW}</span></div></button>`).join('');
if(!noIO){const io=new IntersectionObserver(es=>{for(const e of es)if(e.isIntersecting){e.target.classList.add('in');io.unobserve(e.target);setTimeout(()=>e.target.classList.add('rd'),1900)}},{root:G,threshold:.12});document.querySelectorAll('#posts .rv').forEach(e=>io.observe(e))}
const R=$('#reader'),RS=R.querySelector('.sh');let lastFocus=null;
$('#posts').onclick=e=>{const b=e.target.closest('[data-p]');if(b)openPost(+b.dataset.p)};
function openPost(i){const p=POSTS[i];lastFocus=document.activeElement;$('#rTitle').textContent=p.tag;
 $('#rBody').innerHTML=`<div class="cov">${cover(i,true)}</div><article><div class="meta"><em>${esc(p.tag)}</em><span>${fmtD(p.d)}</span><span>${p.m} ${tx('min')}</span></div><h1>${esc(p.t)}</h1>${p.b}</article>`;
 [...$('#rBody article').children].forEach((c,k)=>c.style.setProperty('--k',Math.min(k,12)));RS.scrollTop=0;R.classList.add('open');R.setAttribute('aria-hidden','false');setTimeout(()=>$('#rClose').focus({preventScroll:true}),50)}
function closePost(){if(!R.classList.contains('open'))return;R.classList.remove('open');R.setAttribute('aria-hidden','true');lastFocus?.focus?.({preventScroll:true})}
$('#rClose').onclick=closePost;R.onclick=e=>{if(e.target===R)closePost()};
RS.addEventListener('scroll',()=>{const m=RS.scrollHeight-RS.clientHeight;R.querySelector('.rp').style.width=(m>0?RS.scrollTop/m*100:0)+'%'},{passive:true});

/* ---------- 4. download: direct, without Drive ---------- */
function direct(u){let m=u.match(/drive\.google\.com\/(?:file\/d\/|open\?id=|uc\?(?:[^#]*&)?id=)([\w-]{20,})/)||u.match(/drive\.usercontent\.google\.com\/[^#]*[?&]id=([\w-]{20,})/);
 if(m)return'https://drive.usercontent.google.com/download?id='+m[1]+'&export=download&confirm=t';
 if(/dropbox\.com\//.test(u))return u.replace(/([?&])dl=0/,'$1dl=1').replace(/^(?!.*[?&]dl=1)(.*)$/,(s)=>s+(s.includes('?')?'&':'?')+'dl=1');
 return u}
const NAMES={win:'NovaLLM-Setup.msi',mac:'NovaLLM-Mac.zip'};
let dtT;const dtoast=(s,err)=>{const e=$('#dtoast');e.classList.toggle('err',!!err);e.lastElementChild.textContent=s;e.classList.add('on');clearTimeout(dtT);dtT=setTimeout(()=>e.classList.remove('on'),5200)};
async function download(os,btn){const url=direct(DOWNLOADS[os]),abs=new URL(url,location.href),same=abs.origin===location.origin&&/^https?:/.test(location.protocol);
 btn.classList.remove('done');btn.classList.add('ing');
 if(same){try{const r=await fetch(abs,{method:'HEAD',cache:'no-store'});const ct=r.headers.get('content-type')||'';if(!r.ok||ct.includes('text/html')){btn.classList.remove('ing');dtoast(tx('dlMissing'),true);return}}catch(e){}}
 const a=document.createElement('a');a.href=abs.href;if(same||abs.protocol==='file:')a.download=NAMES[os];a.rel='noopener';a.style.display='none';document.body.append(a);a.click();a.remove();
 setTimeout(()=>{btn.classList.remove('ing');btn.classList.add('done')},1400);dtoast(tx('dlStart'));
 if(!bare){setOS(os);setTimeout(()=>{goTo('#tut');tutP.held=false;tutP.seek(0);tutP.play()},900)}}
document.querySelectorAll('.dlb').forEach(b=>{b.href=direct(DOWNLOADS[b.dataset.os]);b.addEventListener('click',e=>{e.preventDefault();download(b.dataset.os,b)})});

/* ---------- starting the players ---------- */
const demoP=new Player($('#demoP'),$('#demoS')),tutP=new Player($('#tutP'),$('#tutS'));
const slist=$('#slist'),tabs=[...document.querySelectorAll('.tab')],pill=$('.pill2');
function setOS(os){const sc=os==='mac'?MAC:WIN;tabs.forEach(t=>t.setAttribute('aria-selected',t.dataset.os===os));
 const on=tabs.find(t=>t.dataset.os===os);requestAnimationFrame(()=>{pill.style.width=on.offsetWidth+'px';pill.style.transform=`translateX(${on.offsetLeft-5}px)`});
 slist.innerHTML=sc.steps.map((s,i)=>`<li data-i="${i}"><span><b>${esc(s[1])}</b>${esc(s[2])}</span></li>`).join('');
 tutP.onChap=ci=>[...slist.children].forEach((li,i)=>{li.classList.toggle('on',i===ci);li.classList.toggle('ok',i<ci)});tutP.load(sc)}
slist.onclick=e=>{const li=e.target.closest('li');if(!li)return;const sc=tutP.steps;tutP.seek(sc[+li.dataset.i][0]+.01);if(!tutP.on){tutP.held=false;tutP.play()}};
tabs.forEach(t=>t.onclick=()=>{tutP.held=false;setOS(t.dataset.os)});
addEventListener('resize',()=>{const on=tabs.find(t=>t.getAttribute('aria-selected')==='true');if(on){pill.style.width=on.offsetWidth+'px';pill.style.transform=`translateX(${on.offsetLeft-5}px)`}});
demoP.load(demo);setOS(/Macintosh|Mac OS X/.test(navigator.userAgent)&&!/iPhone|iPad/.test(navigator.userAgent)?'mac':'win');
if(noIO){demoP.vis=tutP.vis=true}
window.__nova={demoP,tutP,setOS};new MutationObserver(()=>{if(!G.classList.contains('away'))for(const p of[demoP,tutP])if(p.vis&&!p.held)p.play()}).observe(G,{attributes:true,attributeFilter:['class']});

/* ---------- after a while it scrolls down to the video by itself ---------- */
let touched=false;const mark=()=>touched=true;
['wheel','touchstart','pointerdown'].forEach(e=>G.addEventListener(e,mark,{passive:true}));addEventListener('keydown',mark);
function autoScroll(){if(bare||touched||G.classList.contains('away')||G.scrollTop>40||$('#codeIn').value||!$('#paired').hidden||pairing)return;
 if(document.hidden){document.addEventListener('visibilitychange',()=>setTimeout(autoScroll,3500),{once:true});return}
 goTo('#demo');setTimeout(()=>{demoP.held=false;demoP.seek(0);demoP.play()},700)}
if(!bare)setTimeout(autoScroll,7000);
})();
