import { useEffect, useState } from 'react'
import { KeyRound, LogOut, Plus } from 'lucide-react'
import useExclusivePanel from '../useExclusivePanel'
import HubPanel from './HubPanel'

const ACCOUNT_ROLES=['Principal','Secundária','Terceira','Quarta']
export default function AccountManager({ accounts,profiles,onRole,onLogout,onAdd,showTrigger=true }) {
  const[open,setOpen]=useState(false),[error,setError]=useState('')
  useExclusivePanel(open,()=>setOpen(false))
  useEffect(()=>{const show=()=>{setError('');setOpen(true)};window.addEventListener('poketrainer:accounts-open',show);return()=>window.removeEventListener('poketrainer:accounts-open',show)},[])
  useEffect(()=>{
    const bridge=window.chrome?.webview
    const receive=e=>{if(e.data?.type==='gpokefarm:account-logout-result'&&!e.data.opened){setError(e.data.error||'Não foi possível abrir a saída do jogo.');setOpen(true)}}
    bridge?.addEventListener('message',receive);return()=>bridge?.removeEventListener('message',receive)
  },[])
  return <>{showTrigger&&<button type="button" className="gpm-top-tool account-manager-trigger" title="Gerenciar contas" aria-label="Gerenciar contas" aria-expanded={open} onClick={()=>{setError('');setOpen(v=>!v)}}><KeyRound size={16}/><span>Contas</span></button>}
    {open&&<HubPanel title="Gerenciar contas" overlay="gpokefarm:accounts-overlay" className="account-manager-panel" onClose={()=>setOpen(false)}>
      <p className="hub-panel-help">Escolha a ordem das contas. A principal será selecionada na próxima abertura. Alterações são salvas automaticamente.</p>
      {error&&<p className="hub-panel-error" role="alert">{error}</p>}
      <div className="managed-accounts">{accounts.map((account,index)=>{const p=profiles[account.id];return <article key={account.id} data-account-id={account.id}>
        <span className="managed-account-id">C{index+1}</span><div className="managed-account-copy"><b>{p?.trainer||`Conta ${index+1}`}</b><small>{p?.trainerLevel!=null?`Lv ${p.trainerLevel}`:p?.gameLoggedIn===false?'Não conectado':'Aguardando leitura'}</small></div>
        <select aria-label={`Prioridade da conta ${index+1}: ${p?.trainer||account.name}`} value={index} onChange={e=>onRole(account.id,Number(e.target.value))}>{accounts.map((_,i)=><option key={i} value={i}>{ACCOUNT_ROLES[i]}</option>)}</select>
        <button type="button" className="managed-logout" title={`Sair do jogo na conta ${index+1}: ${p?.trainer||account.name}`} disabled={!window.chrome?.webview||p?.gameLoggedIn===false} onClick={()=>{setOpen(false);onLogout(account.id)}}><LogOut size={15}/><span>Sair</span></button>
      </article>})}</div>
      <p className="hub-panel-help">“Sair” abre a confirmação oficial do PokeIdle nesta conta. Não apaga o perfil, não afeta as outras contas e não desconecta Twitch/Kick. O × da lateral apenas fecha a conta no hub.</p>
      {accounts.length<4&&<button type="button" className="hub-blue-button" onClick={onAdd}><Plus size={15}/> Adicionar conta</button>}
    </HubPanel>}
  </>
}
