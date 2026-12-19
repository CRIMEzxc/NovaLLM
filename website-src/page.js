'use strict';
/* The app must have the same list: Remote/RemoteHub.cs, Brokers */
const RELAYS=window.NOVA_RELAYS||['wss://broker.emqx.io:8084/mqtt','wss://broker.hivemq.com:8884/mqtt'];
const LAN=!!window.NOVA_LAN,LOCAL=!!window.NOVA_LOCAL,$=s=>document.querySelector(s),enc=new TextEncoder(),dec=new TextDecoder(),sleep=ms=>new Promise(r=>setTimeout(r,ms));
const calm=matchMedia('(prefers-reduced-motion:reduce)').matches;

/* ==================== texts ==================== */
const HU={get:'Töltsd le a NovaLLM-et',getp:'Ingyenes. A saját gépeden futó MI-modellekkel beszélgethetsz vele.',win:'Letöltés Windowsra',winp:'Windows 10 és 11, 64 bites, 97 MB',mac:'Letöltés Macre',macp:'macOS 14 vagy újabb, 96 MB',getn:'A modellek futtatásához Ollama vagy LM Studio is kell. A NovaLLM megmutatja, honnan töltheted le.',title:'Írd be a kódot a gépedről',lead:'Nyisd meg a NovaLLM-et a számítógépeden, nyomd meg a Connect gombot, és írd be a nyolc karaktert, amit mutat.',forget:'Gép elfelejtése',keep:'Emlékezzen erre a gépre ez a böngésző',how:'Így működik',
s1:'Nyomd meg a Connect gombot',s1p:'A NovaLLM jobb felső sarkában. Kapsz egy kódot, ami egyszer használható és tíz percig él.',s2:'Írd be itt',s2p:'Bármilyen telefonon vagy gépen. Nem kell telepíteni semmit, nem kell fiók, és ingyenes.',s3:'Engedélyezd a gépen',s3p:'A NovaLLM megkérdez, mielőtt beenged egy új eszközt. Utána mindkét képernyőn ugyanazok a beszélgetések látszanak, élőben.',
new:'Új beszélgetés',think:'Gondolkodjon',lost:'Megszakadt a kapcsolat. Újrapróbálom...',safeR:'Az üzeneteid egy ingyenes nyilvános közvetítőn mennek át, de a böngésződben titkosítjuk őket, és csak a saját géped tudja elolvasni. A közvetítő annyit lát, hogy két eszköz mikor beszél egymással és milyen címről.',safeL:'Közvetlenül a gépedhez kapcsolódsz a saját hálózatodon. Semmi nem megy ki az internetre.',
find:'Keresem a géped...',wait:'Megvan! Most nyomd meg az Allow gombot a gépeden.',deny:'A gépen elutasították a csatlakozást.',none:'Nem találok gépet ezzel a kóddal. Nézd meg, hogy a NovaLLM-ben nyitva van-e a Connect ablak, és nem járt-e le a kód.',net:'Nem érem el a közvetítőt. Ellenőrizd az internetkapcsolatot.',badcode:'Ez a kód nem jó vagy már lejárt. Nézd meg a gépen az aktuálisat.',gone:'Ez a gép már nem engedi be ezt a böngészőt. Kérj új kódot.',asleep:'A géped most nem válaszol. Fut rajta a NovaLLM, és be van kapcsolva a csatlakozás? Ha ott eltávolították ezt a böngészőt, kérj új kódot.',old:'Ez a böngésző nem tud titkosítani ezen a címen. Nyisd meg https címről.',
open:'Csatlakozás ehhez: ',hello:'Min jár az eszed?',msg:'Üzenet',off:'nem fut',ready:'modell kész',copy:'Másolás',copied:'Másolva',thinking:'Gondolkodom...',thought:'Gondolatmenet',warm:'Bemelegítek...',del:'Koppints újra a törléshez',pic:'kép',nomodel:'Nincs modell'};
const EN={safeR:'Your messages pass through a free public relay, but they are encrypted in your browser and only your own PC can read them. All the relay sees is when two devices talk, and from which address.',safeL:'You are connecting straight to your PC on your own network. Nothing goes out to the internet.',
find:'Looking for your PC...',wait:'Found it! Now press Allow on your PC.',deny:'The connection was refused on the PC.',none:'No PC answers to this code. Check that the Connect window is open in NovaLLM and that the code has not run out.',net:'The relay cannot be reached. Check your internet connection.',badcode:'This code is wrong or has run out. Check the current one on your PC.',gone:'This PC no longer lets this browser in. Ask for a new code.',asleep:'Your PC is not answering. Is NovaLLM open there, with connections turned on? If this browser was removed there, ask for a new code.',old:'This browser cannot encrypt on this address. Open the page from an https address.',
open:'Connect to ',hello:"What's on your mind?",msg:'Message',off:'is off',ready:'models ready',copy:'Copy',copied:'Copied',thinking:'Thinking...',thought:'Thought process',warm:'Warming up...',del:'Tap again to delete',pic:'picture',nomodel:'No model'};
const hu=(navigator.language||'').toLowerCase().startsWith('hu'),T=k=>(hu?HU:EN)[k];
if(hu){document.documentElement.lang='hu';document.querySelectorAll('[data-t]').forEach(e=>e.textContent=HU[e.dataset.t])}
$('#safe').textContent=T(LAN?'safeL':'safeR');$('#text').placeholder=T('msg');
let toastT;const toast=t=>{const e=$('#toast');e.textContent=t;e.classList.add('on');clearTimeout(toastT);toastT=setTimeout(()=>e.classList.remove('on'),2800)};

