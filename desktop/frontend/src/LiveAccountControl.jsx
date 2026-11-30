import { useState } from 'react'
import { Monitor, ChevronDown, ChevronUp, ShieldCheck } from 'lucide-react'
import './LiveAccountControl.css'

/**
 * Controle do Live Manager exibido apenas na conta principal.
 * O checkbox NUNCA abre WebView no React: o C# valida e aplica a permissao
 * ANTES de criar/atualizar StreamBrowserTabsForm.
 */
export default function LiveAccountControl({ accounts, profiles, enabledAccounts, ready, onChange }) {
  const [expanded, setExpanded] = useState(true)
  const ids = [1, 2, 3, 4]
  const enabled = new Set(enabledAccounts)
  const present = new Map(accounts.map(account => [Number(account.id), account]))
  const count = ids.filter(id => enabled.has(id)).length

  return <aside className={`gp-live-access ${expanded ? 'is-open' : 'is-closed'}`}
    aria-label="Controle de contas do Live Manager">
    <button type="button" className="gp-live-access-title" onClick={() => setExpanded(value => !value)}
      aria-expanded={expanded} title="Expandir ou recolher controle de contas">
      <span className="gp-live-access-icon"><Monitor size={15}/></span>
      <span className="gp-live-access-heading"><strong>Contas com lives</strong><small>{count}/4 autorizadas</small></span>
      {expanded ? <ChevronDown size={17}/> : <ChevronUp size={17}/>}
    </button>
    {expanded && <div className="gp-live-access-content">
      <p className="gp-live-access-help">Escolha quais contas podem abrir Twitch/Kick. Desmarcar fecha somente a janela de lives daquela conta — o PokéIdle continua aberto.</p>
      <div className="gp-live-access-list">
        {ids.map(id => {
          const account = present.get(id)
          const profile = profiles?.[id]
          const name = profile?.trainer || account?.name || `Conta ${id}`
          return <label className="gp-live-access-row" key={id}>
            <input type="checkbox" checked={enabled.has(id)} disabled={!ready}
              onChange={event => {
                const next = new Set(enabled)
                if (event.target.checked) next.add(id)
                else next.delete(id)
                onChange([...next].sort((a,b) => a-b))
              }}/>
            <span className="gp-live-access-name"><b>Conta {id}</b><small>{account ? name : 'Ainda não adicionada'}</small></span>
            <span className={`gp-live-access-state ${enabled.has(id) ? 'allowed' : 'blocked'}`}>
              {enabled.has(id) ? 'Ativa' : 'Pausada'}
            </span>
          </label>
        })}
      </div>
      <div className="gp-live-access-foot"><ShieldCheck size={14}/><span>{ready
        ? 'Preferências salvas no PC. Só contas marcadas criam WebViews de lives.'
        : 'Sincronizando preferências com o aplicativo...'}</span></div>
    </div>}
  </aside>
}
