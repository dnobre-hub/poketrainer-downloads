import {TYPE_NAMES} from './engine.mjs'
export function huntEffectivenessLabel(hunt,{manual=false}={}){
  const targets=hunt?.targets||[]
  const prefix=manual?'Filtro manual · ':''
  if(targets.length===1){
    const match=targets[0].match
    if(!match||!Number.isFinite(match.factor))return 'Efetividade não lida'
    return `${prefix}${TYPE_NAMES[match.attack]||match.attack} ×${match.factor.toLocaleString('pt-BR',{maximumFractionDigits:2})}`
  }
  if(!targets.length||hunt.unknown>0)return 'Efetividade incompleta'
  if(!Number.isFinite(hunt.coverage)||hunt.coverage<=0)return 'Nenhum alvo com fraqueza ×4'
  return `${prefix}Alvos com fraqueza ×4: ${Math.round(hunt.coverage*100)}%`
}
