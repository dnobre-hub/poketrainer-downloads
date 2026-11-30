import { memo, useEffect, useMemo, useRef, useState } from 'react'
import { ArrowLeft, ArrowRight, Check, ChevronLeft, ChevronRight, GripVertical, ExternalLink, Headphones, Plus, Radio, RefreshCw, Settings2, Volume2, VolumeX, X } from 'lucide-react'
import './LiveManager.css'

const STORAGE_KEY = 'gpokefarm:live-manager:v11'
const safeNick = (name) => /^[a-z0-9_.-]{2,25}$/i.test(name || '')
const streamKey = (item) => `${item.platform}:${String(item.name || '').toLowerCase()}`
const safeRead = () => {
  try {
    const value = JSON.parse(localStorage.getItem(STORAGE_KEY) || '{}')
    return value && typeof value === 'object' ? value : {}
  } catch { return {} }
}
const defaultPreference = { showTwitch: true, showKick: true, prioritizeKick: [], showOnlyOnline: true }

const StreamFrame = memo(function StreamFrame({ stream }) {
  if (!safeNick(stream.name)) return null
  const hostname = window.location.hostname
  const src = stream.platform === 'Twitch'
    ? `https://player.twitch.tv/?channel=${encodeURIComponent(stream.name)}&parent=${encodeURIComponent(hostname)}&autoplay=true&muted=true`
    : `https://player.kick.com/${encodeURIComponent(stream.name)}?autoplay=true&muted=true`
  return <iframe className="gplm-player-iframe" src={src} title={`${stream.platform} — ${stream.name}`}
    allow="autoplay; fullscreen; encrypted-media; picture-in-picture" allowFullScreen
    scrolling="no" referrerPolicy="strict-origin-when-cross-origin" loading="eager" />
})

