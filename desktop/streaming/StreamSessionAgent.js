(() => {
 'use strict';
 if(window.top!==window||window.__ptStreams||!['www.twitch.tv','twitch.tv','kick.com','www.kick.com'].includes(location.hostname))return;
 const platform=location.hostname.endsWith('twitch.tv')?'Twitch':'Kick';
 const original=window.fetch,valid=s=>typeof s==='string'&&/^[a-z0-9_.-]{2,25}$/i.test(s),amount=value=>{const n=typeof value==='string'&&/^\d+$/.test(value)?Number(value):value;return Number.isSafeInteger(n)&&n>=0&&n<=2147483647?n:null};
 const clean=s=>String(s||'').normalize('NFKD').replace(/[\u0300-\u036f]/g,'').toLowerCase().replace(/poke[\s_-]*idle/g,'pokeidle').replace(/\s+/g,' ').trim();
 const current=()=>location.pathname.split('/').filter(Boolean)[0]?.toLowerCase();
 const post=m=>window.chrome?.webview?.postMessage({...m,platform});
 const balances=new Map(),catalogs=new Map(),channelIds=new Map();let allowed=new Set(),login='',generation=0,template=null,rewardTemplate=null,busy=false,paused=false,controller=null,lastQuery=0,cursor=0;
 const own=(name)=>valid(name)&&allowed.has(name.toLowerCase())&&!!login&&!paused;
 function publish(channel,points,rewards){
  channel=String(channel||'').toLowerCase();if(!own(channel))return;
  const at=Date.now();
  if(amount(points)!==null){balances.set(channel,{points,at});post({type:'spk:session-balance',channel,points,observedAt:at});if(channel===current())window.__spkBonus?.setBalance(points);}
  if(Array.isArray(rewards)){
   const rows=rewards.slice(0,300).filter(r=>r&&typeof r.id==='string'&&r.id.length<=100&&typeof r.title==='string'&&r.title.length<=120&&/\bpokeidle\b/.test(clean(r.title))&&Number.isSafeInteger(r.cost)&&r.cost>0).map(r=>({id:r.id,title:r.title,cost:r.cost,enabled:r.enabled!==false,requiresInput:r.requiresInput===true}));
   catalogs.set(channel,{rows,at});post({type:'spk:session-rewards',channel,rewards:rows,observedAt:at});
  }
 }
 function block(message){paused=true;template=null;rewardTemplate=null;controller?.abort();post({type:'spk:session-status',state:'paused',detail:message});}
 function twitchResult(payload,name){
  const data=payload?.data,account=data?.currentUser?.login;
  if(account&&clean(account)!==clean(login)){block('O login da página mudou. Confira a conta antes de retomar.');return;}
  if(payload?.errors?.length){if(payload.errors.some(e=>/integrity|unauth|forbidden|permission/i.test(String(e?.extensions?.code||e?.message||''))))block('A Twitch recusou a consulta. Confira a sessão para retomar.');return;}
  const channel=data?.community?.channel;
  if(!channel)return;
  if(channel.login&&String(channel.login).toLowerCase()!==name.toLowerCase())return;
  if(own(name)&&typeof channel.id==='string'&&channel.id.length<=100)channelIds.set(name.toLowerCase(),channel.id);
  publish(name,amount(channel.self?.communityPoints?.balance),(channel.communityPointsSettings?.customRewards||[]).map(r=>({id:r.id,title:r.title,cost:amount(r.cost),enabled:r.isEnabled!==false&&!r.isPaused&&r.isInStock!==false,requiresInput:r.isUserInputRequired===true})));
 }
 if(typeof original==='function')window.fetch=function(...args){
  const promise=Reflect.apply(original,this,args);
  try{
   const url=new URL(typeof args[0]==='string'?args[0]:args[0]?.url,location.href),init=args[1],body=init?.body;
   if(platform==='Twitch'&&url.origin==='https://gql.twitch.tv'&&url.pathname==='/gql'&&typeof body==='string'&&body.length<150000){
    const parsed=JSON.parse(body),rows=Array.isArray(parsed)?parsed:[parsed],epoch=generation;
    for(let index=0;index<rows.length;index++){
     const row=rows[index],name=row?.variables?.channelLogin;
     if(row?.operationName==='RedeemCustomReward'&&init?.headers&&!paused){
      const captured={url:url.href,body:JSON.parse(JSON.stringify(row)),headers:new Headers(init.headers)};
      promise.then(async response=>{if(!response.ok||epoch!==generation||paused)return;const text=await response.clone().text();if(text.length>700000)return;const value=JSON.parse(text),result=(Array.isArray(value)?value[index]:value)?.data?.redeemCommunityPointsCustomReward;if(result?.redemption?.id&&!result.error){rewardTemplate=captured;post({type:'spk:session-status',state:'ready'});}}).catch(()=>{});
     }
     if(row?.operationName!=='ChannelPointsContext'||!valid(name))continue;
     // Reuse only the page's own request, in this renderer and session. Never
     // export, persist, generate or send its authentication headers to native UI.
     if(init?.headers&&!paused)template={url:url.href,body:JSON.parse(JSON.stringify(row)),headers:new Headers(init.headers)};
     promise.then(async response=>{if(epoch!==generation||paused)return;if(response.status===401||response.status===403){block('A Twitch pediu uma verificação de sessão. O automático foi pausado.');return;}if(!response.ok||Number(response.headers?.get('content-length'))>700000)return;const text=await response.clone().text();if(text.length>700000||epoch!==generation)return;const value=JSON.parse(text);twitchResult(Array.isArray(value)?value[index]:value,name);}).catch(()=>{});
    }
   }
  }catch{}
  return promise;
 };
 async function json(url,init,epoch){
  const r=await Reflect.apply(original,window,[url,{...init,signal:controller?.signal}]);
  if(epoch!==generation)throw Error('Sessão alterada.');
  if([401,403,429].includes(r.status)){block('A plataforma pediu autenticação, verificação ou intervalo. Confira a sessão.');throw Error('Consulta pausada.');}
  if(!r.ok)throw Error('HTTP '+r.status);
  if(Number(r.headers?.get('content-length'))>700000)throw Error('Resposta grande demais.');
  const text=await r.text();if(text.length>700000)throw Error('Resposta grande demais.');return text?JSON.parse(text):null;
 }
 async function kickRead(name,epoch){
  const base='/api/v2/channels/'+encodeURIComponent(name);
  const p=await json(base+'/points',{credentials:'include',headers:{Accept:'application/json'}},epoch);
  const points=amount(p?.data?.points??p?.points??(typeof p?.data==='number'?p.data:null));
  let rewards;
  if(!catalogs.has(name)||Date.now()-catalogs.get(name).at>600000){
   const r=await json(base+'/rewards',{credentials:'include',headers:{Accept:'application/json'}},epoch);
   rewards=(Array.isArray(r?.data)?r.data:Array.isArray(r)?r:[]).map(v=>({id:String(v.id||''),title:v.title,cost:amount(v.cost),enabled:v.is_enabled!==false&&!v.is_paused,requiresInput:v.is_user_input_required===true}));
  }
  if(epoch===generation)publish(name,points,rewards);
 }
 function configure(config){
  const next=new Set((Array.isArray(config?.channels)?config.channels:[]).filter(valid).map(s=>s.toLowerCase()).slice(0,48));
  const nextLogin=valid(config?.login)?config.login.toLowerCase():'';
  if(nextLogin!==login){if(login){template=null;rewardTemplate=null;}generation++;controller?.abort();controller=null;balances.clear();catalogs.clear();channelIds.clear();login=nextLogin;lastQuery=0;cursor=0;}
  allowed=next;
  for(const name of balances.keys())if(!allowed.has(name))balances.delete(name);
  for(const name of catalogs.keys())if(!allowed.has(name))catalogs.delete(name);
  if(config?.resume===true){paused=false;lastQuery=0;}
 }
 async function query(){
  if(busy||paused||!login||!allowed.size||Date.now()-lastQuery<120000||platform==='Twitch'&&!template)return false;
  busy=true;lastQuery=Date.now();const epoch=generation;controller=new AbortController();const deadline=setTimeout(()=>controller?.abort(),55000);
  try{
   const names=[...allowed],start=cursor%names.length;
   for(let i=0;i<names.length;i++){
    const name=names[(start+i)%names.length];cursor=(start+i+1)%names.length;
    if(epoch!==generation||paused)break;
    try{
     if(platform==='Kick')await kickRead(name,epoch);
     else{
      const request={...template.body,variables:{...template.body.variables,channelLogin:name}};
      const r=await json(template.url,{method:'POST',headers:template.headers,body:JSON.stringify(request),credentials:'include'},epoch);
      if(epoch===generation)twitchResult(Array.isArray(r)?r[0]:r,name);
     }
    }catch{if(controller?.signal.aborted||paused)break;}
    await new Promise(resolve=>setTimeout(resolve,400));
   }
   return true;
  }finally{clearTimeout(deadline);busy=false;controller=null;if(!paused&&epoch===generation)post({type:'spk:session-status',state:'ready'});}
 }
 const alphabet='0123456789ABCDEFGHJKMNPQRSTVWXYZ';
 function transaction(){let t=Date.now(),id='';for(let i=0;i<10;i++){id=alphabet[t%32]+id;t=Math.floor(t/32);}for(const v of crypto.getRandomValues(new Uint8Array(16)))id+=alphabet[v%32];return id;}
 async function redeem(request){
  if(busy||!own(request?.channel)||platform==='Twitch'&&(!template||!rewardTemplate))return false;
  const name=request.channel,epoch=generation;busy=true;controller=new AbortController();const deadline=setTimeout(()=>controller?.abort(),20000);let sent=false;
  const report=(status,error,redemptionId=null,after=null)=>post({type:'spk:session-redemption',channel:name,id:request.id,ruleId:request.ruleId,reward:request.title,cost:request.cost,status,error,redemptionId,after,observedAt:Date.now()});
  try{
   catalogs.delete(name);
   if(platform==='Kick')await kickRead(name,epoch);
   else{const read={...template.body,variables:{...template.body.variables,channelLogin:name}};const r=await json(template.url,{method:'POST',headers:template.headers,body:JSON.stringify(read),credentials:'include'},epoch);twitchResult(Array.isArray(r)?r[0]:r,name);}
   const reward=catalogs.get(name)?.rows.find(r=>r.id===request.rewardId&&clean(r.title)===clean(request.title)&&r.cost===request.cost&&r.enabled&&!r.requiresInput),balance=balances.get(name);
   if(!reward||!balance||balance.points-request.cost<request.reservePoints||epoch!==generation){report('error','Saldo, custo ou recompensa mudou antes do pedido.');return true;}
   let result;
   if(platform==='Twitch'){
    const channelID=channelIds.get(name);if(!channelID||paused){report('error','Identidade do canal não confirmada.');return true;}
    const transactionID=Array.from(crypto.getRandomValues(new Uint8Array(16)),n=>n.toString(16).padStart(2,'0')).join('');
    const body={...rewardTemplate.body,variables:{...rewardTemplate.body.variables,input:{...rewardTemplate.body.variables?.input,channelID,rewardID:reward.id,title:reward.title,cost:reward.cost,prompt:null,transactionID}}};
    sent=true;const raw=await json(rewardTemplate.url,{method:'POST',headers:rewardTemplate.headers,body:JSON.stringify(body),credentials:'include'},epoch),row=Array.isArray(raw)?raw[0]:raw;
    if(row?.errors?.length||row?.data?.redeemCommunityPointsCustomReward?.error){if(row?.errors?.some(e=>/integrity|unauth|forbidden/i.test(String(e?.extensions?.code||e?.message||''))))block('A Twitch recusou o pedido. Confira a sessão.');report('error','A Twitch recusou a recompensa.');return true;}
    result={data:row?.data?.redeemCommunityPointsCustomReward?.redemption};
   }else{
   const headers={Accept:'application/json','Content-Type':'application/json'};
   const xsrf=document.cookie.split(';').map(s=>s.trim()).find(s=>s.startsWith('XSRF-TOKEN='));
   if(xsrf)headers['X-XSRF-TOKEN']=decodeURIComponent(xsrf.slice('XSRF-TOKEN='.length));
   sent=true;
   result=await json('/api/v2/channels/'+encodeURIComponent(name)+'/rewards/'+encodeURIComponent(reward.id)+'/redeem',{method:'POST',credentials:'include',headers,body:JSON.stringify({transaction_id:transaction(),message:''})},epoch);
   }
   const rawId=result?.data?.redemption?.id??result?.redemption?.id??result?.data?.id;
   const redemptionId=typeof rawId==='string'&&rawId.length<=120?rawId:typeof rawId==='number'&&Number.isSafeInteger(rawId)?String(rawId):null;
   if(!redemptionId){report('unconfirmed','Pedido enviado sem identificador de confirmação. Confira o histórico antes de liberar outra tentativa.');return true;}
   const returnedReward=result?.data?.reward?.id??result?.data?.redemption?.reward?.id;
   if(returnedReward&&String(returnedReward)!==reward.id){report('unconfirmed','O identificador da recompensa retornada diverge do pedido. Confira o histórico.');return true;}
   let after=null;try{
    if(platform==='Kick'){const r=await json('/api/v2/channels/'+encodeURIComponent(name)+'/points',{credentials:'include',headers:{Accept:'application/json'}},epoch);after=amount(r?.data?.points??r?.points);if(after!==null)publish(name,after);}
   }catch{}
   report('confirmed',null,redemptionId,after);catalogs.delete(name);return true;
  }catch{report(sent?'unconfirmed':'error',sent?'Sem confirmação da plataforma. Nenhuma repetição automática será feita.':'Não foi possível conferir a recompensa.');return true;}
  finally{clearTimeout(deadline);busy=false;controller=null;}
 }
 Object.defineProperty(window,'__ptStreams',{value:Object.freeze({configure,query,redeem,get busy(){return busy},get paused(){return paused},get canRedeem(){return !!login&&!paused&&(platform==='Kick'||!!template&&!!rewardTemplate)},get ready(){return !!login&&!paused&&(platform==='Kick'||!!template)}})});
})();