/* ==================== the star in the sky ==================== */
const sky=(()=>{
 const cv=$('#sky'),g=cv.getContext('2d');let w,h,dpr,stars=[],dust=[],charge=0,want=0,flash=0,live=0,liveWant=0,small=0,smallWant=0,t=0,last=0,born=calm?1:0;
 const rnd=(a=>()=>{a=a*16807%2147483647;return a/2147483647})(4711),C=['255,235,196','255,174,87','255,82,119','142,92,255'];
 for(let i=0;i<170;i++)stars.push([rnd(),rnd(),.4+rnd()**5*1.5,.15+rnd()*.5]);
 for(let i=0;i<150;i++)dust.push({a:rnd()*6.283,r:.5+rnd()*.95,s:.6+rnd()**3*1.8,v:.08+rnd()*.2,c:C[i%4],k:rnd()});
 const size=()=>{dpr=Math.min(devicePixelRatio||1,2);w=innerWidth;h=innerHeight;cv.width=w*dpr;cv.height=h*dpr};size();addEventListener('resize',()=>{size();if(calm)draw(0)});
 const spark=(L,W,k)=>{g.beginPath();g.moveTo(L,0);g.quadraticCurveTo(k*1.9,k,0,W);g.quadraticCurveTo(-k*1.9,k,-L,0);g.quadraticCurveTo(-k*1.9,-k,0,-W);g.quadraticCurveTo(k*1.9,-k,L,0);g.fill()};
 function draw(dt){
  t+=dt;born=Math.min(1,born+dt/1.9);charge+=(want-charge)*Math.min(1,dt*4);live+=(liveWant-live)*Math.min(1,dt*3);small+=(smallWant-small)*Math.min(1,dt*2.5);flash=Math.max(0,flash-dt*1.3);
  g.setTransform(dpr,0,0,dpr,0,0);g.clearRect(0,0,w,h);const bE=1-(1-born)**3;g.globalAlpha=Math.min(1,born*1.6);
  const side=w>820&&smallWant&&!$('#app').classList.contains('noside')?145:0;
  const x=w/2+side*small,y=h*.235-($('#app').classList.contains('away')?$('#gate').scrollTop:0),R=Math.min(w*.42,h*.2)*(1-.1*small)*(.25+.75*bE),show=$('#app').classList.contains('away')||!msgsShown();
  // nebula
  for(const [cx,cy,r,c,a] of[[w*.88,-h*.05,Math.max(w,h)*.62,C[3],.2],[w*.3,h*1.1,Math.max(w,h)*.5,C[2],.11]]){const q=g.createRadialGradient(cx+Math.sin(t*.05)*40,cy,0,cx,cy,r);q.addColorStop(0,`rgba(${c},${a})`);q.addColorStop(1,`rgba(${c},0)`);g.fillStyle=q;g.fillRect(0,0,w,h)}
  for(const s of stars){g.fillStyle=`rgba(248,241,231,${s[3]*(.8+.2*Math.sin(t*1.5+s[0]*90))})`;g.beginPath();g.arc(s[0]*w,s[1]*h,s[2],0,7);g.fill()}
  if(!show)return;
  g.save();g.translate(x,y);
  const P=1+charge*.35+live*.15+Math.sin(t*1.3)*.03+flash*1.5,q=g.createRadialGradient(0,0,0,0,0,R*1.25*P);
  q.addColorStop(0,`rgba(${C[0]},.95)`);q.addColorStop(.13,`rgba(${C[1]},${.5+charge*.25})`);q.addColorStop(.38,`rgba(${C[2]},${.2+charge*.18})`);q.addColorStop(.7,`rgba(${C[3]},.09)`);q.addColorStop(1,`rgba(${C[3]},0)`);
  g.fillStyle=q;g.beginPath();g.arc(0,0,R*1.25*P,0,7);g.fill();
  // every typed character pulls the dust closer
  for(const d of dust){const k=charge+live*.4,a=d.a+t*d.v*(1+k*5),r=R*d.r*(1.9-charge*1.15)+Math.sin(t+d.k*9)*4,e=.05+.1*k;g.strokeStyle=`rgba(${d.c},${.22+k*.6})`;g.lineWidth=d.s;g.lineCap='round';g.beginPath();g.ellipse(0,0,r,r*.62,-.5,a-e,a);g.stroke()}
  for(let i=0;i<3;i++){const k=(t*.5+i/3)%1,a=(1-k)*.5*Math.max(live,0);if(a>.01){g.strokeStyle=`rgba(${C[1+i%2]},${a})`;g.lineWidth=2;g.beginPath();g.arc(0,0,R*(.2+k*1.2),0,7);g.stroke()}}
  g.save();g.rotate(-.7+Math.sin(t*.6)*.07);g.fillStyle=`rgba(${C[0]},.5)`;spark(R*.5*P,R*.09,R*.03);g.restore();
  g.rotate(.864+Math.sin(t*.45)*.05+live*Math.sin(t*2)*.1);g.fillStyle=`rgba(${C[1]},.55)`;spark(R*.86*P,R*.27,R*.1);g.fillStyle='#fffaf0';spark(R*.76*P,R*.19,R*.066);g.restore();
  if(flash>0){const k=1-flash;g.strokeStyle=`rgba(${C[0]},${flash})`;g.lineWidth=14*flash+1;g.beginPath();g.arc(x,y,Math.max(w,h)*(1-(1-k)**3)*.9,0,7);g.stroke();g.fillStyle=`rgba(${C[0]},${flash**4*.85})`;g.fillRect(0,0,w,h)}
 }
 const msgsShown=()=>!$('#app').classList.contains('away')&&!!$('#msgs').firstElementChild&&$('#msgs').firstElementChild.id!=='hello';
 const loop=n=>{const dt=Math.min(.05,(n-last)/1000);if(!document.hidden&&n-last>15){last=n;draw(dt)}requestAnimationFrame(loop)};
 if(calm)setTimeout(()=>draw(0),50);else requestAnimationFrame(loop);
 return{charge:v=>{want=v;if(calm){charge=v;draw(0)}},live:v=>{liveWant=v?1:0},boom:()=>{if(!calm)flash=1},chat:v=>{smallWant=v?1:0;if(calm){small=smallWant;draw(0)}}}
})();

/* ==================== encryption (counterpart: Remote/Crypto.cs) ==================== */
const S=globalThis.crypto?.subtle,b64=u=>{let s='';for(let i=0;i<u.length;i+=32768)s+=String.fromCharCode(...u.subarray(i,i+32768));return btoa(s)},un64=s=>Uint8Array.from(atob(s),c=>c.charCodeAt(0)),hex=u=>[...u].map(b=>b.toString(16).padStart(2,'0')).join('');
const cat=(...a)=>{const r=new Uint8Array(a.reduce((n,x)=>n+x.length,0));let i=0;for(const x of a){r.set(x,i);i+=x.length}return r};
const hkdf=async(key,info,len,salt=new Uint8Array())=>new Uint8Array(await S.deriveBits({name:'HKDF',hash:'SHA-256',salt,info:enc.encode(info)},await S.importKey('raw',key,'HKDF',false,['deriveBits']),len*8));
const mac=async(key,label,...p)=>new Uint8Array(await S.sign('HMAC',await S.importKey('raw',key,{name:'HMAC',hash:'SHA-256'},false,['sign']),cat(enc.encode(label),...p)));
const same=(a,b)=>{if(a.length!==b.length)return false;let d=0;for(let i=0;i<a.length;i++)d|=a[i]^b[i];return d===0};
const fromCode=async code=>{const d=new Uint8Array(await S.deriveBits({name:'PBKDF2',hash:'SHA-256',salt:enc.encode('NovaLLM pairing v1'),iterations:210000},await S.importKey('raw',enc.encode(code),'PBKDF2',false,['deriveBits']),384));return{room:hex(d.subarray(0,16)),auth:d.slice(16)}};
const nonce=n=>{const u=new Uint8Array(12);new DataView(u.buffer).setBigUint64(4,BigInt(n));return u};

