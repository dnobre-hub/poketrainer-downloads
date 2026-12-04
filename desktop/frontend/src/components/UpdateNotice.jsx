import { useEffect, useState } from 'react'
import { Download } from 'lucide-react'
import './UpdateNotice.css'

export default function UpdateNotice(){
  const [update,setUpdate]=useState(null)
  useEffect(()=>{
    const bridge=window.chrome?.webview
    if(!bridge)return
    let lastCheck=0
    const check=()=>{if(Date.now()-lastCheck<5*60*1000)return;lastCheck=Date.now();bridge.postMessage({type:'gpokefarm:check-updates'})}
    const receive=e=>{const data=e.data;if(data?.type!=='gpokefarm:update-status')return
      if(data.state==='available'&&typeof data.version==='string')setUpdate(data)
      else if(['current','unconfigured','unpublished','error','store'].includes(data.state))setUpdate(null)
    }
    bridge.addEventListener('message',receive)
    const initial=setTimeout(check,7000),periodic=setInterval(check,30*60*1000)
    window.addEventListener('focus',check)
    return()=>{clearTimeout(initial);clearInterval(periodic);window.removeEventListener('focus',check);bridge.removeEventListener('message',receive)}
  },[])
  if(!update)return null
  return <aside className="hub-update-notice" aria-label="Atualização disponível" role="status">
    <span><Download size={14}/><b>Atualização disponível</b><small>POKETRAINER {update.version}</small></span>
    <button type="button" onClick={()=>window.chrome?.webview?.postMessage({type:'gpokefarm:download-update'})}>Baixar atualização</button>
  </aside>
}
