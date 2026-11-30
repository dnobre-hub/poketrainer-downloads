import {publishPanelOverlay} from '../panelOverlayBridge.mjs'
import SystemGuide from './SystemGuide'
import { useLayoutEffect, useRef } from 'react'
import { createPortal } from 'react-dom'
import { X } from 'lucide-react'
import './GridLayoutPicker.css'

export default function GridLayoutPicker({ onChoose, onClose }) {
  const ref = useRef(null)
  useLayoutEffect(() => {
    const report = () => {
      const r = ref.current.getBoundingClientRect()
      publishPanelOverlay(ref,{type:'gpokefarm:grid-overlay',visible:true,
        x:Math.floor(r.x),y:Math.floor(r.y),width:Math.ceil(r.width),height:Math.ceil(r.height),
        viewportWidth:innerWidth,viewportHeight:innerHeight})
    }
    const key = e => {if(e.key === 'Escape')onClose()}
    report();window.addEventListener('resize',report);document.addEventListener('keydown',key)
    return () => {window.removeEventListener('resize',report);document.removeEventListener('keydown',key)
      publishPanelOverlay(ref,{type:'gpokefarm:grid-overlay',visible:false})}
  },[onClose])
  return createPortal(<section className="grid-layout-picker" ref={ref} role="dialog" aria-label="Escolher modo grade">
    <header><div><b>Modo grade</b><small>Escolha como organizar suas contas</small></div><SystemGuide id="grid"/><button onClick={onClose} aria-label="Fechar seletor de grade"><X size={16}/></button></header>
    {[
      ['normal','Grade normal · 2 × 2','Quatro telas do mesmo tamanho'],
      ['columns','Lado a lado · 4 × 1','Quatro telas verticais, como celulares'],
      ['focus','Principal + 3','Conta selecionada maior, outras à direita']
    ].map(([id,title,description])=><button className="grid-layout-option" key={id} onClick={()=>onChoose(id)}>
      <span className={`grid-layout-preview preview-${id}`} aria-hidden="true">{[1,2,3,4].map(n=><i key={n}/>)}</span>
      <span><b>{title}</b><small>{description}</small></span>
    </button>)}
  </section>,document.body)
}
