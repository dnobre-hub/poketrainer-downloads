import {publishPanelOverlay} from '../panelOverlayBridge.mjs'
import HubIcon from './HubIcon'
import useExclusivePanel from '../useExclusivePanel'
import {useEffect,useLayoutEffect,useRef,useState} from 'react'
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
  useLayoutEffect(()=>{
    if(!open||!panel.current)return
    function position(){
      const menu=panel.current,button=trigger.current?.getBoundingClientRect()
      if(!menu||!button)return
      const rail=document.querySelector('.account-rail')?.getBoundingClientRect()
      const left=Math.max(12,Math.min(rail ? rail.right+8 : button.left,window.innerWidth-340))
      const right=window.innerWidth-12
      const width=Math.max(320,right-left),top=rail ? Math.max(12,rail.top) : Math.max(12,document.querySelector('.main-nav')?.getBoundingClientRect().bottom||button.bottom+8)
      menu.style.width=`${width}px`
      menu.style.left=`${left}px`
      menu.style.top=`${top}px`
      menu.style.height=`${Math.max(200,window.innerHeight-top-12)}px`
      const rect=menu.getBoundingClientRect()
      publishPanelOverlay(panel,{type:'gpokefarm:hunt-overlay',visible:true,cornerRadius:10,x:Math.floor(rect.left),y:Math.floor(rect.top),width:Math.ceil(rect.width),height:Math.ceil(rect.height),viewportWidth:window.innerWidth,viewportHeight:window.innerHeight})
    }
    position();window.addEventListener('resize',position)
    const observer=new ResizeObserver(position);observer.observe(panel.current)
    return()=>{observer.disconnect();window.removeEventListener('resize',position);publishPanelOverlay(panel,{type:'gpokefarm:hunt-overlay',visible:false})}
  },[open])
  return <>
    <button ref={trigger} type="button" title="/hunt" aria-label="/hunt" className={`nav-pill hunt-nav ${open?'selected':''}`} aria-expanded={open} aria-controls="hunt-dropdown" onClick={()=>setOpen(value=>!value)}><HubIcon name="hunt"/><span>/hunt</span><ChevronDown size={15} style={{transform:open?'rotate(180deg)':undefined}}/></button>
    {open&&createPortal(<section ref={panel} id="hunt-dropdown" className="hunt-dropdown" role="dialog" aria-label="Analisador de hunt"><header className="hunt-dropdown-title"><strong><Crosshair size={16}/> /HUNT · PLANEJADOR DE CAÇA</strong><button onClick={()=>setOpen(false)} title="Fechar /hunt"><X size={17}/></button></header><HuntPanel accounts={accounts} activeAccount={activeAccount} profiles={profiles} onOpenGame={id=>{setOpen(false);onOpenGame?.(id)}}/></section>,document.body)}
  </>
}
