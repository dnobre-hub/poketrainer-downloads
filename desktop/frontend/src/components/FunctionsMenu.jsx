import HubIcon from './HubIcon'
import {useEffect,useLayoutEffect,useRef,useState} from 'react'
import {createPortal} from 'react-dom'
import {X} from 'lucide-react'
import './FunctionsMenu.css'

export default function FunctionsMenu({children}) {
  const [open,setOpen]=useState(false),trigger=useRef(null),panel=useRef(null)
  useEffect(()=>{
    const close=()=>setOpen(false)
    window.addEventListener('superpokeidle:panel-open',close)
    return()=>window.removeEventListener('superpokeidle:panel-open',close)
  },[])
  useEffect(()=>{
    if(!open)return
    const outside=e=>{if(!panel.current?.contains(e.target)&&!trigger.current?.contains(e.target))setOpen(false)}
    const key=e=>{if(e.key==='Escape'){setOpen(false);trigger.current?.focus()}}
    document.addEventListener('pointerdown',outside);document.addEventListener('keydown',key)
    return()=>{document.removeEventListener('pointerdown',outside);document.removeEventListener('keydown',key)}
  },[open])
  useLayoutEffect(()=>{
    if(!open)return
    const position=()=>{
      const b=trigger.current.getBoundingClientRect(),p=panel.current
      const rail=document.querySelector('.account-rail')?.getBoundingClientRect()
      p.style.left=`${Math.min(rail?rail.right+8:b.left,innerWidth-290)}px`
      p.style.top=`${Math.min(b.top,Math.max(12,innerHeight-500))}px`
      const r=p.getBoundingClientRect()
      window.chrome?.webview?.postMessage({type:'gpokefarm:accounts-overlay',visible:true,cornerRadius:14,x:Math.floor(r.x),y:Math.floor(r.y),width:Math.ceil(r.width),height:Math.ceil(r.height),viewportWidth:innerWidth,viewportHeight:innerHeight})
    }
    position();window.addEventListener('resize',position)
    return()=>{window.removeEventListener('resize',position);window.chrome?.webview?.postMessage({type:'gpokefarm:accounts-overlay',visible:false})}
  },[open])
  return <><button ref={trigger} type="button" className={`nav-pill functions-trigger ${open?'selected':''}`} title="Funções" aria-expanded={open} aria-controls="hub-functions" onClick={()=>setOpen(v=>!v)}><HubIcon name="functions"/><span>Funções</span></button>{createPortal(<section ref={panel} id="hub-functions" className="functions-menu" style={{visibility:open?'visible':'hidden',opacity:open?1:0,pointerEvents:open?'auto':'none',clipPath:open?'none':'inset(100%)'}} aria-hidden={!open} inert={!open} aria-label="Funções do hub"><header><div><b>Funções</b><small>Escolha o que deseja acompanhar</small></div><button title="Fechar funções" onClick={()=>setOpen(false)}><X size={16}/></button></header><div className="functions-menu-items" onClick={e=>{if(e.target.closest('button'))setOpen(false)}}>{children}</div></section>,document.body)}</>
}
