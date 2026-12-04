import {useLayoutEffect,useRef} from 'react'
import {publishPanelOverlay} from './panelOverlayBridge.mjs'

export default function useAnchoredPanel(open,ref,{overlay,width=650,height=null,anchor=true,fallbackRef=null}={}){
  const owner=useRef(Symbol('anchored-panel'))
  useLayoutEffect(()=>{
    if(!open||!ref.current)return
    let previous=''
    const position=()=>{
      const el=ref.current;if(!el)return
      if(anchor){
        const button=fallbackRef?.current||document.querySelector('.hub-function-items button[aria-expanded="true"]')||document.querySelector('.functions-trigger')
        const b=button?.getBoundingClientRect(),rail=document.querySelector('.account-rail')?.getBoundingClientRect()
        const left=Math.max(12,rail?rail.right+8:b?.left||12)
        const w=Math.max(260,Math.min(width,innerWidth-left-12))
        // Every tool starts below the same toolbar, independent of its sidebar row.
        const toolbar=document.querySelector('.main-nav')?.getBoundingClientRect()
        const top=Math.max(12,Math.min(toolbar?.bottom!=null?toolbar.bottom+8:rail?rail.top+8:(b?.bottom||52)+8,innerHeight-252))
        el.style.position='fixed';el.style.left=`${Math.min(left,innerWidth-w-12)}px`;el.style.top=`${top}px`
        el.style.right='auto';el.style.bottom='auto';el.style.width=`${w}px`;el.style.maxHeight=`${innerHeight-top-12}px`
        if(height!==null)el.style.height=`${Math.min(height,innerHeight-top-12)}px`
      }
      const r=el.getBoundingClientRect()
      const message={type:overlay,visible:true,x:Math.floor(r.x),y:Math.floor(r.y),width:Math.ceil(r.width),height:Math.ceil(r.height),cornerRadius:parseFloat(getComputedStyle(el).borderTopLeftRadius)||0,viewportWidth:innerWidth,viewportHeight:innerHeight}
      const json=JSON.stringify(message);if(json!==previous){previous=json;publishPanelOverlay(owner.current,message)}
    }
    position();const observer=new ResizeObserver(position);observer.observe(ref.current);window.addEventListener('resize',position)
    return()=>{observer.disconnect();window.removeEventListener('resize',position);publishPanelOverlay(owner.current,{type:overlay,visible:false})}
  },[open,ref,overlay,width,height,anchor,fallbackRef])
}
