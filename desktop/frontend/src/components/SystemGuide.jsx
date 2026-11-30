import {useCallback,useEffect,useLayoutEffect,useRef,useState} from 'react'
import {CircleHelp,ChevronLeft,ChevronRight,X} from 'lucide-react'
import {placeHuntTour} from '../hunt/tourPosition.mjs'
import {systemGuides} from '../guides/systemGuides.mjs'
import './SystemGuide.css'

const seen=new Set()
const storageKey=id=>`poketrainer:guide:v2:${id}`
function wasShown(id){try{return seen.has(id)||localStorage.getItem(storageKey(id))==='shown'}catch{return seen.has(id)}}
function remember(id){seen.add(id);try{localStorage.setItem(storageKey(id),'shown')}catch{}}

function GuideTour({id,rootSelector,steps,restartKey,onFinish}){
  const[step,setStep]=useState(()=>restartKey||!wasShown(id)?0:-1),[position,setPosition]=useState(null)
  const card=useRef(null),finished=useRef(onFinish)
  finished.current=onFinish
  const finish=useCallback(()=>{remember(id);setStep(-1);finished.current?.()},[id])
  useEffect(()=>{
    if(step<0)return
    const escape=e=>{if(e.key==='Escape'){e.preventDefault();e.stopImmediatePropagation();finish()}}
    document.addEventListener('keydown',escape,true)
    return()=>document.removeEventListener('keydown',escape,true)
  },[step,finish])
  useLayoutEffect(()=>{
    if(step<0||!card.current)return
    const root=card.current.closest(rootSelector)||document.querySelector(rootSelector)
    if(!root)return
    let target=null,frame=0
    const find=()=>root.querySelector(steps[step].target)||root.querySelector(steps[step].fallback||'header')||root
    const reveal=node=>{
      // Only scroll this system's panel; never scroll the game behind it.
      for(let p=node?.parentElement;p&&root.contains(p);p=p.parentElement){
        if(!/(auto|scroll)/.test(getComputedStyle(p).overflowY)||p.scrollHeight<=p.clientHeight)continue
        const r=node.getBoundingClientRect(),b=p.getBoundingClientRect()
        if(r.top<b.top+8)p.scrollTop+=r.top-b.top-8
        else if(r.bottom>b.bottom-8)p.scrollTop+=r.height>b.height-16?r.top-b.top-8:r.bottom-b.bottom+8
      }
    }
    const update=()=>{
      if(!card.current||!root.isConnected)return
      const node=find()
      if(node!==target){target?.classList.remove('system-guide-highlight');target=node;target.classList.add('system-guide-highlight')}
      const b=root.getBoundingClientRect(),r=target.getBoundingClientRect(),c=card.current.getBoundingClientRect()
      const bounds={left:Math.max(0,b.left),right:Math.min(innerWidth,b.right),top:Math.max(0,b.top),bottom:Math.min(innerHeight,b.bottom)}
      if(bounds.right-bounds.left<100||bounds.bottom-bounds.top<90)return
      const clipped={left:Math.max(bounds.left,r.left),right:Math.min(bounds.right,r.right),top:Math.max(bounds.top,r.top),bottom:Math.min(bounds.bottom,r.bottom)}
      const p=placeHuntTour(clipped,bounds,{width:Math.min(325,bounds.right-bounds.left-24),height:c.height},steps[step].side||'right')
      setPosition(old=>old&&JSON.stringify(old)===JSON.stringify(p)?old:p)
      remember(id)
    }
    const schedule=()=>{cancelAnimationFrame(frame);frame=requestAnimationFrame(update)}
    reveal(find());update()
    const resize=new ResizeObserver(schedule);resize.observe(root);resize.observe(card.current)
    const mutations=new MutationObserver(schedule);mutations.observe(root,{childList:true,subtree:true,characterData:true})
    root.addEventListener('scroll',schedule,true);window.addEventListener('resize',schedule)
    return()=>{cancelAnimationFrame(frame);resize.disconnect();mutations.disconnect();root.removeEventListener('scroll',schedule,true);window.removeEventListener('resize',schedule);target?.classList.remove('system-guide-highlight')}
  },[step,id,rootSelector,steps])
  if(step<0)return null
  return <aside ref={card} className="system-guide" data-guide={id} data-step={step} data-placement={position?.side} style={{left:position?.left,top:position?.top,width:position?.width,maxHeight:position?.maxHeight,opacity:position?1:0}} role="region" aria-label={`Dicas de ${systemGuides[id]?.name||id}`} aria-live="polite">
    <div className="system-guide-label"><span>GUIA RÁPIDO · {step+1}/{steps.length}</span><button type="button" aria-label="Fechar dicas" onClick={finish}><X size={14}/></button></div>
    <h3>{steps[step].title}</h3><p>{steps[step].text}</p>
    <footer><button type="button" onClick={finish}>Pular dicas</button><span>{step>0&&<button type="button" aria-label="Dica anterior" onClick={()=>setStep(s=>s-1)}><ChevronLeft size={14}/></button>}<button type="button" className="system-guide-next" onClick={()=>step===steps.length-1?finish():setStep(s=>s+1)}>{step===steps.length-1?'Entendi':'Próximo'}<ChevronRight size={13}/></button></span></footer>
  </aside>
}

export default function SystemGuide({id,root,steps:customSteps}){
  const[run,setRun]=useState(0),help=useRef(null)
  const config=systemGuides[id],steps=customSteps||config?.steps
  if(!steps?.length)return null
  return <span className="system-guide-control"><button ref={help} type="button" className="system-guide-help" aria-label={`Como usar? ${config?.name||id}`} onClick={()=>setRun(n=>n+1)}><CircleHelp size={13}/><span>Como usar?</span></button><GuideTour key={`${id}:${run}`} id={id} rootSelector={root||config.root} steps={steps} restartKey={run} onFinish={()=>{if(run>0)help.current?.focus()}}/></span>
}
