import {useEffect,useLayoutEffect,useRef,useState} from 'react'
import {placeHuntTour} from '../hunt/tourPosition.mjs'
const KEY='superpokeidle:hunt-tour:v2'
const steps=[
  {target:'.hunt-selected-card',fallback:'.hunt-team',title:'1. Conheça seu Pokémon',text:'Escolha a conta e o Pokémon à esquerda. A imagem, o nível e os atributos vêm da leitura do jogo.'},
  {target:'.hunt-map-tabs',side:'bottom',title:'2. Escolha seu destino',text:'Os mapas aparecem por nome e nível. Use Todos para comparar os destinos disponíveis.'},
  {target:'.hunt-collection-compare',title:'3. Encontre quem rende mais',text:'Encontrar melhor XP compara sua coleção nas hunts liberadas. O resultado é uma projeção; usar a comparação não troca o Pokémon no jogo.'},
  {target:'.hunt-table-wrap',side:'top',title:'4. Compare antes de viajar',text:'XP/h estimado é diferente da medição real. Confira o risco, os bônus e a atualização dos dados antes de usar Ir caçar.'}
]
export default function HuntTour({restartKey=0}){
  const [step,setStep]=useState(()=>{if(restartKey>0)return 0;try{return localStorage.getItem(KEY)==='done'?-1:0}catch{return 0}})
  const card=useRef(null),[position,setPosition]=useState(null)
  useEffect(()=>{try{localStorage.setItem(KEY,'done')}catch{}},[])
  useLayoutEffect(()=>{
    if(step<0||!card.current)return
    const root=card.current.closest('.hunt-v2')
    if(!root)return
    let target=null,frame=0
    const find=()=>root.querySelector(steps[step].target)||root.querySelector(steps[step].fallback||'.hunt-results')
    const reveal=node=>{
      for(let parent=node?.parentElement;parent&&parent!==root;parent=parent.parentElement){
        if(!/(auto|scroll)/.test(getComputedStyle(parent).overflowY)||parent.scrollHeight<=parent.clientHeight)continue
        const r=node.getBoundingClientRect(),p=parent.getBoundingClientRect()
        if(r.top<p.top+8)parent.scrollTop+=r.top-p.top-8
        else if(r.bottom>p.bottom-8)parent.scrollTop+=r.height>p.height-16?r.top-p.top-8:r.bottom-p.bottom+8
      }
    }
    const update=()=>{
      const next=find();if(!next||!card.current)return
      if(target!==next){target?.classList.remove('hunt-tour-highlight');target=next;target.classList.add('hunt-tour-highlight')}
      const bounds=root.getBoundingClientRect(),r=target.getBoundingClientRect(),c=card.current.getBoundingClientRect()
      if(bounds.width<40||bounds.height<80)return
      const clipped={left:Math.max(bounds.left,r.left),right:Math.min(bounds.right,r.right),top:Math.max(bounds.top,r.top),bottom:Math.min(bounds.bottom,r.bottom)}
      const p=placeHuntTour(clipped,bounds,{width:Math.min(330,bounds.width-24),height:c.height},steps[step].side||'right')
      setPosition(old=>old&&old.left===p.left&&old.top===p.top&&old.side===p.side&&old.width===p.width&&old.maxHeight===p.maxHeight?old:p)
    }
    const schedule=()=>{cancelAnimationFrame(frame);frame=requestAnimationFrame(update)}
    reveal(find());update()
    const observer=new ResizeObserver(schedule);observer.observe(root);observer.observe(card.current)
    const mutations=new MutationObserver(schedule);mutations.observe(root,{childList:true,subtree:true,characterData:true})
    root.addEventListener('scroll',schedule,true);window.addEventListener('resize',schedule)
    return()=>{cancelAnimationFrame(frame);observer.disconnect();mutations.disconnect();root.removeEventListener('scroll',schedule,true);window.removeEventListener('resize',schedule);target?.classList.remove('hunt-tour-highlight')}
  },[step])
  const finish=()=>{try{localStorage.setItem(KEY,'done')}catch{};setStep(-1)}
  if(step<0)return null
  return <aside ref={card} className="hunt-tour" data-step={step} data-placement={position?.side} style={{position:'fixed',left:position?.left,top:position?.top,width:position?.width,maxHeight:position?.maxHeight,opacity:position?1:0}} role="region" aria-label="Tutorial do hunt" aria-live="polite"><span>GUIA RÁPIDO · {step+1}/{steps.length}</span><h3>{steps[step].title}</h3><p>{steps[step].text}</p><footer><button onClick={finish}>Pular tutorial</button><button className="hunt-tour-next" onClick={()=>step===steps.length-1?finish():setStep(s=>s+1)}>{step===steps.length-1?'Entendi':'Próximo →'}</button></footer></aside>
}