/* ==================== tiny MQTT client ==================== */
class Mqtt{
 constructor(url){this.url=url;this.buf=new Uint8Array();this.on=()=>{};this.onclose=()=>{}}
 open(){return new Promise((ok,no)=>{const t=setTimeout(()=>{this.close();no(new Error('net'))},9000);let ws;try{ws=this.ws=new WebSocket(this.url,'mqtt')}catch(e){clearTimeout(t);return no(new Error('net'))}
  ws.binaryType='arraybuffer';this.ready=()=>{clearTimeout(t);this.ping=setInterval(()=>this.raw(0xC0,new Uint8Array()),25000);ok(this)};
  ws.onopen=()=>this.raw(0x10,cat(this.str('MQTT'),new Uint8Array([4,2,0,60]),this.str('nova-'+hex(crypto.getRandomValues(new Uint8Array(8))))));
  ws.onmessage=e=>this.feed(new Uint8Array(e.data));ws.onerror=()=>{};ws.onclose=()=>{clearTimeout(t);clearInterval(this.ping);no(new Error('net'));this.onclose()}})}
 str(s){const b=enc.encode(s);return cat(new Uint8Array([b.length>>8,b.length&255]),b)}
 raw(head,body){if(this.ws?.readyState!==1)return;const l=[];let n=body.length;do{let b=n%128;n=n>>7;l.push(n?b|128:b)}while(n);this.ws.send(cat(new Uint8Array([head,...l]),body))}
 sub(topic){return new Promise((ok,no)=>{this.suback=ok;setTimeout(()=>no(new Error('net')),8000);this.raw(0x82,cat(new Uint8Array([0,1]),this.str(topic),new Uint8Array([0])))})}
 pub(topic,o){this.raw(0x30,cat(this.str(topic),enc.encode(JSON.stringify(o))))}
 feed(d){this.buf=cat(this.buf,d);for(;;){const b=this.buf;let n=0,m=1,i=1;for(;;){if(i>=b.length)return;n+=(b[i]&127)*m;m*=128;if(!(b[i++]&128))break}if(b.length<i+n)return;const type=b[0]>>4,p=b.slice(i,i+n);this.buf=b.slice(i+n);
  if(type===2){p[1]?this.close():this.ready()}else if(type===9)this.suback?.();else if(type===3){const l=p[0]<<8|p[1];let o;try{o=JSON.parse(dec.decode(p.subarray(2+l+(b[0]&6?2:0))))}catch(e){continue}this.on(o)}}}
 close(){clearInterval(this.ping);try{this.ws?.close()}catch(e){}}
}
const PRE='novallm/1/';
/* Opens a room on the first relay where the computer answers. */
async function reach(room,first,accept,wait){let net=true;
 for(const url of RELAYS){const m=new Mqtt(url);try{await m.open()}catch(e){continue}net=false;
  try{await m.sub(PRE+room+'/w');const got=new Promise(r=>{m.on=o=>{if(accept.includes(o.t))r(o)}});m.pub(PRE+room+'/a',first);const a=await Promise.race([got,sleep(wait)]);if(a)return[m,a]}catch(e){}m.close()}
 throw new Error(net?'net':'none')}

