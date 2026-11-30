import { ArrowRight, Pause, Play, ShieldCheck, Sparkles } from 'lucide-react'
import { APP_VERSION } from '../appVersion'
import {useEffect,useRef,useState} from 'react'
import './LauncherPolish.css'

const previews = [
  { id: 'session', title: 'Sessão Completa', text: 'Sua equipe, XP/h, moedas, bônus e progresso em um painel.', status: 'ACOMPANHAMENTO' },
  { id: 'hunt', title: '/hunt integrado', text: 'Compare hunts e acompanhe XP/h e drops por hora.', status: 'ANÁLISE DE HUNTS' },
  { id: 'automarket', title: 'Auto Market', text: 'Reposição de Pokébolas por conta, com estoque e reserva de gold.', status: 'VAMOS APRIMORAR' },
  { id: 'live', title: 'Live Manager', text: 'Gerencie lives, canais permitidos e pontos das suas contas.', status: 'TRANSMISSÕES' },
  { id: 'evo', title: 'EVO', text: 'Consulte evoluções, atributos e requisitos de cada Pokémon.', status: 'EVOLUÇÕES' },
  { id: 'price', title: 'Precificador do Pokémon', text: 'Compare ofertas e vendas para avaliar seus Pokémon.', status: 'AVALIAÇÃO DE MERCADO' }
]

export default function TrainerWelcome({ onStart }) {
  const [slide,setSlide]=useState(0),[paused,setPaused]=useState(false),[hovering,setHovering]=useState(false),[focused,setFocused]=useState(false)
  const [hidden,setHidden]=useState(()=>document.hidden)
  const [reduced,setReduced]=useState(()=>window.matchMedia('(prefers-reduced-motion: reduce)').matches)
  const fill=useRef(null),elapsed=useRef(0)
  useEffect(()=>{
    const visibility=()=>setHidden(document.hidden),media=window.matchMedia('(prefers-reduced-motion: reduce)'),motion=()=>setReduced(media.matches)
    document.addEventListener('visibilitychange',visibility);media.addEventListener('change',motion)
    return()=>{document.removeEventListener('visibilitychange',visibility);media.removeEventListener('change',motion)}
  },[])
  useEffect(()=>{elapsed.current=0;if(fill.current)fill.current.style.transform='scaleX(0)'},[slide])
  useEffect(()=>{
    if(paused||hovering||focused||hidden)return
    let frame,last=performance.now(),lastPaint=0
    const tick=now=>{
      elapsed.current+=now-last;last=now
      if(!reduced||now-lastPaint>=1000||elapsed.current>=5000){
        if(fill.current)fill.current.style.transform=`scaleX(${Math.min(1,elapsed.current/5000)})`
        lastPaint=now
      }
      if(elapsed.current>=5000){setSlide(s=>(s+1)%previews.length);return}
      frame=requestAnimationFrame(tick)
    }
    frame=requestAnimationFrame(tick)
    return()=>cancelAnimationFrame(frame)
  },[slide,paused,hovering,focused,hidden,reduced])
  const choose=index=>{elapsed.current=0;if(fill.current)fill.current.style.transform='scaleX(0)';setSlide(index)}
  const preview=previews[slide]
  return <main className="trainer-launcher launcher-v3" aria-label="POKETRAINER">
    <header className="trainer-launcher-brand"><img className="launcher-pokeball-icon" src="./poketrainer-icon.svg" alt=""/><b>POKE<em>TRAINER</em></b><span>v{APP_VERSION}</span><small>SEU PONTO DE PARTIDA</small></header>
    <section className="launcher-features launcher-carousel" aria-label="Prévias das funções" aria-roledescription="carrossel" onMouseEnter={()=>setHovering(true)} onMouseLeave={()=>setHovering(false)} onFocus={()=>setFocused(true)} onBlur={e=>{if(!e.currentTarget.contains(e.relatedTarget))setFocused(false)}}>
      <article className={`launcher-feature launcher-feature-${preview.id}`}>
        <div className="launcher-preview-stage"><div className="launcher-preview-window"><div className="launcher-preview-chrome"><i/><i/><i/><span>POKETRAINER · {preview.title}</span></div><img key={preview.id} src={`./previews/${preview.id}.webp`} alt={`Print do painel ${preview.title}`} width="1100" height="740"/></div><div className="launcher-pokemon-scene"><span className="launcher-scene-orbit"/><img className="hud-charizard" src="./charizard.svg" alt="Charizard"/><span className="launcher-scene-label"><Sparkles size={11}/> SUA EQUIPE, MAIS LONGE</span></div><span className="launcher-preview-count">0{slide+1} / 0{previews.length}</span></div>
        <div className="launcher-preview-caption"><div><span>{preview.status}</span><h3>{preview.title}</h3></div><p>{preview.text}</p><small>Prévia de demonstração</small></div>
      </article>
      <div className="launcher-carousel-controls"><div className="launcher-progress-bars">{previews.map((p,i)=><button key={p.id} className={slide===i?'selected':''} aria-label={`Mostrar ${p.title}`} aria-pressed={slide===i} onClick={()=>choose(i)}><span className="launcher-progress-track"><span ref={i===slide?fill:null} className="launcher-progress-fill" style={{transform:`scaleX(${i<slide?1:0})`}}/></span></button>)}</div><button className="launcher-carousel-pause" onClick={()=>setPaused(v=>!v)}>{paused?<Play size={12}/>:<Pause size={12}/>}<span>{paused?'Continuar':'Pausar'}</span></button></div>
    </section>
    <div className="launcher-welcome-copy"><div><span><Sparkles size={12}/> BEM-VINDO À SUA PRÓXIMA AVENTURA</span><h2>Bom ter você por aqui, <em>treinador.</em></h2><p>Sua equipe, seus destinos e suas conquistas. Continue de onde parou.</p></div><span className="launcher-profile-note"><ShieldCheck size={14}/> Seus perfis continuam com você</span></div>
    <footer className="trainer-launcher-footer"><span>CENTRAL DE AVENTURAS<small>Pronto para mais uma jornada?</small></span><button autoFocus className="trainer-start" onClick={onStart}>INICIAR AVENTURA <ArrowRight size={20}/></button></footer>
  </main>
}