/** Somente as transmissões com online === true entram nos players. */
export default function LiveManager({ accounts, profiles, gameBonus, streams, selectedStreamId,
  onAddChannel, onRemoveChannel, onSaveLinks, manualLinks, onRefresh, refreshResult, streamCheckedAt, initialAccountId, onChangeAccount }) {
  const [settings, setSettings] = useState(safeRead)
  const [modalOpen, setModalOpen] = useState(false)
  const [showAdd, setShowAdd] = useState(false)
  const [newChannel, setNewChannel] = useState('')
  const [newPlatform, setNewPlatform] = useState('Twitch')
  const [linkTwitch, setLinkTwitch] = useState('')
  const [linkKick, setLinkKick] = useState('')
  const [selectedAccountId, setSelectedAccountId] = useState(() => initialAccountId ?? accounts[0]?.id ?? 1)
  const [refreshStatus, setRefreshStatus] = useState('idle')
  const [refreshMessage, setRefreshMessage] = useState('')
  const activeRefresh = useRef(null)
  const refreshTimers = useRef([])
  const startRefresh = () => {
    if (refreshStatus === 'loading') return
    const id = `${Date.now()}-${Math.random().toString(36).slice(2, 8)}`
    activeRefresh.current = id
    setRefreshStatus('loading')
    setRefreshMessage('Consultando canais…')
    onRefresh?.(id)
    refreshTimers.current.forEach(clearTimeout)
    refreshTimers.current = [setTimeout(() => {
      if (activeRefresh.current === id) {
        activeRefresh.current = null
        setRefreshStatus('error')
        setRefreshMessage('Tempo limite da consulta. Verifique sua conexão e tente atualizar.')
      }
    }, 25000)]
  }
  useEffect(() => {
    if (!refreshResult || refreshResult.requestId !== activeRefresh.current) return
    activeRefresh.current = null
    setRefreshStatus(refreshResult.result === 'success' ? 'success' :
      refreshResult.result === 'partial' ? 'partial' : 'error')
    setRefreshMessage(`${refreshResult.message || 'Consulta concluída'} · ${refreshResult.verified ?? 0} verificados`)
    refreshTimers.current.forEach(clearTimeout)
    refreshTimers.current = [setTimeout(() => { setRefreshStatus('idle'); setRefreshMessage('') }, 6500)]
  }, [refreshResult])
  useEffect(() => () => refreshTimers.current.forEach(clearTimeout), [])

  useEffect(() => {
    if (initialAccountId && accounts.some(a => a.id === initialAccountId)) setSelectedAccountId(initialAccountId)
  }, [initialAccountId, accounts])
  useEffect(() => {
    if (!accounts.some(a => a.id === selectedAccountId)) setSelectedAccountId(accounts[0]?.id ?? 1)
  }, [selectedAccountId, accounts])
  useEffect(() => {
    try { localStorage.setItem(STORAGE_KEY, JSON.stringify(settings)) } catch {}
  }, [settings])

  const globalMuted = settings.muted !== false
  useEffect(()=>{
    const bridge=window.chrome?.webview;if(!bridge)return
    const receive=e=>{if(e.data?.type==='gpokefarm:live-output-muted'&&typeof e.data.muted==='boolean')setSettings(prev=>prev.muted===e.data.muted?prev:{...prev,muted:e.data.muted})}
    bridge.addEventListener('message',receive);return()=>bridge.removeEventListener('message',receive)
  },[])
  // Janela atrás do jogo é diferente de janela minimizada: o WebView2 pode
  // limitar a reprodução quando Windows minimiza ou oculta a superfície.
  const keepInBackground = settings.keepInBackground !== false
  useEffect(() => {
    window.chrome?.webview?.postMessage({ type: 'gpokefarm:live-keep-background', enabled: keepInBackground })
  }, [keepInBackground])
  useEffect(() => {
    // Silencia a saída do WebView2 da interface React, não os WebViews das contas do jogo.
    // A API nativa não pausa os iframes nem depende de tentar alterar players cross-origin.
    window.chrome?.webview?.postMessage({ type: 'gpokefarm:live-audio-mute', muted: globalMuted })
  }, [globalMuted])

  const perAccount = settings.accounts?.[selectedAccountId] || {}
  const prefs = { ...defaultPreference, ...perAccount }
  const changePref = (patch) => setSettings(prev => ({ ...prev, accounts: {
    ...(prev.accounts || {}),
    [selectedAccountId]: { ...defaultPreference, ...(prev.accounts?.[selectedAccountId] || {}), ...patch }
  }}))

  const index = Math.max(0, accounts.findIndex(account => account.id === selectedAccountId))
  const currentAccount = accounts[index]
  const profile = profiles[selectedAccountId] || {}
  const trainerName = profile.trainer || `Conta ${selectedAccountId}`
  const level = Number.isFinite(profile.trainerLevel) ? `Lv ${profile.trainerLevel}` : 'Nível não identificado'
  const twitchNick = profile.twitchUser || manualLinks[selectedAccountId]?.twitchUser || ''
  const kickNick = profile.kickUser || manualLinks[selectedAccountId]?.kickUser || ''
  const bonus = profile.twitchBonus || ''
  const allAccountChannels = useMemo(() => streams.filter(s => Number(s.accountId) === selectedAccountId), [streams, selectedAccountId])
  const connectedChannels = useMemo(() => {
    const seen = new Set()
    return allAccountChannels.filter(s => {
      const key = streamKey(s)
      if (seen.has(key)) return false
      seen.add(key)
      return true
    })
  }, [allAccountChannels])
  const onlineTwitch = connectedChannels.filter(s => s.platform === 'Twitch' && s.online === true)
  const onlineKick = connectedChannels.filter(s => s.platform === 'Kick' && s.online === true)
  const offlineCount = connectedChannels.filter(s => s.online === false).length
  const unverifiedCount = connectedChannels.filter(s => s.online == null).length
  const channelErrors = connectedChannels.filter(s => s.online == null && s.statusError &&
    !/^(?:Aguardando consulta|Status consultado no jogo)$/i.test(s.statusError))
  const loadingChannelStatus = unverifiedCount > 0 && channelErrors.length === 0
  const backendUnavailable = channelErrors.some(s => /indispon[ií]vel/i.test(s.statusError))
  const channels = connectedChannels.filter(s => {
    if (!prefs.showTwitch && s.platform === 'Twitch') return false
    if (!prefs.showKick && s.platform === 'Kick') return false
    return prefs.showOnlyOnline ? s.online === true : true
  })
  const prioritized = Array.isArray(prefs.prioritizeKick) ? prefs.prioritizeKick : []
  const showEmbeddedPreviews = prefs.showEmbeddedPreviews === true
  // Player incorporado não é confirmação de visualização no PokéIdle.
  // A aba única reúne várias transmissões em uma só página, aberta por ação do usuário.
  const openNativeTab = (stream) => window.chrome?.webview?.postMessage({
    type: 'gpokefarm:live-action', action: 'open-native-tab', accountId: selectedAccountId,
    platform: stream.platform, name: stream.name
  })
  const maxPlayers = [2, 4, 6].includes(Number(prefs.maxPlayers)) ? Number(prefs.maxPlayers) : 0
  const sorted = [...channels].sort((a, b) => {
    if (a.platform !== b.platform) return a.platform === 'Twitch' ? -1 : 1
    if (a.platform === 'Kick') {
      const ai = prioritized.indexOf(streamKey(a))
      const bi = prioritized.indexOf(streamKey(b))
      if (ai !== bi) return (ai < 0 ? 999 : ai) - (bi < 0 ? 999 : bi)
    }
    return String(a.name).localeCompare(String(b.name), 'pt-BR')
  })
  const onlinePlayers = sorted.filter(s => s.online === true)
  const visiblePlayers = maxPlayers ? onlinePlayers.slice(0, maxPlayers) : onlinePlayers
  const waitingPlayers = maxPlayers ? Math.max(0, onlinePlayers.length - visiblePlayers.length) : 0
  const checkedBonusRows = gameBonus[selectedAccountId]?.Twitch?.rows || []
  const isBonusRecent = Date.now() - (gameBonus[selectedAccountId]?.Twitch?.observedAt || 0) < 90 * 1000
  const watchedInGame = isBonusRecent ? checkedBonusRows.filter(s => s.watching).length : null

  useEffect(() => {
    setLinkTwitch(manualLinks[selectedAccountId]?.twitchUser || '')
    setLinkKick(manualLinks[selectedAccountId]?.kickUser || '')
  }, [manualLinks, selectedAccountId])

  const changeAccount = (offset) => {
    const next = accounts[index + offset]
    if (!next) return
    setSelectedAccountId(next.id)
    onChangeAccount?.(next.id)
    setModalOpen(false)
    setShowAdd(false)
  }
  const submitChannel = (e) => {
    e.preventDefault()
    const nick = newChannel.trim().replace(/^https?:\/\/(?:www\.)?(?:twitch\.tv|kick\.com)\//i, '').split(/[/?#]/)[0].replace(/^@/, '')
    if (!safeNick(nick)) return
    onAddChannel?.({ platform: newPlatform, name: nick, accountId: selectedAccountId })
    setNewChannel('')
    setShowAdd(false)
  }
  const togglePriority = (channel) => {
    const key = streamKey(channel)
    const others = prioritized.filter(k => k !== key)
    changePref({ prioritizeKick: prioritized.includes(key) ? others : [...others, key].slice(-2) })
  }

  return <main className="gplm" aria-label="Live Manager">
    <div className="gplm-top">
      <div className="gplm-identity">
        <span className="gplm-identity-eyebrow">LIVE MANAGER <span>· CONTA {index + 1}/{accounts.length}</span></span>
        <div className="gplm-player-name"><span className="gplm-player-led"/>{trainerName}<span className="gplm-level">{level}</span></div>
        <div className="gplm-linked"><span className="gplm-platform-mini twitch">TW</span><span>{twitchNick || 'Twitch não identificada'}</span></div>
        <div className="gplm-linked"><span className="gplm-platform-mini kick">KICK</span><span>{kickNick || 'Kick não vinculada'}</span></div>
      </div>
      <div className="gplm-stats">
        <div className="gplm-stat"><small>TWITCH</small><b>{onlineTwitch.length === 0 && connectedChannels.some(s => s.platform === 'Twitch' && s.online == null) ? '—' : onlineTwitch.length}</b><span>{loadingChannelStatus ? 'verificando...' : 'ao vivo nesta conta'}</span></div>
        <div className="gplm-stat"><small>KICK</small><b>{onlineKick.length === 0 && connectedChannels.some(s => s.platform === 'Kick' && s.online == null) ? '—' : onlineKick.length}</b><span>{loadingChannelStatus ? 'verificando...' : 'ao vivo nesta conta'}</span></div>
        <div className="gplm-stat"><small>BÔNUS TWITCH</small><b>{bonus.match(/\+\s*\d{1,3}(?:[.,]\d{1,2})?\s*%/)?.[0]?.replace(/\s/g, '') || 'N/D'}</b><span>{isBonusRecent && checkedBonusRows.length ? `${watchedInGame}/${checkedBonusRows.length} reconhecidas no modal` : bonus ? 'bônus geral exibido pelo jogo' : 'sem confirmação'}</span></div>
        <div className="gplm-stat"><small>PONTOS KICK</small><b>N/D</b><span>API sem saldo disponível</span></div>
        <div className="gplm-stat gplm-offline-stat"><small>CANAIS OFFLINE</small><b>{offlineCount}</b><span>{unverifiedCount ? `${unverifiedCount} aguardando consulta` : 'offline confirmado pela API'}</span></div>
      </div>
    </div>

    <section className="gplm-board" aria-label="Grade de transmissões">
      <div className="gplm-board-toolbar">
        <div className="gplm-board-indicator"><span className="gplm-red-dot"/> TRANSMISSÕES <span className="gplm-weak">{onlinePlayers.length} online · Twitch primeiro{waitingPlayers ? ` · ${waitingPlayers} em espera` : ''}</span></div>
        <div className="gplm-board-actions">
          <div className={`gplm-refresh-indicator ${refreshStatus}`} role="status" aria-live="polite">
            {refreshStatus !== 'idle' && <span>{refreshMessage}</span>}
            <button type="button" title={refreshStatus === 'loading' ? 'Consultando canais' : 'Atualizar status'}
              aria-label="Atualizar status dos canais" onClick={startRefresh}
              disabled={refreshStatus === 'loading'}>
              {refreshStatus === 'success' ? <Check size={16}/> : <RefreshCw className={refreshStatus === 'loading' ? 'gplm-rotate' : ''} size={16}/>}
            </button>
          </div>
          <button type="button" title={globalMuted?'Ativar saída de áudio de todas as lives':'Silenciar saída de todas as lives sem mutar os players'} aria-label={globalMuted?'Ativar som de todas as lives':'Silenciar todas as lives'} aria-pressed={globalMuted} onClick={()=>setSettings(prev=>({...prev,muted:!globalMuted}))}>{globalMuted?<VolumeX size={17}/>:<Volume2 size={17}/>}</button>
          <button type="button" title="Adicionar canal" aria-label="Adicionar canal" onClick={() => setShowAdd(s => !s)}><Plus size={18}/></button>
          <button type="button" title="Configurações da grade" aria-label="Configurações da grade" className={modalOpen ? 'gplm-tool-active' : ''} onClick={() => setModalOpen(v => !v)}><Settings2 size={17}/></button>
        </div>
      </div>
      {unverifiedCount > 0 && <div role="status" style={{padding:'9px 14px',borderBottom:'1px solid #7a5539',background:'#412d1e',color:'#f4e0d0',fontSize:12}}>
        {backendUnavailable
          ? 'Serviço de transmissões indisponível. Verifique sua conexão e clique no ícone Atualizar.'
          : channelErrors.length > 0
            ? `Sem confirmação para ${channelErrors.slice(0, 3).map(s => `${s.platform}: ${s.name} (${s.statusError})`).join('; ')}${channelErrors.length > 3 ? ` e mais ${channelErrors.length - 3} canais` : ''}. Os demais canais continuam disponíveis. Clique em Atualizar para tentar novamente.`
            : `Verificando ${unverifiedCount} canais. A lista será exibida quando a API responder.`}
      </div>}
      {showAdd && <form className="gplm-quick-add" onSubmit={submitChannel}>
        <select aria-label="Plataforma do canal" value={newPlatform} onChange={e => setNewPlatform(e.target.value)}><option>Twitch</option><option>Kick</option></select>
        <input value={newChannel} onChange={e => setNewChannel(e.target.value)} placeholder="Nome ou URL do canal" aria-label="Nome do canal" autoFocus/>
        <button type="submit">Adicionar à {trainerName}</button>
        <button type="button" aria-label="Fechar cadastro" onClick={() => setShowAdd(false)}><X size={16}/></button>
      </form>}
      <div className="gplm-scroll-zone" key={selectedAccountId}>
        {visiblePlayers.length > 0 ? <div className="gplm-grid">
          {visiblePlayers.map(stream => {
            const selected = String(selectedStreamId) === String(stream.id)
            const priorityIndex = prioritized.indexOf(streamKey(stream))
            const seenByGame = isBonusRecent && stream.platform === 'Twitch'
              ? checkedBonusRows.find(row => row.name?.toLowerCase() === stream.name?.toLowerCase())
              : null
            return <article key={streamKey(stream)} className={`gplm-live-card ${selected ? 'gplm-selected' : ''}`}>
              <div className="gplm-video">
                {showEmbeddedPreviews ? <StreamFrame stream={stream}/> : <div className={`gplm-watch-card ${stream.platform === 'Twitch' ? 'twitch' : 'kick'}`}>
                  <div className="gplm-watch-top"><span className={`gplm-watch-platform ${stream.platform === 'Twitch' ? 'tw' : 'kk'}`}>{stream.platform === 'Twitch' ? 'TW' : 'KICK'}</span><span className="gplm-watch-live">● AO VIVO</span></div>
                  <div className="gplm-watch-center"><Radio size={23}/><strong>{stream.name}</strong><small title={stream.title || ''}>{stream.title || 'Transmissão ao vivo'}</small></div>
                  <button type="button" className="gplm-watch-button" onClick={() => openNativeTab(stream)}><ExternalLink size={15}/> ASSISTIR EM UMA ABA</button>
                  <span className="gplm-watch-caption">Uma janela · login compartilhado por conta</span>
                </div>}
              </div>
              <div className="gplm-live-meta">
                <div className="gplm-live-title"><span className="gplm-live-dot"/><strong title={stream.title || stream.name}>{stream.name}</strong><span className="gplm-live-viewers">{stream.viewers != null ? `${Number(stream.viewers).toLocaleString('pt-BR')} viewers` : 'AO VIVO'}</span></div>
                <div className="gplm-live-tail">
                  {seenByGame?.watching === true && <span className="gplm-game-recognized" title="O modal Bônus Twitch do PokéIdle mostrou VOCÊ JÁ ESTÁ LÁ">✓ VENDO NO JOGO</span>}
                  {seenByGame?.watching !== true && seenByGame?.bonusActivated === true && <span className="gplm-game-eligible" title="O canal é elegível, mas não houve reconhecimento de visualização">BÔNUS ATIVADO</span>}
                  {showEmbeddedPreviews && <button type="button" className="gplm-open-tab" title="Adicionar transmissão à aba única" onClick={() => openNativeTab(stream)}><ExternalLink size={12}/> Assistir</button>}
                  {stream.platform === 'Kick' && priorityIndex !== -1 && <span className="gplm-focus">FOCO {priorityIndex + 1}</span>}
                  <span className={`gplm-platform-tag ${stream.platform === 'Twitch' ? 'twitch' : 'kick'}`}>{stream.platform === 'Twitch' ? 'TW' : 'KICK'}</span>
                </div>
              </div>
            </article>
          })}</div> : <div className="gplm-empty">
          <Radio size={30}/><h3>{unverifiedCount > 0 ? 'Aguardando status das transmissões' : 'Nenhuma transmissão online confirmada'}</h3>
          <p>{backendUnavailable ? 'O serviço online não respondeu. Verifique sua conexão e clique em Atualizar.' : unverifiedCount > 0 ? 'A consulta ainda não confirmou os canais cadastrados. O bônus do PokéIdle não significa que a API respondeu.' : 'Nenhum dos canais cadastrados foi confirmado online. Você pode atualizar ou adicionar um canal.'}</p>
          <button onClick={() => setShowAdd(true)}><Plus size={15}/> Adicionar canal</button>
        </div>}

      </div>
    </section>

    <div className="gplm-footer">
      <div className="gplm-footer-center" aria-label={`Conta ${index + 1} de ${accounts.length}: ${trainerName}`}>
        <GripVertical size={15} className="gplm-chip-handle" aria-hidden="true"/>
        <button type="button" className="gplm-page-arrow" aria-label="Conta anterior" disabled={index === 0} onClick={() => changeAccount(-1)}><ChevronLeft size={18}/></button>
        <span className="gplm-chip-online" title="Conta selecionada"/>
        <div className="gplm-account-chip"><strong>{trainerName}</strong><span className="gplm-chip-level">{level}</span><small>Conta {index + 1}/{accounts.length}</small></div>
        <button type="button" className="gplm-page-arrow" aria-label="Próxima conta" disabled={index === accounts.length - 1} onClick={() => changeAccount(1)}><ChevronRight size={19}/></button>
      </div>
    </div>

    {modalOpen && <div className="gplm-modal-overlay" onMouseDown={e => { if (e.target === e.currentTarget) setModalOpen(false) }}>
      <div className="gplm-modal" role="dialog" aria-modal="true" aria-label="Configurações do Live Manager">
        <header><div><small>POKETRAINER</small><h2>Configurações das lives</h2></div><button type="button" aria-label="Fechar configurações" onClick={() => setModalOpen(false)}><X size={18}/></button></header>
        <label className="gplm-setting-row"><span><b><VolumeX size={16}/> Silenciar todas as lives</b><small>Silencia só a saída do hub, mantendo o áudio dos players ativo. Não pausa as lives nem silencia o jogo.</small></span><input type="checkbox" checked={globalMuted} onChange={e => setSettings(prev => ({ ...prev, muted: e.target.checked }))}/></label>
        <div className="gplm-setting-info"><Headphones size={15}/> O WebView2 silencia toda a saída independentemente dos players. A reprodução com áudio e o autoplay podem depender de interação do usuário e das políticas das plataformas.</div>
        <label className="gplm-setting-row"><span><b>Manter janela em segundo plano</b><small>Ao clicar em Início, deixar o Live Manager aberto atrás do jogo, sem minimizar. Reduz o risco de pausa por minimização, mas não garante reprodução contínua.</small></span><input type="checkbox" checked={keepInBackground} onChange={e => setSettings(prev => ({ ...prev, keepInBackground: e.target.checked }))}/></label>
        <div className="gplm-setting-info">Se você minimizar manualmente a janela, ou o Windows suspender o navegador, uma live poderá pausar. Mantenha o Live Manager aberto para testar a estabilidade. Pontos e bônus dependem das plataformas.</div>
        <div className="gplm-setting-divider"/>
        <label className="gplm-setting-row"><span><b>Prévia incorporada na grade</b><small>Desativada por padrão: os iframes não comprovam bônus no PokéIdle e consomem recursos. Use PAINEL para abrir o canal oficial.</small></span><input type="checkbox" checked={showEmbeddedPreviews} onChange={e => changePref({ showEmbeddedPreviews: e.target.checked })}/></label>
        <div className="gplm-setting-info">A aba única reúne os players incorporados em uma só janela e reutiliza o perfil de navegador da conta. Isso não garante reconhecimento no PokéIdle: confirme “VOCÊ JÁ ESTÁ LÁ” dentro do jogo. Para assistir na página oficial, use o botão Página oficial na aba única.</div>
        <label className="gplm-setting-row"><span><b>Limite de players (desempenho)</b><small>Use 2 ou 4 se o PC travar. Os canais restantes ficam em espera e NÃO são reproduzidos; todos continuam contabilizados no topo.</small></span>
          <select className="gplm-performance-select" value={maxPlayers} onChange={e => changePref({ maxPlayers: Number(e.target.value) })}>
            <option value={0}>Todos</option><option value={2}>2 players</option><option value={4}>4 players</option><option value={6}>6 players</option>
          </select>
        </label>
        <div className="gplm-setting-divider"/>
        <label className="gplm-setting-row"><span><b>Mostrar Twitch</b><small>Exibir primeiro os canais online da Twitch</small></span><input type="checkbox" checked={prefs.showTwitch} onChange={e => changePref({ showTwitch: e.target.checked })}/></label>
        <label className="gplm-setting-row"><span><b>Mostrar Kick</b><small>Exibir os canais Kick depois da Twitch</small></span><input type="checkbox" checked={prefs.showKick} onChange={e => changePref({ showKick: e.target.checked })}/></label>
        <div className="gplm-setting-divider"/>
        <div className="gplm-modal-section"><b>Prioridade visual Kick · {trainerName}</b><small>Selecione até 2 canais para destacar. A escolha não comprova nem altera o recebimento de pontos.</small></div>
        {connectedChannels.filter(s => s.platform === 'Kick').length ? connectedChannels.filter(s => s.platform === 'Kick').map(s => <label key={streamKey(s)} className="gplm-priority-row"><span>{s.name}<small>{s.online === true ? 'ao vivo' : s.online === false ? 'offline' : 'sem verificação'}</small></span><input type="checkbox" checked={prioritized.includes(streamKey(s))} onChange={() => togglePriority(s)}/></label>) : <p className="gplm-modal-muted">Ainda não há canais Kick cadastrados nesta conta.</p>}
        <div className="gplm-setting-divider"/>
        <div className="gplm-modal-section"><b>Nicks vinculados · {trainerName}</b><small>A Twitch é lida do jogo quando visível. A Kick pode ser informada manualmente.</small></div>
        <form className="gplm-links-form" onSubmit={e => {
          e.preventDefault()
          const valid = value => safeNick(value.trim()) ? value.trim() : null
          onSaveLinks?.(selectedAccountId, { twitchUser: valid(linkTwitch), kickUser: valid(linkKick) })
        }}>
          <label>Twitch<input value={linkTwitch} onChange={e => setLinkTwitch(e.target.value)} placeholder={profile.twitchUser || 'Nick da Twitch'}/></label>
          <label>Kick<input value={linkKick} onChange={e => setLinkKick(e.target.value)} placeholder="Nick da Kick"/></label>
          <button type="submit"><Check size={15}/> Salvar nicks</button>
        </form>
        <div className="gplm-modal-footer"><button type="button" className="gplm-button-refresh" onClick={startRefresh} disabled={refreshStatus === 'loading'}><RefreshCw className={refreshStatus === 'loading' ? 'gplm-rotate' : ''} size={15}/> {refreshStatus === 'loading' ? 'Atualizando…' : 'Atualizar canais agora'}</button><button type="button" onClick={() => setModalOpen(false)}>Concluir</button></div>
      </div>
    </div>}
  </main>
}