/* ==================== connection: over the internet ==================== */
const myName=()=>{const u=navigator.userAgent,b=/Edg\//.test(u)?'Edge':/OPR\//.test(u)?'Opera':/Firefox\//.test(u)?'Firefox':/Chrome\//.test(u)?'Chrome':/Safari\//.test(u)?'Safari':'Browser',o=/Android/.test(u)?'Android':/iPhone|iPad/.test(u)?'iPhone or iPad':/Windows/.test(u)?'Windows':/Mac OS/.test(u)?'Mac':/Linux/.test(u)?'Linux':'another device';return b+' on '+o};
const Relay={
 async pair(code,found){if(!S)throw new Error('old');const{room,auth}=await fromCode(code),pair=await S.generateKey({name:'ECDH',namedCurve:'P-256'},false,['deriveBits']),pub=new Uint8Array(await S.exportKey('raw',pair.publicKey)),name=myName();
  const[m,a]=await reach(room,{t:'pair1',pub:b64(pub),name,mac:b64(await mac(auth,'web',pub,enc.encode(name)))},['wait','pair2','deny'],6000);
  const end=a.t==='wait'?await(found(),new Promise((ok,no)=>{m.on=o=>{if(o.t==='pair2'||o.t==='deny')ok(o)};m.onclose=()=>no(new Error('net'));setTimeout(()=>no(new Error('deny')),70000)})):a;m.onclose=()=>{};m.close();
  if(end.t==='deny')throw new Error('deny');const theirs=un64(end.pub);if(!same(un64(end.mac),await mac(auth,'app',pub,theirs)))throw new Error('badcode');
  const shared=new Uint8Array(await S.deriveBits({name:'ECDH',public:await S.importKey('raw',theirs,{name:'ECDH',namedCurve:'P-256'},false,[])},pair.privateKey,256));
  return{kind:'relay',key:b64(await hkdf(shared,'novallm device key',32,auth))}},
 async connect(cred,onEvent,onLost){const key=un64(cred.key),room=hex(await hkdf(key,'room',16)),auth=await hkdf(key,'auth',32),n1=crypto.getRandomValues(new Uint8Array(16));
  let m,a;try{[m,a]=await reach(room,{t:'s1',n:b64(n1),m:b64(await mac(auth,'s1',n1))},['s2'],6000)}catch(e){throw new Error(e.message==='none'?'asleep':e.message)}
  const n2=un64(a.n);if(!same(un64(a.m),await mac(auth,'s2',n1,n2))){m.close();throw new Error('gone')}
  const ks=await hkdf(key,'session',64,cat(n1,n2)),out=await S.importKey('raw',ks.subarray(0,32),'AES-GCM',false,['encrypt']),inn=await S.importKey('raw',ks.subarray(32),'AES-GCM',false,['decrypt']),sid=hex(n2.subarray(0,8));
  let seq=0,seen=-1,part=[],id=0,over=false,line=Promise.resolve(),sendLine=Promise.resolve();const waits=new Map();
  const lost=()=>{if(over)return;over=true;clearInterval(beat);m.onclose=()=>{};m.close();for(const w of waits.values())w[1](new Error('lost'));waits.clear();onLost()};
  m.onclose=lost;m.on=o=>{if(o.s===sid)line=line.then(()=>take(o)).catch(lost)};
  async function take(o){if(o.n<=seen)return;if(o.n!==seen+1)throw 0;const p=new Uint8Array(await S.decrypt({name:'AES-GCM',iv:nonce(o.n)},inn,un64(o.d)));seen=o.n;part.push(p.subarray(1));if(p[0])return;const q=JSON.parse(dec.decode(cat(...part)));part=[];
   if(q.e)return onEvent(q);const w=waits.get(q.i);if(!w)return;waits.delete(q.i);q.x!==undefined?w[1](new Error(q.x)):w[0](q.r)}
  const call=(method,p={})=>{if(over)return Promise.reject(new Error('lost'));const i=++id,data=enc.encode(JSON.stringify({i,m:method,p}));
   sendLine=sendLine.then(async()=>{for(let at=0;at===0||at<data.length;at+=45000){const piece=data.subarray(at,at+45000),n=seq++;m.pub(PRE+room+'/a',{s:sid,n,d:b64(new Uint8Array(await S.encrypt({name:'AES-GCM',iv:nonce(n)},out,cat(new Uint8Array([at+45000<data.length?1:0]),piece))))})}});
   return new Promise((ok,no)=>{const t=setTimeout(()=>{waits.delete(i);no(new Error('lost'));lost()},20000);waits.set(i,[v=>{clearTimeout(t);ok(v)},e=>{clearTimeout(t);no(e)}])})};
  const beat=setInterval(()=>call('hello').then(onEvent).catch(()=>{}),30000);
  await call('watch');return{call,close:()=>{over=true;clearInterval(beat);m.onclose=()=>{};m.close()}}}
};

/* ==================== connection: directly, on the same Wi-Fi ==================== */
const Lan={
 async pair(code,found){const t=setTimeout(found,900);let r;try{r=await fetch('/api/pair',{method:'POST',headers:{'X-Nova':'1','Content-Type':'application/json'},body:JSON.stringify({code,name:myName()})})}catch(e){throw new Error('asleep')}finally{clearTimeout(t)}
  const o=await r.json();if(!r.ok)throw new Error(o.error==='denied'?'deny':'badcode');return{kind:'lan',token:o.token}},
 async connect(cred,onEvent,onLost){const H={'X-Nova':cred.token,'Content-Type':'application/json'},post=(m,p,signal)=>fetch('/api/rpc',{method:'POST',headers:H,signal,body:JSON.stringify({m,p})});let over=false;const stop=new AbortController();
  const lost=()=>{if(!over){over=true;stop.abort();onLost()}};
  const call=async(m,p={})=>{let r;try{r=await post(m,p)}catch(e){lost();throw new Error('lost')}if(r.status===401)throw new Error('gone');const o=await r.json();if(o.x!==undefined)throw new Error(o.x);return o.r};
  let r;try{r=await post('watch',{},stop.signal)}catch(e){throw new Error('asleep')}if(r.status===401)throw new Error('gone');
  (async()=>{const rd=r.body.getReader();let b='';try{for(;;){const{done,value}=await rd.read();if(done)break;b+=dec.decode(value,{stream:true});let i;while((i=b.indexOf('\n'))>=0){const o=JSON.parse(b.slice(0,i));b=b.slice(i+1);if(o.e!=='beat'&&o.e!=='open')onEvent(o)}}}catch(e){}lost()})();
  return{call,close:()=>{over=true;stop.abort()}}}
};
const Wire=LAN?Lan:Relay;

/* ==================== saved computer ==================== */
const KEY='novallm-'+(LAN?'lan':'relay');
const store={get(){for(const s of['localStorage','sessionStorage'])try{const v=window[s].getItem(KEY);if(v)return JSON.parse(v)}catch(e){}return null},
 put(v,keep){this.drop();try{window[keep?'localStorage':'sessionStorage'].setItem(KEY,JSON.stringify(v))}catch(e){}},drop(){for(const s of['localStorage','sessionStorage'])try{window[s].removeItem(KEY)}catch(e){}}};

/* ==================== typing the code ==================== */
const inp=$('#codeIn'),cells=[...document.querySelectorAll('#code span')];cells.forEach((c,i)=>c.style.setProperty('--i',i));let pairing=false;
const say=(k,err)=>{const e=$('#say');e.textContent=k?T(k)||k:'';e.hidden=!k;$('.lead').hidden=!!k;e.classList.toggle('err',!!err)};
const clean=s=>s.toUpperCase().replace(/[^23456789ABCDEFGHJKLMNPQRSTUVWXYZ]/g,'').slice(0,8);
function showCode(){const v=inp.value=clean(inp.value);cells.forEach((c,i)=>{c.textContent=v[i]||'';c.className=v[i]?'full':i===v.length?'next':''});if(!pairing)sky.charge(v.length/8*.8);return v}
inp.oninput=()=>{if(pairing)return;$('#code').classList.remove('bad');say('');if(showCode().length===8)pair()};
inp.onselect=inp.onclick=()=>inp.setSelectionRange(9,9);showCode();
async function pair(){pairing=true;inp.disabled=true;$('#code').className='code busy';say('find');sky.charge(1);sky.live(true);
 try{const cred=await Wire.pair(inp.value,()=>say('wait'));await enter(cred);store.put(Object.assign(cred,{pc:info.pc}),$('#keep').checked);}
 catch(e){$('#code').className='code bad';say(T(e.message)?e.message:'none',true);sky.live(false);setTimeout(()=>{inp.value='';showCode();inp.disabled=false;inp.focus()},700);setTimeout(()=>$('#code').classList.remove('bad'),1600)}
 pairing=false}
function gate(){const c=store.get();$('#paired').hidden=!c;if(c)$('#again').textContent=T('open')+(c.pc||'PC');$('#gate').classList.remove('away');$('#app').classList.add('away');$('#code').className='code';inp.disabled=false;inp.value='';showCode();sky.live(false);sky.chat(false)}
$('#again').onclick=async()=>{const c=store.get();if(!c)return gate();$('#again').disabled=true;say('find');sky.charge(1);sky.live(true);try{await enter(c)}catch(e){say(T(e.message)?e.message:'asleep',true);sky.charge(0);sky.live(false);if(e.message==='gone'){store.drop();$('#paired').hidden=true}}$('#again').disabled=false};
$('#forget').onclick=()=>{store.drop();$('#paired').hidden=true;say('');inp.focus()};

/* ==================== a program ==================== */
let wire=null,cred=null,info={},chats=[],cur=null,chat=null,pics=[],stick=true,retry=0;
async function enter(c){cred=c;wire=await Wire.connect(c,event,lost);info=await wire.call('hello');chats=await wire.call('chats');retry=0;$('#lost').hidden=true;
 if($('#app').classList.contains('away')){sky.boom();sky.charge(0);$('#gate').classList.add('away');$('#app').classList.remove('away');if(innerWidth>820)$('#app').classList.remove('noside');sky.chat(true);sky.live(false)}
 if(LOCAL)setup();showInfo();showChats();cur&&chats.some(x=>x.id===cur)?await load():(cur=null,chat=null,showChat());if(innerWidth>820)$('#text').focus()}
async function lost(){wire=null;$('#lost').hidden=false;while(cred&&!wire){await sleep(Math.min(1500*2**retry++,20000));if(!cred)return;try{await enter(cred)}catch(e){if(e.message==='gone'){store.drop();cred=null;gate();say('gone',true);return}}}}
async function ask(m,p){if(!wire){toast(T('lost'));return}try{return await wire.call(m,p)}catch(e){if(e.message==='gone'){const c=wire;wire=null;c?.close();store.drop();cred=null;gate();say('gone',true)}else if(e.message!=='lost')toast(e.message)}}
let listT;
function event(o){if(o.e==='status'||o.e==='hello'){info=o;showInfo()}
 else if(o.e==='setup'){clearTimeout(event.s);event.s=setTimeout(()=>setup(),90)}
 else if(o.e==='list'){clearTimeout(listT);listT=setTimeout(async()=>{const l=await ask('chats');if(l){chats=l;showChats();if(cur&&!l.some(c=>c.id===cur)){cur=null;chat=null;showChat()}}},120)}
 else if(o.e==='chat'&&o.id===cur)load();
 else if(o.e==='delta'&&o.id===cur&&chat){const m=chat.messages[chat.messages.length-1];const join=(have,at,add)=>at+add.length>have.length?have.slice(0,at)+add:have; // the full download may have come before this piece
  if(!m||m.role==='user'||!m.live||m.content.length<o.co||(m.thinking||'').length<o.to)return load();m.content=join(m.content,o.co,o.c);m.thinking=join(m.thinking||'',o.to,o.t);liveDraw()}}
let loading=false,reload=false;
async function load(){if(loading){reload=true;return}loading=true;do{reload=false;const id=cur,c=await ask('chat',{id});if(c&&id===cur){const n=chat&&chat.id===c.id?chat.messages.length:-1;chat=c;showChat(n)}}while(reload);loading=false}

const esc=s=>String(s).replace(/&/g,'&amp;').replace(/</g,'&lt;').replace(/>/g,'&gt;').replace(/"/g,'&quot;');
const STAR='<svg viewBox="0 0 44 44" aria-hidden="true"><defs><radialGradient id="rg"><stop offset="0" stop-color="#ffebc4"/><stop offset=".22" stop-color="#ffae57" stop-opacity=".65"/><stop offset=".5" stop-color="#ff5277" stop-opacity=".28"/><stop offset="1" stop-color="#8e5cff" stop-opacity="0"/></radialGradient></defs><circle cx="22" cy="22" r="20" fill="url(#rg)" stroke="none"/><circle class="halo" cx="22" cy="22" r="19"/><circle class="halo" cx="22" cy="22" r="19"/><path class="star" d="M33 35.3Q22.7 25.5 18.2 25.3 18.7 21 11 8.700 21.300 18.500 25.800 18.700 25.300 23 33 35.300Z"/></svg>';
const IC={say:'<svg viewBox="0 0 24 24"><path d="M4 9.500h4l5-4.500v14l-5-4.500H4zM16.500 9a4.300 4.300 0 0 1 0 6M19 6.500a8 8 0 0 1 0 11"/></svg>',copy:'<svg viewBox="0 0 24 24"><rect x="9" y="9" width="12" height="12" rx="3"/><path d="M5 15V6a2 2 0 0 1 2-2h9"/></svg>',redo:'<svg viewBox="0 0 24 24"><path d="M21 12a9 9 0 1 1-3-6.700L21 8M21 3v5h-5"/></svg>',bin:'<svg viewBox="0 0 24 24"><path d="M3 6h18M8 6V4h8v2M6 6l1 14h10l1-14"/></svg>',send:'<svg viewBox="0 0 24 24"><path d="M12 19V5M5 12l7-7 7 7"/></svg>',stop:'<svg viewBox="0 0 24 24"><rect x="7" y="7" width="10" height="10" rx="2.500" fill="currentColor"/></svg>'};
/* markdown: first all text is made harmless, only then comes the formatting */
function inl(s){const keep=[];s=s.replace(/`([^`\n]+)`/g,(m,c)=>{keep.push('<code>'+c+'</code>');return'\u0001'+(keep.length-1)+'\u0002'}).replace(/\[([^\]\n]+)\]\((https?:\/\/[^)\s]+)\)/g,(m,l,u)=>{keep.push('<a href="'+u+'" target="_blank" rel="noopener noreferrer">'+l+'</a>');return'\u0001'+(keep.length-1)+'\u0002'});
 s=s.replace(/\*\*(.+?)\*\*/g,'<strong>$1</strong>').replace(/(^|[^*\w])\*([^*\s][^*\n]*?)\*(?![*\w])/g,'$1<em>$2</em>').replace(/~~([^~\n]+)~~/g,'<del>$1</del>');for(let i=0;i<2;i++)s=s.replace(/\u0001(\d+)\u0002/g,(m,i)=>keep[i]??'');return s}
function md(src){const L=src.replace(/[\u0001\u0002]/g,'').split('\n');let out='',para=[],ls=[];const endP=()=>{if(para.length){out+='<p>'+inl(esc(para.join('\n'))).replace(/\n/g,'<br>')+'</p>';para=[]}},endL=(to=-1)=>{while(ls.length&&ls[ls.length-1].i>to)out+='</li></'+ls.pop().t+'>'};
 for(let i=0;i<L.length;i++){const l=L[i];let m;
  if(m=l.match(/^\s*(`{3,})\s*([\w+#-]*)/)){endP();if(!/^\s/.test(l))endL();const c=[];for(i++;i<L.length&&!(L[i].trim().length>=m[1].length&&/^`+$/.test(L[i].trim()));i++)c.push(L[i]);out+='<div class="cb"><div><span>'+(m[2]||'code')+'</span><button data-cp>'+T('copy')+'</button></div><pre><code>'+esc(c.join('\n'))+'</code></pre></div>';continue}
  if(!l.trim()){endP();continue}
  if(m=l.match(/^(#{1,6})\s+(.*)$/)){endP();endL();const n=Math.min(4,m[1].length+1);out+=`<h${n}>${inl(esc(m[2]))}</h${n}>`;continue}
  if(/^\s*([-*_])(\s*\1){2,}\s*$/.test(l)){endP();endL();out+='<hr>';continue}
  if(m=l.match(/^(\s*)([-*+]|\d+[.)])\s+(.*)$/)){endP();const ind=m[1].length,t=/\d/.test(m[2])?'ol':'ul',top=()=>ls[ls.length-1];while(ls.length>1&&ind<top().i)out+='</li></'+ls.pop().t+'>';
   if(!ls.length||ind>=top().i+2){out+='<'+t+(t==='ol'?' start="'+parseInt(m[2])+'"':'')+'>';ls.push({i:ind,t})}else if(top().t!==t){out+='</li></'+ls.pop().t+'><'+t+(t==='ol'?' start="'+parseInt(m[2])+'"':'')+'>';ls.push({i:ind,t})}else out+='</li>';out+='<li>'+inl(esc(m[3]));continue}
  if(l[0]==='>'){endP();endL();const q=[];for(;i<L.length&&L[i][0]==='>';i++)q.push(L[i].slice(1).trim());i--;out+='<blockquote>'+inl(esc(q.join('\n'))).replace(/\n/g,'<br>')+'</blockquote>';continue}
  if(l.trim()[0]==='|'&&/^\s*\|?\s*:?-{2,}/.test(L[i+1]||'')){endP();endL();const r=[];for(;i<L.length&&L[i].trim()[0]==='|';i++)r.push(L[i].trim().replace(/^\||\|$/g,'').split('|').map(c=>inl(esc(c.trim()))));i--;out+='<div class="tw"><table><tr>'+r[0].map(c=>'<th>'+c+'</th>').join('')+'</tr>'+r.slice(2).map(x=>'<tr>'+x.map(c=>'<td>'+c+'</td>').join('')+'</tr>').join('')+'</table></div>';continue}
  if(ls.length&&/^\s{2,}/.test(l)){out+='<br>'+inl(esc(l.trim()));continue}
  endL();para.push(l)}
 endP();endL();return out}
const split=m=>{let c=m.content||'',t=m.thinking||'';const x=c.match(/^\s*<think>([\s\S]*?)(<\/think>|$)/);if(x){t=(t?t+'\n':'')+x[1].trim();c=c.slice(x[0].length)}return[c.trim()?c.trimStart():'',t.trim()]};
function aiBody(m,last){const[c,t]=split(m);let h='';if(t)h+='<details'+(m.live&&!c?' open':'')+'><summary>'+T(m.live&&!c?'thinking':'thought')+'</summary><div>'+esc(t)+'</div></details>';
 if(c)h+='<div class="md">'+md(c)+'</div>';else if(m.live&&!t)h+='<span style="color:var(--dim)">'+T('warm')+'</span>';if(m.error)h+='<div class="bad-ans">'+esc(m.error)+'</div>';
 if(!m.live)h+='<div class="foot">'+(c?'<button class="ic" data-copy aria-label="'+T('copy')+'">'+IC.copy+'</button>':'')+(c&&window.speechSynthesis?'<button class="ic" data-say aria-label="'+(hu?'Felolvasás':'Read aloud')+'">'+IC.say+'</button>':'')+(last?'<button class="ic" data-redo aria-label="Redo">'+IC.redo+'</button>':'')+'<span>'+esc(m.stats||'')+'</span></div>';return h}
function showChat(before=-1){const box=$('#msgs'),ms=chat?.messages||[];
 if(!ms.length){box.innerHTML='<div id="hello"><h2></h2><p></p></div>';box.querySelector('h2').textContent=T('hello');box.querySelector('p').textContent=info.model||''}
 else box.innerHTML=ms.map((m,i)=>{const n=before>=0&&i>=before?' new':'';if(m.role==='user')return'<div class="me'+n+'">'+(m.images?'<small>'+m.images+' '+T('pic')+'</small>':'')+(m.files||[]).map(f=>'<small>'+esc(f)+'</small>').join('')+(m.content?'<div>'+esc(m.content)+'</div>':'')+'</div>';return'<div class="ai'+n+(m.live?' live':'')+'" data-i="'+i+'">'+STAR+'<div>'+aiBody(m,i===ms.length-1)+'</div></div>'}).join('');
 if(stick)$('#scroll').scrollTop=1e9;goBtn()}
let raf=0;function liveDraw(){if(raf)return;raf=requestAnimationFrame(()=>{raf=0;const e=$('#msgs').lastElementChild,m=chat?.messages[chat.messages.length-1];if(!e||!m||!e.classList.contains('ai'))return;e.lastElementChild.innerHTML=aiBody(m,true);if(stick)$('#scroll').scrollTop=1e9})}
$('#scroll').onscroll=e=>{const s=e.target;stick=s.scrollHeight-s.scrollTop-s.clientHeight<90};
function showChats(){$('#chats').innerHTML=chats.map(c=>'<div class="row'+(c.id===cur?' on':'')+'" data-id="'+esc(c.id)+'"><button>'+esc(c.title)+'</button>'+(c.busy?'<i class="spin"></i>':'<button class="ic" data-del aria-label="Delete">'+IC.bin+'</button>')+'</div>').join('')}
function showInfo(){$('#pcName').textContent=info.pc||'PC';$('#pcSub').textContent=info.running?`${info.provider}, ${info.models.length} ${T('ready')}`:`${info.provider||''} ${T('off')}`;$('#pc').classList.toggle('ok',!!info.running);
 const s=$('#model'),ms=info.models||[];s.innerHTML=ms.length?ms.map(m=>'<option>'+esc(m)+'</option>').join(''):'<option>'+T('nomodel')+'</option>';s.disabled=!ms.length;if(ms.length)s.value=info.model;$('#think').setAttribute('aria-pressed',!!info.think);const p=$('#hello p');if(p)p.textContent=info.model||''}
const busy=()=>!!chat?.messages.some(m=>m.live);
function goBtn(){const b=busy(),g=$('#go');g.innerHTML=b?IC.stop:IC.send;g.setAttribute('aria-label',b?'Stop':'Send');g.disabled=!b&&!$('#text').value.trim()&&!pics.length}
async function send(){if(busy()){ask('stop',{id:cur});return}const t=$('#text'),text=t.value,im=pics;if(!text.trim()&&!im.length)return;t.value='';pics=[];showPics();grow();stick=true;$('#go').disabled=true;
 const r=await ask('send',{id:cur||'',text,images:im.map(p=>p.b)});if(!r){t.value=text;pics=im;showPics();grow();goBtn();return}if(cur!==r.id){cur=r.id;chat=null;showChats()}await load()}
function grow(){const t=$('#text');t.style.height='auto';t.style.height=Math.min(t.scrollHeight,190)+'px'}
$('#text').oninput=()=>{grow();goBtn()};$('#text').onkeydown=e=>{if(e.key==='Enter'&&!e.shiftKey&&!e.isComposing&&matchMedia('(hover:hover)').matches){e.preventDefault();if(!busy())send()}};
$('#go').onclick=send;$('#menu').onclick=()=>$('#app').classList.toggle('noside');$('#shade').onclick=()=>$('#app').classList.add('noside');
const tuck=()=>{if(innerWidth<=820)$('#app').classList.add('noside')};
$('#new').onclick=()=>{cur=null;chat=null;stick=true;showChats();showChat();tuck();$('#text').focus()};
let arm=null;$('#chats').onclick=e=>{const r=e.target.closest('.row');if(!r)return;const id=r.dataset.id;if(e.target.closest('[data-del]')){if(arm!==id){arm=id;toast(T('del'));setTimeout(()=>arm=null,2800)}else{arm=null;ask('delete',{id})}return}cur=id;chat=null;stick=true;showChats();load();tuck()};
$('#msgs').onclick=async e=>{const c=e.target.closest('[data-cp]'),k=e.target.closest('[data-copy]');let s;if(c)s=c.closest('.cb').querySelector('code').textContent;else if(k)s=split(chat.messages[+k.closest('.ai').dataset.i])[0];else if(e.target.closest('[data-say]')){speak(split(chat.messages[+e.target.closest('.ai').dataset.i])[0]);return}else{if(e.target.closest('[data-redo]'))ask('redo',{id:cur});return}
 try{if(navigator.clipboard&&isSecureContext)await navigator.clipboard.writeText(s);else{const x=document.createElement('textarea');x.value=s;document.body.append(x);x.select();document.execCommand('copy');x.remove()}toast(T('copied'))}catch(x){}};
$('#model').onchange=e=>ask('model',{id:e.target.value});$('#think').onclick=()=>ask('think',{on:!info.think});
$('#leave').onclick=()=>{cred=null;const w=wire;wire=null;w?.close();cur=null;chat=null;gate();say('')};
/* reading aloud with the browser's voice */
function speak(t){const y=speechSynthesis;if(y.speaking){y.cancel();return}t=t.replace(/```[\s\S]*?(```|$)/g,' ').replace(/\[([^\]]+)\]\([^)]*\)/g,'$1').replace(/[*_`#>|~]|-{3,}/g,'');const u=new SpeechSynthesisUtterance(t),h=(t.match(/[őűŐŰ]|(^|\s)(és|hogy|nem|egy|van|az|is|vagy)(?=\s)/gi)||[]).length*25>t.length/6;u.lang=h?'hu-HU':'en-US';y.speak(u)}

/* ==================== settings (only on the Mac version's own page) ==================== */
const P={hu:{set:'Beállítások',eng:'Motor',engp:'Ez futtatja a modelleket a gépeden.',run:'fut',off:'nem fut',miss:'nincs telepítve',start:'Indítás',get:'Letöltés',addr:'Szerver címe',key:'API-kulcs (ha kell)',use:'Használat',mod:'Modellek',modp:'Írd be a modell nevét, vagy válassz a listából.',down:'Letöltés',stop:'Leállítás',mem:'Memória',memp:'Ezeket minden beszélgetésben tudja. Csevegés közben is megjegyzi, ha így kezded: „Jegyezd meg, hogy...”',add:'Megjegyzés',role:'Hogyan viselkedjen',dev:'Csatlakozás másik gépről',devp:'Telefonról vagy másik gépről a kóddal éred el a modelljeidet.',ton:'Bekapcsolás',toff:'Kikapcsolás',fresh:'Új kód',lan:'Azonos Wi-Fin itt írd be: ',rem:'Eltávolítás',askt:'Beengeded ezt az eszközt?',askp:'Látni fogja az összes beszélgetésedet. Csak akkor engedd be, ha most te írtad be a kódot.',yes:'Engedélyezem',no:'Nem',quit:'Kilépés a NovaLLM-ből',bye:'A NovaLLM leállt. Bezárhatod ezt a lapot.',left:'perc múlva lejár',app:'Indítsd el a NovaLLM-et az Alkalmazások mappából.'},
en:{set:'Settings',eng:'Engine',engp:'This runs the models on your computer.',run:'running',off:'not running',miss:'not installed',start:'Start',get:'Download',addr:'Server address',key:'API key (if needed)',use:'Use',mod:'Models',modp:'Type a model name, or pick one from the list.',down:'Download',stop:'Stop',mem:'Memory',memp:'NovaLLM knows these in every chat. It also remembers messages that start with "Remember that".',add:'Remember',role:'How it should behave',dev:'Connect a device',devp:'Use your models from a phone or another computer with a code.',ton:'Turn on',toff:'Turn off',fresh:'New code',lan:'On the same Wi-Fi, type it at: ',rem:'Remove',askt:'Let this device in?',askp:'It will see all your chats. Only allow it if you just typed the code there yourself.',yes:'Allow',no:"Don't allow",quit:'Quit NovaLLM',bye:'NovaLLM has stopped. You can close this tab.',left:'minutes left',app:'Start NovaLLM from your Applications folder.'}}[hu?'hu':'en'];
let my=null,open=false,names=null;const box=()=>$('#panel>div');
async function setup(m='my.setup',p){const r=await ask(m,p);if(r&&typeof r==='object'){my=r;drawSetup()}return r}
function drawSetup(){if(!my)return;const show=open||!!my.asking||!my.provider;$('#panel').hidden=!show;if(!show)return;
 const b=box(),f=document.activeElement,keep=b.contains(f)&&f.id?[f.id,f.selectionStart]:null,vals={};b.querySelectorAll('input,textarea').forEach(i=>{if(i.id)vals[i.id]=i.value});const top=b.scrollTop;
 if(my.asking)b.innerHTML=`<h2>${P.askt}</h2><h3>${esc(my.asking)}</h3><p>${P.askp}</p><div class="line"><button class="soft" data-m="my.answer">${P.no}</button><button class="big" data-m="my.answer" data-on="1">${P.yes}</button></div>`;
 else{const pr=vals.pick||my.provider;b.innerHTML=`<h2>${P.set}${my.provider?'<button class="ic" data-close aria-label="Close">✕</button>':''}</h2>
 <h3>${P.eng}</h3><p>${my.provider?esc(my.name)+' '+(my.running?P.run:my.installed?P.off:P.miss):P.engp}</p><div class="line">${[['ollama','Ollama'],['lmstudio','LM Studio'],['custom',hu?'Saját szerver':'Custom server']].map(([i,n])=>`<button class="soft" aria-pressed="${pr===i}" data-pick="${i}">${n}</button>`).join('')}${my.provider&&!my.running&&my.canStart&&my.installed?`<button class="big" data-m="my.start">${P.start}</button>`:''}${my.provider&&!my.installed&&my.get?`<a class="soft" style="display:grid;place-items:center;color:inherit" href="${esc(my.get)}" target="_blank" rel="noopener">${P.get}: ${esc(my.name)}</a>`:''}</div>
 ${my.provider&&!my.installed&&my.cmd?`<div class="assist"><h3>${hu?'Telepítsd egy lépésben':'Install it in one step'}</h3><p>${hu?'Válassz egyet. A NovaLLM magától észreveszi, ha kész.':'Pick one. NovaLLM notices by itself when it is ready.'}</p>
  <div class="line"><button class="big" data-m="my.install" ${my.installing?'disabled':''}>${hu?'Telepítsd nekem':'Install it for me'}</button>${my.installing?`<p style="margin:0">${esc(my.installing)}</p>`:''}</div>
  <p style="margin-top:14px">${hu?'Vagy másold be ezt a parancsot a(z) '+esc(my.shell)+' ablakba, és nyomj Entert:':'Or paste this command into '+esc(my.shell)+' and press Enter:'}</p>
  <div class="cb"><div><span>${esc(my.shell)}</span><button data-cmd>${T('copy')}</button></div><pre><code>${esc(my.cmd)}</code></pre></div>
  <div class="line"><button class="soft" data-m="my.shell">${hu?'Megnyitom: ':'Open '}${esc(my.shell)}</button>${my.installer?`<a class="soft" style="display:grid;place-items:center;color:inherit" href="${esc(my.installer)}" target="_blank" rel="noopener">${hu?'Telepítő letöltése kézzel':'Download the installer yourself'}</a>`:''}</div></div>`:''}
 <div class="line" id="own" style="margin-top:10px" ${my.provider==='custom'?'':'hidden'}><input type="text" id="curl" placeholder="${P.addr}" value="${esc(my.url)}"><input type="password" id="ckey" placeholder="${P.key}"><button class="soft" data-own>${P.use}</button></div>
 ${my.canPull&&my.provider?`<h3>${P.mod}</h3>${my.pull?`<p>${esc(my.pull.name)}</p><div class="meter"><i style="width:${my.pull.percent}%"></i></div><div class="line"><p style="flex:1">${esc(my.pull.detail)}</p><button class="soft" data-m="my.pullstop">${P.stop}</button></div>`:`<p>${esc(my.pulled)||P.modp}</p><div class="line"><input type="text" id="pull" list="names" placeholder="qwen3.5:4b" autocapitalize="off" spellcheck="false"><datalist id="names"></datalist><button class="big" data-pull>${P.down}</button></div>`}`:''}
 ${my.provider?`<h3>${P.mem}</h3><p>${P.memp}</p>${my.memories.map(m=>`<div class="item"><span>${esc(m)}</span><button class="ic" data-m="my.forget" data-text="${esc(m)}" aria-label="Forget">✕</button></div>`).join('')}<div class="line" style="margin-top:10px"><input type="text" id="mem" maxlength="300"><button class="soft" data-mem>${P.add}</button></div>
 <h3>${P.role}</h3><textarea id="sys">${esc(my.system)}</textarea>
 <h3>${P.dev}</h3><p>${P.devp}</p>${my.remote?(my.code?`<div class="bigcode">${my.code}</div><p>${Math.ceil(my.until/60)} ${P.left}. ${P.lan}<b>${esc(my.lan)}</b></p>`:'')+my.devices.map(d=>`<div class="item"><span>${esc(d.name)}<small>${esc(d.info)}</small></span><button class="soft" data-m="my.remove" data-id="${d.id}">${P.rem}</button></div>`).join('')+`<div class="line" style="margin-top:10px"><button class="soft" data-m="my.code">${P.fresh}</button><button class="soft" data-m="my.remote">${P.toff}</button></div>`:`<button class="soft" data-m="my.remote" data-on="1">${P.ton}</button>`}
 <div style="margin-top:28px"><button class="plain" data-quit>${P.quit}</button></div>`:''}`;
 for(const i in vals){const e=document.getElementById(i);if(e&&b.contains(e)&&i!=='sys')e.value=vals[i]}if(names&&$('#names'))$('#names').innerHTML=names.map(n=>'<option value="'+esc(n)+'">').join('');b.scrollTop=top;if(keep){const e=document.getElementById(keep[0]);e?.focus();try{e?.setSelectionRange(keep[1],keep[1])}catch(x){}}}}
if(LOCAL){$('#gear').hidden=false;$('#leave').hidden=true;const shut=()=>{open=false;drawSetup();if(my?.code)ask('my.codeend')};
 $('#gear').onclick=async()=>{open=true;await setup();names=await ask('my.catalog');drawSetup()};
 $('#panel').onclick=async e=>{if(e.target.id==='panel'&&my?.provider&&!my.asking)return shut();const t=e.target.closest('button');if(!t)return;const d=t.dataset;
  if('cmd'in d){try{await navigator.clipboard.writeText(t.closest('.cb').querySelector('code').textContent);t.textContent=T('copied');setTimeout(()=>t.textContent=T('copy'),1600)}catch(x){}return}
  if('close'in d)shut();else if(d.pick==='custom'){$('#own').hidden=false;$('#curl').focus()}else if(d.pick){const r=await setup('my.provider',{id:d.pick});if(r){names=await ask('my.catalog');open=true;drawSetup()}}else if('own'in d)setup('my.provider',{id:'custom',url:$('#curl').value,key:$('#ckey').value});
  else if('pull'in d)setup('my.pull',{name:$('#pull').value});else if('mem'in d){const v=$('#mem').value;$('#mem').value='';setup('my.remember',{text:v})}
  else if('quit'in d){cred=null;await ask('my.quit').catch(()=>{});wire?.close();document.body.insertAdjacentHTML('beforeend','<div style="position:fixed;inset:0;z-index:9;background:var(--back);display:grid;place-items:center;padding:20px;text-align:center">'+P.bye+'</div>')}
  else if(d.m)setup(d.m,{on:!!d.on,text:d.text||'',id:d.id||''})};
 $('#panel').addEventListener('change',e=>{if(e.target.id==='sys')ask('my.system',{text:e.target.value})});$('#panel').addEventListener('keydown',e=>{if(e.key==='Escape'&&my?.provider&&!my.asking)shut();if(e.key==='Enter'&&e.target.id==='pull')$('[data-pull]').click();if(e.key==='Enter'&&e.target.id==='mem')$('[data-mem]').click()})}

/* images: JPEG of at most 1280 pixels */
$('#clip').onclick=()=>$('#file').click();$('#file').onchange=e=>{add([...e.target.files]);e.target.value=''};
addEventListener('paste',e=>{const f=[...(e.clipboardData?.files||[])].filter(f=>f.type.startsWith('image/'));if(f.length&&wire)add(f)});
async function add(files){for(const f of files.slice(0,4-pics.length))try{const i=await createImageBitmap(f),k=Math.min(1,1280/Math.max(i.width,i.height)),c=document.createElement('canvas');c.width=i.width*k;c.height=i.height*k;const x=c.getContext('2d');x.fillStyle='#fff';x.fillRect(0,0,c.width,c.height);x.drawImage(i,0,0,c.width,c.height);const u=c.toDataURL('image/jpeg',.82);pics.push({u,b:u.split(',')[1]})}catch(e){}showPics();goBtn()}
function showPics(){$('#pics').replaceChildren(...pics.map(p=>{const b=document.createElement('button');b.style.backgroundImage=`url(${p.u})`;b.setAttribute('aria-label','Remove');b.onclick=()=>{pics=pics.filter(x=>x!==p);showPics();goBtn()};return b}))}

/* ==================== startup ==================== */
$('#get').hidden=LAN;if(/Windows/.test(navigator.userAgent))$('#win').classList.add('mine');else if(/Macintosh/.test(navigator.userAgent)&&!navigator.maxTouchPoints)$('#mac').classList.add('mine');gate();goBtn();if(LOCAL){const t=new URLSearchParams(location.hash.slice(1)).get('t');if(t){store.put({kind:'lan',token:t,pc:'Mac'},true);history.replaceState(null,'',location.pathname)}$('#code').hidden=$('.keep').hidden=$('#how').hidden=$('#forget').hidden=true;$('#gate h1').textContent='NovaLLM';if(store.get())$('#again').click();else say(P.app)}else{const c=new URLSearchParams(location.hash.slice(1)).get('code');if(c){history.replaceState(null,'',location.pathname);inp.value=c;if(showCode().length===8)pair()}else if(store.get())$('#again').click();else if(matchMedia('(hover:hover)').matches)inp.focus()}
