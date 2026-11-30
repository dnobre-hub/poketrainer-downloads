import { useLayoutEffect, useRef, useState } from 'react'
import { ChevronLeft, ChevronRight, LockKeyhole, UnlockKeyhole } from 'lucide-react'
import { streamPanelWidth } from '../uiSettings.mjs'

export default function StreamsDock({ settings, onChange, children }) {
  const dock = useRef(null), drag = useRef(null)
  const [available, setAvailable] = useState(1000)
  const width = streamPanelWidth(settings.streamsWidth, available, settings.streamsCollapsed)
  useLayoutEffect(() => {
    const parent = dock.current?.parentElement
    if (!parent) return
    const observe = () => setAvailable(parent.clientWidth)
    observe()
    const observer = new ResizeObserver(observe)
    observer.observe(parent)
    return () => observer.disconnect()
  }, [])
  const finish = event => {
    drag.current = null
    if (event.currentTarget.hasPointerCapture(event.pointerId)) event.currentTarget.releasePointerCapture(event.pointerId)
  }
  return <aside ref={dock} className={`streams-dock ${settings.streamsCollapsed ? 'is-collapsed' : ''} ${settings.streamsLocked ? 'is-locked' : ''}`}
    style={{ width, flexBasis: width }} aria-label="Painel de streams">
    <div className="streams-dock-controls">
      <button type="button" aria-label={settings.streamsCollapsed ? 'Expandir streams' : 'Recolher streams'}
        title={settings.streamsCollapsed ? 'Expandir streams' : 'Recolher streams'} aria-expanded={!settings.streamsCollapsed}
        onClick={() => { drag.current = null; onChange({ streamsCollapsed: !settings.streamsCollapsed }) }}>
        {settings.streamsCollapsed ? <ChevronLeft size={15}/> : <ChevronRight size={15}/>}</button>
      {!settings.streamsCollapsed && <><span>STREAMS</span><button type="button" aria-pressed={settings.streamsLocked}
        title={settings.streamsLocked ? 'Destravar largura do painel' : 'Travar largura do painel'}
        aria-label={settings.streamsLocked ? 'Destravar largura do painel' : 'Travar largura do painel'}
        onClick={() => { drag.current = null; onChange({ streamsLocked: !settings.streamsLocked }) }}>
        {settings.streamsLocked ? <LockKeyhole size={13}/> : <UnlockKeyhole size={13}/>}</button></>}
    </div>
    {settings.streamsCollapsed && <span className="streams-dock-label">STREAMS</span>}
    {!settings.streamsCollapsed && <div className="streams-dock-resizer" role="separator" aria-label="Largura do painel de streams"
      aria-orientation="vertical" aria-valuemin={176} aria-valuemax={streamPanelWidth(360, available, false)} aria-valuenow={width}
      aria-disabled={settings.streamsLocked} tabIndex={settings.streamsLocked ? -1 : 0}
      title={settings.streamsLocked ? 'Destrave o cadeado para ajustar' : 'Arraste para ajustar. Setas também ajustam a largura.'}
      onPointerDown={event => {
        if (settings.streamsLocked || event.button !== 0) return
        event.preventDefault()
        drag.current = { x: event.clientX, width, pointer: event.pointerId }
        event.currentTarget.setPointerCapture(event.pointerId)
      }}
      onPointerMove={event => {
        if (!drag.current || settings.streamsLocked || event.pointerId !== drag.current.pointer) return
        onChange({ streamsWidth: streamPanelWidth(drag.current.width + drag.current.x - event.clientX, available, false) })
      }} onPointerUp={finish} onPointerCancel={finish} onLostPointerCapture={() => { drag.current = null }}
      onKeyDown={event => {
        if (settings.streamsLocked || !['ArrowLeft', 'ArrowRight', 'Home', 'End'].includes(event.key)) return
        event.preventDefault()
        onChange({ streamsWidth: streamPanelWidth(event.key === 'Home' ? 176 : event.key === 'End' ? 360 : width + (event.key === 'ArrowLeft' ? 10 : -10), available, false) })
      }}><span/></div>}
    <div className="streams-dock-content" hidden={settings.streamsCollapsed}>{children}</div>
  </aside>
}
