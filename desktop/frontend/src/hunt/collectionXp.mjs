import {huntsForPokemon} from './engine.mjs'
import {simulateHunt} from './simulation.mjs'

export function bestXpForPokemon(snapshot,pokemon,map='all',catalogue=new Map((snapshot?.species||[]).map(s=>[s.pokeId,s]))) {
  const hunts=huntsForPokemon(snapshot,pokemon,map).filter(h=>Number.isFinite(Number(snapshot?.player?.level))&&Number(h.nivel)<=Number(snapshot.player.level))
  let best=null,missing=0,excludedRisk=0
  for(const hunt of hunts){
    const simulation=simulateHunt(snapshot,pokemon,hunt,catalogue)
    if(simulation.status==='unviable'){excludedRisk++;continue}
    if(simulation.status!=='ok'||!Number.isFinite(simulation.xpPokemonH)||simulation.xpPokemonH<=0){missing++;continue}
    if(!Number.isFinite(simulation.worstHitPct)||!Number.isFinite(simulation.lossPct)||simulation.worstHitPct>=100||simulation.lossPct>=100){excludedRisk++;continue}
    if(!best||simulation.xpPokemonH>best.simulation.xpPokemonH)best={pokemonId:String(pokemon.id),pokemonName:pokemon.nome||`Pokémon #${pokemon.speciesId}`,hunt,simulation}
  }
  return {best,checked:hunts.length,missing,excludedRisk}
}

export function sortXpCandidates(rows){
  return rows.filter(r=>r?.simulation?.status==='ok'&&Number.isFinite(r.simulation.xpPokemonH)&&r.simulation.xpPokemonH>0&&Number.isFinite(r.simulation.worstHitPct)&&r.simulation.worstHitPct<100&&Number.isFinite(r.simulation.lossPct)&&r.simulation.lossPct<100)
    .sort((a,b)=>b.simulation.xpPokemonH-a.simulation.xpPokemonH||a.simulation.worstHitPct-b.simulation.worstHitPct)
}
