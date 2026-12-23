'use strict';
/* The app must have the same list: Remote/RemoteHub.cs, Brokers */
const RELAYS=window.NOVA_RELAYS||['wss://broker.emqx.io:8084/mqtt','wss://broker.hivemq.com:8884/mqtt'];
const LAN=!!window.NOVA_LAN,LOCAL=!!window.NOVA_LOCAL,$=s=>document.querySelector(s),enc=new TextEncoder(),dec=new TextDecoder(),sleep=ms=>new Promise(r=>setTimeout(r,ms));
const calm=matchMedia('(prefers-reduced-motion:reduce)').matches;

/* ==================== texts ==================== */
const HU={get:'Töltsd le a NovaLLM-et',getp:'Ingyenes. A saját gépeden futó MI-modellekkel beszélgethetsz vele.',win:'Letöltés Windowsra',winp:'Windows 10 és 11, 64 bites, 97 MB',mac:'Letöltés Macre',macp:'macOS 14 vagy újabb, 96 MB',getn:'A modellek futtatásához Ollama vagy LM Studio is kell. A NovaLLM megmutatja, honnan töltheted le.',title:'Írd be a kódot a gépedről',lead:'Nyisd meg a NovaLLM-et a számítógépeden, nyomd meg a Connect gombot, és írd be a nyolc karaktert, amit mutat.',forget:'Gép elfelejtése',keep:'Emlékezzen erre a gépre ez a böngésző',alt:'Vagy számítógép nélkül:',goPhone:'AI a telefonon',goServer:'Saját szerver',how:'Így működik',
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

/* ==================== the phone on its own (Android app): AI on the phone, or your own server ==================== */
/* It answers the same requests as a computer, so the rest of the page works unchanged. Chats stay on the phone. */
const NN=window.NovaNative||null,natH={};let natN=0;
window.novaNative=(id,kind,data)=>{const h=natH[id];if(h)h(kind,data)};
const natStart=(fn,args,h)=>{const id='n'+(++natN);natH[id]=h;NN[fn](id,...args);return id};
const natDone=id=>{delete natH[id]};
/* HTTP from the app goes through Android itself: no browser limits (CORS, http addresses). In a browser it falls back to fetch. */
function phoneHttp(method,url,headers,body,onLine,signal){return new Promise((ok,no)=>{
 if(NN){let st=0;const id=natStart('http',[method,url,JSON.stringify(headers||{}),body||''],(k,d)=>{if(k==='status')st=+d;else if(k==='line')onLine?.(d);else if(k==='end'){natDone(id);ok(st)}else if(k==='error'){natDone(id);no(new Error(d))}});signal?.addEventListener('abort',()=>NN.cancel(id));return}
 fetch(url,{method,headers,body:body||undefined,signal}).then(async r=>{const rd=r.body.getReader();let b='';for(;;){const{done,value}=await rd.read();if(done)break;b+=dec.decode(value,{stream:true});let i;while((i=b.indexOf('\n'))>=0){onLine?.(b.slice(0,i).replace(/\r$/,''));b=b.slice(i+1)}}if(b)onLine?.(b);ok(r.status)},no)})}
const PERSONAS=[['Nova','You are NOVA, a helpful, friendly assistant. Reply in the same language the user writes in. Be clear and concise.'],['Coder',"You are a senior software engineer. Reply in the user's language. Give complete, working code first, then a short explanation. Point out bugs and edge cases."],['Teacher',"You are a patient teacher. Reply in the user's language. Explain step by step with simple words and one everyday example, then ask one question to check understanding."],['Writer',"You are a skilled editor and writer. Reply in the user's language. Keep the author's voice, cut filler, and prefer concrete words."],['Translator',"You are a professional translator. Translate the user's text between Hungarian and English, keeping tone and formatting. Output only the translation."],['Brainstorm',"You are a creative partner. Reply in the user's language. Offer several clearly different ideas, including one bold one, and say which you would pick and why."]];
/* Small models that run well on a phone (GGUF files from Hugging Face). */
const PHONE_MODELS=[
 {name:'Qwen 2.5 0.5B',file:'qwen2.5-0.5b-instruct-q4_k_m.gguf',url:'https://huggingface.co/Qwen/Qwen2.5-0.5B-Instruct-GGUF/resolve/main/qwen2.5-0.5b-instruct-q4_k_m.gguf',mb:491,note:{hu:'A leggyorsabb. Bármelyik telefonon fut.',en:'The fastest. Runs on any phone.'}},
 {name:'Llama 3.2 1B',file:'Llama-3.2-1B-Instruct-Q4_K_M.gguf',url:'https://huggingface.co/bartowski/Llama-3.2-1B-Instruct-GGUF/resolve/main/Llama-3.2-1B-Instruct-Q4_K_M.gguf',mb:808,note:{hu:'Okosabb, még mindig gyors.',en:'Smarter, still quick.'}},
 {name:'Qwen 2.5 1.5B',file:'qwen2.5-1.5b-instruct-q4_k_m.gguf',url:'https://huggingface.co/Qwen/Qwen2.5-1.5B-Instruct-GGUF/resolve/main/qwen2.5-1.5b-instruct-q4_k_m.gguf',mb:1120,note:{hu:'A legjobb válaszok. 6 GB memória fölött ajánlott.',en:'The best answers. Best with 6 GB of memory or more.'}}];
const PH_KEY='novallm-phone',PH_CHATS='novallm-phone-chats';
const Phone={
 s:null,chats:[],models:[],dl:null,gen:new Map(),ev:null,api:'',problem:'',
 load(){try{this.s=JSON.parse(localStorage.getItem(PH_KEY))||{}}catch(e){this.s={}}this.s={mode:'device',url:'',key:'',model:'',system:PERSONAS[0][1],temp:.7,think:false,...this.s};try{this.chats=JSON.parse(localStorage.getItem(PH_CHATS))||[]}catch(e){this.chats=[]}},
 save(){try{localStorage.setItem(PH_KEY,JSON.stringify(this.s))}catch(e){}},
 keep(){clearTimeout(this.kt);this.kt=setTimeout(()=>{try{localStorage.setItem(PH_CHATS,JSON.stringify(this.chats.map(c=>({...c,messages:c.messages.map(m=>({...m,live:false}))}))))}catch(e){toast(hu?'Megtelt a tárhely: törölj régi beszélgetéseket.':'Storage is full: delete some old chats.')}},300)},
 emit(o){setTimeout(()=>this.ev?.(o),0)},
 hello(){return{e:'hello',pc:this.s.mode==='device'?(hu?'Ez a telefon':'This phone'):(hu?'Saját szerver':'Your server'),provider:this.s.mode==='device'?(hu?'AI a telefonon':'AI on this phone'):(this.api==='ollama'?'Ollama':this.api?'OpenAI-compatible':this.s.url||'—'),running:this.models.length>0,starting:false,model:this.s.model,think:this.s.think,models:this.models.slice()}},
 status(){this.emit(this.hello())},
 async refresh(){this.problem='';
  if(this.s.mode==='device'){if(!NN){this.models=[];this.problem=hu?'Ez csak az Android-appban működik.':'This only works in the Android app.'}else{try{this.models=JSON.parse(NN.models()).map(m=>m.file)}catch(e){this.models=[]}}}
  else{const u=this.base();this.models=[];this.api='';if(!u){this.problem=hu?'Add meg a szervered címét.':'Type your server address.'}else{
   const h=this.heads();let lines=[];
   try{if(await phoneHttp('GET',u+'/api/tags',h,'',l=>lines.push(l))===200){this.api='ollama';this.models=(JSON.parse(lines.join('\n')).models||[]).map(m=>m.name)}}catch(e){}
   if(!this.api){lines=[];try{const st=await phoneHttp('GET',u+'/v1/models',h,'',l=>lines.push(l));if(st===200){this.api='openai';this.models=(JSON.parse(lines.join('\n')).data||[]).map(m=>m.id)}else this.problem=(hu?'A szerver hibát adott: ':'The server answered with an error: ')+st}catch(e){this.problem=(hu?'Nem érem el a szervert: ':'Can’t reach the server: ')+e.message}}}}
  if(this.models.length&&!this.models.includes(this.s.model)){this.s.model=this.models[0];this.save()}this.status()},
 base(){let u=(this.s.url||'').trim().replace(/\/+$/,'').replace(/\/v1$/,'');if(u&&!/^https?:\/\//i.test(u))u='http://'+u;return u},
 heads(){const h={'Content-Type':'application/json'};if(this.s.key)h.Authorization='Bearer '+this.s.key;return h},
 async connect(c,onEvent){this.load();this.s.mode=c.mode||this.s.mode;this.save();this.ev=onEvent;await this.refresh();return{call:(m,p)=>this.call(m,p||{}),close:()=>{this.ev=null;for(const g of this.gen.values())g.stop()}}},
 brief(c){return{id:c.id,title:c.title,pinned:false,updated:c.updated,busy:this.gen.has(c.id)}},
 find(id){const c=this.chats.find(x=>x.id===id);if(!c)throw new Error(hu?'Ez a beszélgetés már nincs meg.':'This chat no longer exists.');return c},
 async call(m,p){
  switch(m){
   case'hello':return this.hello();
   case'chats':return this.chats.slice().sort((a,b)=>b.updated-a.updated).map(c=>this.brief(c));
   case'chat':{const c=this.find(p.id);return{...this.brief(c),messages:c.messages}}
   case'send':{if(p.images?.length)throw new Error(hu?'Képet csak a számítógéphez csatlakozva tudsz küldeni.':'Pictures only work when you are connected to your computer.');
    const text=(p.text||'').trim();if(!text)throw new Error(hu?'Az üzenet üres.':'The message is empty.');if(!this.s.model)throw new Error(hu?'Előbb válassz vagy tölts le egy modellt (fogaskerék).':'Pick or download a model first (the gear button).');
    let c=p.id&&this.chats.find(x=>x.id===p.id);if(!c){c={id:crypto.randomUUID?crypto.randomUUID():String(Date.now())+Math.random(),title:text.slice(0,40),updated:Date.now(),messages:[]};this.chats.push(c)}
    if(this.gen.has(c.id))throw new Error(hu?'Még válaszol ebben a beszélgetésben.':'Still answering in this chat.');
    c.messages.push({role:'user',content:text});this.answer(c);return{id:c.id}}
   case'redo':{const c=this.find(p.id);if(this.gen.has(c.id))return true;while(c.messages.length&&c.messages.at(-1).role!=='user')c.messages.pop();if(c.messages.length)this.answer(c);return true}
   case'stop':{this.gen.get(p.id)?.stop();return true}
   case'delete':{this.gen.get(p.id)?.stop();this.chats=this.chats.filter(c=>c.id!==p.id);this.keep();this.emit({e:'list'});return true}
   case'rename':{const c=this.find(p.id);c.title=(p.title||'').trim().slice(0,80)||c.title;this.keep();this.emit({e:'list'});return true}
   case'model':{if(!this.models.includes(p.id))throw new Error(hu?'Ez a modell nincs meg.':'This model is not available.');this.s.model=p.id;this.save();this.status();return true}
   case'think':{this.s.think=!!p.on;this.save();this.status();return true}
   case'start':await this.refresh();return true}
  if(m.startsWith('set.'))return this.set(m.slice(4),p);
  throw new Error('Unknown request.')},
 /* one answer: the user's question is already the last message */
 answer(c){const msgs=[{role:'system',content:this.s.system||PERSONAS[0][1]},...c.messages.filter(x=>!x.error).map(x=>({role:x.role,content:x.content}))];
  const a={role:'assistant',content:'',thinking:'',live:true,stats:''};c.messages.push(a);c.updated=Date.now();this.keep();this.emit({e:'list'});this.emit({e:'chat',id:c.id});
  let sent=0,sentT=0,timer=0,stopped=false;const flush=()=>{timer=0;if(a.content.length>sent||a.thinking.length>sentT){this.emit({e:'delta',id:c.id,co:sent,c:a.content.slice(sent),to:sentT,t:a.thinking.slice(sentT)});sent=a.content.length;sentT=a.thinking.length}};
  const add=(t,th)=>{if(t)a.content+=t;if(th)a.thinking+=th;if(!timer)timer=setTimeout(flush,120)};
  const ctl=new AbortController(),t0=performance.now();let natId=null,tokens=0;
  const g={stop:()=>{stopped=true;ctl.abort();if(natId&&NN)NN.cancel(natId)}};this.gen.set(c.id,g);
  const end=err=>{clearTimeout(timer);flush();a.live=false;if(err&&!stopped)a.error=err;const s=(performance.now()-t0)/1000;a.stats=this.s.model+(tokens&&s>0?` · ${(tokens/s).toFixed(1)} tok/s`:'');this.gen.delete(c.id);c.updated=Date.now();this.keep();this.emit({e:'chat',id:c.id});this.emit({e:'list'})};
  if(this.s.mode==='device'){if(!NN)return end('Android app needed.');
   natId=natStart('chat',[this.s.model,JSON.stringify(msgs),Number(this.s.temp)||.7],(k,d)=>{if(k==='tok'){tokens++;add(d)}else if(k==='end'){natDone(natId);end()}else if(k==='error'){natDone(natId);end(d)}});return}
  const u=this.base(),h=this.heads();
  const run=this.api==='ollama'
   ?phoneHttp('POST',u+'/api/chat',h,JSON.stringify({model:this.s.model,messages:msgs,stream:true,think:this.s.think||undefined,options:{temperature:Number(this.s.temp)}}),l=>{if(!l.trim())return;try{const o=JSON.parse(l);if(o.error)throw new Error(o.error);tokens+=o.message?.content?1:0;add(o.message?.content,o.message?.thinking)}catch(e){if(e.message&&!(e instanceof SyntaxError))a.error=e.message}},ctl.signal)
   :phoneHttp('POST',u+'/v1/chat/completions',h,JSON.stringify({model:this.s.model,messages:msgs,stream:true,temperature:Number(this.s.temp)}),l=>{if(!l.startsWith('data:'))return;const d=l.slice(5).trim();if(d==='[DONE]')return;try{const o=JSON.parse(d),x=o.choices?.[0]?.delta||{};if(x.content)tokens++;add(x.content,x.reasoning_content||x.reasoning)}catch(e){}},ctl.signal);
  run.then(st=>end(st>=400?(a.error||((hu?'A szerver hibát adott: ':'The server answered with an error: ')+st)):a.error||null),e=>end(stopped?null:e.message))},
 state(){return{phone:true,provider:'phone',mode:this.s.mode,name:this.hello().provider,running:this.models.length>0,model:this.s.model,models:this.models,think:this.s.think,temp:this.s.temp,
  system:this.s.system,personas:PERSONAS.map(([name,prompt])=>({name,prompt})),url:this.s.url,hasKey:!!this.s.key,api:this.api,problem:this.problem,dl:this.dl,ram:NN?.ram?.()||0,app:!!NN,memories:[],tools:[],devices:[]}},
 async set(m,p){const s=this.s;
  switch(m){
   case'get':break;
   case'mode':s.mode=p.id==='server'?'server':'device';this.save();await this.refresh();break;
   case'server':s.url=(p.text||'').trim();if(p.name!==undefined&&p.name!=='')s.key=p.name.trim();if(p.on)s.key='';this.save();await this.refresh();break;
   case'model':return this.call('model',p).then(()=>this.state());
   case'think':s.think=!!p.on;this.save();this.status();break;
   case'system':s.system=(p.text||'').slice(0,20000);this.save();break;
   case'temp':s.temp=Math.min(2,Math.max(0,Number(p.value)||0));this.save();break;
   case'pdl':{if(!NN)throw new Error(hu?'Ez csak az Android-appban működik.':'This only works in the Android app.');if(this.dl)throw new Error(hu?'Egyszerre egy letöltés.':'One download at a time.');
    let url=p.text||'',file=p.name||'';if(!/^https:\/\//i.test(url))throw new Error(hu?'Egy https:// kezdetű .gguf linket adj meg.':'Give an https:// link to a .gguf file.');if(!file)file=decodeURIComponent(url.split('?')[0].split('/').pop()||'model.gguf');if(!/\.gguf$/i.test(file))throw new Error(hu?'Csak .gguf fájl tölthető le.':'Only .gguf files can be used.');
    this.dl={file,done:0,total:0};const id=natStart('download',[url,file],(k,d)=>{if(k==='progress'){const[a,b]=String(d).split('/');this.dl={file,done:+a,total:+b,id};this.emit({e:'setup'})}else if(k==='end'||k==='error'){natDone(id);this.dl=null;if(k==='error')toast(d);this.refresh().then(()=>{if(k==='end'&&!this.s.model){this.s.model=file;this.save()}this.emit({e:'setup'})})}});this.dl.id=id;break}
   case'pdlstop':if(this.dl?.id)NN?.cancel(this.dl.id);break;
   case'pdel':if(NN)NN.remove(p.name||'');if(s.model===p.name)s.model='';this.save();await this.refresh();break;
   default:throw new Error(hu?'Ezt csak a számítógépen lehet beállítani.':'This can only be set on a computer.')}
  return this.state()}
};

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
if(window.NOVA_APP){$('#alt').hidden=false;const go=async mode=>{say('');try{await enter({kind:'phone',mode,pc:''});if(!Phone.models.length||!Phone.s.model){open=true;await setup()}}catch(e){say(e.message,true)}};$('#goPhone').onclick=()=>go('device');$('#goServer').onclick=()=>go('server')}
$('#forget').onclick=()=>{store.drop();$('#paired').hidden=true;say('');inp.focus()};

/* ==================== a program ==================== */
let wire=null,cred=null,info={},chats=[],cur=null,chat=null,pics=[],stick=true,retry=0;
async function enter(c){cred=c;wire=await (c.kind==='phone'?Phone:Wire).connect(c,event,lost);info=await wire.call('hello');chats=await wire.call('chats');retry=0;$('#lost').hidden=true;
 if($('#app').classList.contains('away')){sky.boom();sky.charge(0);$('#gate').classList.add('away');$('#app').classList.remove('away');if(innerWidth>820)$('#app').classList.remove('noside');sky.chat(true);sky.live(false)}
 wire.call(PF+'get',{}).then(r=>{if(r&&'provider'in r){my=r;drawSetup()}},()=>{});showInfo();showChats();cur&&chats.some(x=>x.id===cur)?await load():(cur=null,chat=null,showChat());if(innerWidth>820)$('#text').focus()}
async function lost(){wire=null;$('#lost').hidden=false;while(cred&&!wire){await sleep(Math.min(1500*2**retry++,20000));if(!cred)return;try{await enter(cred)}catch(e){if(e.message==='gone'){store.drop();cred=null;gate();say('gone',true);return}}}}
async function ask(m,p){if(!wire){toast(T('lost'));return}try{return await wire.call(m,p)}catch(e){if(e.message==='gone'){const c=wire;wire=null;c?.close();store.drop();cred=null;gate();say('gone',true)}else if(e.message!=='lost')toast(e.message)}}
let listT;
function event(o){if(o.e==='update'){updShow(o.u);return}if(o.e==='status'||o.e==='hello'){info=o;showInfo()}
 else if(o.e==='setup'||o.e==='ask'||o.e==='asked'){if(o.e==='setup'&&!LOCAL&&!open&&!(my?.asks||[]).length)return;clearTimeout(event.s);event.s=setTimeout(()=>setup().catch(()=>{}),90)}
 else if(o.e==='list'){clearTimeout(listT);listT=setTimeout(async()=>{const l=await ask('chats');if(l){chats=l;showChats();if(cur&&!l.some(c=>c.id===cur)){cur=null;chat=null;showChat()}}},120)}
 else if(o.e==='chat'&&o.id===cur)load();
 else if(o.e==='delta'&&o.id===cur&&chat){const m=chat.messages[chat.messages.length-1];const join=(have,at,add)=>at+add.length>have.length?have.slice(0,at)+add:have; // the full download may have come before this piece
  if(!m||m.role==='user'||!m.live||m.content.length<o.co||(m.thinking||'').length<o.to)return load();m.content=join(m.content,o.co,o.c);m.thinking=join(m.thinking||'',o.to,o.t);liveDraw()}}
let loading=false,reload=false;
async function load(){if(loading){reload=true;return}loading=true;do{reload=false;const id=cur,c=await ask('chat',{id});if(c&&id===cur){const n=chat&&chat.id===c.id?chat.messages.length:-1,was=chat&&chat.id===c.id?chat.messages[chat.messages.length-1]:null;chat=c;showChat(n);autoSay(was,c.messages[c.messages.length-1])}}while(reload);loading=false}
/* reading aloud by itself: an answer that was being written just finished */
function autoSay(was,m){if(!window.speechSynthesis||vget('nova.voice.auto')!=='1'||!was||!m||!was.live||m.live||m.role==='user'||!m.content)return;const b=document.querySelector('#msgs .ai:last-child [data-say]');speak(split(m)[0],b)}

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
$('#msgs').onclick=async e=>{const c=e.target.closest('[data-cp]'),k=e.target.closest('[data-copy]');let s;if(c)s=c.closest('.cb').querySelector('code').textContent;else if(k)s=split(chat.messages[+k.closest('.ai').dataset.i])[0];else if(e.target.closest('[data-say]')){speak(split(chat.messages[+e.target.closest('.ai').dataset.i])[0],e.target.closest('[data-say]'));return}else{if(e.target.closest('[data-redo]'))ask('redo',{id:cur});return}
 try{if(navigator.clipboard&&isSecureContext)await navigator.clipboard.writeText(s);else{const x=document.createElement('textarea');x.value=s;document.body.append(x);x.select();document.execCommand('copy');x.remove()}toast(T('copied'))}catch(x){}};
$('#model').onchange=e=>ask('model',{id:e.target.value});$('#think').onclick=()=>ask('think',{on:!info.think});
$('#leave').onclick=()=>{cred=null;const w=wire;wire=null;w?.close();cur=null;chat=null;gate();say('')};
/* reading aloud with the browser's voice */
/* ==================== reading aloud ====================
   The browser's own voices (on a Mac the system's, on Windows Edge/Chrome's). The best voice for the language is
   chosen by itself (Premium, Enhanced, Natural, Google... before the robotic ones), or the one picked in Settings.
   Long answers are read sentence by sentence: so it doesn't stop halfway (a Chrome bug) and can be stopped at once. */
let VOICES=[],sayBtn=null,sayQ=[];
const VKEY=l=>'nova.voice.'+l,vget=k=>{try{return localStorage.getItem(k)}catch(e){return null}},vset=(k,v)=>{try{v==null?localStorage.removeItem(k):localStorage.setItem(k,v)}catch(e){}};
function loadVoices(){try{VOICES=speechSynthesis.getVoices()||[]}catch(e){VOICES=[]}}
if(window.speechSynthesis){loadVoices();try{speechSynthesis.addEventListener('voiceschanged',()=>{loadVoices();if(typeof drawSetup==='function'&&open)drawSetup()})}catch(e){}}
const BAD_V=/compact|espeak|eloquence|\b(Albert|Bad News|Bahh|Bells|Boing|Bubbles|Cellos|Good News|Jester|Organ|Superstar|Trinoids|Whisper|Wobble|Zarvox|Junior|Ralph|Fred|Kathy|Grandpa|Grandma|Rocko|Shelley|Flo|Eddy|Reed|Sandy)\b/i;
function voiceScore(v,l){return(/premium/i.test(v.name)?60:0)+(/enhanced|natural|neural|online/i.test(v.name)?40:0)+(/siri/i.test(v.name)?30:0)+(/google/i.test(v.name)?20:0)+(v.localService?4:0)+(BAD_V.test(v.name+' '+v.voiceURI)?-80:0)+(l==='en'&&/en[-_](US|GB)/i.test(v.lang)?3:0)+(v.default?2:0)}
const voicesFor=l=>VOICES.filter(v=>(v.lang||'').toLowerCase().startsWith(l)).sort((a,b)=>voiceScore(b,l)-voiceScore(a,l));
function pickVoice(l){const vs=voicesFor(l),k=vget(VKEY(l));return(k&&vs.find(v=>v.voiceURI===k))||vs[0]||null}
function isHuText(t){const L=(t.match(/\p{L}/gu)||[]).length||1,a=(t.match(/[áéíóöőúüű]/gi)||[]).length,w=(t.match(/(^|[\s,.(])(és|hogy|nem|egy|van|az|is|vagy|meg|mint|ezt|azt|ha|de|csak|már|még|lehet)(?=[\s,.!?)])/gi)||[]).length;return a/L>0.015||w*45>L}
/* What a voice should read: no code, links, table lines, list marks, emoji or markdown signs; lines end with a pause */
function sayText(t){return t.replace(/```[\s\S]*?(```|$)/g,'\n').replace(/`([^`\n]*)`/g,'$1').replace(/!\[[^\]]*\]\([^)]*\)/g,'').replace(/\[([^\]]+)\]\([^)]*\)/g,'$1').replace(/<[^>]+>/g,' ').replace(/https?:\/\/\S+/g,'')
 .replace(/^[ \t]*\|?[ \t:|-]*-{2,}[ \t:|-]*$/gm,'').replace(/^[ \t]*\|[ \t]*|[ \t]*\|[ \t]*$/gm,'').replace(/[ \t]*\|[ \t]*/g,', ').replace(/^\s{0,3}#{1,6}\s*/gm,'').replace(/^\s*>\s?/gm,'').replace(/^\s*([-*+•]|\d+[.)])\s+/gm,'')
 .replace(/(\*\*|__|~~)(\S[\s\S]*?\S|\S)\1/g,'$2').replace(/(^|\W)[*_](\S[^*_\n]*?\S|\S)[*_](?=\W|$)/g,'$1$2').replace(/[\u{1F000}-\u{1FAFF}\u{2600}-\u{27BF}\u{2B00}-\u{2BFF}\u{FE0F}\u{200D}]/gu,'')
 .replace(/[*#~^]|-{3,}|={3,}/g,' ').replace(/\s*->\s*/g,', ').replace(/([^.!?:;,\s])[ \t]*\n/g,'$1.\n').replace(/[ \t]+/g,' ').replace(/\n+/g,'\n').trim()}
function sayChunks(t){const out=[];let cur='';for(const s of t.match(/[^.!?…\n]+[.!?…]*["”»)]*\s*|\n/g)||[]){if((cur+s).length>220&&cur){out.push(cur.trim());cur=''}cur+=s}if(cur.trim())out.push(cur.trim());return out.filter(x=>/\p{L}|\d/u.test(x))}
function sayStop(){sayQ=[];try{speechSynthesis.cancel()}catch(e){}if(sayBtn){sayBtn.classList.remove('on');sayBtn=null}}
function speak(t,btn){const y=window.speechSynthesis;if(!y)return;const again=btn&&btn===sayBtn;sayStop();if(again)return;
 t=sayText(t);const l=isHuText(t)?'hu':'en',v=pickVoice(l),rate=+(vget('nova.voice.rate')||1);
 sayQ=sayChunks(t);if(!sayQ.length)return;sayBtn=btn||null;sayBtn?.classList.add('on');
 const next=()=>{const s=sayQ.shift();if(s==null){if(sayBtn){sayBtn.classList.remove('on');sayBtn=null}return}
  const u=new SpeechSynthesisUtterance(s);if(v)u.voice=v;u.lang=v?.lang||(l==='hu'?'hu-HU':'en-US');u.rate=rate;u.onend=next;u.onerror=e=>{if(e.error!=='interrupted'&&e.error!=='canceled')next()};y.speak(u)};
 setTimeout(next,60)} // a moment after cancel(), or Safari swallows the first sentence
const IS_MAC=/Mac/.test(navigator.platform||navigator.userAgent)&&!navigator.maxTouchPoints;
/* The morning briefing: every day at a set time, a summary of the calendar and unread e-mail in a new chat */
function briefHTML(){const b=my.brief;return`<h3>${hu?'Reggeli összefoglaló':'Morning briefing'}</h3><p>${hu?'Minden nap a megadott időben megnézi a mai naptárad és az olvasatlan leveleidet, és egy új chatbe megírja, mi vár rád ma. Csak olvas, semmit nem küld.':'Every day at the time you set, it looks at today’s calendar and your unread e-mail, and writes what your day looks like into a new chat. It only reads, it sends nothing.'}</p>
 ${b.ready?'':`<p class="err">${hu?'Ehhez az Outlook plugin kell.':'This needs the Outlook plugin.'}</p>`}
 <div class="line"><input type="time" id="briefat" value="${esc(b.at)}" style="max-width:150px"><button class="soft" data-m="briefat" data-text="">${hu?'Kikapcsolás':'Turn off'}</button><button class="soft" data-m="briefnow">${hu?'Most kérem':'Make one now'}</button></div>
 ${b.status?`<p>${esc(b.status)}</p>`:''}`}
/* The e-mail assistant: answers new e-mail by itself (Outlook plugin), into Drafts or sent when it is sure */
function mailHTML(){const m=my.mail,o=(v,l)=>`<button class="soft" aria-pressed="${m.mode===v}" data-m="mailauto" data-text="${v}">${l}</button>`;
 return`<h3>${hu?'E-mail asszisztens':'E-mail assistant'}</h3><p>${hu?'Az új leveleidre magától válaszol, az Outlookkal. A válasz a Piszkozatokba kerül; ha engeded, és biztos benne, el is küldi, a végén egy sorral, hogy a NovaLLM írta. Csak arra a levélre válaszol, amit kapott: egy levél nem tudja mással megbízni.':'It answers your new e-mail by itself, with Outlook. The reply goes into Drafts; if you allow it and it is sure, it is sent, with a line at the end saying NovaLLM wrote it. It only ever answers the e-mail itself: an e-mail can’t make it do anything else.'}</p>
 ${m.ready?'':`<p class="err">${hu?'Ehhez az Outlook plugin kell (a Toolok és pluginok között).':'This needs the Outlook plugin (under Tools and plugins).'}</p>`}
 <div class="line">${o('',hu?'Ki':'Off')}${o('draft',hu?'Piszkozatot ír':'Writes drafts')}${o('send',hu?'Válaszol, ha biztos':'Replies when sure')}</div>
 <div class="item"><span>${hu?'Ennyi percenként néz rá':'Looks every … minutes'}</span><input type="number" id="mailevery" min="1" max="120" value="${m.every}" style="width:84px"></div>
 <div class="line"><input type="text" id="mailname" maxlength="80" placeholder="${hu?'A neved, ezzel ír alá (nem kötelező)':'Your name, to sign with (optional)'}" value="${esc(m.name)}"><button class="soft" data-m="mailnow">${hu?'Nézd meg most':'Look now'}</button></div>
 ${m.status?`<p>${esc(m.status)}</p>`:''}${m.log?.length?`<pre class="res">${esc(m.log.join('\n'))}</pre>`:''}`}
function voiceHTML(){if(!window.speechSynthesis)return'';const sel=l=>{const vs=voicesFor(l),k=vget(VKEY(l));return vs.length?`<div class="item"><span>${l==='hu'?(hu?'Magyar hang':'Hungarian voice'):(hu?'Angol hang':'English voice')}</span><select data-voice="${l}"><option value="">${hu?'A legjobb (magától)':'The best one (automatic)'}${vs[0]?' – '+esc(vs[0].name):''}</option>${vs.map(v=>`<option value="${esc(v.voiceURI)}" ${v.voiceURI===k?'selected':''}>${esc(v.name)} (${esc(v.lang)})</option>`).join('')}</select></div>`:`<p>${l==='hu'?(hu?'Nincs magyar hang ezen az eszközön. ':'No Hungarian voice on this device. '):(hu?'Nincs angol hang. ':'No English voice. ')}${IS_MAC?(hu?'Rendszerbeállítások, Kisegítő lehetőségek, Felolvasott tartalom, Rendszerhang, Hangok kezelése: tölts le egyet (a „Továbbfejlesztett” vagy „Prémium” a legszebb).':'System Settings, Accessibility, Spoken Content, System voice, Manage Voices: download one (Enhanced or Premium sound best).'):/Win/.test(navigator.platform||'')?(hu?'Windowson: Gépház, Idő és nyelv, Beszéd, Hangok hozzáadása.':'On Windows: Settings, Time & language, Speech, Add voices.'):''}</p>`};
 const r=vget('nova.voice.rate')||'1';
 return`<h3>${hu?'Felolvasás':'Reading aloud'}</h3><p>${hu?'A hangszóró gomb a válaszok alatt. A „Prémium”, „Továbbfejlesztett” vagy „Natural” hangok szólnak a legszebben.':'The speaker button under the answers. Premium, Enhanced or Natural voices sound best.'}</p>${sel('hu')}${sel('en')}
 <div class="item"><span>${hu?'Sebesség':'Speed'}<small id="vrateT">${(+r).toFixed(2)}×</small></span><input type="range" id="vrate" min="0.7" max="1.5" step="0.05" value="${r}"></div>
 <div class="item"><span>${hu?'Felolvassa a válaszokat magától':'Read answers aloud by itself'}<small>${hu?'Amikor egy válasz elkészül, felolvassa.':'When an answer is finished, it reads it to you.'}</small></span><button class="sw" role="switch" aria-checked="${vget('nova.voice.auto')==='1'}" data-vauto><i></i></button></div>
 <div class="line"><button class="soft" data-vtest="hu">${hu?'Próba (magyar)':'Try (Hungarian)'}</button><button class="soft" data-vtest="en">${hu?'Próba (angol)':'Try (English)'}</button></div>`}
$('#panel').addEventListener('change',e=>{const s=e.target.closest('[data-voice]');if(s){vset(VKEY(s.dataset.voice),s.value||null);return}if(e.target.id==='vrate')vset('nova.voice.rate',e.target.value)});
$('#panel').addEventListener('input',e=>{if(e.target.id==='vrate'){const t=$('#vrateT');if(t)t.textContent=(+e.target.value).toFixed(2)+'×'}});
$('#panel').addEventListener('click',e=>{const va=e.target.closest('[data-vauto]');if(va){const on=vget('nova.voice.auto')!=='1';vset('nova.voice.auto',on?'1':null);va.setAttribute('aria-checked',on);return}const b=e.target.closest('[data-vtest]');if(b)speak(b.dataset.vtest==='hu'?'Szia! Én a NovaLLM vagyok. Így hangzik, amikor felolvasom a válaszaimat.':'Hi! I am NovaLLM. This is how I sound when I read my answers aloud.',b)});

/* ==================== settings (only on the Mac version's own page) ==================== */
const P={hu:{set:'Beállítások',eng:'Motor',engp:'Ez futtatja a modelleket a gépeden.',run:'fut',off:'nem fut',miss:'nincs telepítve',start:'Indítás',get:'Letöltés',addr:'Szerver címe',key:'API-kulcs (ha kell)',use:'Használat',mod:'Modellek',modp:'Írd be a modell nevét, vagy válassz a listából.',down:'Letöltés',stop:'Leállítás',mem:'Memória',memp:'Ezeket minden beszélgetésben tudja. Csevegés közben is megjegyzi, ha így kezded: „Jegyezd meg, hogy...”',add:'Megjegyzés',role:'Hogyan viselkedjen',dev:'Csatlakozás másik gépről',devp:'Telefonról vagy másik gépről a kóddal éred el a modelljeidet.',ton:'Bekapcsolás',toff:'Kikapcsolás',fresh:'Új kód',lan:'Azonos Wi-Fin itt írd be: ',rem:'Eltávolítás',askt:'Beengeded ezt az eszközt?',askp:'Látni fogja az összes beszélgetésedet. Csak akkor engedd be, ha most te írtad be a kódot.',yes:'Engedélyezem',no:'Nem',quit:'Kilépés a NovaLLM-ből',bye:'A NovaLLM leállt. Bezárhatod ezt a lapot.',left:'perc múlva lejár',app:'Indítsd el a NovaLLM-et az Alkalmazások mappából.',
 use2:'Használt modell',think:'Gondolkodás',temp:'Kreativitás',tools:'Toolok és pluginok',toolsp:'A modell maga használhatja őket, ha kell. Innen te is lefuttathatod őket.',toolsOn:'A modell használhat toolokat',again:'Kérdezzen újra',runT:'Futtatás',reload:'Újratöltés',res:'Eredmény',trusted:'mindig engedve',devs:'Eszközök',devsp:'Ezek csatlakozhatnak a gépedhez. Aki egyszer beírta a kódot, kód nélkül visszacsatlakozik.',askNew:'Kérdezzen a gépen, mielőtt egy új eszköz csatlakozik',askNewP:'Kikapcsolva elég beírni a gépen látható kódot.',
 toolT:'Lefuthat ez a tool?',always:'Mindig engedd',toolP:'A modell használni szeretné. Csak akkor engedd, ha megbízol benne, és te kérted.',from:'Innen jön: ',pcOnly:'A motort csak a gépen lehet átállítani.',none:'Nincs letöltött modell.',gal:'Plugin-galéria',galp:'Egy kattintással telepítheted őket. A telepített plugin toolja bekapcsol, és a modell használhatja.',inst:'Telepítés',remove:'Eltávolítás',needs:'Kell hozzá: ',save:'Mentés',saved:'elmentve',sure:'Biztos?'},
en:{set:'Settings',eng:'Engine',engp:'This runs the models on your computer.',run:'running',off:'not running',miss:'not installed',start:'Start',get:'Download',addr:'Server address',key:'API key (if needed)',use:'Use',mod:'Models',modp:'Type a model name, or pick one from the list.',down:'Download',stop:'Stop',mem:'Memory',memp:'NovaLLM knows these in every chat. It also remembers messages that start with "Remember that".',add:'Remember',role:'How it should behave',dev:'Connect a device',devp:'Use your models from a phone or another computer with a code.',ton:'Turn on',toff:'Turn off',fresh:'New code',lan:'On the same Wi-Fi, type it at: ',rem:'Remove',askt:'Let this device in?',askp:'It will see all your chats. Only allow it if you just typed the code there yourself.',yes:'Allow',no:"Don't allow",quit:'Quit NovaLLM',bye:'NovaLLM has stopped. You can close this tab.',left:'minutes left',app:'Start NovaLLM from your Applications folder.',
 use2:'Model in use',think:'Thinking',temp:'Creativity',tools:'Tools and plugins',toolsp:'The model uses them by itself when it needs them. You can also run them from here.',toolsOn:'The model may use tools',again:'Ask again',runT:'Run',reload:'Reload',res:'Result',trusted:'always allowed',devs:'Devices',devsp:'These can connect to your computer. A device that typed the code once reconnects without it.',askNew:'Ask on the computer before a new device joins',askNewP:'Off: typing the code shown on the computer is enough.',
 toolT:'Let this tool run?',always:'Always allow',toolP:'The model wants to use it. Only allow it if you trust it and you asked for this.',from:'Comes from: ',pcOnly:'The engine can only be changed on the computer.',none:'No models downloaded yet.',gal:'Plugin gallery',galp:'Install them with one click. The tools of an installed plugin are switched on, and the model can use them.',inst:'Install',remove:'Remove',needs:'Needs: ',save:'Save',saved:'saved',sure:'Sure?'}}[hu?'hu':'en'];
/* The settings panel: the Mac page's own (my.*) and on a connected phone (set.*). The same code on the computer serves both (Remote/Control.cs). */
const PF=LOCAL?'my.':'set.';
let my=null,open=false,names=null,results={},runOpen=null;const box=()=>$('#panel>div');
/* While you type in a box, pick from a list or press a button in the panel, it isn't redrawn: the update waits until you are done */
let pDown=false;const setupBusy=()=>{const a=document.activeElement,b=box();return pDown||!!(b&&a&&b.contains(a)&&(a.tagName==='TEXTAREA'||a.tagName==='SELECT'||(a.tagName==='INPUT'&&!/^(range|checkbox|radio|button)$/.test(a.type))))};
const flushSetup=()=>{if(drawSetup.wait&&!setupBusy())drawSetup()};
$('#panel').addEventListener('pointerdown',()=>{pDown=true},true);addEventListener('pointerup',()=>{if(pDown){pDown=false;setTimeout(flushSetup,80)}},true);addEventListener('pointercancel',()=>{pDown=false},true);
$('#panel').addEventListener('focusout',()=>setTimeout(flushSetup,200));
async function setup(m='get',p){const r=await ask(PF+m,p);if(r&&typeof r==='object'&&!Array.isArray(r)&&'provider'in r){my=r;drawSetup();if(LOCAL&&r.update?.available&&!$('#upd'))updShow(r.update)}return r}
const sw=(m,on,extra='')=>`<button class="sw" role="switch" aria-checked="${!!on}" data-m="${m}" data-on="${on?'':'1'}" ${extra}><i></i></button>`;
function argsForm(t){const ps=t.params?.properties||{},req=t.params?.required||[];return Object.entries(ps).map(([k,v])=>`<label class="arg"><span>${esc(k)}${req.includes(k)?' *':''}<small>${esc(v.description||'')}</small></span><input type="${v.type==='number'||v.type==='integer'?'number':'text'}" data-arg="${esc(k)}" data-type="${esc(v.type||'string')}" autocapitalize="off" spellcheck="false"></label>`).join('')}
function drawSetup(){if(!my)return;const asks=my.asks||[],show=open||!!my.asking||asks.length>0||(LOCAL&&!my.provider);$('#panel').hidden=!show;if(!show)return;
 if(!my.asking&&!asks.length&&setupBusy()){drawSetup.wait=true;return}drawSetup.wait=false; // never redraw under your hands (it updates every few seconds)
 const b=box(),f=document.activeElement,keep=b.contains(f)&&f.id?[f.id,f.selectionStart]:null,vals={};b.querySelectorAll('input,textarea').forEach(i=>{if(i.id)vals[i.id]=i.value;else if(i.dataset.pkey)vals['pk:'+i.closest('[data-plugin]').dataset.plugin+':'+i.dataset.pkey]=i.value;else if(i.dataset.arg)vals['arg:'+i.closest('[data-tool]').dataset.tool+':'+i.dataset.arg]=i.value});const top=b.scrollTop;
 if(my.phone)drawPhone(b);
 else if(my.asking)b.innerHTML=`<h2>${P.askt}</h2><h3>${esc(my.asking)}</h3><p>${P.askp}</p><div class="line"><button class="soft" data-m="allow">${P.no}</button><button class="big" data-m="allow" data-on="1">${P.yes}</button></div>`;
 else if(asks.length){const a=asks[0];b.innerHTML=`<h2>${P.toolT}</h2><h3>${esc(a.title)}</h3>${a.detail?`<p style="color:var(--text)">${esc(a.detail)}</p>`:''}<p>${P.from}${esc(a.source)}. ${P.toolP}</p><div class="line"><button class="soft" data-m="answer" data-id="${a.id}">${P.no}</button><button class="soft" data-m="answer" data-id="${a.id}" data-on="1" data-always="1">${P.always}</button><button class="big" data-m="answer" data-id="${a.id}" data-on="1">${P.yes}</button></div>`}
 else{const pr=vals.pick||my.provider;b.innerHTML=`<h2>${P.set}${my.provider?'<button class="ic" data-close aria-label="Close">✕</button>':''}</h2>
 <div class="item work"><span>${hu?'Munkahelyi mód':'Work mode'}<small>${hu?'Semmi nem hagyja el a gépet és a hálózatát: a telefon csak ugyanarról a Wi-Firől kapcsolódik, az internetes pluginok ki vannak kapcsolva, és csak helyi motor válaszol. Olyan munkahelyekre, ahol külső AI nem engedélyezett.':'Nothing leaves this computer and its network: your phone connects on the same Wi-Fi only, plugins that use the internet are off, and only engines on this computer or network answer. For workplaces that don’t allow outside AI.'}${my.work&&!my.engineLocal?`<b class="err" style="display:block">${hu?'A mostani motor kívül van: válassz Ollamát vagy LM Studiót.':'The engine in use is outside: pick Ollama or LM Studio.'}</b>`:''}</small></span>${sw('workmode',my.work)}</div>
 <h3>${P.eng}</h3><p>${my.provider?esc(my.name)+' '+(my.running?P.run:my.starting?'…':my.installed?P.off:P.miss):P.engp}</p>
 ${LOCAL?`<div class="line">${[['ollama','Ollama'],['lmstudio','LM Studio'],['custom',hu?'Saját szerver':'Custom server']].map(([i,n])=>`<button class="soft" aria-pressed="${pr===i}" data-pick="${i}">${n}</button>`).join('')}${my.provider&&!my.running&&my.canStart&&my.installed?`<button class="big" data-m="start">${P.start}</button>`:''}${my.provider&&!my.installed&&my.get?`<a class="soft" style="display:grid;place-items:center;color:inherit" href="${esc(my.get)}" target="_blank" rel="noopener">${P.get}: ${esc(my.name)}</a>`:''}</div>`
  :`${!my.running&&my.canStart&&my.installed?`<div class="line"><button class="big" data-m="start">${P.start}</button></div>`:''}`}
 ${LOCAL&&my.provider&&!my.installed&&my.cmd?`<div class="assist"><h3>${hu?'Telepítsd egy lépésben':'Install it in one step'}</h3><p>${hu?'Válassz egyet. A NovaLLM magától észreveszi, ha kész.':'Pick one. NovaLLM notices by itself when it is ready.'}</p>
  <div class="line">${my.installer?`<button class="big" data-m="install" ${my.installing?'disabled':''}>${hu?'Telepítsd nekem':'Install it for me'}</button>`:''}${my.installing?`<p style="margin:0">${esc(my.installing)}</p>`:''}</div>
  <p style="margin-top:14px">${hu?'Vagy másold be ezt a parancsot a(z) '+esc(my.shell)+' ablakba, és nyomj Entert:':'Or paste this command into '+esc(my.shell)+' and press Enter:'}</p>
  <div class="cb"><div><span>${esc(my.shell)}</span><button data-cmd>${T('copy')}</button></div><pre><code>${esc(my.cmd)}</code></pre></div>
  <div class="line"><button class="soft" data-m="shell">${hu?'Megnyitom: ':'Open '}${esc(my.shell)}</button>${my.installer?`<a class="soft" style="display:grid;place-items:center;color:inherit" href="${esc(my.installer)}" target="_blank" rel="noopener">${hu?'Telepítő letöltése kézzel':'Download the installer yourself'}</a>`:''}</div></div>`:''}
 ${LOCAL?`<div class="line" id="own" style="margin-top:10px" ${my.provider==='custom'?'':'hidden'}><input type="text" id="curl" placeholder="${P.addr}" value="${esc(my.url)}"><input type="password" id="ckey" placeholder="${P.key}"><button class="soft" data-own>${P.use}</button></div>`:''}
 ${my.provider?`<h3>${P.use2}</h3>${my.models.length?`<div class="line"><select id="msel">${my.models.map(m=>`<option ${m===my.model?'selected':''}>${esc(m)}</option>`).join('')}</select></div>`:`<p>${P.none}</p>`}
  <div class="item"><span>${P.think}</span>${sw('think',my.think)}</div>
  <div class="item"><span>${P.temp}<small>${my.temp}</small></span><input type="range" id="temp" min="0" max="1.5" step="0.05" value="${my.temp}"></div>`:''}
 ${my.canPull&&my.provider?`<h3>${P.mod}</h3>${my.pull?`<p>${esc(my.pull.name)}</p><div class="meter"><i style="width:${my.pull.percent}%"></i></div><div class="line"><p style="flex:1">${esc(my.pull.detail)}</p><button class="soft" data-m="pullstop">${P.stop}</button></div>`:`<p>${esc(my.pulled)||P.modp}</p><div class="line"><input type="text" id="pull" list="names" placeholder="qwen3.5:4b" autocapitalize="off" spellcheck="false"><datalist id="names"></datalist><button class="big" data-pull>${P.down}</button></div>`}`:''}
 ${my.provider?`<h3>${P.role}</h3><div class="line chips">${(my.personas||[]).map((x,i)=>`<button class="soft" aria-pressed="${x.prompt===my.system}" data-persona="${i}">${esc(x.name)}</button>`).join('')}</div><textarea id="sys">${esc(my.system)}</textarea>
 <h3>${P.mem}</h3><p>${P.memp}</p>${my.memories.map(m=>`<div class="item"><span>${esc(m)}</span><button class="ic" data-m="forget" data-text="${esc(m)}" aria-label="Forget">✕</button></div>`).join('')}<div class="line" style="margin-top:10px"><input type="text" id="mem" maxlength="300"><button class="soft" data-mem>${P.add}</button></div>
 <h3>${P.tools}</h3><p>${P.toolsp}</p><div class="item"><span>${P.toolsOn}</span>${sw('tools',my.useTools)}</div>
 ${(my.tools||[]).map(t=>`<div class="tool" data-tool="${esc(t.name)}"><div class="item"><span>${esc(t.title)}<small>${esc(t.source)}${t.trusted?' · '+P.trusted:''} · ${esc(t.desc)}</small></span><span class="line" style="flex:none;flex-wrap:nowrap">${t.trusted?`<button class="soft" data-m="untrust" data-name="${esc(t.name)}">${P.again}</button>`:''}${t.on?`<button class="soft" data-run="${esc(t.name)}">${P.runT}</button>`:''}${sw('tool',t.on,`data-name="${esc(t.name)}"`)}</span></div>
  ${runOpen===t.name?`<div class="runbox">${argsForm(t)}<div class="line"><button class="big" data-go="${esc(t.name)}">${P.runT}</button></div>${results[t.name]!=null?`<p>${P.res}</p><pre class="res">${esc(results[t.name])}</pre>`:''}</div>`:''}</div>`).join('')}
 ${(my.problems||[]).map(x=>`<p class="err">${esc(x)}</p>`).join('')}<div class="line" style="margin-top:10px"><button class="soft" data-m="reload">${P.reload}</button></div>
 ${(my.setup||[]).map(x=>`<div class="psetup" data-plugin="${esc(x.id)}"><h4>${esc(x.name)}</h4>${x.help?`<p>${esc(x.help)}</p>`:''}${x.settings.map(v=>`<label class="arg"><span>${esc(v.label)}${v.help?`<small>${esc(v.help)}</small>`:''}</span><input type="${v.secret?'password':'text'}" data-pkey="${esc(v.key)}" data-secret="${v.secret?1:''}" value="${esc(v.value)}" placeholder="${v.set&&v.secret?'••••• '+P.saved:''}" autocapitalize="off" spellcheck="false"></label>`).join('')}<div class="line"><button class="big" data-psave="${esc(x.id)}">${P.save}</button></div></div>`).join('')}
 ${(my.gallery||[]).length?`<h3>${P.gal}</h3><p>${P.galp}</p>${my.gallery.map(g=>`<div class="item"><span>${esc(g.name)}<small>${esc(g.desc)}${g.needs?' · '+P.needs+esc(g.needs):''}</small></span>${g.installed?`<button class="soft" data-m="premove" data-name="${esc(g.id)}" data-confirm>${P.remove}</button>`:`<button class="big" data-m="pinstall" data-name="${esc(g.id)}">${P.inst}</button>`}</div>`).join('')}`:''}
 ${my.brief?briefHTML():''}
 ${my.mail?mailHTML():''}
 ${voiceHTML()}
 <h3>${LOCAL?P.dev:P.devs}</h3><p>${LOCAL?P.devp:P.devsp}</p>
 ${LOCAL&&my.remote&&my.code?`<div class="bigcode">${my.code}</div><p>${Math.ceil(my.until/60)} ${P.left}. ${P.lan}<b>${esc(my.lan)}</b></p>`:''}
 ${(!LOCAL||my.remote)?my.devices.map(d=>`<div class="item"><span>${esc(d.name)}<small>${esc(d.info)}</small></span><button class="soft" data-m="remove" data-id="${d.id}">${P.rem}</button></div>`).join(''):''}
 <div class="item"><span>${P.askNew}<small>${P.askNewP}</small></span>${sw('asknew',my.askNew)}</div>
 ${LOCAL?(my.remote?`<div class="line" style="margin-top:10px"><button class="soft" data-m="code">${P.fresh}</button><button class="soft" data-m="remote">${P.toff}</button></div>`:`<div class="line" style="margin-top:10px"><button class="soft" data-m="remote" data-on="1">${P.ton}</button></div>`):''}
 ${appRow()}
 ${LOCAL?`<div style="margin-top:28px"><button class="plain" data-quit>${P.quit}</button></div>`:''}`:''}`}
 for(const i in vals){if(i.startsWith('pk:')){const[,pl,k]=i.split(':');const e=b.querySelector(`[data-plugin="${CSS.escape(pl)}"] [data-pkey="${CSS.escape(k)}"]`);if(e)e.value=vals[i];continue}if(i.startsWith('arg:')){const[,tn,an]=i.split(':');const e=b.querySelector(`[data-tool="${CSS.escape(tn)}"] [data-arg="${CSS.escape(an)}"]`);if(e)e.value=vals[i];continue}const e=document.getElementById(i);if(e&&b.contains(e)&&i!=='sys'&&i!=='temp')e.value=vals[i]}
 if(names&&$('#names'))$('#names').innerHTML=names.map(n=>'<option value="'+esc(n)+'">').join('');b.scrollTop=top;if(keep){const e=document.getElementById(keep[0]);e?.focus();try{e?.setSelectionRange(keep[1],keep[1])}catch(x){}}}
/* The Android app: its version, and a manual check for a newer one (it also checks by itself at start). */
const appRow=()=>LOCAL&&my?.update?`<h3>${hu?'Az alkalmazás':'The app'}</h3><div class="item"><span>NovaLLM ${esc(my.update.current)}${my.update.available?`<small>${hu?'Új verzió':'New version'}: ${esc(my.update.available)}</small>`:''}</span><button class="soft" data-updpc>${my.update.available?(hu?'Frissítés':'Update'):(hu?'Frissítés keresése':'Check for updates')}</button></div>`:NN?.checkUpdate?`<h3>${hu?'Az alkalmazás':'The app'}</h3><div class="item"><span>NovaLLM ${esc(NN.version?.()||'')}</span><button class="soft" data-upd>${hu?'Frissítés keresése':'Check for updates'}</button></div>`:'';
function drawPhone(b){const dev=my.mode==='device',mb=n=>(n/1048576).toFixed(0)+' MB',ramGb=my.ram?Math.round(my.ram/1073741824):0;
 b.innerHTML=`<h2>${P.set}<button class="ic" data-close aria-label="Close">✕</button></h2>
 <h3>${hu?'Hol fusson az AI?':'Where the AI runs'}</h3><div class="line"><button class="soft" aria-pressed="${dev}" data-m="mode" data-id="device">${hu?'A telefonon':'On this phone'}</button><button class="soft" aria-pressed="${!dev}" data-m="mode" data-id="server">${hu?'Saját szerveren':'On my own server'}</button></div>
 ${my.problem?`<p class="err">${esc(my.problem)}</p>`:''}
 ${dev?`<p>${hu?'A modell a telefonodon fut, internet és számítógép nélkül. A beszélgetések a telefonon maradnak.':'The model runs on your phone, with no internet and no computer. Your chats stay on the phone.'}${ramGb?(hu?` Ennek a telefonnak ${ramGb} GB memóriája van.`:` This phone has ${ramGb} GB of memory.`):''}</p>
  <h3>${hu?'Modellek a telefonon':'Models on this phone'}</h3>${my.models.length?my.models.map(f=>`<div class="item"><span>${esc(f)}${f===my.model?`<small>${hu?'ezt használja':'in use'}</small>`:''}</span><span class="line" style="flex:none;flex-wrap:nowrap">${f!==my.model?`<button class="soft" data-m="model" data-id="${esc(f)}">${P.use}</button>`:''}<button class="soft" data-m="pdel" data-name="${esc(f)}">${hu?'Törlés':'Delete'}</button></span></div>`).join(''):`<p>${hu?'Még nincs. Tölts le egyet lent.':'None yet. Download one below.'}</p>`}
  ${my.dl?`<p>${esc(my.dl.file)}</p><div class="meter"><i style="width:${my.dl.total?my.dl.done/my.dl.total*100:2}%"></i></div><div class="line"><p style="flex:1">${mb(my.dl.done)}${my.dl.total?' / '+mb(my.dl.total):''}</p><button class="soft" data-m="pdlstop">${P.stop}</button></div>`:''}
  <h3>${hu?'Modell letöltése':'Download a model'}</h3>${PHONE_MODELS.map(x=>`<div class="item"><span>${x.name}<small>${x.mb} MB · ${x.note[hu?'hu':'en']}</small></span>${my.models.includes(x.file)?`<small>${hu?'megvan':'downloaded'}</small>`:`<button class="soft" data-m="pdl" data-text="${esc(x.url)}" data-name="${esc(x.file)}" ${my.dl?'disabled':''}>${P.down}</button>`}</div>`).join('')}
  <p style="margin-top:12px">${hu?'Vagy bármelyik .gguf modell linkje (pl. a Hugging Face-ről):':'Or a link to any .gguf model (e.g. from Hugging Face):'}</p><div class="line"><input type="text" id="gurl" placeholder="https://huggingface.co/…/model-Q4_K_M.gguf" autocapitalize="off" spellcheck="false"><button class="soft" data-pgurl ${my.dl?'disabled':''}>${P.down}</button></div>`
 :`<p>${hu?'Ollama, LM Studio, llama.cpp vagy bármilyen OpenAI-kompatibilis szerver. A telefon közvetlenül hozzá csatlakozik.':'Ollama, LM Studio, llama.cpp or any OpenAI-compatible server. The phone talks to it directly.'}</p>
  <div class="line"><input type="text" id="surl" placeholder="http://192.168.1.20:11434" value="${esc(my.url)}" autocapitalize="off" spellcheck="false"><input type="password" id="skey" placeholder="${my.hasKey?(hu?'API-kulcs elmentve':'API key saved'):P.key}"><button class="big" data-psrv>${P.use}</button></div>
  ${my.api?`<p style="margin-top:8px">${my.api==='ollama'?'Ollama':'OpenAI-compatible'} · ${my.models.length} ${hu?'modell':'models'}</p>`:''}
  ${my.models.length?`<h3>${P.use2}</h3><div class="line"><select id="msel">${my.models.map(m=>`<option ${m===my.model?'selected':''}>${esc(m)}</option>`).join('')}</select></div><div class="item"><span>${P.think}</span>${sw('think',my.think)}</div>`:''}`}
 <div class="item"><span>${P.temp}<small>${my.temp}</small></span><input type="range" id="temp" min="0" max="1.5" step="0.05" value="${my.temp}"></div>
 <h3>${P.role}</h3><div class="line chips">${my.personas.map((x,i)=>`<button class="soft" aria-pressed="${x.prompt===my.system}" data-persona="${i}">${esc(x.name)}</button>`).join('')}</div><textarea id="sys">${esc(my.system)}</textarea>
 <h3>${hu?'Számítógép':'Computer'}</h3><p>${hu?'A saját gépeden futó NovaLLM-hez kóddal csatlakozhatsz.':'Connect to NovaLLM on your own computer with a code.'}</p><button class="soft" data-leave>${hu?'Csatlakozás a gépemhez':'Connect to my computer'}</button>${appRow()}`}

const shut=()=>{open=false;runOpen=null;drawSetup();if(LOCAL&&my?.code)ask('my.codeend')};
$('#gear').hidden=false;if(LOCAL)$('#leave').hidden=true;
$('#gear').onclick=async()=>{open=true;await setup();if(my?.canPull){names=await ask(PF+'catalog');drawSetup()}};$('#gear2').onclick=()=>$('#gear').onclick();
$('#panel').onclick=async e=>{if(e.target.id==='panel'&&(my?.provider||!LOCAL)&&!my?.asking&&!(my?.asks||[]).length)return shut();const t=e.target.closest('button');if(!t)return;const d=t.dataset;
 if('cmd'in d){try{await navigator.clipboard.writeText(t.closest('.cb').querySelector('code').textContent);t.textContent=T('copied');setTimeout(()=>t.textContent=T('copy'),1600)}catch(x){}return}
 if('confirm'in d&&!t.dataset.armed){t.dataset.armed='1';t.textContent=P.sure;setTimeout(()=>{if(t.isConnected){delete t.dataset.armed;t.textContent=P.remove}},3000);return}
 if('psave'in d){const blk=t.closest('[data-plugin]');for(const i of blk.querySelectorAll('[data-pkey]')){if(i.dataset.secret&&!i.value)continue;await ask(PF+'pset',{name:d.psave,id:i.dataset.pkey,text:i.value});i.value=i.dataset.secret?'':i.value}await setup();toast(P.saved);return}
 if('close'in d)shut();else if(d.pick==='custom'){$('#own').hidden=false;$('#curl').focus()}else if(d.pick){const r=await setup('provider',{id:d.pick});if(r){names=await ask(PF+'catalog');open=true;drawSetup()}}else if('own'in d)setup('provider',{id:'custom',url:$('#curl').value,key:$('#ckey').value});
 else if('pull'in d)setup('pull',{name:$('#pull').value});else if('mem'in d){const v=$('#mem').value;$('#mem').value='';setup('remember',{text:v})}
 else if('upd'in d)NN?.checkUpdate();else if('updpc'in d){const u=await ask('my.updcheck').catch(()=>null);if(u?.available)updShow(u,true);else toast(hu?`A NovaLLM naprakész (${u?.current||''}).`:`NovaLLM is up to date (${u?.current||''}).`)}else if('pgurl'in d)setup('pdl',{text:$('#gurl').value});else if('psrv'in d){setup('server',{text:$('#surl').value,name:$('#skey').value});$('#skey').value=''}else if('leave'in d){shut();$('#leave').click()}
 else if('persona'in d){const x=my.personas[+d.persona];if(x){$('#sys').value=x.prompt;setup('system',{text:x.prompt})}}
 else if('run'in d){runOpen=runOpen===d.run?null:d.run;drawSetup()}
 else if('go'in d){const box2=t.closest('[data-tool]'),args={};for(const i of box2.querySelectorAll('[data-arg]')){if(i.value==='')continue;args[i.dataset.arg]=/number|integer/.test(i.dataset.type)?Number(i.value):i.value}
  t.disabled=true;results[d.go]='…';drawSetup();try{const r=await wire.call(PF+'run',{name:d.go,args});results[d.go]=r?.result??''}catch(x){results[d.go]=x.message||String(x)}drawSetup()}
 else if('quit'in d){cred=null;await ask('my.quit').catch(()=>{});wire?.close();document.body.insertAdjacentHTML('beforeend','<div style="position:fixed;inset:0;z-index:9;background:var(--back);display:grid;place-items:center;padding:20px;text-align:center">'+P.bye+'</div>')}
 else if(d.m)setup(d.m,{on:!!d.on,always:!!d.always,text:d.text||'',id:d.id||'',name:d.name||''})};
$('#panel').addEventListener('change',e=>{const i=e.target;if(i.id==='briefat')setup('briefat',{text:i.value});else if(i.id==='mailevery')setup('mailevery',{value:Math.round(Number(i.value))||5});else if(i.id==='mailname')setup('mailname',{text:i.value});else if(i.id==='sys')setup('system',{text:i.value});else if(i.id==='msel')setup('model',{id:i.value});else if(i.id==='temp')setup('temp',{value:Number(i.value)})});
$('#panel').addEventListener('keydown',e=>{if(e.key==='Escape'&&(my?.provider||!LOCAL)&&!my?.asking&&!(my?.asks||[]).length)shut();if(e.key==='Enter'&&e.target.id==='pull')$('[data-pull]').click();if(e.key==='Enter'&&e.target.id==='mem')$('[data-mem]').click();if(e.key==='Enter'&&e.target.dataset.arg)e.target.closest('[data-tool]').querySelector('[data-go]').click()});

/* images: JPEG of at most 1280 pixels */
$('#clip').onclick=()=>$('#file').click();$('#file').onchange=e=>{add([...e.target.files]);e.target.value=''};
addEventListener('paste',e=>{const f=[...(e.clipboardData?.files||[])].filter(f=>f.type.startsWith('image/'));if(f.length&&wire)add(f)});
async function add(files){for(const f of files.slice(0,4-pics.length))try{const i=await createImageBitmap(f),k=Math.min(1,1280/Math.max(i.width,i.height)),c=document.createElement('canvas');c.width=i.width*k;c.height=i.height*k;const x=c.getContext('2d');x.fillStyle='#fff';x.fillRect(0,0,c.width,c.height);x.drawImage(i,0,0,c.width,c.height);const u=c.toDataURL('image/jpeg',.82);pics.push({u,b:u.split(',')[1]})}catch(e){}showPics();goBtn()}
function showPics(){$('#pics').replaceChildren(...pics.map(p=>{const b=document.createElement('button');b.style.backgroundImage=`url(${p.u})`;b.setAttribute('aria-label','Remove');b.onclick=()=>{pics=pics.filter(x=>x!==p);showPics();goBtn()};return b}))}

/* ==================== startup ==================== */
$('#get').hidden=LAN;if(/Windows/.test(navigator.userAgent))$('#win').classList.add('mine');else if(/Macintosh/.test(navigator.userAgent)&&!navigator.maxTouchPoints)$('#mac').classList.add('mine');gate();goBtn();if(LOCAL){const t=new URLSearchParams(location.hash.slice(1)).get('t');if(t){store.put({kind:'lan',token:t,pc:'Mac'},true);history.replaceState(null,'',location.pathname)}$('#code').hidden=$('.keep').hidden=$('#how').hidden=$('#forget').hidden=true;$('#gate h1').textContent='NovaLLM';if(store.get())$('#again').click();else say(P.app)}else{const c=new URLSearchParams(location.hash.slice(1)).get('code');if(c){history.replaceState(null,'',location.pathname);inp.value=c;if(showCode().length===8)pair()}else if(store.get())$('#again').click();else if(matchMedia('(hover:hover)').matches)inp.focus()}
/* ==================== startup animation ====================
   In the apps (Mac, Linux, Android), once per launch: the star comes in with a glow, rings and sparks, the name
   writes itself, then it fades into the app. A click skips it; with "reduce motion" it is only a short fade. */
(()=>{if(!(LOCAL||window.NOVA_APP))return;try{if(sessionStorage.getItem('nova.intro'))return;sessionStorage.setItem('nova.intro','1')}catch(e){}
 const calm=matchMedia('(prefers-reduced-motion: reduce)').matches,n=16,d=document.createElement('div');d.id='intro';
 d.innerHTML=`<div class="in-mark"><div class="in-glow"></div><div class="in-ring"></div><div class="in-ring r2"></div>${'<i class="in-dot"></i>'.repeat(n)}<svg class="in-star" viewBox="0 0 100 100" aria-hidden="true"><defs><linearGradient id="ing" x1="0" y1="0" x2="1" y2="1"><stop offset=".1" stop-color="#ffae57"/><stop offset="1" stop-color="#ff5277"/></linearGradient></defs><path d="M50 3C54 38 62 46 97 50C62 54 54 62 50 97C46 62 38 54 3 50C38 46 46 38 50 3Z" fill="url(#ing)"/></svg></div><div class="in-word" aria-label="NovaLLM">${[...'NovaLLM'].map((c,i)=>`<span style="--i:${i}">${c}</span>`).join('')}</div><div class="in-by">by NOVALabs</div><div class="in-bar"><i></i></div>`;
 d.querySelectorAll('.in-dot').forEach((x,i)=>{const a=i/n*Math.PI*2+Math.random()*.3,r=110+Math.random()*110;x.style.setProperty('--x',(Math.cos(a)*r).toFixed(1)+'px');x.style.setProperty('--y',(Math.sin(a)*r).toFixed(1)+'px');x.style.setProperty('--d',(Math.random()*.25).toFixed(2)+'s')});
 if(calm)d.classList.add('calm');document.body.appendChild(d);document.body.classList.add('introing');
 const end=()=>{if(d.classList.contains('out'))return;d.classList.add('out');document.body.classList.remove('introing');setTimeout(()=>d.remove(),700)};
 d.addEventListener('pointerdown',end);addEventListener('keydown',end,{once:true});setTimeout(end,calm?450:2350)})();

/* Updating the computer app (Mac, Linux): asks once, then shows the download with its progress, then NovaLLM restarts by itself */
let updU=null;
function updShow(u,force){if(!LOCAL||!u)return;updU=u;let w=$('#upd');const ph=u.phase||'';
 if(!w){if(!u.available||(!force&&!ph&&updLater(u.available)))return;w=document.createElement('div');w.id='upd';w.setAttribute('role','dialog');w.setAttribute('aria-modal','true');document.body.appendChild(w);
  w.onclick=e=>{const b=e.target.closest('button');if(!b)return;const k=b.dataset.k;
   if(k==='go'||k==='again')ask('my.updgo').then(updShow).catch(x=>toast(x.message));
   else if(k==='stop')ask('my.updcancel').then(updShow).catch(()=>{});
   else if(k==='later'){try{localStorage.setItem('nova.upd.later',JSON.stringify({v:updU.available,at:Date.now()}))}catch(x){}w.classList.add('out');setTimeout(()=>w.remove(),250)}}}
 const mb=n=>(n/1048576).toFixed(2)+'MB',pct=u.total?Math.floor(u.got*100/u.total):0,v=esc(u.available||'');
 const head=`<div class="up-head"><svg viewBox="0 0 100 100" aria-hidden="true"><defs><linearGradient id="upg" x1="0" y1="0" x2="1" y2="1"><stop offset=".1" stop-color="#ffae57"/><stop offset="1" stop-color="#ff5277"/></linearGradient></defs><rect width="100" height="100" rx="24" fill="#1c152b"/><path d="M50 14C53 40 60 47 86 50C60 53 53 60 50 86C47 60 40 53 14 50C40 47 47 40 50 14Z" fill="url(#upg)"/></svg><div><b>${hu?'Verziófrissítés':'Update'}</b><small>NovaLLM ${esc(u.current)} → ${v}</small></div></div>`;
 let body;
 if(ph==='downloading')body=`<p>${v} ${hu?'letöltése folyamatban…':'downloading…'} ${mb(u.got)}/${u.total?mb(u.total):'?'}${u.total?` (${pct}%)`:''}</p><div class="up-bar${u.total?'':' busy'}"><i style="width:${pct}%"></i></div><div class="up-btns"><button class="soft" data-k="stop">${hu?'Mégse':'Cancel'}</button></div>`;
 else if(ph==='installing')body=`<p>${hu?'Telepítés… A NovaLLM bezárul, és magától újraindul az új verzióval.':'Installing… NovaLLM closes and starts again with the new version.'}</p><div class="up-bar busy"><i style="width:100%"></i></div>`;
 else if(ph==='error')body=`<p class="err">${hu?'Nem sikerült':'It didn\'t work'}: ${esc(u.error)}</p><div class="up-btns"><button class="soft" data-k="later">${hu?'Bezárás':'Close'}</button><button class="big" data-k="again">${hu?'Újra':'Try again'}</button></div>`;
 else body=`${u.notes?`<div class="up-notes">${esc(u.notes)}</div>`:''}<p class="up-dim">${hu?'A beszélgetéseid és a beállításaid megmaradnak.':'Your chats and settings stay.'}</p><div class="up-btns"><button class="soft" data-k="later">${hu?'Később':'Later'}</button><button class="big" data-k="go">${hu?'Frissítés most':'Update now'}</button></div>`;
 w.innerHTML=`<div class="up-card">${head}${body}</div>`}
function updLater(v){try{const l=JSON.parse(localStorage.getItem('nova.upd.later')||'null');return l&&l.v===v&&Date.now()-l.at<86400000}catch(e){return false}}
