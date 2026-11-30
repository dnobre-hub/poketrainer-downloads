export const TYPES = 'NORMAL FIRE WATER GRASS ELECTRIC ICE FIGHTING POISON GROUND FLYING PSYCHIC BUG ROCK GHOST DRAGON DARK STEEL FAIRY'.split(' ')
export const TYPE_NAMES = { NORMAL:'Normal', FIRE:'Fogo', WATER:'Água', GRASS:'Planta', ELECTRIC:'Elétrico', ICE:'Gelo', FIGHTING:'Lutador', POISON:'Veneno', GROUND:'Terra', FLYING:'Voador', PSYCHIC:'Psíquico', BUG:'Inseto', ROCK:'Pedra', GHOST:'Fantasma', DRAGON:'Dragão', DARK:'Sombrio', STEEL:'Aço', FAIRY:'Fada' }
const SELF_RESIST = new Set('FIRE WATER ELECTRIC GRASS ICE POISON PSYCHIC DARK STEEL'.split(' '))
export const normalizeTypes = list => [...new Set((list || []).map(t => String(t).toUpperCase()).filter(t => TYPES.includes(t)))]

export const MAPS = [['kanto','Kanto',1],['outland','Outland',150],['johto','Johto',200],['hoenn','Hoenn',500],['sinnoh','Sinnoh',1000],['unova','Unova',5000],['kalos','Kalos',10000],['alola','Alola',25000],['galar','Galar',40000],['paldea','Paldea',75000]].map(([id,name,level])=>({id,name,level}))
export function huntRegion(h) {
  const explicit = String(h.regiao || h.region || '').toLowerCase()
  if (MAPS.some(m=>m.id===explicit)) return explicit
  if (h.area==='outland') return 'outland'
  const ends=[151,251,386,493,649,721,809,905,1025], ids=['kanto','johto','hoenn','sinnoh','unova','kalos','alola','galar','paldea']
  const weights=new Map()
  for(const e of h.especies||[]) {
    const id=Number(e.pokeId), dex=id<=1025?id:id>=10000?id%1000:null
    if(!dex||dex>1025)continue
    const region=ids[ends.findIndex(end=>dex<=end)]
    weights.set(region,(weights.get(region)||0)+Math.max(0,Number(e.pontos??1)))
  }
  return [...weights].sort((a,b)=>b[1]-a[1])[0]?.[0] || null
}
export function huntsForPokemon(snapshot,pokemon,map='all') {
  const level=Number(pokemon?.level)||0
  return (snapshot?.hunts||[]).filter(h=>{
    const region=huntRegion(h), minimum=MAPS.find(m=>m.id===region)?.level
    return minimum!=null && level>=minimum && level>=Number(h.nivel??h.level??minimum) && (map==='all'||region===map)
  }).map(h=>({...h,regiao:huntRegion(h)}))
}

// Tabela recebida do servidor; diagonal conforme modulo publico tipo-efetividade.mjs.
export function effectiveness(attack, defenses, table) {
  const a = String(attack).toUpperCase(), defenders = normalizeTypes(defenses)
  if (!TYPES.includes(a) || !defenders.length || !table?.[a]) return null
  return defenders.reduce((result, d) => {
    const factor = a === d ? (SELF_RESIST.has(a) ? 0.5 : ['GHOST','DRAGON'].includes(a) ? 2 : 1) : table[a][d] ?? 1
    return result * factor
  }, 1)
}

export function bestMatch(attackTypes, defenseTypes, table) {
  let best = null
  for (const attack of normalizeTypes(attackTypes)) {
    const factor = effectiveness(attack, defenseTypes, table)
    if (factor !== null && (best === null || factor > best.factor)) best = { attack, factor }
  }
  return best
}

