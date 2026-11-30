import {bestXpForPokemon,sortXpCandidates} from './collectionXp.mjs'
self.onmessage=({data})=>{
  const snapshot=data.snapshot,pokemons=snapshot?.pokemons||[],catalogue=new Map((snapshot?.species||[]).map(s=>[s.pokeId,s]))
  let index=0,missing=0,excludedRisk=0,checked=0,lastProgress=0
  const rows=[]
  const next=()=>{
    try{
      if(index>=pokemons.length){self.postMessage({done:true,rows:sortXpCandidates(rows),total:pokemons.length,missing,excludedRisk,checked});return}
      const result=bestXpForPokemon(snapshot,pokemons[index++],data.map,catalogue)
      if(result.best)rows.push(result.best)
      missing+=result.missing;excludedRisk+=result.excludedRisk;checked+=result.checked
      const now=performance.now()
      if(now-lastProgress>=100||index===pokemons.length){self.postMessage({progress:index,total:pokemons.length});lastProgress=now}
      setTimeout(next,0)
    }catch{self.postMessage({error:'Não foi possível comparar a coleção. Atualize a leitura e tente novamente.'})}
  }
  next()
}
