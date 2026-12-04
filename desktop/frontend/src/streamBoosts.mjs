const boostKinds={
 xp:{name:'Bônus de XP',icon:'exp.png',order:0},
 captura:{name:'Bônus de captura',icon:'catch.png',order:1},
 shiny:{name:'Secret Lure',icon:'shinysecretlure.png',order:2},
}
const aliases={capture:'captura',secret:'shiny',secretLure:'shiny',lure:'shiny'}
export function sidebarBoostReadings(streamBoosts,accountId,now=Date.now()){
 return ['Twitch','Kick'].flatMap(platform=>activeBoosts(streamBoosts?.[accountId]?.[platform],now).map(boost=>({...boost,platform,slot:boost.order+1})))
}
export function remainingBoostTime(expiresAt,now){const total=Math.max(1,Math.ceil((expiresAt-now)/60000));return `${Math.floor(total/60)}h ${String(total%60).padStart(2,'0')}m`}
export function activeBoosts(entry,now=Date.now()){
 if(!entry?.known)return []
 const found=new Map()
 for(const boost of entry.bonuses||[]){
  const kind=aliases[boost.kind]||boost.kind,meta=boostKinds[kind]
  if(!meta||!Number.isFinite(boost.expiresAt)||boost.expiresAt<=now)continue
  const previous=found.get(kind)
  if(previous&&previous.expiresAt>=boost.expiresAt)continue
  found.set(kind,{kind,...meta,expiresAt:boost.expiresAt,icon:`https://pokeidle.io/assets/site/assets/loja/${meta.icon}`,time:remainingBoostTime(boost.expiresAt,now)})
 }
 return [...found.values()].sort((a,b)=>a.order-b.order)
}
export function boostClock(entry,now=Date.now()){
  if(!entry?.known)return {text:'—',title:'Prazo do bônus ainda não lido do jogo.',active:false}
  const labels={xp:'XP',captura:'Captura',capture:'Captura',secret:'Secret Lure',secretLure:'Secret Lure'}
  const active=(entry.bonuses||[]).filter(b=>Number.isFinite(b.expiresAt)&&b.expiresAt>now).sort((a,b)=>a.expiresAt-b.expiresAt)
  const format=until=>{const total=Math.max(1,Math.ceil((until-now)/60000));return `${Math.floor(total/60)}h ${String(total%60).padStart(2,'0')}m`}
  if(!active.length)return {text:'0h 00m',title:'Nenhum bônus ativo nesta plataforma na última leitura do jogo.',active:false}
  return {text:format(active[0].expiresAt),title:active.map(b=>`${labels[b.kind]||b.kind}: ${format(b.expiresAt)}`).join(' · ')+(active.length>1?' · Exibindo o próximo a expirar.':''),active:true}
}