export function availableAttacks(pokemon, species) {
  if (!pokemon) return []
  if (Array.isArray(pokemon.confirmedAttacks) && pokemon.confirmedAttacks.length)
    return pokemon.confirmedAttacks.filter(a => TYPES.includes(a.type)).map(a => ({...a,source:'painel do jogo'}))
  const attacks = (species?.attacks || []).filter(a => Number(a.power) > 0 && Number(a.learnLevel ?? 1) <= Number(pokemon.level))
    .map(a => ({ ...a, name: a.name, type: String(a.type).toUpperCase(), source: 'catálogo' })).filter(a => TYPES.includes(a.type))
  if (TYPES.includes(String(pokemon.tmElemental).toUpperCase())) attacks.push({ ...pokemon.tmMove,name:pokemon.tmMove?.name||'TM Elemental', type:String(pokemon.tmElemental).toUpperCase(), source:'conta' })
  return attacks
}

export function rankHunts(snapshot, attackTypes, goal = 'coverage', unlocked = true) {
  if (!snapshot) return []
  const species = new Map((snapshot.species || []).map(s => [s.pokeId, s]))
  const rates = new Map((snapshot.rates || []).map(r => [r.slug, r]))
  return (snapshot.hunts || []).filter(h => !unlocked || Number(h.nivel) <= Number(snapshot.player?.level || 0)).map(h => {
    let weight = 0, covered = 0, unknown = 0
    const targets = (h.especies || []).map(e => {
      const s = species.get(e.pokeId), w = Math.max(0, Number(e.pontos) || 0)
      weight += w
      const match = s ? bestMatch(attackTypes, [s.type1, s.type2], snapshot.table) : null
      if (match?.factor >= 4) covered += w
      if (!match) unknown += w
      return { id:e.pokeId, name:s?.name || e.nome || `#${e.pokeId}`, types:normalizeTypes([s?.type1,s?.type2]), match, weight:w }
    })
    return { ...h, targets, coverage:weight ? covered / weight : 0, unknown:weight ? unknown / weight : 1, rates:rates.get(h.slug) || null }
  }).sort((a,b) => {
    const key = goal === 'gold' ? 'goldH' : goal === 'trainer' ? 'xpTreinadorH' : 'xpPokemonH'
    return goal === 'coverage' ? b.coverage - a.coverage || Number(a.nivel) - Number(b.nivel)
      : (b.rates?.[key] ?? -1) - (a.rates?.[key] ?? -1) || b.coverage - a.coverage
  })
}

// Comparacao de cobertura, nao uma simulacao de XP/DPS. Agrega tipos uma vez.
export function rankCollection(snapshot, unlocked = true) {
  if (!snapshot) return []
  const species = new Map((snapshot.species || []).map(s => [s.pokeId,s]))
  const defenseWeights = new Map()
  let total = 0
  for (const hunt of snapshot.hunts || []) {
    if (unlocked && Number(hunt.nivel) > Number(snapshot.player?.level || 0)) continue
    for (const e of hunt.especies || []) {
      const s = species.get(e.pokeId), weight = Math.max(0,Number(e.pontos)||0)
      if (!s) continue
      const key = normalizeTypes([s.type1,s.type2]).sort().join(',')
      if (!key) continue
      defenseWeights.set(key,(defenseWeights.get(key)||0)+weight); total+=weight
    }
  }
  const byAttacks = new Map()
  return (snapshot.pokemons || []).map(p => {
    const attacks = normalizeTypes(availableAttacks(p,species.get(p.speciesId)).map(a=>a.type)).sort()
    const key = attacks.join(',')
    if (!byAttacks.has(key)) {
      let covered = 0
      for (const [defenses,weight] of defenseWeights) if (bestMatch(attacks,defenses.split(','),snapshot.table)?.factor >= 4) covered+=weight
      byAttacks.set(key,total && attacks.length ? covered/total : null)
    }
    return { ...p, attackTypes:attacks, coverage:byAttacks.get(key) }
  }).sort((a,b)=>(b.coverage ?? -1)-(a.coverage ?? -1) || (Number(b.poder)||0)-(Number(a.poder)||0))
}
