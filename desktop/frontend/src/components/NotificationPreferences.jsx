import {NOTICE_OPTIONS} from '../desktopSettings.mjs'

export default function NotificationPreferences({values,onChange,disabled}) {
  const toggle=(channel,key)=>onChange(channel,{...values[channel],[key]:!values[channel][key]})
  const all=enabled=>{
    onChange('desktopNotifications',Object.fromEntries(NOTICE_OPTIONS.map(([key])=>[key,enabled])))
    onChange('mobileNotifications',Object.fromEntries(NOTICE_OPTIONS.map(([key])=>[key,enabled])))
  }
  return <section className="pt-notification-settings">
    <div className="pt-notification-heading"><div><h3>Avisar quando</h3><p>Escolha em quais dispositivos receber cada aviso.</p></div><div className="sp-notice-actions"><button disabled={disabled} type="button" onClick={()=>all(true)}>Ativar todos</button><button disabled={disabled} type="button" onClick={()=>all(false)}>Silenciar</button></div></div>
    <div className="pt-notification-table" role="table" aria-label="Avisos por dispositivo">
      <div className="pt-notification-table-header" role="row"><span role="columnheader">PokéIdle</span><span role="columnheader">Computador</span><span role="columnheader">Celular</span></div>
      <div className="pt-notification-rows" role="rowgroup">{NOTICE_OPTIONS.map(([key,title,description])=><div className="pt-notification-row" role="row" key={key}>
        <div className="pt-notification-copy" role="cell"><strong>{title}</strong><p>{description}</p>{key==='market-sale'&&<div className="pt-sale-currencies"><span>Avisar de</span><div role="group" aria-label="Moeda das vendas">{[['all','As duas'],['gems','Só gemas'],['gold','Só gold']].map(([value,label])=><button type="button" key={value} disabled={disabled} aria-pressed={values.saleCurrency===value} onClick={()=>onChange('saleCurrency',value)}>{label}</button>)}</div></div>}</div>
        {[['desktopNotifications','Computador'],['mobileNotifications','Celular']].map(([channel,label])=><div role="cell" key={channel} className="pt-notification-switch-cell"><input type="checkbox" role="switch" aria-label={`${title}: ${label}`} disabled={disabled} checked={values[channel][key]} onChange={()=>toggle(channel,key)}/></div>)}
      </div>)}</div>
    </div>
    <p className="sp-settings-help">No celular, o pareamento e a permissão de notificações do aparelho também precisam estar ativos. Os filtros não apagam o histórico das contas.</p>
  </section>
}
