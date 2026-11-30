import {useEffect,useRef,useState} from 'react'
import TwitchRedemptionSettings from './TwitchRedemptionSettings'
import './TwitchRedemptionSettings.css'
const send=data=>window.chrome?.webview?.postMessage(data)
export default function LiveOptimizationSettings({accounts,profiles,streams}){
 const[platform,setPlatform]=useState('Twitch'),[account,setAccount]=useState(accounts[0]?.id||1),[options,setOptions]=useState({}),[drafts,setDrafts]=useState({}),[saving,setSaving]=useState(false),[note,setNote]=useState(''),[loaded,setLoaded]=useState(false)
 const pendingAccount=useRef(null)
 useEffect(()=>{const bridge=window.chrome?.webview;const receive=({data:m})=>{if(m?.type==='gpokefarm:live-efficiency-error'){setNote(m.error||'Não foi possível salvar.');setSaving(false);pendingAccount.current=null;return}if(m?.type!=='gpokefarm:live-efficiency')return;setOptions(Object.fromEntries((m.accounts||[]).map(a=>[a.id,a.config])));if(pendingAccount.current!==null){const id=pendingAccount.current;setDrafts(previous=>{const next={...previous};delete next[id];return next});pendingAccount.current=null}setSaving(false);setLoaded(true);setNote('Preferências sincronizadas.')};bridge?.addEventListener('message',receive);send({type:'gpokefarm:live-efficiency-get'});return()=>bridge?.removeEventListener('message',receive)},[])
 const config=drafts[account]||options[account]||{twitch:2,kick:2,lowQuality:true},dirty=!!drafts[account],change=patch=>setDrafts(previous=>({...previous,[account]:{...config,...patch}}))
 return <div className="live-optimization">
  <section className="live-efficiency-card"><header><b>Menos páginas, mais controle</b><span>POKETRAINER V2</span></header><p>As consultas usam a sessão já aberta. O chat extra é uma alternativa somente quando a leitura principal não estiver disponível.</p>
   <div className="tw-auto-fields"><label>Conta<select value={account} onChange={e=>setAccount(Number(e.target.value))}>{accounts.map((a,i)=><option key={a.id} value={a.id}>C{i+1} · {profiles[a.id]?.trainer||a.name||'Conta'}</option>)}</select></label><label>Vídeo<span className="live-low-quality"><input type="checkbox" checked={config.lowQuality} disabled={!loaded} onChange={e=>change({lowQuality:e.target.checked})}/> Preferir qualidade baixa</span></label>
    {[['twitch','Twitch'],['kick','Kick']].map(([key,name])=><label key={key}>Lives automáticas · {name}<select disabled={!loaded} value={config[key]} onChange={e=>change({[key]:Number(e.target.value)})}>{[1,2,3,4].map(n=><option key={n} value={n}>{n} {n===1?'live':'lives'}</option>)}</select></label>)}
   </div><p>Comece com duas lives por plataforma. Abrir mais páginas aumenta o consumo e não garante mais pontos. Canais abertos manualmente continuam sob seu controle. A preferência de vídeo vale para próximas aberturas.</p>
   <button disabled={!loaded||!dirty||saving} onClick={()=>{pendingAccount.current=account;setSaving(true);setNote('Salvando…');send({type:'gpokefarm:live-efficiency-set',accountId:account,config})}}>Salvar desempenho desta conta</button><small role="status">{note}</small>
  </section>
  <nav className="live-automation-platforms" aria-label="Plataforma para resgates">{['Twitch','Kick'].map(p=><button key={p} aria-pressed={platform===p} onClick={()=>setPlatform(p)}>{p}</button>)}</nav>
  <TwitchRedemptionSettings key={platform} platform={platform} activeAccount={account} accounts={accounts} profiles={profiles} streams={streams}/>
 </div>
}
