import useAnchoredPanel from '../useAnchoredPanel'
import { useEffect, useRef } from 'react'
import { createPortal } from 'react-dom'
import { X } from 'lucide-react'
import './HubPanel.css'
import SystemGuide from './SystemGuide'

export default function HubPanel({ title, overlay, className='', width=650, height, onClose, children }) {
  const ref=useRef(null),close=useRef(onClose)
  const guide=className.includes('prey-panel')?'prey':className.includes('evolution-panel')?'evo':className.includes('account-manager-panel')?'accounts':null
  close.current=onClose
  useAnchoredPanel(true,ref,{overlay,width,height:height??(overlay==='gpokefarm:evo-overlay'?560:null),anchor:overlay==='gpokefarm:evo-overlay'})
  useEffect(()=>{
    const previous=document.activeElement
    ref.current?.querySelector('button')?.focus()
    const key=e=>{
      if(e.key==='Escape'){e.preventDefault();close.current?.()}
      if(e.key==='Tab'){
        const elements=[...ref.current.querySelectorAll('button:not(:disabled),input:not(:disabled),select:not(:disabled),[tabindex="0"]')].filter(el=>el.getClientRects().length)
        if(!elements.length)return
        const first=elements[0],last=elements.at(-1)
        if(e.shiftKey&&(document.activeElement===first||!ref.current.contains(document.activeElement))){e.preventDefault();last.focus()}
        else if(!e.shiftKey&&(document.activeElement===last||!ref.current.contains(document.activeElement))){e.preventDefault();first.focus()}
      }
    }
    document.addEventListener('keydown',key)
    return()=>{document.removeEventListener('keydown',key);if(previous?.isConnected)previous.focus()}
  },[])
  return createPortal(<div className={`hub-panel-backdrop ${overlay==='gpokefarm:evo-overlay'?'hub-panel-anchored':''}`} onPointerDown={e=>{if(e.target===e.currentTarget)onClose()}}>
    <section ref={ref} className={`hub-panel ${className}`} role="dialog" aria-modal="true" aria-label={title}>
      <header><h2>{title}</h2>{guide&&<SystemGuide id={guide}/>}<button type="button" aria-label={`Fechar ${title}`} onClick={onClose}><X size={18}/></button></header>
      <div className="hub-panel-content">{children}</div>
    </section>
  </div>,document.body)
}
