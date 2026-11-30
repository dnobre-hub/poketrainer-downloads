import { useEffect, useState } from 'react'
import { Download, RefreshCw } from 'lucide-react'
export default function UpdateStatus(){
  const [status,setStatus]=useState({state:'idle',message:'Consulte novas versões do POKETRAINER.'})
  const bridge=window.chrome?.webview
  useEffect(()=>{if(!bridge)return;const receive=e=>{if(e.data?.type==='gpokefarm:update-status')setStatus(e.data)};bridge.addEventListener('message',receive);return()=>bridge.removeEventListener('message',receive)},[])
  return <section className="sp-update-section" aria-label="Atualizações do aplicativo"><h3>Atualizações do hub</h3>
    <p role="status">{status.message}{status.state==='available'?` Versão ${status.version}.`:''}</p>
    {status.notes&&<small>{status.notes}</small>}
    <div><button type="button" disabled={!bridge||status.state==='checking'} onClick={()=>{setStatus({state:'checking',message:'Consultando atualizações…'});bridge.postMessage({type:'gpokefarm:check-updates'})}}><RefreshCw size={14}/> Verificar atualização</button>
    {status.state==='available'&&<button type="button" onClick={()=>bridge.postMessage({type:'gpokefarm:download-update'})}><Download size={14}/> Baixar versão {status.version}</button>}</div>
    <small>Abriremos o download oficial no navegador. A instalação depende da sua confirmação.</small>
  </section>
}
