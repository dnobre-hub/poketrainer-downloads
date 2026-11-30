import {useEffect,useState} from 'react'
import {Shield} from 'lucide-react'
const names={bronze:'Bronze',prata:'Prata',ouro:'Ouro',platina:'Platina',diamante:'Diamante',mestre:'Mestre',graomestre:'Grão-Mestre',challenger:'Challenger'};
export default function GridPvpBadge({snapshot}){
 const[failed,setFailed]=useState(false);useEffect(()=>setFailed(false),[snapshot?.tierId]);
 const tier=snapshot?.tierId,name=snapshot?.placement?'Posicionamento':snapshot?.rankPending?'Atualizando rank':names[tier]||'PvP aguardando';
 const points=Number.isFinite(snapshot?.points)?snapshot.points.toLocaleString('pt-BR'):'—';
 return <div className={`grid-pvp-badge ${snapshot?.connected===false?'disconnected':''}`} title={`${name} ${snapshot?.division||''} · ${points} PR. Últimas partidas: mais recente primeiro. V = vitória, D = derrota.${snapshot?.connected===false?' Conta desconectada; última leitura.':''}`}>
 {names[tier]&&!snapshot?.placement&&!failed?<img src={`https://pokeidle.io/img/ranks/${tier}.webp`} alt={`Emblema ${names[tier]}`} onError={()=>setFailed(true)}/>:<Shield size={19}/>}
 <span className="grid-pvp-info"><b>{name}{!snapshot?.placement&&snapshot?.division?` ${snapshot.division}`:''}</b><small>{points} PR</small></span>
 <span className="grid-pvp-results" aria-label="Últimas três partidas">{[0,1,2].map(i=>{const r=snapshot?.results?.[i];return <i key={i} className={r?(r.won?'win':'loss'):''} title={r?(r.won?'Vitória':'Derrota'):'Sem resultado lido'}>{r?(r.won?'V':'D'):'—'}</i>})}</span>
 </div>
}
