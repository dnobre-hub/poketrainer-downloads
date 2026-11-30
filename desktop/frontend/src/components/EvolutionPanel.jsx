import HubIcon from './HubIcon'
import { lazy, Suspense, useState } from 'react'
import useExclusivePanel from '../useExclusivePanel'
import HubPanel from './HubPanel'
import './EvolutionPanel.css'
const EvolutionContent=lazy(()=>import('./EvolutionContent'))
export default function EvolutionPanel(){
  const[open,setOpen]=useState(false)
  useExclusivePanel(open,()=>setOpen(false))
  return <><button type="button" className={`nav-pill evo-nav ${open?'selected':''}`} title="EVO — Evoluções" aria-label="EVO — Evoluções" aria-expanded={open} onClick={()=>setOpen(v=>!v)}><HubIcon name="evo"/><span>EVO</span></button>
    {open&&<HubPanel title="EVO · Evoluções e formas anteriores" className="evolution-panel" overlay="gpokefarm:evo-overlay" onClose={()=>setOpen(false)}><Suspense fallback={<div className="evo-loading" role="status">Carregando EVO...</div>}><EvolutionContent/></Suspense></HubPanel>}
  </>
}
