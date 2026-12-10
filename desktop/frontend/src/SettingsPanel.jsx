import SystemGuide from './components/SystemGuide'
import {publishPanelOverlay} from './panelOverlayBridge.mjs'
import {APP_VERSION} from './appVersion'
import {useEffect,useRef,useState} from 'react'
import {createPortal} from 'react-dom'
import {Settings,X,Monitor,Moon,RefreshCw,RotateCcw,Save,SlidersHorizontal,Power,Bell,Puzzle,Download,ExternalLink,Trash2,Smartphone} from 'lucide-react'
import './SettingsPanel.css'
import './settingsExtensions.css'
import UpdateStatus from './components/UpdateStatus'
import NotificationPreferences from './components/NotificationPreferences'
import {UI_DEFAULTS} from './uiSettings.mjs'
import {DESKTOP_DEFAULTS,EXTENSIONS,normalizeDesktopSettings} from './desktopSettings.mjs'

function Option({title,description,checked,onChange,disabled,icon:Icon=Settings}) {
 return <label className="sp-settings-option"><span className="sp-settings-option-icon"><Icon size={18}/></span><span className="sp-settings-option-copy"><strong>{title}</strong><small>{description}</small></span><input type="checkbox" checked={checked} disabled={disabled} onChange={e=>onChange(e.target.checked)}/></label>
}
const tabs=[['general','Geral',Settings],['performance','Desempenho',SlidersHorizontal],['startup','Inicialização',Power],['notifications','Notificações',Bell]]
export default function SettingsPanel({values,onClose,onSave,onRefresh,canRefresh,extensionsOnly=false,accountId=1}) {
 const [draft,setDraft]=useState(()=>({...values}))
 const [desktop,setDesktop]=useState(()=>normalizeDesktopSettings())
 const [tab,setTab]=useState(extensionsOnly?'extensions':'general'),[ready,setReady]=useState(false),[saving,setSaving]=useState(false)
 const [status,setStatus]=useState(''),[schedule,setSchedule]=useState(null),[extensions,setExtensions]=useState(EXTENSIONS)
 const [extensionBusy,setExtensionBusy]=useState(false),[extensionDetail,setExtensionDetail]=useState('')
 const [configAccounts,setConfigAccounts]=useState({[EXTENSIONS[0].id]:accountId})
 const [refreshSent,setRefreshSent]=useState(false)
 const [startup,setStartup]=useState(null)
 const dialogRef=useRef(null),loaded=useRef(false),pending=useRef(null),savedCallback=useRef(onSave)
 useEffect(()=>{savedCallback.current=onSave},[onSave])
 const bridge=window.chrome?.webview
 const send=message=>bridge?.postMessage(message)
 useEffect(()=>{
   if(!bridge)return
   const receive=event=>{
     const data=event.data
     if(data?.type==='gpokefarm:desktop-settings') {
       setReady(true)
       if(!loaded.current){setDesktop(normalizeDesktopSettings(data.values));loaded.current=true}
       setSchedule({at:data.nextReloadAt,status:data.reloadStatus})
       setStartup({registration:data.startupRegistration,progress:data.startupProgress})
       if(data.requestId&&data.requestId===pending.current?.id){
         clearTimeout(pending.current.timer);setSaving(false)
         const done=pending.current;pending.current=null
         if(data.error)setStatus(data.error)
         else { window.dispatchEvent(new CustomEvent('poketrainer:notification-settings',{detail:data.values.desktopNotifications}));savedCallback.current(done.ui) }
       }
     }
     if(data?.type==='gpokefarm:extensions-state') {
       if(Array.isArray(data.extensions))setExtensions(EXTENSIONS.map(base=>({...base,...data.extensions.find(e=>e.id===base.id)})))
       setExtensionBusy(!!data.busy);setExtensionDetail(data.detail||'')
     }
   }
   bridge.addEventListener('message',receive)
   bridge.postMessage({type:'gpokefarm:desktop-settings-get'})
   const retry=setTimeout(()=>{if(!loaded.current)bridge.postMessage({type:'gpokefarm:desktop-settings-get'})},2500)
   return()=>{bridge.removeEventListener('message',receive);clearTimeout(retry);if(pending.current)clearTimeout(pending.current.timer)}
 },[bridge])
  // O jogo roda em outro WebView2 nativo, acima da interface React.
  // Informa ao C# a posição real do modal para recortar só essa área do jogo.
  // Assim o painel é clicável, sem pausar, reiniciar nem ocultar o navegador Pokémon.
  useEffect(() => {
    const bridge = window.chrome?.webview
    if (!bridge) return
    let requestId = 0
    let lastPayload = ''
    const announce = () => {
      const rect = dialogRef.current?.getBoundingClientRect()
      if (!rect || rect.width < 10 || rect.height < 10) return
      const data = {
        type: 'gpokefarm:settings-overlay', visible: true,
        x: Math.floor(rect.left), y: Math.floor(rect.top),
        width: Math.ceil(rect.width), height: Math.ceil(rect.height),
        viewportWidth: window.innerWidth, viewportHeight: window.innerHeight
      }
      const serialized = JSON.stringify(data)
      if (lastPayload === serialized) return
      lastPayload = serialized
      publishPanelOverlay(dialogRef,data)
    }
    requestId = window.requestAnimationFrame(announce)
    window.addEventListener('resize', announce)
    const observer = typeof ResizeObserver !== 'undefined' ? new ResizeObserver(announce) : null
    if (dialogRef.current) observer?.observe(dialogRef.current)
    return () => {
      window.cancelAnimationFrame(requestId)
      window.removeEventListener('resize', announce)
      observer?.disconnect()
      publishPanelOverlay(dialogRef,{ type: 'gpokefarm:settings-overlay', visible: false })
    }
  }, [])

  useEffect(() => {
    const handleKey = event => {
      if (event.key === 'Escape') onClose()
    }
    document.addEventListener('keydown', handleKey)
    return () => document.removeEventListener('keydown', handleKey)
  }, [onClose])


 const change=(key,value)=>setDraft(prev=>({...prev,[key]:value}))
 const changeDesktop=(key,value)=>{setDesktop(prev=>({...prev,[key]:value}));setStatus('')}
 const save=()=>{
   if(!bridge){onSave(draft);return}
   if(!ready||saving)return
   setSaving(true);setStatus('Salvando…')
   const id='settings:'+Date.now()+':'+Math.random().toString(36).slice(2)
   pending.current={id,ui:draft,timer:setTimeout(()=>{pending.current=null;setSaving(false);setStatus('Sem confirmação do PC. Abra novamente as configurações para conferir.')},15000)}
   send({type:'gpokefarm:desktop-settings-set',requestId:id,values:desktop})
 }
 const extensionAction=(id,action,extra={})=>send({type:'gpokefarm:extension-command',id,action,...extra})
 return createPortal(<div className="sp-settings-backdrop" onMouseDown={e=>{if(e.target===e.currentTarget&&!saving)onClose()}}>
 <section ref={dialogRef} className={`sp-settings-dialog ${extensionsOnly?'sp-extensions-dialog':''}`} role="dialog" aria-modal="true" aria-labelledby="sp-settings-title" data-theme={draft.darkMode?'dark':'light'}>
  <header className="sp-settings-header"><div className="sp-settings-heading"><span className="sp-settings-icon">{extensionsOnly?<Puzzle size={22}/>:<Settings size={22}/>}</span><div><div className="sp-settings-eyebrow">POKETRAINER · v{APP_VERSION}</div><h2 id="sp-settings-title">{extensionsOnly?'Extensões':'Configurações'}</h2></div></div><div className="sp-settings-header-actions"><SystemGuide id={extensionsOnly?'extensions':'settings'}/><button autoFocus disabled={saving} type="button" className="sp-settings-close" aria-label={extensionsOnly?'Fechar extensões':'Fechar configurações'} onClick={onClose}><X size={19}/></button></div></header>
  {!extensionsOnly&&<nav className="sp-settings-tabs" aria-label="Categorias de configuração">{tabs.map(([key,label,Icon])=><button key={key} type="button" aria-current={tab===key?'page':undefined} onClick={()=>setTab(key)}><Icon size={16}/>{label}</button>)}</nav>}
  <div className="sp-settings-content">
   {!ready&&<p className="sp-settings-help" role="status">{bridge?'Conectando às configurações do PC…':'Abra no POKETRAINER para configurar o funcionamento e as extensões.'}</p>}
   {tab==='general'&&<><p className="sp-settings-intro">Seu painel, do seu jeito. As mudanças entram em vigor ao salvar.</p><h3>Aparência</h3>
     <Option icon={Moon} title="Tema escuro" description="Alternar a aparência do painel." checked={draft.darkMode} onChange={v=>change('darkMode',v)}/>
     <Option icon={Monitor} title="Mostrar CPU, GPU e RAM" description="Indicadores de uso no topo da janela." checked={draft.showMetrics} onChange={v=>change('showMetrics',v)}/>
     <h3>Botões superiores</h3><div className="sp-toolbar-choice"><button type="button" aria-pressed={draft.toolbarLabels} onClick={()=>change('toolbarLabels',true)}>Ícone e texto</button><button type="button" aria-pressed={!draft.toolbarLabels} onClick={()=>change('toolbarLabels',false)}>Somente Ícones</button></div>
     <UpdateStatus/><h3>Contas</h3><div className="sp-settings-refresh-row"><div><strong>Gerenciar contas</strong><small>Organize os quatro perfis, escolha a conta principal e acesse a saída do jogo.</small></div><button type="button" onClick={()=>{onClose();setTimeout(()=>window.dispatchEvent(new Event('poketrainer:accounts-open')),80)}}>Contas</button></div><h3>PokeTrainer no celular</h3><div className="sp-settings-refresh-row"><div><strong>Gerenciar aparelhos</strong><small>Pareamento e remoção de acesso.</small></div><button type="button" onClick={()=>{onClose();setTimeout(()=>window.dispatchEvent(new Event('poketrainer:mobile-open')),80)}}><Smartphone size={15}/> Abrir</button></div>
     <h3>Lives</h3><div className="sp-settings-refresh-row"><div><strong>Atualizar canais</strong><small>Consultar a lista do Live Manager.</small></div><button type="button" disabled={!canRefresh} onClick={()=>{onRefresh();setRefreshSent(true)}}><RefreshCw size={15}/>Atualizar</button></div>{refreshSent&&<p role="status" className="sp-settings-help">Consulta solicitada.</p>}
   </>}
   {tab==='performance'&&<><p className="sp-settings-intro">Ajuste as quatro contas sem alterar seus logins.</p><h3>Fluidez do jogo</h3><div className="sp-fps-options" role="group" aria-label="Limite de FPS">{[15,30,60,0].map(fps=><button disabled={!ready} type="button" key={fps} aria-pressed={desktop.fps===fps} onClick={()=>changeDesktop('fps',fps)}><strong>{fps||'∞'}</strong><small>{fps?'FPS':'Sem limite'}</small></button>)}</div><p className="sp-settings-help">Limita os quadros de animação nas contas. O modo Ultra continua disponível separadamente.</p>
     <h3>Recarga automática de todas as contas</h3><label className="sp-settings-field"><span>Intervalo entre recargas</span><select disabled={!ready} value={desktop.reloadMinutes} onChange={e=>changeDesktop('reloadMinutes',Number(e.target.value))}>{[[0,'Desativada'],[15,'15 minutos'],[30,'30 minutos'],[60,'1 hora'],[120,'2 horas'],[180,'3 horas'],[360,'6 horas'],[720,'12 horas'],[1440,'24 horas']].map(([v,t])=><option key={v} value={v}>{t}</option>)}</select></label>
     <p className="sp-settings-help">Recarrega uma conta por vez. Ações do celular e compras em andamento do hub adiam a recarga. A contagem começa ao salvar ou abrir o hub.</p>
     {schedule&&<div className="sp-settings-note" role="status"><RefreshCw size={17}/><span>{schedule.status}{schedule.at?' · Próxima: '+new Date(schedule.at).toLocaleString('pt-BR'):''}</span></div>}
   </>}
   {tab==='startup'&&<><p className="sp-settings-intro">Escolha como o POKETRAINER inicia e como se comporta ao fechar a janela.</p>
     <Option icon={Power} title="Iniciar com o Windows" description="Abrir ao entrar no Windows. Com esta opção ativa, o aplicativo entra direto no hub, sem a tela de boas-vindas." disabled={!ready} checked={desktop.startWithWindows} onChange={v=>changeDesktop('startWithWindows',v)}/>
     <Option icon={Monitor} title="Iniciar minimizado" description="Ao iniciar com o Windows, abrir na bandeja junto ao relógio." disabled={!ready||!desktop.startWithWindows} checked={desktop.startMinimized} onChange={v=>changeDesktop('startMinimized',v)}/>
     <label className="sp-settings-field"><span>Espera antes de iniciar as lives</span><select disabled={!ready} value={desktop.startupLiveDelayMinutes} onChange={e=>changeDesktop('startupLiveDelayMinutes',Number(e.target.value))}><option value={1}>1 minuto</option><option value={2}>2 minutos</option></select></label>
     <p className="sp-settings-help">Suas contas abrem juntas, com os logins salvos. A espera das lives começa só quando todas as contas abertas estiverem com status verde. Se alguma desconectar durante a espera, a contagem recomeça quando todas estiverem prontas.</p>
     <Option icon={Monitor} title="Abrir lives automaticamente" description="Depois que as contas entrarem no jogo, iniciar as lives apenas das contas marcadas no Live Manager." disabled={!ready} checked={desktop.autoStartLives} onChange={v=>changeDesktop('autoStartLives',v)}/>
     <Option icon={Moon} title="Manter lives em segundo plano" description="As lives automáticas abrem sem mostrar janelas. O X da janela esconde as transmissões e mantém a reprodução; Fechar guia encerra o canal." disabled={!ready} checked={desktop.keepLivesInBackground} onChange={v=>changeDesktop('keepLivesInBackground',v)}/>
     <Option icon={Moon} title="Continuar rodando ao fechar" description="O X esconde a janela. Contas, lives abertas e conexão com o celular continuam ativas." disabled={!ready} checked={desktop.closeToTray} onChange={v=>changeDesktop('closeToTray',v)}/>
     <div className="sp-settings-note"><Monitor size={20}/><span>Para voltar, dê dois cliques no ícone do POKETRAINER na bandeja. No botão direito, “Mostrar lives” abre as janelas e “Sair do POKETRAINER” encerra tudo. O computador precisa continuar ligado e conectado.</span></div>
     {startup?.registration&&<div className="sp-settings-refresh-row"><div><strong>Inicialização no Windows</strong><small>{startup.registration.message}</small></div><button type="button" onClick={()=>send({type:'gpokefarm:windows-startup-settings'})}>Ver no Windows</button></div>}
     {startup?.progress&&<p className="sp-settings-help" role="status">{startup.progress}</p>}
   </>}
   {tab==='notifications'&&<NotificationPreferences values={desktop} onChange={changeDesktop} disabled={!ready}/>}
   {tab==='extensions'&&<><p className="sp-settings-intro">Baixe apenas o que quiser usar. Os pacotes vêm da Chrome Web Store, com a assinatura e a identidade verificadas.</p><div className="sp-extension-grid">{extensions.map(ext=><article key={ext.id} className="sp-extension-card"><div className={'sp-extension-art '+(ext.liveOnly?'is-betterttv':'is-rotom')}><img src={'/extensions/'+ext.image} alt=""/><span>{ext.version?'Instalada · '+ext.version:'Download opcional'}</span></div><h3>{ext.name}</h3><p>{ext.description}</p><small>{ext.liveOnly?'Perfis das lives':'Perfis do jogo'} · </small><small>Por {ext.author} · Extensão independente</small><div className="sp-extension-primary"><button type="button" disabled={!ready||extensionBusy} onClick={()=>extensionAction(ext.id,'install')}><Download size={15}/>{ext.version?'Buscar atualização':'Baixar e instalar'}</button><button type="button" disabled={!ready} aria-label={'Ver '+ext.name+' na loja'} title="Ver na Chrome Web Store" onClick={()=>extensionAction(ext.id,'store')}><ExternalLink size={15}/></button></div>
    {ext.version&&<><div className="sp-extension-accounts" aria-label={'Ativar '+ext.name+' nas contas'}>{[1,2,3,4].map(id=>{const account=ext.accounts?.find(a=>a.id===id);return <label key={id} title={'Conta '+id}><input type="checkbox" disabled={extensionBusy} checked={account?.selected===true} onChange={e=>extensionAction(ext.id,'enable',{accountId:id,enabled:e.target.checked})}/>C{id}</label>})}</div>{ext.configurable?<div className="sp-extension-config"><select aria-label={'Conta para configurar '+ext.name} value={configAccounts[ext.id]||1} onChange={e=>setConfigAccounts(p=>({...p,[ext.id]:Number(e.target.value)}))}>{[1,2,3,4].map(id=><option key={id} value={id}>Conta {id}</option>)}</select><button type="button" disabled={extensionBusy||!ext.accounts?.some(a=>a.id===(configAccounts[ext.id]||1)&&a.selected)} onClick={()=>extensionAction(ext.id,'configure',{accountId:configAccounts[ext.id]||1})}>Configurar</button></div>:null}<button className="sp-extension-remove" type="button" disabled={extensionBusy} onClick={()=>extensionAction(ext.id,'remove')}><Trash2 size={13}/> Remover dos quatro perfis</button></>}
   </article>)}</div><p className="sp-settings-help">Rotom Sniper é instalado nas contas do jogo. BetterTTV é instalado nas lives da Twitch; depois de instalar, ative o resgate automático nas configurações do BetterTTV dentro da Twitch. Com o resgate do BetterTTV ativo, o hub deixa os cliques dos baús por conta da extensão e mantém o registro das confirmações.</p>{extensionDetail&&<div className="sp-settings-note" role="status"><Puzzle size={18}/><span>{extensionDetail}</span></div>}</>}
  </div>
  {!extensionsOnly?<footer className="sp-settings-footer"><button type="button" className="sp-settings-reset" disabled={saving} onClick={()=>{setDraft({...UI_DEFAULTS});setDesktop(normalizeDesktopSettings(DESKTOP_DEFAULTS));setStatus('Padrões preparados. Clique em Salvar para aplicar.')}}><RotateCcw size={15}/>Restaurar padrão</button><div className="sp-settings-actions"><button type="button" className="sp-settings-cancel" disabled={saving} onClick={onClose}>Cancelar</button><button type="button" className="sp-settings-save" disabled={saving||!!bridge&&!ready} onClick={save}><Save size={16}/>{saving?'Salvando…':'Salvar alterações'}</button></div>{status&&<p className="sp-settings-save-status" role="status">{status}</p>}</footer>:<footer className="sp-settings-footer"><p className="sp-settings-help">O /hunt continua integrado ao POKETRAINER.</p><div className="sp-settings-actions"><button type="button" className="sp-settings-cancel" onClick={onClose}>Fechar</button></div></footer>}
 </section></div>,document.body)
}
