import useAnchoredPanel from '../useAnchoredPanel'
import HubIcon from './HubIcon'
import useExclusivePanel from '../useExclusivePanel'
import {useEffect,useRef,useState} from 'react'
import {createPortal} from 'react-dom'
import {ChevronDown,X,Crosshair} from 'lucide-react'
import HuntPanel from './HuntPanel'

export default function HuntDropdown({accounts,activeAccount,profiles,onOpenGame}) {
  const [open,setOpen]=useState(false)
  const trigger=useRef(null),panel=useRef(null)
  useExclusivePanel(open,()=>setOpen(false))
  useEffect(()=>{
    const toggle=()=>setOpen(value=>!value)
    window.addEventListener('superpokeidle:toggle-hunt',toggle)
    return()=>window.removeEventListener('superpokeidle:toggle-hunt',toggle)
  },[])
  useEffect(()=>{
    if(!open)return
    const outside=e=>{if(!panel.current?.contains(e.target)&&!trigger.current?.contains(e.target))setOpen(false)}
    const escape=e=>{if(e.key==='Escape'){setOpen(false);trigger.current?.focus()}}
    document.addEventListener('pointerdown',outside);document.addEventListener('keydown',escape)
    return()=>{document.removeEventListener('pointerdown',outside);document.removeEventListener('keydown',escape)}
  },[open])
  useAnchoredPanel(open,panel,{overlay:'gpokefarm:hunt-overlay',width:100000,height:100000,fallbackRef:trigger})
  return <>
    <button ref={trigger} type="button" title="/hunt" aria-label="/hunt" className={`nav-pill hunt-nav ${open?'selected':''}`} aria-expanded={open} aria-controls="hunt-dropdown" onClick={()=>setOpen(value=>!value)}><HubIcon name="hunt"/><span>/hunt</span><ChevronDown size={15} style={{transform:open?'rotate(180deg)':undefined}}/></button>
    {open&&createPortal(<section ref={panel} id="hunt-dropdown" className="hunt-dropdown" role="dialog" aria-label="Analisador de hunt"><header className="hunt-dropdown-title"><strong><Crosshair size={16}/> /HUNT · PLANEJADOR DE CAÇA</strong><button onClick={()=>setOpen(false)} title="Fechar /hunt"><X size={17}/></button></header><HuntPanel accounts={accounts} activeAccount={activeAccount} profiles={profiles} onOpenGame={id=>{setOpen(false);onOpenGame?.(id)}}/></section>,document.body)}
  </>
}
