import {useEffect,useState} from 'react'
import {streamerCatalog} from '../liveChannelExclusions.mjs'
const send=m=>window.chrome?.webview?.postMessage(m)
export default function LiveChannelExclusions({streams,accounts=[],profiles={}}){
 const[selected,setSelected]=useState(()=>accounts[0]?.id||1),[snapshot,setSnapshot]=useState(null),[ready,setReady]=useState(false),[pending,setPending]=useState(false),[search,setSearch]=useState('')
 useEffect(()=>{const bridge=window.chrome?.webview;const receive=({data:m})=>{if(m?.type!=='gpokefarm:live-channel-exclusions')return;setSnapshot(m);setReady(true);setPending(false)};bridge?.addEventListener('message',receive);send({type:'gpokefarm:live-channel-exclusions-get'});return()=>bridge?.removeEventListener('message',receive)},[])
 const excluded=snapshot?.excludedByAccount?.[selected]||snapshot?.excluded||[],error=snapshot?.errorsByAccount?.[selected]||snapshot?.error||''
 const rows=streamerCatalog(streams,excluded),query=search.trim().toLowerCase()
 const change=(row,channel)=>{setPending(true);send({type:'gpokefarm:live-channel-exclusions-set',accountId:selected,channels:row.keys.filter(key=>key.startsWith(channel.platform+':')),excluded:channel.enabled})}
 return <div className="ld-exclusions"><label className="ld-account-choice">Conta <select aria-label="Conta dos streamers" disabled={pending} value={selected} onChange={e=>setSelected(Number(e.target.value))}>{accounts.map((account,index)=><option key={account.id} value={account.id}>C{index+1} - {profiles[account.id]?.trainer||`Conta ${index+1}`}</option>)}</select></label><p>Clique no canal para ligar ou desligar. Cinza = desativado nesta conta.</p><input className="ld-channel-search" value={search} onChange={e=>setSearch(e.target.value)} placeholder="Buscar streamer..." aria-label="Buscar streamer"/>{error&&<p className="ld-log-error" role="alert">{error}</p>}
 <div className="ld-streamer-count">{rows.length} streamers</div>
 {rows.filter(row=>(row.name+' '+row.keys.join(' ')).toLowerCase().includes(query)).map(row=><div className="ld-channel-row ld-streamer-row" key={row.id}><b>{row.name}</b><div className="ld-streamer-platforms">{row.channels.map(c=><button key={c.platform} className={`ld-platform-toggle ${c.platform.toLowerCase()}`} role="switch" aria-checked={c.enabled} aria-label={`${c.platform} ${row.name}`} title={`${c.enabled?'Desativar':'Ativar'} ${c.platform} nesta conta`} disabled={!ready||pending} onClick={()=>change(row,c)}><small>{c.platform}</small>{c.name}</button>)}</div></div>)}
 {!ready&&<p>Carregando...</p>}
 </div>
}
