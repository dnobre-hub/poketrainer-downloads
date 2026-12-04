import { useState } from 'react'
import { Zap, Crosshair, Sparkles } from 'lucide-react'
import { activeBoosts } from '../streamBoosts.mjs'
const icons={xp:Zap,captura:Crosshair,shiny:Sparkles}
export function BoostIcon({boost}){
 const[failed,setFailed]=useState(false),Fallback=icons[boost.kind]
 return failed?<Fallback size={15} aria-hidden="true"/>:<img src={boost.icon} alt="" width="18" height="18" loading="lazy" onError={()=>setFailed(true)}/>
}
export default function PlatformBoosts({entry,now,platform}){
 const boosts=activeBoosts(entry,now)
 if(!boosts.length)return null
 return <div className={`gm-platform-boosts ${platform.toLowerCase()}`} aria-label={`Bônus ativos da ${platform}`}>
  {boosts.map(boost=><span className="gm-boost-item" key={boost.kind} data-kind={boost.kind} title={`${boost.name}: ${boost.time}`} aria-label={`${boost.name}: ${boost.time}`}>
   <BoostIcon boost={boost}/><time dateTime={new Date(boost.expiresAt).toISOString()}>{boost.time}</time>
  </span>)}
 </div>
}
