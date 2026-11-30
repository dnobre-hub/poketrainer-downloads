export const normalizeSpeciesName=value=>String(value||'').normalize('NFD').replace(/[\u0300-\u036f]/g,'').toLowerCase().replace(/[^a-z0-9]/g,'')
export function evolutionCatalogue(data){return [...new Map((data?.species||[]).filter(n=>Number.isInteger(n.pokeId)&&!(n.pokeId>=13000&&n.pokeId<14000)).map(n=>[n.pokeId,n])).values()]}
export function evolutionFamily(data, selected) {
  const nodes=new Map(evolutionCatalogue(data).map(n=>[n.pokeId,n]))
  const edges=[...new Map((data?.edges||[]).filter(e=>nodes.has(e.from)&&nodes.has(e.to)&&e.from!==e.to).map(e=>[`${e.from}:${e.to}:${e.kind}`,e])).values()]
  const seen=new Set(nodes.has(selected)?[selected]:[]),queue=[...seen]
  while(queue.length&&seen.size<80){const id=queue.shift();for(const edge of edges){const other=edge.from===id?edge.to:edge.to===id?edge.from:null;if(other&&!seen.has(other)&&seen.size<80){seen.add(other);queue.push(other)}}}
  const familyEdges=edges.filter(e=>seen.has(e.from)&&seen.has(e.to))
  const roots=[...seen].filter(id=>!familyEdges.some(e=>e.to===id)),depth=new Map(),walk=roots.map(id=>[id,0])
  for(let i=0;i<walk.length&&i<160;i++){const[id,d]=walk[i];if(depth.has(id))continue;depth.set(id,d);for(const e of familyEdges.filter(e=>e.from===id))walk.push([e.to,d+1])}
  return {nodes:[...seen].map(id=>({...nodes.get(id),depth:depth.get(id)??0})).sort((a,b)=>a.depth-b.depth||a.pokeId-b.pokeId),edges:familyEdges}
}
export function evolutionRequirements(edge,pokemon) {
  const item=pokemon?.shiny?edge.shinyItem:edge.item
  const current=Number(pokemon?.speciesId)===edge.from
  const missingLevels=current&&Number.isFinite(edge.level)&&Number.isFinite(pokemon?.level)?Math.max(0,edge.level-pokemon.level):null
  const blocked=edge.hasArt===false||(pokemon?.shiny&&edge.shinyAllowed===false)
  return {item,missingLevels,current,blocked,ready:current&&!blocked&&missingLevels!==null&&missingLevels===0&&item?.quantity>=1,
    knownItem:!!item?.itemId}
}
