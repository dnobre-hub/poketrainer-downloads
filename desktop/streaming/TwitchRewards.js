(() => {
 if(window.top!==window||!['www.twitch.tv','twitch.tv'].includes(location.hostname)||window.__spkRewards)return;
 const channel=()=>{const p=location.pathname.split('/').filter(Boolean);return(p[0]==='popout'?p[1]:p[0])?.toLowerCase()||''};
 const normalize=v=>String(v||'').normalize('NFKD').replace(/[\u0300-\u036f]/g,'').toLowerCase().replace(/poke[\s_-]*idle/g,'pokeidle').replace(/\s+/g,' ').trim();
 const isPokeIdle=v=>/\bpokeidle\b/.test(normalize(v));
 const validAmount=v=>Number.isSafeInteger(v)&&v>=0&&v<=2147483647?v:null;
 const post=m=>window.chrome?.webview?.postMessage(m);
 const catalog=new Map(),lastStatus=new Map();let rules=[],work=null,requested=false,lastInteraction=0,nativeInputUntil=0,nextScan=0,sequence=0,fingerprint='',catalogSeen=false;
 let catalogChannel=channel();
 function syncChannel(){if(channel()===catalogChannel)return;if(work?.stage==='pending')result('unconfirmed','Canal alterado antes da confirmação; confira o histórico.',null);else reset(1000);catalogChannel=channel();catalog.clear();catalogSeen=false;}
 const visible=el=>el&&!el.disabled&&el.getAttribute('aria-disabled')!=='true'&&el.getClientRects().length&&getComputedStyle(el).display!=='none'&&getComputedStyle(el).visibility!=='hidden';
 function status(rule,text){const key=rule.id+':'+channel();if(lastStatus.get(key)===text)return;lastStatus.set(key,text);post({type:'spk:reward-status',channel:channel(),ruleId:rule.id,reward:rule.rewardTitle,detail:text});}
 function reset(delay=30000){work=null;requested=false;nextScan=Date.now()+delay;}
 function result(state,error,after,redemptionId,observedAt=Date.now()){
  const pending=work;if(!pending)return;
  post({type:'spk:reward-result',id:pending.id,channel:pending.channel,ruleId:pending.rule.id,reward:pending.rule.rewardTitle,cost:pending.cost,mode:'automatic',status:state,before:pending.before,after:validAmount(after),redemptionId:redemptionId||null,observedAt,error:error||null});
  status(pending.rule,state==='confirmed'?'Resgate confirmado.':error||'Resgate sem confirmação.');reset(state==='confirmed'?60000:300000);
 }
 function metadata(value){
  if(!value||typeof value.id!=='string'||typeof value.title!=='string'||value.title.length>120||!isPokeIdle(value.title)||!Number.isSafeInteger(value.cost)||value.cost<1)return null;
  return{id:value.id.slice(0,100),title:value.title.trim(),cost:value.cost,enabled:value.isEnabled!==false,paused:value.isPaused===true,available:value.isInStock!==false,requiresInput:value.isUserInputRequired===true||value.userInputRequired===true};
 }
 function collect(value,depth=0){
  if(depth===0)syncChannel();
  if(!value||typeof value!=='object'||depth>8)return;
  for(const[key,child]of Object.entries(value).slice(0,60)){
   if(['customRewards','rewards'].includes(key)&&Array.isArray(child)){
    catalogSeen=true;catalog.clear();
    for(const row of child.slice(0,500)){const data=metadata(row?.node||row);if(data)catalog.set(data.id,data);}
    post({type:'spk:reward-catalog',channel:channel(),rewards:[...catalog.values()].slice(0,300)});
   }else if(typeof child==='object')collect(child,depth+1);
  }
 }
 function inspect(payload,operations,ids){
  const rows=Array.isArray(payload)?payload:[payload];rows.forEach((row,index)=>{
   collect(row?.data);
   if(!work||work.stage!=='pending'||!operations[index]?.match(/RedeemCustomReward|RedeemCommunityPoints/i))return;
   if(work.rewardId&&ids[index]&&work.rewardId!==ids[index])return;
   if(row?.errors?.length){result('error',String(row.errors[0]?.extensions?.code||row.errors[0]?.message||'A Twitch recusou a recompensa.').slice(0,160),null);return;}
   const data=row?.data?.redeemCommunityPointsCustomReward;if(!data)return;
   if(data.error){result('error',String(data.error.code||'A Twitch recusou a recompensa.').slice(0,160),null);return;}
   const redemption=data.redemption;
   if(!redemption?.id||typeof redemption.id!=='string'||redemption.id.length>120)return;
   if(redemption.reward?.id&&work.rewardId!==redemption.reward.id)return;
   if(redemption.reward?.title&&normalize(redemption.reward.title)!==normalize(work.rule.rewardTitle))return;
   const readAt=Date.now(),expected=work.id,after=validAmount(data.currentPoints??data.balance?.balance);
   setTimeout(()=>{if(work?.id===expected)result('confirmed',null,after??window.__spkBonus?.getBalance(true),redemption.id,after===null?Date.now():readAt)},1000);
  });
 }
 const originalFetch=window.fetch;
 if(typeof originalFetch==='function')window.fetch=function(...args){
  const promise=Reflect.apply(originalFetch,this,args);
  try{
   const url=new URL(typeof args[0]==='string'?args[0]:args[0]?.url,location.href),body=args[1]?.body;
   if(url.protocol==='https:'&&url.hostname==='gql.twitch.tv'&&typeof body==='string'&&body.length<150000){
    const request=JSON.parse(body),rows=Array.isArray(request)?request:[request],ops=rows.map(r=>r?.operationName||''),ids=rows.map(r=>r?.variables?.input?.rewardID||r?.variables?.input?.rewardId||null),expectedChannel=channel();
    if(ops.some(op=>/CommunityPoints|ChannelPoints|RedeemCustomReward/i.test(op)))promise.then(async response=>{
     if(Number(response.headers?.get('content-length'))>500000)return;
     const text=await response.clone().text();if(text.length<=500000&&channel()===expectedChannel)inspect(JSON.parse(text),ops,ids);
    }).catch(()=>{if(work?.stage==='pending')result('unconfirmed','Falha de conexão; confira o histórico da Twitch antes de liberar a regra.',null)});
   }
  }catch{}
  return promise;
 };
 document.addEventListener('pointerdown',e=>{if(e.isTrusted&&!requested&&Date.now()>nativeInputUntil)lastInteraction=Date.now()},true);
 const cards=()=>[...document.querySelectorAll('[data-test-selector="reward-list-item"],[data-a-target="reward-list-item"],[data-test-selector="community-points-reward-list-item"]')];
 function cardFor(rule){return cards().find(card=>{
  const title=card.querySelector('[data-test-selector="reward-title"],[data-a-target="reward-title"],h4,h3')?.textContent||card.getAttribute('title')||card.getAttribute('aria-label');
  return normalize(title)===normalize(rule.rewardTitle);
 });}
 function candidate(){
  if(!work)return null;
  if(work.stage==='open'){
   const root=document.querySelector('[data-test-selector="community-points-summary"],[data-a-target="community-points-summary"],.community-points-summary');
   return [...(root?.querySelectorAll('button')||[])].find(b=>visible(b)&&!b.closest('.claimable-bonus__icon')&&!b.querySelector('.claimable-bonus__icon,[data-test-selector="claimable-bonus__icon"]')&&!/claimable-bonus/.test((b.getAttribute('data-test-selector')||'')+(b.getAttribute('data-a-target')||'')));
  }
  if(work.stage==='select'){const card=cardFor(work.rule);return card&&(card.matches('button')?card:card.querySelector('button'));}
  if(work.stage==='confirm'){
   const details=document.querySelector('[data-test-selector="reward-redemption-view"],[data-test-selector="community-points-reward-details"],[data-a-target="reward-redemption-view"]');
   if(!details)return null;
   if(details.querySelector('textarea,input:not([type="hidden"])')){status(work.rule,'Recompensa exige texto. O automático não envia mensagens.');reset();return null;}
   const title=details.querySelector('[data-test-selector="reward-title"],h4,h3,h2')?.textContent;
   if(normalize(title)!==normalize(work.rule.rewardTitle))return null;
   return details.querySelector('button[data-test-selector="reward-redemption-submit"],button[data-a-target="reward-redemption-submit"],button[data-test-selector="redeem-button"]');
  }
  return null;
 }
 function step(){
  syncChannel();
  const now=Date.now();
  if(work?.stage==='pending'){if(now>work.until)result('unconfirmed','A Twitch não confirmou a recompensa. Regra pausada para evitar duplicação.',null);return;}
  if(now<nextScan||now-lastInteraction<20000||window.__spkBonus?.state.pending)return;
  if(!work){
   const eligible=rules.filter(r=>r.enabled&&isPokeIdle(r.rewardTitle)&&(r.channel==='*'||r.channel.toLowerCase()===channel())&&!(r.blockedUntil>now));if(!eligible.length)return;
   const rule=eligible.find(r=>!catalogSeen||[...catalog.values()].some(m=>normalize(m.title)===normalize(r.rewardTitle)&&m.enabled&&!m.paused&&m.available&&!m.requiresInput));
   if(!rule){status(eligible[0],'Recompensa PokeIdle ausente ou indisponível neste canal; canal ignorado.');nextScan=now+60000;return;}
   if(catalogSeen&&![...catalog.values()].some(r=>normalize(r.title)===normalize(rule.rewardTitle))){status(rule,'Recompensa PokeIdle ausente neste canal; canal ignorado.');nextScan=now+60000;return;}
   if(document.querySelector('[data-test-selector="reward-redemption-view"],[data-test-selector="community-points-reward-details"]'))return;
   work={rule,channel:channel(),stage:cards().length?'select':'open',until:now+15000,steps:0};
  }
  if(now>work.until||work.steps>4){status(work.rule,'Controles da recompensa não localizados. Abra os pontos do canal para atualizar a leitura.');reset(60000);return;}
  if(work.stage==='select'){
   const meta=[...catalog.values()].find(r=>normalize(r.title)===normalize(work.rule.rewardTitle));
   if(!meta){status(work.rule,catalogSeen?'Recompensa PokeIdle ausente neste canal; canal ignorado.':'Aguardando catálogo oficial PokeIdle deste canal.');reset(60000);return;}
   if(!meta.enabled||meta.paused||!meta.available||meta.requiresInput){status(work.rule,'Recompensa indisponível ou exige texto.');reset(60000);return;}
   const before=window.__spkBonus?.getBalance();
   if(!Number.isSafeInteger(before)||before<meta.cost+work.rule.reservePoints||meta.cost>work.rule.maxCost){status(work.rule,'Saldo exato insuficiente/não lido, ou custo acima do limite.');reset(60000);return;}
   work.rewardId=meta.id;work.cost=meta.cost;
  }
  const button=candidate();if(!work||!visible(button)||requested)return;
  requested=true;post({type:'spk:reward-click-request',channel:channel()});
  setTimeout(()=>{requested=false},6000);
 }
 const api={get pending(){return !!work&&work.stage!=='open'},configure(next){const value=Array.isArray(next)?next.slice(0,24):[],serialized=JSON.stringify(value);if(serialized===fingerprint)return;fingerprint=serialized;rules=value;if(work?.stage!=='pending')reset(1000)},
  scanCatalog(){if(work?.stage==='pending')return false;if(cards().length){post({type:'spk:reward-catalog',channel:channel(),rewards:[...catalog.values()].slice(0,300)});return true;}work={rule:{id:'catalog',rewardTitle:'Leitura de catálogo'},channel:channel(),stage:'open',until:Date.now()+15000,steps:0,discovery:true};nextScan=0;lastInteraction=0;return true;},
  prepare(){
   if(!work||!requested||work.stage==='pending'||window.__spkBonus?.state.pending)return null;
   const button=candidate();if(!work||!visible(button))return null;
   const rect=button.getBoundingClientRect(),x=rect.left+rect.width/2,y=rect.top+rect.height/2,top=document.elementFromPoint(x,y);
   if(x<0||y<0||x>=innerWidth||y>=innerHeight||!top||!(top===button||button.contains(top)))return null;
   const stage=work.stage;requested=false;nativeInputUntil=Date.now()+1500;work.steps++;work.until=Date.now()+15000;
   if(work.discovery){reset(60000);return{id:`ui-${Date.now().toString(36)}-${++sequence}`,x,y,kind:'ui',channel:channel()};}
   if(stage==='confirm'){
    const details=button.closest('[data-test-selector="reward-redemption-view"],[data-test-selector="community-points-reward-details"],[data-a-target="reward-redemption-view"]');
    const costNode=details?.querySelector('[data-test-selector="reward-cost"],[data-a-target="reward-cost"],[data-test-selector="reward-redemption-cost"]');
    const raw=String(costNode?.textContent||button.textContent||'').trim();
    const match=raw.match(/^(?:(?:resgatar|redeem)\s*)?([0-9]+|[0-9]{1,3}(?:[.,\s][0-9]{3})+)(?:\s*(?:pontos|points))?$/i);
    const displayed=match?validAmount(Number(match[1].replace(/[.,\s]/g,''))):null;
    if(displayed===null||displayed!==work.cost||displayed>work.rule.maxCost){status(work.rule,'Custo final não confirmado ou alterado. Resgate não enviado.');reset(60000);return null;}
    const before=window.__spkBonus?.getBalance();if(!Number.isSafeInteger(before)||before<work.cost+work.rule.reservePoints){reset();return null;}
    work.before=before;work.id=`r-${Date.now().toString(36)}-${++sequence}-${Math.random().toString(36).slice(2,8)}`;work.stage='pending';work.until=Date.now()+20000;
    return{id:work.id,x,y,kind:'reward',channel:work.channel,before,cost:work.cost,reward:work.rule.rewardTitle,ruleId:work.rule.id};
   }
   work.stage=stage==='open'?'select':'confirm';nextScan=Date.now()+1500;
   return{id:`ui-${Date.now().toString(36)}-${++sequence}`,x,y,kind:'ui',channel:work.channel};
  },fail(id,message){if(work?.id===id)result('error',message||'Não foi possível enviar a interação.',null);else reset();}
 };
 Object.defineProperty(window,'__spkRewards',{value:api});setInterval(step,3000);
})();
