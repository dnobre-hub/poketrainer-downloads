import SystemGuide from './components/SystemGuide'
import {publishPanelOverlay} from './panelOverlayBridge.mjs'
import { APP_VERSION } from './appVersion'
import { useEffect, useRef, useState } from 'react'
import { createPortal } from 'react-dom'
import { Settings, X, Monitor, Moon, RefreshCw, RotateCcw, ShieldCheck, Save } from 'lucide-react'
import './SettingsPanel.css'
import UpdateStatus from './components/UpdateStatus'

export default function SettingsPanel({ values, onClose, onSave, onReset, onRefresh, canRefresh }) {
  const [draft, setDraft] = useState(() => ({ ...values }))
  const [refreshSent, setRefreshSent] = useState(false)
  const dialogRef = useRef(null)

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

  const change = (key, checked) => setDraft(previous => ({ ...previous, [key]: checked }))

  return createPortal(
    <div className="sp-settings-backdrop" onMouseDown={event => {
      if (event.target === event.currentTarget) onClose()
    }}>
      <section ref={dialogRef} className="sp-settings-dialog" role="dialog" aria-modal="true"
        aria-labelledby="sp-settings-title" data-theme={draft.darkMode ? 'dark' : 'light'}>
        <header className="sp-settings-header">
          <div className="sp-settings-heading">
            <span className="sp-settings-icon"><Settings size={20}/></span>
            <div>
              <div className="sp-settings-eyebrow">POKETRAINER · v{APP_VERSION}</div>
              <h2 id="sp-settings-title">Configurações</h2>
            </div>
          </div>
          <SystemGuide id="settings"/><button autoFocus type="button" className="sp-settings-close"
            aria-label="Fechar configurações" onClick={onClose}><X size={19}/></button>
        </header>
        <div className="sp-settings-content">
          <p className="sp-settings-intro">Personalize o visual do aplicativo. Suas contas, automações e logins não serão modificados.</p>
          <h3>Aparência</h3>
          <label className="sp-settings-option">
            <span className="sp-settings-option-icon"><Moon size={18}/></span>
            <span className="sp-settings-option-copy"><strong>Tema escuro</strong><small>Alternar entre aparência escura e clara.</small></span>
            <input type="checkbox" checked={draft.darkMode} onChange={event => change('darkMode', event.target.checked)}/>
          </label>
          <label className="sp-settings-option">
            <span className="sp-settings-option-icon"><Monitor size={18}/></span>
            <span className="sp-settings-option-copy"><strong>Mostrar CPU, GPU e RAM</strong><small>Exibir os indicadores no topo da janela.</small></span>
            <input type="checkbox" checked={draft.showMetrics} onChange={event => change('showMetrics', event.target.checked)}/>
          </label>
          <label className="sp-settings-option">
            <span className="sp-settings-option-icon"><ShieldCheck size={18}/></span>
            <span className="sp-settings-option-copy"><strong>Mostrar pontos dos canais</strong><small>Exibir saldos Twitch e Kick na lista rápida de lives.</small></span>
            <input type="checkbox" checked={draft.showPoints} onChange={event => change('showPoints', event.target.checked)}/>
          </label>
          <UpdateStatus/>
          <h3>PokeTrainer no celular</h3>
          <div className="sp-settings-refresh-row"><div><strong>Gerenciar aparelhos</strong><small>Pareamento, autorização e remoção de acesso.</small></div><button type="button" onClick={()=>{onClose();window.setTimeout(()=>window.dispatchEvent(new Event('poketrainer:mobile-open')),80)}}>Abrir</button></div>
          <h3>Botões superiores</h3>
          <div className="sp-toolbar-choice" role="group" aria-label="Visual dos botões superiores">
            <button type="button" aria-pressed={draft.toolbarLabels} onClick={() => change('toolbarLabels', true)}>Ícone e texto</button>
            <button type="button" aria-pressed={!draft.toolbarLabels} onClick={() => change('toolbarLabels', false)}>Somente ícones</button>
          </div>
          <p className="sp-settings-help">De Alertas até Configurações. O nome continua disponível ao passar o mouse. Na grade, os botões permanecem compactos.</p>
          <h3>Painel de streams</h3>
          <label className="sp-settings-option">
            <span className="sp-settings-option-icon"><Monitor size={18}/></span>
            <span className="sp-settings-option-copy"><strong>Travar largura</strong><small>Desative para arrastar a borda. A largura fica salva em todo o hub.</small></span>
            <input type="checkbox" checked={draft.streamsLocked} onChange={event => change('streamsLocked', event.target.checked)}/>
          </label>
          <label className="sp-settings-option">
            <span className="sp-settings-option-icon"><Monitor size={18}/></span>
            <span className="sp-settings-option-copy"><strong>Recolher streams</strong><small>Libere espaço para o jogo. A seta lateral reabre o painel.</small></span>
            <input type="checkbox" checked={draft.streamsCollapsed} onChange={event => change('streamsCollapsed', event.target.checked)}/>
          </label>
          <h3>Lives</h3>
          <div className="sp-settings-refresh-row">
            <div><strong>Atualizar canais</strong><small>Solicitar uma nova consulta ao Live Manager.</small></div>
            <button type="button" disabled={!canRefresh} onClick={() => {
              onRefresh()
              setRefreshSent(true)
            }}><RefreshCw size={15}/> Atualizar</button>
          </div>
          {refreshSent && <p className="sp-settings-refresh-status" role="status">Atualização solicitada. Os resultados aparecerão conforme as consultas terminarem.</p>}
        </div>
        <footer className="sp-settings-footer">
          <button type="button" className="sp-settings-reset" onClick={onReset}><RotateCcw size={15}/> Restaurar padrão</button>
          <div className="sp-settings-actions">
            <button type="button" className="sp-settings-cancel" onClick={onClose}>Cancelar</button>
            <button type="button" className="sp-settings-save" onClick={() => onSave(draft)}><Save size={16}/> Salvar</button>
          </div>
        </footer>
      </section>
    </div>, document.body
  )
}
