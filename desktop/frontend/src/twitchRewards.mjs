export function pokeIdleRewardKey(title){return String(title||'').normalize('NFKD').replace(/[\u0300-\u036f]/g,'').toLowerCase().replace(/poke[\s_-]*idle/g,'pokeidle').replace(/\s+/g,' ').trim()}
export function isPokeIdleReward(title){return /\bpokeidle\b/.test(pokeIdleRewardKey(title))}
export function duplicateTwitchRewardRuleIds(rules){
 const ids=new Set()
 for(let i=0;i<rules.length;i++)for(let j=i+1;j<rules.length;j++){
  const a=rules[i],b=rules[j],ca=String(a.channel||'').toLowerCase(),cb=String(b.channel||'').toLowerCase()
  if(a.enabled&&b.enabled&&Number(a.accountId)===Number(b.accountId)&&pokeIdleRewardKey(a.rewardTitle)===pokeIdleRewardKey(b.rewardTitle)&&(ca==='*'||cb==='*'||ca===cb)){ids.add(a.id);ids.add(b.id)}
 }
 return ids
}
export function uniquePokeIdleRewards(rows){
 const unique=new Map()
 for(const row of rows){
  if(!isPokeIdleReward(row?.title)||!Number.isSafeInteger(row.cost)||row.cost<=0)continue
  const key=pokeIdleRewardKey(row.title),old=unique.get(key)
  if(old){old.cost=Math.min(old.cost,row.cost);old.maxCost=Math.max(old.maxCost,row.cost)}
  else unique.set(key,{key,title:row.title.trim(),cost:row.cost,maxCost:row.cost})
 }
 return [...unique.values()].sort((a,b)=>a.title.localeCompare(b.title,'pt-BR'))
}
