(() => {
 if(window.top!==window||!['pokeidle.io','www.pokeidle.io'].includes(location.hostname)||window.__spkPvp)return;
 const tiers=new Set(['bronze','prata','ouro','platina','diamante','mestre','graomestre','challenger']);
 let watching=false,socket=null,owner=null,rank=null,history=[],connected=false,lastRead=0,wantRead=false,lastPublished='',factory=null,pendingRank=null,positioning=5;
 const seenMatches=new Set();
 const num=v=>typeof v==='number'&&Number.isFinite(v)&&v>=0?v:null;
 function publish(){const snapshot={connected,tierId:tiers.has(rank?.tierId)?rank.tierId:null,division:typeof rank?.divisaoNum==='string'?rank.divisaoNum.slice(0,4):'',points:num(rank?.pontos),placement:num(rank?.partidas)!==null&&rank.partidas<positioning,results:history.slice(0,3).map(h=>({id:h.id,won:h.won})),rankPending:!!pendingRank};const serialized=JSON.stringify(snapshot);if(lastPublished===serialized)return;lastPublished=serialized;window.chrome?.webview?.postMessage({type:'spk:pvp-state',snapshot:{...snapshot,at:Date.now()}})}
 function rows(list){return (Array.isArray(list)?list:[]).filter(r=>r&&!r.amistoso&&typeof r.venci==='boolean'&&(typeof r.id==='number'||typeof r.id==='string')).slice(0,100).map(r=>({id:String(r.id).slice(0,80),won:r.venci}));}
 function addResults(list,authoritative=false){const seen=new Set();history=[...list,...(authoritative?[]:history)].filter(r=>!seen.has(r.id)&&seen.add(r.id)).slice(0,5);}
 function applyPending(){if(!factory||!pendingRank)return;try{const computed=factory(pendingRank.points,pendingRank.position);rank={...rank,...computed};pendingRank=null;publish()}catch{}}
 // Same rank/elite-seat calculation as the game; no guessed PR thresholds.
 import('/shared/pvp-rank.mjs').then(api=>{factory=api.rankComVaga;positioning=api.PVP_PARTIDAS_POSICIONAMENTO||5;applyPending()}).catch(()=>{});
 function read(){wantRead=true;if(!socket||socket.readyState!==1)return;if(Date.now()-lastRead<60000){publish();return}lastRead=Date.now();wantRead=false;try{socket.send(JSON.stringify({t:'pvp.info',semLadder:1}))}catch{}}
 function capture(m,source){
  if(m?.t==='welcome'){
   socket=source;connected=true;owner=m.estado?.nick??m.estado?.nome??null;rank=null;history=[];seenMatches.clear();pendingRank=null;lastRead=0;lastPublished='';
   if(m.estado?.pvp)rank={...m.estado.pvp};publish();if(wantRead||watching)read();return;
  }
  if(source!==socket||!connected)return;
  const nick=m.estado?.nick??m.estado?.nome;
  if(nick&&owner&&nick!==owner){owner=nick;rank=null;history=[];seenMatches.clear();pendingRank=null;lastRead=0;}
  if(m.estado&&Object.hasOwn(m.estado,'pvp')){rank=m.estado.pvp?{...rank,...m.estado.pvp}:null;pendingRank=null;}
  if(m.t==='pvp'){
   if(Object.hasOwn(m,'rank')){rank=m.rank?{...m.rank}:null;pendingRank=null;}
   if(Number.isSafeInteger(m.regras?.posicionamento)&&m.regras.posicionamento>0)positioning=m.regras.posicionamento;
   if(Array.isArray(m.historico))addResults(rows(m.historico),true);
   const p=m.partida;if(p&&!p.amistoso&&typeof p.venci==='boolean'&&(typeof p.id==='number'||typeof p.id==='string')&&!seenMatches.has(String(p.id))){seenMatches.add(String(p.id));if(seenMatches.size>256)seenMatches.delete(seenMatches.values().next().value);addResults(rows([p]));if(num(p.pontos)!==null&&!Object.hasOwn(m,'rank')){rank={...rank,pontos:p.pontos,partidas:(rank?.partidas??0)+1};pendingRank={points:p.pontos,position:num(p.posicao)};applyPending();}}
  }
  publish();
 }
 function watch(enabled){watching=enabled===true;if(watching)read();else wantRead=false}
 function disconnect(){connected=false;socket=null;publish()}
 function summary(){return{connected,tierId:tiers.has(rank?.tierId)?rank.tierId:null,division:typeof rank?.divisaoNum==='string'?rank.divisaoNum.slice(0,4):'',points:num(rank?.pontos),position:num(rank?.posicao),placement:num(rank?.partidas)!==null&&rank.partidas<positioning,results:history.slice(0,5).map(h=>({id:h.id,won:h.won})),rankPending:!!pendingRank,at:Date.now()};}
 Object.defineProperty(window,'__spkPvp',{value:Object.freeze({capture,read,watch,disconnect,summary}),configurable:false});
})();
