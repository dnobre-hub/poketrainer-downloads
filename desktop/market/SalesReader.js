/* Authenticated account history only. No listing disappearance is treated as a sale. */
(()=>{
 if(window.top!==window||!['pokeidle.io','www.pokeidle.io'].includes(location.hostname)||window.__spkSales)return;
 let owner='',socket=null,pending=null,lastRead=0,sequence=1800000000,since=Date.now(),seen=new Set(),recent=[],listings=[],status='waiting',storageOk=true,liveSequence=0;
 const key=()=>`poketrainer:sales:v2:${owner.toLowerCase()}`;
 const stamp=v=>typeof v==='number'?(v<1e11?v*1000:v):typeof v==='string'?Date.parse(v):NaN;
 const num=v=>Number.isSafeInteger(v)&&v>=0?v:null;
 function save(){try{localStorage.setItem(key(),JSON.stringify({owner,since,seen:[...seen].slice(-1000),recent:recent.slice(-100)}));return true}catch{storageOk=false;status='storage-error';return false}}
 function identify(nick,s){if(typeof nick!=='string'||!nick||nick.length>80)return;socket=s;if(nick===owner)return;owner=nick;pending=null;listings=[];seen=new Set();since=Date.now();storageOk=true;lastRead=0;recent=[];
  try{const stored=JSON.parse(localStorage.getItem(key())||'null');if(stored?.owner===owner&&Number.isFinite(stored.since)){since=Math.max(stored.since,Date.now()-86400000);seen=new Set((stored.seen||[]).filter(x=>typeof x==='string').slice(-1000));recent=(stored.recent||[]).slice(-100)}else{const old=JSON.parse(localStorage.getItem(`poketrainer:sales:v1:${owner.toLowerCase()}`)||'null');if(old?.owner===owner)since=Date.now()-86400000}}catch{storageOk=false}save();
 }
 function notify(id,item,currency,amount,at,source){
  if(!storageOk||seen.has(id)||num(amount)===null||amount<=0||!['gold','gems'].includes(currency)||!Number.isFinite(at)||at<since||at>Date.now()+60000)return;
  seen.add(id);recent=recent.filter(r=>r.at>Date.now()-300000);
  const paired=recent.find(r=>!r.paired&&r.source!==source&&r.item===item&&r.currency===currency&&Math.abs(r.at-at)<120000&&([r.amount,Math.round(r.amount*.9),Math.round(r.amount*.85)].includes(amount)||[Math.round(amount*.9),Math.round(amount*.85)].includes(r.amount)));
  if(paired){paired.paired=true;save();return}
  recent.push({item,currency,amount,at,source,paired:false});if(!save())return;
  window.chrome?.webview?.postMessage({type:'spk:market-sale',actorNick:owner,eventId:'sale:v2:'+id.slice(0,140),item,currency,amount,soldAt:at,origin:source==='live'?'own-sale-event':'own-sales-history'});
 }
 function visibleMarket(){const e=document.querySelector('#cm-busca,.cm-folha');return !!e&&e.getClientRects().length>0}
 function poll(){if(!owner||!socket||socket.readyState!==1||pending||!storageOk||visibleMarket()||Date.now()-lastRead<30000)return;
  lastRead=Date.now();pending={seq:++sequence,owner,at:Date.now()};status='reading';
  try{socket.send(JSON.stringify({t:'market.historico',pagina:0,seq:pending.seq}));socket.send(JSON.stringify({t:'market.meus',seq:pending.seq}));}catch{pending=null;status='disconnected'}
 }
 function capture(m,s,nick){
  if(m?.t==='welcome'){socket=s;pending=null;status='waiting';return}
  identify(nick,s);if(s!==socket||!owner)return;
  if(m?.t==='batalha'&&Array.isArray(m.ev))for(const e of m.ev){if(e?.k!=='marketVendido')continue;const currency=e.moeda==='orb'?'gems':(e.moeda==='gold'||e.moeda==null)?'gold':null;if(!currency)continue;const at=Number.isFinite(stamp(e.em))?stamp(e.em):Date.now();notify('live:'+(e.id??`${at}:${++liveSequence}`),String(e.descricao||'Venda').slice(0,100),currency,e.valor,at,'live');lastRead=0;}
  if(m?.t!=='market'||!pending||pending.owner!==owner||m.seq!=null&&m.seq!==pending.seq||m.seq==null&&visibleMarket()||!Array.isArray(m.linhas))return;
  if(m.aba==='meus'){listings=m.linhas.slice(0,60).filter(l=>l&&['pokemon','item'].includes(l.tipo)&&num(l.preco)>0&&['gold','orb'].includes(l.moeda)).map(l=>({id:String(l.id),name:String(l.descricao||l.ficha?.nome||'Anúncio').slice(0,100),currency:l.moeda==='orb'?'gems':'gold',price:l.preco,quantity:num(l.qtd)??1}));return}
  if(m.aba!=='historico')return;
  const rows=m.linhas.slice(0,100).filter(l=>l&&['pokemon','item'].includes(l.tipo)&&['gold','orb'].includes(l.moeda)&&num(l.bruto)>0&&Number.isFinite(stamp(l.em))&&stamp(l.em)<=Date.now()+60000).sort((a,b)=>stamp(a.em)-stamp(b.em));
  for(const l of rows)notify([l.id??'',l.em,l.tipo,l.pokemonId??l.itemId??'',l.bruto,l.moeda,l.descricao??''].join(':'),String(l.descricao||l.ficha?.nome||'Venda').slice(0,100),l.moeda==='orb'?'gems':'gold',l.bruto,stamp(l.em),'history');
  if(rows.length)since=Math.max(since,...rows.map(l=>stamp(l.em)));save();status='ready';
  // Keep a short window for the companion listings reply, which may arrive second.
  pending.done=true;
 }
 function summary(){return{trainer:owner,status,listings,checkedAt:lastRead}}
 setInterval(()=>{if(pending&&Date.now()-pending.at>12000){status=pending.done?'ready':'timeout';pending=null}poll()},2000);
 Object.defineProperty(window,'__spkSales',{value:Object.freeze({capture,summary,poll}),configurable:false});
})();
