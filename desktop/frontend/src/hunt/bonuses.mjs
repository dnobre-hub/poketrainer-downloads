const factor=value=>Number.isFinite(value)&&value>0?value:1
export const XP_BONUS_NAMES={vip:'VIP',boostXp:'XP Boost treinador',boostPokexp:'XP Boost Pokémon',guildBoost:'Boost da Guild',twitch:'Bônus Twitch',kick:'Bônus Kick',sacrificio:'Sacrifício',guild:'Ranking da Guild',evento:'Evento',raid:'Boss Raid',atrasados:'Bônus de recuperação',outros:'Outros bônus'}
export function currentXpBonus(bonus,now=Date.now()){
 if(!bonus||!(bonus.tr>0)||!(bonus.pk>0))return null
 const parts=Array.isArray(bonus.partes)?bonus.partes:[],active=parts.filter(p=>!(p.expiresAt>0)||p.expiresAt>now)
 const product=(rows,key)=>rows.reduce((value,p)=>value*factor(p[key]),1)
 return {tr:bonus.tr/product(parts,'tr')*product(active,'tr'),pk:bonus.pk/product(parts,'pk')*product(active,'pk'),parts:parts.map(p=>({...p,active:active.includes(p)}))}
}
// Worker values already include the bonuses at snapshot time. Only apply the ratio.
export function adjustXpProjection(simulation,bonus,now){
 if(!simulation)return simulation
 const current=currentXpBonus(bonus,now);if(!current)return simulation
 return {...simulation,xpPokemonH:Number.isFinite(simulation.xpPokemonH)?simulation.xpPokemonH*current.pk/bonus.pk:simulation.xpPokemonH,xpTreinadorH:Number.isFinite(simulation.xpTreinadorH)?simulation.xpTreinadorH*current.tr/bonus.tr:simulation.xpTreinadorH}
}
