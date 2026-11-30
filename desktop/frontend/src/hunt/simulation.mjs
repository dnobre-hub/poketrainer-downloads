import {effectiveness,normalizeTypes} from './engine.mjs'

// PvE model: game Wiki (combat/stats), public cooldown and hunt analyser rules.
// One opponent at a time; reference wild IV 16, quality 1, potency 1.
// No healing, AoE, critical hits, simultaneous attackers or death recovery.
const KEYS=['hp','atk','def','spAtk','spDef','speed']
const BASE=['baseHp','baseAtk','baseDef','baseSpAtk','baseSpDef','baseSpeed']
const positive=v=>Number.isFinite(Number(v))&&Number(v)>0
export const amplified=(v,amp=1.5)=>v===0||v===1?v:v>1?1+(v-1)*amp:v/amp
export function damage(move,attacker,defender,table,rules={},variation=.925,wild=false){
  const ef=effectiveness(move.type,defender.types,table)
  if(ef===null)return null
  const special=move.category==='SPECIAL'
  const attack=attacker.stats[special?'spAtk':'atk'],defense=defender.stats[special?'spDef':'def']
  if(!positive(attack)||!positive(defense)||!positive(move.power))return null
  return Math.max(0,(((2*attacker.level/5+2)*move.power*attack/defense)/50+2)
    *(attacker.types.includes(move.type)?1.5:1)*amplified(ef,rules.amplification??1.5)
    *variation*(wild?(rules.wildDamage??1.8):1)*(wild?(rules.preyIncoming??1):(rules.preyOutgoing??1)))
}
function cooldown(move,fighter){
  const iv=Math.max(0,Math.min(32,Number(fighter.ivSpeed)||0))
  if(move.basic)return Math.max(400,2000-10*iv)
  const speed=Number(fighter.baseSpeed)||0,potential=Math.min(12,speed<=120?speed/20:6+(speed-120)/40)
  return Math.max(400,Number(move.cooldownMs||10000)*(1-potential*(iv/32)/100))
}
function movesFor(p,s){
  let moves=(s.attacks||[]).filter(a=>positive(a.power)&&Number(a.learnLevel??1)<=Number(p.level)).map(a=>({...a,type:String(a.type).toUpperCase()}))
  if(p.confirmedAttacks?.length){
    moves=p.confirmedAttacks.map(a=>({...moves.find(g=>g.name===a.name),...a})).filter(a=>positive(a.power))
  }
  if(p.tmMove?.power)moves.push(p.tmMove)
  return moves.filter(a=>normalizeTypes([a.type]).length)
}
function basic(fighter,defender,table){
  const type=fighter.types.find(t=>effectiveness(t,defender.types,table)!==0)||fighter.types[0]
  return {name:'Investida',type,power:30,category:'PHYSICAL',cooldownMs:2000,basic:true}
}
function nextAttack(fighter,defender,table,rules,ready,time,wild=false){
  const candidates=[...fighter.moves,basic(fighter,defender,table)]
  let best=null,earliest=Infinity
  for(const m of candidates){
    const d=damage(m,fighter,defender,table,rules,.925,wild)
    if(d===null)return {missing:true}
    if(d<=0)continue
    const available=ready.get(m.name)||0;earliest=Math.min(earliest,available)
    if(available<=time+.001&&(!best||d>best.damage))best={move:m,damage:d}
  }
  return best||{wait:earliest}
}
export function simulateHunt(snapshot,pokemon,hunt,catalogue=new Map((snapshot.species||[]).map(s=>[s.pokeId,s])),preyEffect=null){
  const s=catalogue.get(pokemon?.speciesId)
  const missing=reason=>({status:'missing',reason})
  if(snapshot.cataloguePrepared===false)return missing('Aguardando o catálogo atualizado do jogo. Atualize a leitura antes de comparar.');
  if(!s||!KEYS.every(k=>positive(pokemon?.stats?.[k]))||!positive(pokemon.maxHp)||!positive(pokemon.level))return missing('Aguardando os seis atributos e HP de combate do seu Pokémon.')
  const rules=snapshot.combatRules||{},table=snapshot.table
  const own={level:Number(pokemon.level),stats:pokemon.stats,types:normalizeTypes(pokemon.tipos?.length?pokemon.tipos:[s.type1,s.type2]),moves:movesFor(pokemon,s),baseSpeed:s.baseSpeed,ivSpeed:pokemon.ivs?.speed}
  if(!own.types.length)return missing('Tipos do Pokémon não recebidos.')
  if(pokemon.confirmedAttacks?.length&&!own.moves.length)return missing('Os golpes do painel ainda não foram associados ao catálogo. Atualize a leitura.')
  if(pokemon.tmElemental&&!pokemon.tmMove)return missing('Aguardando as regras do TM elemental do jogo.')
  const original=(hunt.especies||[]).filter(e=>Number(e.pontos)>0)
  const effects=new Map([...(snapshot.preyEffects||[]),preyEffect].filter(e=>e&&Number.isSafeInteger(e.speciesId)&&['dano','defesa','captura','spawn'].includes(e.bonus)&&Number.isFinite(e.value)&&e.value>=0&&e.value<=50).map(e=>[e.speciesId,e]))
  const spawnFor=id=>effects.get(id)?.bonus==='spawn'?Math.min(5,effects.get(id).value):0
  const extra=original.reduce((sum,e)=>sum+spawnFor(e.pokeId),0)
  const entries=original.map(e=>({...e,pontos:Number(e.pontos)+spawnFor(e.pokeId)}))
  if(!entries.length)return missing('Spawns não recebidos.')
  const perWave=Math.max(1,Math.min(16,original.reduce((sum,e)=>sum+Number(e.pontos),0))+extra)
  // Skill cooldowns are already simulated; only add travel, the next global attack
  // interval and the amortized wave pause, rather than counting a second skill delay.
  const overhead=.6+Math.max(.4,.9-(Number(own.ivSpeed)||0)*.01)+2.6/perWave
  let averageTime=0,averageLoss=0,worst=0,totalWeight=0,dominant=null,dominantWeight=-1,unviable=false
  for(const e of entries){
    const target=catalogue.get(e.pokeId),level=Number(hunt.nivel),weight=Number(e.pontos)
    const effect=effects.get(e.pokeId)
    const targetRules=effect?{...rules,preyOutgoing:effect.bonus==='dano'?1+effect.value/100:1,preyIncoming:effect.bonus==='defesa'?1-effect.value/100:1}:rules
    if(!target||!BASE.every(k=>positive(target[k]))||!positive(level))return missing('Bases de um selvagem não recebidas.')
    const stats=Object.fromEntries(KEYS.map((k,i)=>[k,Math.max(1,Math.round((target[BASE[i]]+32)*level/100))]))
    const wild={level,stats,types:normalizeTypes([target.type1,target.type2]),moves:movesFor({level},target),baseSpeed:target.baseSpeed,ivSpeed:16}
    const hp=Math.max(24,Math.round(stats.hp*12))*(rules.wildHp??5)
    if(!wild.types.length)return missing('Tipos de um selvagem não recebidos.')
    for(const m of [...wild.moves,basic(wild,own,table)]){
      const d=damage(m,wild,own,table,targetRules,1,true)
      if(d===null)return missing('Tabela de tipos incompleta.')
      worst=Math.max(worst,d/Number(pokemon.maxHp)*100)
    }
    // Repeated fights retain our move cooldowns, avoiding a fresh ultimate on every kill.
    const ready=new Map();let clock=0,sumTime=0,sumLoss=0,used=new Map()
    for(let sample=0;sample<12;sample++){
      const start=clock,wildReady=new Map();let remaining=hp,loss=0,nextOwn=clock,nextWild=clock+.7,events=0
      while(remaining>0&&events++<3000&&clock-start<180){
        if(nextOwn<=nextWild){
          clock=nextOwn
          const hit=nextAttack(own,wild,table,targetRules,ready,clock)
          if(hit.missing)return missing('Dados de dano incompletos.')
          if(!hit.move){if(!Number.isFinite(hit.wait)){unviable=true;break}nextOwn=Math.max(clock+.001,hit.wait);continue}
          remaining-=hit.damage;used.set(hit.move.name,(used.get(hit.move.name)||0)+hit.damage)
          ready.set(hit.move.name,clock+cooldown(hit.move,own)/1000)
          nextOwn=clock+Math.max(.4,.9-(Number(own.ivSpeed)||0)*.01)
        }else{
          clock=nextWild
          const hit=nextAttack(wild,own,table,targetRules,wildReady,clock,true)
          if(hit.missing)return missing('Dados de dano incompletos.')
          if(!hit.move){nextWild=Number.isFinite(hit.wait)?Math.max(clock+.001,hit.wait):Infinity;continue}
          loss+=hit.damage;wildReady.set(hit.move.name,clock+cooldown(hit.move,wild)/1000);nextWild=clock+1.4
        }
      }
      if(remaining>0){unviable=true;break}
      sumTime+=Math.max(.1,clock-start);sumLoss+=loss;clock+=overhead
    }
    if(unviable)break
    const main=[...used].sort((a,b)=>b[1]-a[1])[0]?.[0]
    if(weight>dominantWeight){dominant=main;dominantWeight=weight}
    averageTime+=sumTime/12*weight;averageLoss+=sumLoss/12*weight;totalWeight+=weight
  }
  if(unviable)return {status:'unviable',reason:'Imunidade ou luta acima de 180 segundos.',killsH:0,xpPokemonH:0,xpTreinadorH:0,goldH:0,worstHitPct:worst}
  const seconds=averageTime/totalWeight,lossPct=averageLoss/totalWeight/Number(pokemon.maxHp)*100
  const killsH=3600/(seconds+overhead)
  const rate=snapshot.rates?.find(r=>r.slug===hunt.slug),scale=positive(rate?.killsH)?killsH/rate.killsH:null
  const projected=(perKill,hour)=>Number.isFinite(perKill)?perKill*killsH:scale===null||!Number.isFinite(hour)?null:hour*scale
  return {status:'ok',seconds,killsH,worstHitPct:worst,lossPct,move:dominant,
    xpPokemonH:projected(rate?.xpPokemonPerKill,rate?.xpPokemonH),xpTreinadorH:projected(rate?.xpTreinadorPerKill,rate?.xpTreinadorH),goldH:projected(rate?.goldPerKill,rate?.goldH)}
}
export function simulateHunts(snapshot,pokemon){
  const catalogue=new Map((snapshot.species||[]).map(s=>[s.pokeId,s]))
  return Object.fromEntries((snapshot.hunts||[]).map(h=>[h.slug,simulateHunt(snapshot,pokemon,h,catalogue)]))
}
