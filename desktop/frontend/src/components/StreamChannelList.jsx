import {ArrowUpRight,ChevronDown} from 'lucide-react'
import './StreamEarningsList.css'
export default function StreamChannelList({platform,streams=[],onOpenStream,onOpenKickRewards}){
 const open=(row,manualAccess=false)=>{if(manualAccess)window.chrome?.webview?.postMessage({type:'gpokefarm:open-native-channel',accountId:Number(row.accountId),platform,name:row.name,manualAccess:true});else if(row.id&&platform==='Kick'&&onOpenKickRewards)onOpenKickRewards(row);else if(row.id&&onOpenStream)onOpenStream(row.id);else window.chrome?.webview?.postMessage({type:'gpokefarm:open-native-channel',accountId:Number(row.accountId),platform,name:row.name})}
 const rows=streams.filter(row=>row.online===true&&!row.channelDisabled)
 const offline=streams.filter(row=>row.channelDisabled||row.online===false).sort((a,b)=>String(a.name).localeCompare(String(b.name),'pt-BR'))
 const renderRow=(row,isOffline=false)=>{
  const validPoints=Number.isSafeInteger(row.channelPoints)&&row.channelPoints>=0
  const observed=Number.isFinite(row.channelPointsAt)&&row.channelPointsAt>0?new Date(row.channelPointsAt).toLocaleString('pt-BR'):null
  const description=validPoints?`${isOffline?'Último saldo registrado':'Saldo'}${row.channelPointsApproximate?' (aproximado)':''}: ${row.channelPoints.toLocaleString('pt-BR')} pontos${observed?` · ${observed}`:''}`:'Saldo ainda não lido; 0 é apenas um indicador, não uma leitura confirmada'
  return <div key={row.name.toLowerCase()} className={`gm-stream-row ${isOffline?'gm-stream-offline':''} ${isOffline&&row.online===true?`gm-stream-live-paused ${platform.toLowerCase()}`:''}`}>
   <button type="button" className="gm-stream-name" onClick={()=>open(row,isOffline)} title={row.channelDisabled?'Abrir manualmente; abertura automática continua desativada':`Abrir ${row.name}${isOffline?' · offline':''}`}>{row.name}{row.channelDisabled&&<small className="gm-channel-paused">pausado</small>}</button>
   <button type="button" className={`gm-session-points ${platform.toLowerCase()} ${validPoints?'':'gm-points-unread'}`} onClick={()=>open(row,isOffline)} title={description} aria-label={`${row.name}: ${description}`}><b>{validPoints?row.channelPoints.toLocaleString('pt-BR'):'0'}{!validPoints&&<sup>*</sup>}</b></button>
   <button type="button" className="gm-see" onClick={()=>open(row,isOffline)} title={`Abrir ${row.name}`}>VER <ArrowUpRight size={11}/></button>
  </div>
 }
 return <div>
  {rows.map(row=>renderRow(row))}
  {import.meta.env.VITE_PUBLIC_DISTRIBUTION !== 'true' && offline.length>0 && <details className="gm-offline-channels">
   <summary><span>Offline ({offline.length})</span><ChevronDown size={12}/></summary>
   {offline.map(row=>renderRow(row,true))}
  </details>}
 </div>
}
