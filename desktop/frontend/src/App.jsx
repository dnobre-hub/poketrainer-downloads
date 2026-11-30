import HubIcon from './components/HubIcon'
import MobileAccess from './components/MobileAccess'
import FunctionsMenu from './components/FunctionsMenu'
import streamerIdentities from './streamerIdentities.json'
import {accountExclusions} from './liveChannelExclusions.mjs'
import { normalizeStreamChannels, streamChannelKey, canonicalStatusMap } from './streamChannels.mjs'
import {updateStreamPointReading} from './streamPoints.mjs'
import GridPvpBadge from './components/GridPvpBadge'

import useExclusivePanel from './useExclusivePanel'
import { APP_VERSION } from './appVersion'
import UpdateNotice from './components/UpdateNotice'
import GridLayoutPicker from './components/GridLayoutPicker'
import HuntDropdown from './components/HuntDropdown'
import MarketPanel from './components/MarketPanel'
import CompleteSession from './components/CompleteSession'
import './V8_extra.css'
import './GridDisplay.css'
import AccountTabs from './components/AccountTabs'
import { arrayMove } from '@dnd-kit/sortable'
import MonitorSidebar from './components/MonitorSidebar'
import GameAlertsPanel from './components/GameAlertsPanel'
import AutoMarketPanel from './components/AutoMarketPanel'

import LiveAccountControl from './LiveAccountControl'
import LiveManager from './components/LiveManager'
import LiveDropdown from './components/LiveDropdown'
import { useCallback, useEffect, useRef, useState } from 'react'
import { Radio, LayoutGrid, Moon, Sun, Plus, X, Cpu, MemoryStick, Monitor, Gamepad2, Bell, ExternalLink, Video, ArrowLeft, Maximize2, RefreshCw, RotateCw, Settings, XCircle } from 'lucide-react'
import './V18_polish.css'
import './v2_toolbar.css'
import './SuperPokeidleBrand.css'
import SettingsPanel from './SettingsPanel'

import { UI_SETTINGS_KEY, UI_DEFAULTS, normalizeUiSettings, readUiSettings } from './uiSettings.mjs'
import StreamsDock from './components/StreamsDock'
import EvolutionPanel from './components/EvolutionPanel'


import AccountManager from './components/AccountManager'

const IS_LIVE_WINDOW = new URLSearchParams(window.location.search).get('view') === 'live'
const PERSONAL_BUILD = false // This source tree is the public edition.
const PARTNER_CHANNELS = Object.fromEntries(['Twitch','Kick'].map(platform=>[platform,streamerIdentities.filter(p=>p.id!=='gragolandia'&&p.listed!==false).map(p=>p[platform]).filter(Boolean)]))
const MAX_CHANNELS = 2000
const channelKey = streamChannelKey

function ensurePartnerChannels(existing, accountIds) {
  const clean = normalizeStreamChannels(existing)
  const result = [...clean]
  const keys = new Set(result.map(s => `${s.accountId}:${channelKey(s)}`))
  for (const accountId of [...new Set(accountIds)].filter(id => Number.isInteger(id) && id >= 1 && id <= 4)) {
    for (const [platform, names] of Object.entries(PARTNER_CHANNELS)) {
      for (const name of names) {
        const key = `${accountId}:${platform}:${name.toLowerCase()}`
        if (keys.has(key) || result.length >= MAX_CHANNELS) continue
        keys.add(key)
        result.push({ id: `catalog:${key}`, accountId, platform, name,
          online: null, statusError: 'Aguardando consulta', source: 'lista-inicial' })
      }
    }
  }
  return result.length === clean.length ? clean : result
}

const initialStreams = (() => {
  let accounts = [1]
  let saved = []
  try {
    const ids = JSON.parse(localStorage.getItem('gpokefarm:accounts') || '[1]')
    if (Array.isArray(ids)) accounts = ids
  } catch {}
  try {
    const items = JSON.parse(localStorage.getItem('gpokefarm:stream-channels') || '[]')
    if (Array.isArray(items)) {
      saved = items.filter(s => ['Twitch', 'Kick'].includes(s.platform) &&
        /^[a-z0-9_.-]{2,25}$/i.test(s.name || '')).map(s => ({
          ...s, accountId: [1,2,3,4].includes(Number(s.accountId)) ? Number(s.accountId) : 1,
          online: null, statusError: 'Aguardando consulta', playerOpen: false,
          bonusConfirmed: false, channelPoints: Number.isSafeInteger(s.channelPoints) && s.channelPoints >= 0 ? s.channelPoints : null,
          channelPointsAt: Number.isFinite(s.channelPointsAt) ? s.channelPointsAt : null,
          channelPointsApproximate: s.channelPointsApproximate === true
        })).slice(0, MAX_CHANNELS)
    }
  } catch {}
  return ensurePartnerChannels(saved, accounts)
})()

export default function App() {
  const [uiSettings, setUiSettings] = useState(readUiSettings)
  const dark = uiSettings.darkMode
  const showMetrics = uiSettings.showMetrics
  const showPoints = uiSettings.showPoints
  const saveUiSettings = next => setUiSettings(previous => normalizeUiSettings({ ...previous, ...next }))
  useEffect(() => {
    const timer = window.setTimeout(() => {
      try { localStorage.setItem(UI_SETTINGS_KEY, JSON.stringify(uiSettings)) } catch {}
    }, 150)
    return () => window.clearTimeout(timer)
  }, [uiSettings])
  const [settingsOpen, setSettingsOpen] = useState(false)
  const [toolbarRefreshing, setToolbarRefreshing] = useState(false)
  const [page, setPage] = useState(IS_LIVE_WINDOW ? 'live' : 'home')
  const [gridMode, setGridMode] = useState(false)
  const showSingleAccountToolbar = PERSONAL_BUILD && !IS_LIVE_WINDOW && !gridMode && page === 'home'
  const [pvpStates,setPvpStates]=useState({})
  useEffect(()=>{const bridge=window.chrome?.webview;const receive=e=>{const m=e.data;if(m?.type==='gpokefarm:pvp-state'&&[1,2,3,4].includes(m.accountId)&&m.snapshot)setPvpStates(s=>({...s,[m.accountId]:m.snapshot}));if(m?.type==='gpokefarm:account-reset')setPvpStates(s=>{const next={...s};delete next[m.accountId];return next})};bridge?.addEventListener('message',receive);return()=>bridge?.removeEventListener('message',receive)},[])
  useEffect(()=>{window.chrome?.webview?.postMessage({type:'gpokefarm:pvp-watch',visible:gridMode});return()=>{window.chrome?.webview?.postMessage({type:'gpokefarm:pvp-watch',visible:false})}},[gridMode])

  const [accountZoom,setAccountZoom]=useState({})
  const [borderless,setBorderless]=useState(false)
  useEffect(()=>{const bridge=window.chrome?.webview;const receive=e=>{if(e.data?.type==='gpokefarm:display-settings'){setAccountZoom(e.data.zoom||{});setBorderless(e.data.borderless===true)}};bridge?.addEventListener('message',receive);bridge?.postMessage({type:'gpokefarm:display-settings-get'});return()=>bridge?.removeEventListener('message',receive)},[])
  const changeAccountZoom=(id,value)=>{const percent=Math.max(50,Math.min(150,value));setAccountZoom(z=>({...z,[id]:percent}));window.chrome?.webview?.postMessage({type:'gpokefarm:account-zoom',accountId:id,percent,mode:'grid'})}

  const [gridPickerOpen,setGridPickerOpen]=useState(false)
  const [gridLayout,setGridLayout]=useState(()=>{try{const value=localStorage.getItem('gpokefarm:grid-layout');return ['normal','columns','focus'].includes(value)?value:'normal'}catch{return 'normal'}})
  useExclusivePanel(settingsOpen,()=>setSettingsOpen(false))
  useExclusivePanel(gridPickerOpen,()=>setGridPickerOpen(false))
  const [accounts, setAccounts] = useState(() => {
    try {
      const ids = JSON.parse(localStorage.getItem('gpokefarm:accounts') || '[1]')
      if (Array.isArray(ids)) {
        const valid = [...new Set(ids.filter(id => Number.isInteger(id) && id >= 1 && id <= 4))]
        return (valid.length ? valid : [1]).map(id => ({ id, name: `Conta ${id}` }))
      }
    } catch { /* Configuração inicial ou corrompida. */ }
    return [{ id: 1, name: 'Conta 1' }]
  })
  const [profiles, setProfiles] = useState({})
  const [streamLogins, setStreamLogins] = useState(() => {
    try {
      const data = JSON.parse(localStorage.getItem('gpokefarm:stream-logins') || '{}')
      return data && typeof data === 'object' ? data : {}
    } catch { return {} }
  })
  const [streamBoosts,setStreamBoosts]=useState({})
  useEffect(()=>{const bridge=window.chrome?.webview;const receive=e=>{const m=e.data;
    if(m?.type==='gpokefarm:stream-boosts'&&[1,2,3,4].includes(m.accountId)&&['Twitch','Kick'].includes(m.entry?.platform)){setBonusClock(Date.now());setStreamBoosts(s=>({...s,[m.accountId]:{...s[m.accountId],[m.entry.platform]:m.entry}}));}
    if(m?.type==='gpokefarm:account-reset')setStreamBoosts(s=>{const copy={...s};delete copy[m.accountId];return copy})
  };bridge?.addEventListener('message',receive);bridge?.postMessage({type:'gpokefarm:stream-boosts-get'});return()=>bridge?.removeEventListener('message',receive)},[])
  const [gameBonus, setGameBonus] = useState({})
  const [bonusClock, setBonusClock] = useState(Date.now())
  const [systemMetrics, setSystemMetrics] = useState(null)
  const [browserStates, setBrowserStates] = useState({})
  const [ultraStates,setUltraStates]=useState({}),[ultraBusy,setUltraBusy]=useState(false),[ultraNote,setUltraNote]=useState('')
  const ultraTimer=useRef(null)
  useEffect(()=>{const bridge=window.chrome?.webview;const receive=e=>{
    const m=e.data;if(m?.type==='gpokefarm:ultra-state')setUltraStates(Object.fromEntries((m.states||[]).map(s=>[s.accountId,s.enabled])));
    if(m?.type==='gpokefarm:ultra-result'){clearTimeout(ultraTimer.current);setUltraBusy(false);setUltraStates(previous=>({...previous,...Object.fromEntries((m.results||[]).map(r=>[r.accountId,r.enabled]))}));const errors=(m.results||[]).filter(r=>!r.success);setUltraNote(errors.length?errors.map(r=>`${profiles[r.accountId]?.trainer||'Conta'}: ${r.error||'N\u00e3o aplicado'}`).join(' \u00b7 '):'Ultra atualizado em todas as contas abertas.')}
  };bridge?.addEventListener('message',receive);return()=>{bridge?.removeEventListener('message',receive)}},[profiles])
  useEffect(()=>{if(!gridMode)return;const read=()=>window.chrome?.webview?.postMessage({type:'gpokefarm:ultra-get',accounts:accounts.map(a=>a.id)});read();const timer=setInterval(read,10000);return()=>clearInterval(timer)},[gridMode,accounts])
  const allUltra=accounts.length>0&&accounts.every(a=>ultraStates[a.id]===true)
  const setAllUltra=()=>{if(ultraBusy||!window.chrome?.webview)return;setUltraBusy(true);setUltraNote('');clearTimeout(ultraTimer.current);ultraTimer.current=setTimeout(()=>{setUltraBusy(false);setUltraNote('Aguarde a conex\u00e3o do jogo e tente novamente.')},22000);window.chrome.webview.postMessage({type:'gpokefarm:ultra-set',accounts:accounts.map(a=>a.id),enabled:!allUltra})}
  const reloadAccount=id=>{if(!window.chrome?.webview)return;window.chrome.webview.postMessage({type:'gpokefarm:reload-account',accountId:id})}
  useEffect(()=>()=>clearTimeout(ultraTimer.current),[])

  const [active, setActive] = useState(() => accounts[0]?.id ?? 1)

  const [selectedStreamId, setSelectedStreamId] = useState(null)
  const [liveAccountId, setLiveAccountId] = useState(() => accounts[0]?.id ?? 1)
  const [liveEnabledAccounts, setLiveEnabledAccounts] = useState([1, 2, 3, 4])
  const [liveAccessReady, setLiveAccessReady] = useState(!IS_LIVE_WINDOW || !window.chrome?.webview)
  const [streams, setStreamsRaw] = useState(initialStreams)
  const setStreams = useCallback(next => setStreamsRaw(previous => normalizeStreamChannels(typeof next === 'function' ? next(previous) : next)), [])
  const [channelExclusions,setChannelExclusions]=useState(null)
  useEffect(()=>{const bridge=window.chrome?.webview;const receive=({data:m})=>{if(m?.type==='gpokefarm:live-channel-exclusions')setChannelExclusions(accountExclusions(m))};bridge?.addEventListener('message',receive);bridge?.postMessage({type:'gpokefarm:live-channel-exclusions-get'});return()=>bridge?.removeEventListener('message',receive)},[])

  const [manualLinks, setManualLinks] = useState(() => {
    try { return JSON.parse(localStorage.getItem('gpokefarm:manual-linked') || '{}') || {} }
    catch { return {} }
  })
  const [linkAccount, setLinkAccount] = useState(1)
  const [linkTwitch, setLinkTwitch] = useState('')
  const [linkKick, setLinkKick] = useState('')
  const [streamCheckedAt, setStreamCheckedAt] = useState(null)
  const [liveRefreshResult, setLiveRefreshResult] = useState(null)
  useEffect(() => { const timer = window.setInterval(() => setBonusClock(Date.now()), 30000); return () => clearInterval(timer) }, [])
  const [newChannel, setNewChannel] = useState('')
  const [newPlatform, setNewPlatform] = useState('Twitch')
  const [showOnlyOnline, setShowOnlyOnline] = useState(true)
  // Ultimas leituras persistem por conta/canal; o horario original nao e renovado ao abrir.


  useEffect(() => {
    const bridge = window.chrome?.webview
    if (!bridge) return

    const onBackendMessage = (event) => {
      const data = event.data
      if (data?.type === 'gpokefarm:live-accounts-settings') {
        if (Array.isArray(data.enabledAccounts)) {
          setLiveEnabledAccounts([...new Set(data.enabledAccounts.map(Number)
            .filter(id => Number.isInteger(id) && id >= 1 && id <= 4))].sort((a,b) => a-b))
          setLiveAccessReady(true)
        }
        return
      }
      if (IS_LIVE_WINDOW && data?.type === 'gpokefarm:live-refresh-result') {
        setLiveRefreshResult(data)
        return
      }
      if (IS_LIVE_WINDOW && data?.type === 'gpokefarm:live-metrics') {
        if (data.metrics) setSystemMetrics(data.metrics)
        return
      }
      if (IS_LIVE_WINDOW && data?.type === 'gpokefarm:live-sync' && data.state) {
        const snapshot = data.state
        if (Array.isArray(snapshot.accounts)) setAccounts(snapshot.accounts)
        if (snapshot.profiles) setProfiles(snapshot.profiles)
        if (snapshot.streamLogins) setStreamLogins(snapshot.streamLogins)
        if (snapshot.gameBonus) setGameBonus(snapshot.gameBonus)
        if (Array.isArray(snapshot.streams)) setStreams(snapshot.streams)
        if (snapshot.manualLinks) setManualLinks(snapshot.manualLinks)
        if (snapshot.systemMetrics) setSystemMetrics(snapshot.systemMetrics)
        if (snapshot.streamCheckedAt != null) setStreamCheckedAt(snapshot.streamCheckedAt)
        return
      }
      if (IS_LIVE_WINDOW && data?.type === 'gpokefarm:live-select') {
        if (Number.isInteger(data.accountId)) setLiveAccountId(data.accountId)
        if (data.streamId != null) setSelectedStreamId(data.streamId)
        return
      }
      if (!IS_LIVE_WINDOW && data?.type === 'gpokefarm:live-action') {
        if (data.action === 'add-channel') {
          const { platform, name, accountId } = data
          if (!['Twitch','Kick'].includes(platform) || !/^[a-z0-9_.-]{2,25}$/i.test(name || '') ||
              ![1,2,3,4].includes(Number(accountId))) return
          setStreams(list => list.some(s => s.platform === platform &&
            s.name.toLowerCase() === name.toLowerCase() && Number(s.accountId) === Number(accountId))
            ? list : [...list, { id: `manual:${accountId}:${platform}:${name.toLowerCase()}`,
              platform, name, accountId: Number(accountId), online: null, source: 'manual',
              statusError: 'Aguardando consulta' }])
        } else if (data.action === 'remove-channel') {
          setStreams(list => list.filter(s => !(Number(s.accountId) === Number(data.accountId) &&
            s.platform === data.platform && s.name.toLowerCase() === String(data.name).toLowerCase())))
        } else if (data.action === 'save-links' && [1,2,3,4].includes(Number(data.accountId))) {
          const valid = n => /^[a-z0-9_.-]{2,25}$/i.test(n || '') ? n : null
          setManualLinks(previous => ({ ...previous, [data.accountId]: {
            twitchUser: valid(data.links?.twitchUser), kickUser: valid(data.links?.kickUser)
          } }))
        } else if (data.action === 'grid') {
          setPage('home')
          setGridPickerOpen(true)
        }
        return
      }
      if (!IS_LIVE_WINDOW && data?.type === 'gpokefarm:focus-account') {
        if([1,2,3,4].includes(Number(data.accountId)))setActive(Number(data.accountId))
        setGridMode(false);setPage('home');return
      }
      if (!IS_LIVE_WINDOW && data?.type === 'gpokefarm:open-hunt') {
        window.dispatchEvent(new Event('superpokeidle:toggle-hunt')); return
      }
      if (IS_LIVE_WINDOW) return
      if (data?.type === 'gpokefarm:account-reset') {
        const id = Number(data.accountId)
        if ([1,2,3,4].includes(id)) {
          setProfiles(p => ({ ...p, [id]: { gameLoggedIn: null } }))
          setGameBonus(p => { const next = { ...p }; delete next[id]; return next })
        }
        return
      }
      if (data?.type === 'gpokefarm:stream-login') {
        const id = Number(data.accountId)
        const platform = data.platform
        const username = data.username
        if (![1, 2, 3, 4].includes(id) || !['Twitch', 'Kick'].includes(platform) ||
            !(username == null || /^[A-Za-z0-9_.-]{2,25}$/.test(username))) return
        setStreamLogins(previous => {
          const current = previous[id] || {}
          if ((current[platform] || null) === username) return previous
          const updated = { ...current, [platform]: username }
          return { ...previous, [id]: updated }
        })
        return
      }
      if (data?.type === 'gpokefarm:kick-points' || data?.type === 'gpokefarm:twitch-points') {
        const platform = data.type === 'gpokefarm:twitch-points' ? 'Twitch' : 'Kick'
        const accountId = Number(data.accountId)
        const name = String(data.name || '').toLowerCase()
        const points = data.points
        if (![1,2,3,4].includes(accountId) || !/^[a-z0-9_.-]{2,25}$/.test(name) ||
            !Number.isSafeInteger(points) || points < 0) return
        const observedAt=Number.isSafeInteger(data.observedAt)&&data.observedAt>0&&data.observedAt<=Date.now()+1000?data.observedAt:Date.now()
        setStreams(list => updateStreamPointReading(list,{accountId,platform,name,points,approximate:data.approximate===true,observedAt}))
        return
      }
      if (data?.type === 'gpokefarm:system-metrics') { setSystemMetrics(data); return }
      if (data?.type === 'gpokefarm:browser-state') {
        const id = Number(data.accountId)
        if (Number.isInteger(id) && id >= 1 && id <= 4) {
          setBrowserStates(previous => ({ ...previous, [id]: {
            state: data.state, detail: data.detail ?? ''
          }}))
        }
        return
      }
      if (data?.type === 'gpokefarm:game-bonus-channels') {
        const id = Number(data.accountId)
        if (!Number.isInteger(id) || id < 1 || id > 4 || !['Twitch', 'Kick'].includes(data.platform)) return
        setBonusClock(Date.now())
        const rows = (Array.isArray(data.channels) ? data.channels : []).filter(row =>
          /^[a-z0-9_.-]{2,25}$/i.test(row.name || '')
        ).map(row => ({ name: row.name, online: row.online === true,
          watching: row.watching === true, bonusActivated: row.bonusActivated === true }))
        setGameBonus(previous => ({ ...previous, [id]: { ...(previous[id] || {}),
          [data.platform]: { rows, observedAt: Number(data.observedAt) || Date.now(),
            needsSelectors: data.needsSelectors === true }
        }}))
        setStreams(previous => {
          const existing = new Set(previous.map(s => `${s.accountId}:${channelKey(s)}`))
          const added = rows.filter(s => !existing.has(`${id}:${data.platform}:${s.name.toLowerCase()}`))
            .map(s => ({ id: `pokebonus:${id}:${data.platform}:${s.name.toLowerCase()}`,
              name: s.name, platform: data.platform, accountId: id,
              online: null, statusError: 'Status consultado no jogo', source: 'Bônus PokéIdle' }))
          return added.length ? [...previous, ...added].slice(0, MAX_CHANNELS) : previous
        })
        return
      }
      if (data?.type === 'gpokefarm:stream-status') {
        const statuses = canonicalStatusMap(data.channels || [])
        setStreams(list => {
          let changed = false
          const next = list.map(stream => {
            const status = statuses.get(channelKey(stream))
            if (!status) return stream
            const online = typeof status.online === 'boolean' ? status.online : null
            const title = status.title || null
            const viewers = status.viewers ?? null
            const statusError = status.error || null
            if (online === stream.online && title === (stream.title ?? null) &&
                viewers === (stream.viewers ?? null) && statusError === (stream.statusError ?? null)) return stream
            changed = true
            return { ...stream, online, title, viewers, statusError }
          })
          return changed ? next : list
        })
        setStreamCheckedAt(data.checkedAt || null)
        return
      }
      if (data?.type !== 'gpokefarm:account-status') return
      const id = Number(data.accountId)
      if (!Number.isInteger(id) || id < 1 || id > 4) return
      if (data.gameLoggedIn !== true && data.gameLoggedIn !== false && data.gameLoggedIn !== null) return

      if (Array.isArray(data.discoveredChannels) && data.discoveredChannels.length) {
        setStreams(previous => {
          const existing = new Set(previous.map(s => `${s.accountId}:${channelKey(s)}`))
          const added = data.discoveredChannels
            .filter(s => ['Twitch','Kick'].includes(s.platform) && /^[a-z0-9_.-]{2,25}$/i.test(s.name || ''))
            .filter(s => !existing.has(`${id}:${channelKey(s)}`))
            .map(s => ({ id: `${channelKey(s)}:${id}`, name: s.name, platform: s.platform,
              accountId: id, online: null, statusError: 'Aguardando consulta',
              playerOpen: false, bonusConfirmed: false, channelPoints: null, source: 'PokéIdle' }))
          return added.length ? [...previous, ...added].slice(0, MAX_CHANNELS) : previous
        })
      }
      setProfiles(previous => {
        const nextProfile = {
          gameLoggedIn: data.gameLoggedIn,
          trainer: typeof data.trainer === 'string' ? data.trainer : null,
          trainerLevel: Number.isFinite(data.trainerLevel) ? data.trainerLevel : null,
          pokemon: typeof data.pokemon === 'string' ? data.pokemon : null,
          pokemonLevel: Number.isFinite(data.pokemonLevel) ? data.pokemonLevel : null,
          twitchUser: typeof data.twitchUser === 'string' ? data.twitchUser : null,
          kickUser: typeof data.kickUser === 'string' ? data.kickUser : null,
          twitchBonus: typeof data.twitchBonus === 'string' ? data.twitchBonus : null,
          kickBonusActive: data.kickBonusActive === true,
        }
        const oldProfile = previous[id]
        if (oldProfile && Object.keys(nextProfile).every(key => oldProfile[key] === nextProfile[key])) return previous
        return { ...previous, [id]: nextProfile }
      })
    }
    bridge.addEventListener('message', onBackendMessage)
    bridge.postMessage(IS_LIVE_WINDOW ? 'gpokefarm:live-window-ready' : 'gpokefarm:ready')
    return () => bridge.removeEventListener('message', onBackendMessage)
  }, [])


  useEffect(() => {
    if (IS_LIVE_WINDOW || !window.chrome?.webview) return
    const timer = window.setTimeout(() => {
      window.chrome?.webview?.postMessage({ type: 'gpokefarm:streams-refresh' })
    }, 2500)
    return () => window.clearTimeout(timer)
  }, [])

  useEffect(() => {
    if (IS_LIVE_WINDOW) return
    window.chrome?.webview?.postMessage({ type: 'gpokefarm:live-sync',
      state: { accounts, profiles, streamLogins, gameBonus, streams, manualLinks, streamCheckedAt } })
  }, [accounts, profiles, streamLogins, gameBonus, streams, manualLinks, streamCheckedAt])

  useEffect(() => {
    if (IS_LIVE_WINDOW || !systemMetrics) return
    window.chrome?.webview?.postMessage({ type: 'gpokefarm:live-metrics', metrics: systemMetrics })
  }, [systemMetrics])

  useEffect(() => {
    if (IS_LIVE_WINDOW) return
    try {
      localStorage.setItem('gpokefarm:stream-channels', JSON.stringify(streams.map(s => ({
        id: s.id, name: s.name, platform: s.platform, accountId: s.accountId, source: s.source || 'manual',
        channelPoints: Number.isSafeInteger(s.channelPoints) && s.channelPoints >= 0 ? s.channelPoints : null,
        channelPointsAt: Number.isFinite(s.channelPointsAt) ? s.channelPointsAt : null,
        channelPointsApproximate: s.channelPointsApproximate === true
      }))))
    } catch {}
  }, [streams])
  // v2.3: os cards "Twitch online" e "Kick online" contam canais únicos,
  // e não a quantidade de contas que assiste ao mesmo streamer. Mantemos a
  // lista de cada conta sem alterações.
  const uniqueOnlineSignature = [...new Set(streams.filter(s => s.online === true)
    .map(s => `${s.platform}:${String(s.name).toLowerCase()}`))].sort().join('|')
  useEffect(() => {
    if (IS_LIVE_WINDOW) return
    const totals = { Twitch: 0, Kick: 0 }
    for (const entry of uniqueOnlineSignature.split('|').filter(Boolean)) {
      if (entry.startsWith('Twitch:')) totals.Twitch++
      if (entry.startsWith('Kick:')) totals.Kick++
    }
    let observer
    const apply = () => {
      const panel = document.querySelector('.gm-monitor')
      if (!panel) return
      for (const item of panel.querySelectorAll('.gm-summary-row')) {
        const label = item.querySelector('span')?.textContent?.trim()
        const count = item.querySelector('strong')
        if (count && (label === 'Twitch online' || label === 'Kick online')) {
          const expected = String(totals[label.split(' ')[0]])
          if (count.textContent !== expected) count.textContent = expected
        }
      }
    }
    const start = window.setTimeout(() => {
      const panel = document.querySelector('.gm-monitor')
      if (panel) {
        observer = new MutationObserver(apply)
        observer.observe(panel, { subtree: true, childList: true, characterData: true })
      }
      apply()
    }, 100)
    return () => { window.clearTimeout(start); observer?.disconnect() }
  }, [uniqueOnlineSignature, page])

  const kickPointsSignature = streams.filter(s => s.platform === 'Kick' &&
    Number.isSafeInteger(s.channelPoints) && s.channelPoints >= 0 &&
    Date.now() - Number(s.channelPointsAt) < 24 * 60 * 60 * 1000)
    .map(s => `${s.accountId}:${s.name.toLowerCase()}:${s.channelPoints}`).sort().join('|')
  useEffect(() => {
    if (IS_LIVE_WINDOW || !kickPointsSignature) return
    const balances = streams.filter(s => s.platform === 'Kick' &&
      Number.isSafeInteger(s.channelPoints) && s.channelPoints >= 0 &&
      Date.now() - Number(s.channelPointsAt) < 24 * 60 * 60 * 1000)
      .map(s => ({ accountId: Number(s.accountId), name: s.name,
        points: s.channelPoints }))
    window.chrome?.webview?.postMessage({ type: 'gpokefarm:kick-points-cache', balances })
  }, [kickPointsSignature])
  useEffect(() => {
    if (IS_LIVE_WINDOW) return
    try { localStorage.setItem('gpokefarm:stream-logins', JSON.stringify(streamLogins)) } catch {}
  }, [streamLogins])
  const channelSignature = [...new Set(streams.map(channelKey))].sort().join('|')
  useEffect(() => {
    if (IS_LIVE_WINDOW) return
    const unique = new Map(streams.map(s => [channelKey(s), { platform: s.platform, name: s.name }]))
    window.chrome?.webview?.postMessage({ type: 'gpokefarm:channels-set',
      channels: [...unique.values()] })
  }, [channelSignature]) // Não reenviar ao receber cada atualização de status.
  useEffect(() => {
    if (IS_LIVE_WINDOW) return
    try { localStorage.setItem('gpokefarm:manual-linked', JSON.stringify(manualLinks)) } catch {}
  }, [manualLinks])
  useEffect(() => {
    setLinkTwitch(manualLinks[linkAccount]?.twitchUser || '')
    setLinkKick(manualLinks[linkAccount]?.kickUser || '')
  }, [linkAccount, manualLinks])

  useEffect(() => {
    if (IS_LIVE_WINDOW) return
    const bridge = window.chrome?.webview
    if (!bridge) return
    let previous = ''
    const publishSlots = () => {
      const slots = [...document.querySelectorAll('[data-pokemon-account-id]')]
        .map(element => {
          const id = Number(element.dataset.pokemonAccountId)
          const rect = element.getBoundingClientRect()
          const style = window.getComputedStyle(element)
          if (!Number.isInteger(id) || id < 1 || id > 4 ||
              style.display === 'none' || style.visibility === 'hidden' ||
              rect.width < 120 || rect.height < 100 ||
              rect.right <= 0 || rect.bottom <= 0 ||
              rect.left >= window.innerWidth || rect.top >= window.innerHeight) return null
          return {
            account: id,
            x: Math.round(rect.left), y: Math.round(rect.top),
            width: Math.round(rect.width), height: Math.round(rect.height)
          }
        }).filter(Boolean)
      const payload = {
        type: 'gpokefarm:game-slots', slots, gridMode, accounts:accounts.map(a=>Number(a.id)),
        viewportWidth: window.innerWidth, viewportHeight: window.innerHeight
      }
      const serialized = JSON.stringify(payload)
      if (serialized !== previous) {
        previous = serialized
        bridge.postMessage(payload)
      }
    }
    const observer = new ResizeObserver(publishSlots)
    document.querySelectorAll('[data-pokemon-account-id]').forEach(el => observer.observe(el))
    const interval = window.setInterval(publishSlots, 1200)
    window.addEventListener('resize', publishSlots)
    window.addEventListener('scroll', publishSlots, true)
    publishSlots()
    return () => {
      observer.disconnect()
      window.clearInterval(interval)
      window.removeEventListener('resize', publishSlots)
      window.removeEventListener('scroll', publishSlots, true)
    }
  }, [page, gridMode, gridLayout, active, accounts])

  const reorderAccounts = (fromId, toId) => setAccounts(list => {
    const from = list.findIndex(a => a.id === fromId)
    const to = list.findIndex(a => a.id === toId)
    return from < 0 || to < 0 ? list : arrayMove(list, from, to)
  })
  const mergedProfiles = Object.fromEntries(accounts.map(a => [a.id, {
    ...profiles[a.id],
    twitchUser: streamLogins[a.id]?.Twitch || profiles[a.id]?.twitchUser || manualLinks[a.id]?.twitchUser || null,
    kickUser: streamLogins[a.id]?.Kick || profiles[a.id]?.kickUser || manualLinks[a.id]?.kickUser || null,
    twitchUserFromBrowser: !!streamLogins[a.id]?.Twitch,
    kickUserFromBrowser: !!streamLogins[a.id]?.Kick,
    twitchUserManual: !profiles[a.id]?.twitchUser && !!manualLinks[a.id]?.twitchUser,
    kickUserManual: !profiles[a.id]?.kickUser && !!manualLinks[a.id]?.kickUser,
  }]))
  const accountTitle = (a) => mergedProfiles[a.id]?.trainer?.trim() || `Conta ${a.id}`
  const accountLevel = (a) => Number.isFinite(mergedProfiles[a.id]?.trainerLevel) ? `Lv ${mergedProfiles[a.id].trainerLevel}` :
    mergedProfiles[a.id]?.gameLoggedIn === false ? 'Não logado' : 'Verificando…'

  useEffect(() => {
    if (IS_LIVE_WINDOW) return
    setStreams(previous => ensurePartnerChannels(previous, accounts.map(a => a.id)))
  }, [accounts])

  useEffect(() => {
    if (IS_LIVE_WINDOW) return
    try { localStorage.setItem('gpokefarm:accounts', JSON.stringify(accounts.map(a => a.id))) } catch {}
  }, [accounts])

  const addAccount = () => {
    if (accounts.length >= 4) return
    const id = [1, 2, 3, 4].find(n => !accounts.some(a => a.id === n))
    setAccounts(list => [...list, { id, name: `Conta ${id}` }])
    setActive(id)
  }
  const removeAccount = (id) => {
    const rest = accounts.filter(a => a.id !== id)
    setAccounts(rest)
    if (active === id) setActive(rest[0]?.id ?? null)
    setProfiles(p => { const next = { ...p }; delete next[id]; return next })
    setStreamLogins(p => { const next = { ...p }; delete next[id]; return next })
    window.chrome?.webview?.postMessage({ type: 'gpokefarm:close-account', accountId: id })
  }
  const addChannel = (e) => {
    e.preventDefault()
    const raw = newChannel.trim()
    const name = raw.replace(/^https?:\/\/(?:www\.)?(?:twitch\.tv|kick\.com)\//i, '').split(/[/?#]/)[0].replace(/^@/, '')
    if (!/^[a-z0-9_.-]{2,25}$/i.test(name)) return
    setStreams(list => list.some(s => s.platform === newPlatform && s.name.toLowerCase() === name.toLowerCase())
      ? list : [...list, { id: Date.now(), name, platform: newPlatform, accountId: active,
        online: null, playerOpen: false, bonusConfirmed: false, channelPoints: null, source: 'manual' }])
    setNewChannel('')
  }
  const openStreamInManager = (id) => {
    const channel = streams.find(s => String(s.id) === String(id))
    if (channel?.accountId) setLiveAccountId(Number(channel.accountId))
    setSelectedStreamId(id)
    setGridMode(false)
    if (window.chrome?.webview) {
      window.chrome.webview.postMessage({ type: 'gpokefarm:open-native-channel',accountId:channel?.accountId,platform:channel?.platform,name:channel?.name })
    } else setPage('live')
  }
  const playerUrl = (stream) => {
    if (!stream || !/^[a-z0-9_.-]{2,25}$/i.test(stream.name)) return null
    if (stream.platform === 'Kick')
      return `https://player.kick.com/${encodeURIComponent(stream.name)}?autoplay=false&muted=true`
    if (stream.platform !== 'Twitch') return null
    const parent = window.location.hostname
    if (!/^[a-z0-9.-]+$/i.test(parent)) return null
    return `https://player.twitch.tv/?channel=${encodeURIComponent(stream.name)}&parent=${encodeURIComponent(parent)}&autoplay=false&muted=true`
  }
  const refreshChannels = () => {
    if (!window.chrome?.webview) return
    setToolbarRefreshing(true)
    window.chrome.webview.postMessage(IS_LIVE_WINDOW
      ? { type: 'gpokefarm:live-action', action: 'refresh' }
      : { type: 'gpokefarm:streams-refresh' })
  }
  useEffect(() => {
    if (!toolbarRefreshing) return
    const id = window.setTimeout(() => setToolbarRefreshing(false), 3000)
    return () => window.clearTimeout(id)
  }, [toolbarRefreshing])
  const enterGridMode = () => setGridPickerOpen(true)
  const chooseGridLayout = layout => {setGridLayout(layout);try{localStorage.setItem('gpokefarm:grid-layout',layout)}catch{};setGridPickerOpen(false);setPage('home');setGridMode(true)}
  const exitGridMode = () => { setGridMode(false); setPage('home') }
  const openAccountNormal = (id) => { setActive(id); exitGridMode() }
  const huntControl = (<HuntDropdown accounts={accounts} activeAccount={IS_LIVE_WINDOW ? liveAccountId : active} profiles={mergedProfiles}
            onOpenGame={id => {
              if(IS_LIVE_WINDOW) window.chrome?.webview?.postMessage({type:'gpokefarm:live-action',action:'hunt-game',accountId:id})
              else {setActive(id);setGridMode(false);setPage('home')}
            }}/>)
  const evoControl = <EvolutionPanel/>
  const navigationLinks = (<div className="main-links">
    <button title="Início" className={`nav-pill ${page==='home'?'selected':''}`} onClick={()=>IS_LIVE_WINDOW&&window.chrome?.webview?window.chrome.webview.postMessage({type:'gpokefarm:live-action',action:'hide'}):(setGridMode(false),setPage('home'))}><HubIcon name="home"/><span>Início</span></button>
    {!IS_LIVE_WINDOW ? <FunctionsMenu>
      {huntControl}
      <LiveDropdown onActivate={()=>window.chrome?.webview?.postMessage({type:'gpokefarm:start-live-session',accountOrder:accounts.map(a=>a.id)})} accounts={accounts} profiles={mergedProfiles} enabledAccounts={liveEnabledAccounts} ready={liveAccessReady} streams={streams} onRefresh={refreshChannels} onChange={ids=>window.chrome?.webview?.postMessage({type:'gpokefarm:live-accounts-set',enabledAccounts:ids})} onOpen={(accountId,platform)=>window.chrome?.webview?.postMessage({type:'gpokefarm:open-live-platform',accountId,platform})}/>
      <button className="nav-pill session-nav" title="Sessão Completa" onClick={()=>{window.dispatchEvent(new CustomEvent('superpokeidle:panel-open',{detail:'session'}));setGridMode(false);setPage('session')}}><HubIcon name="team"/><span>Sessão Completa</span></button>
      <AutoMarketPanel accounts={accounts} activeAccount={active}/>
      {/* Private-edition panel excluded from the public source. */}
      {evoControl}
      {/* Private-edition panel excluded from the public source. */}
      <MarketPanel accounts={accounts} activeAccount={active} profiles={mergedProfiles} label="Precificador do Pokémon"/>
    </FunctionsMenu> : <>{huntControl}<LiveDropdown onActivate={()=>window.chrome?.webview?.postMessage({type:'gpokefarm:start-live-session',accountOrder:accounts.map(a=>a.id)})} accounts={accounts} profiles={mergedProfiles} enabledAccounts={liveEnabledAccounts} ready={liveAccessReady} streams={streams} onRefresh={refreshChannels} onChange={ids=>window.chrome?.webview?.postMessage({type:'gpokefarm:live-accounts-set',enabledAccounts:ids})} onOpen={(accountId,platform)=>window.chrome?.webview?.postMessage({type:'gpokefarm:open-live-platform',accountId,platform})}/></>}
  </div>)
  return (
    <div className={`app copper-theme ${dark ? 'dark' : 'light'} ${gridMode ? 'grid-view' : ''} ${IS_LIVE_WINDOW ? 'live-detached' : ''} ${!showPoints ? 'super-hide-stream-points' : ''} ${!uiSettings.toolbarLabels ? 'toolbar-icons-only' : ''} ${!IS_LIVE_WINDOW && !gridMode ? 'compact-hub' : ''}`}>
      {!IS_LIVE_WINDOW&&<UpdateNotice/>}
      {<>
      <nav className="main-nav" aria-label="Navegação principal">
        {(gridMode || IS_LIVE_WINDOW) && navigationLinks}
        <div className="gpm-top-tools" role="group" aria-label="Ferramentas">
          {!IS_LIVE_WINDOW&&<GameAlertsPanel/>}
          <button type="button" className="gpm-top-tool" onClick={() => IS_LIVE_WINDOW && window.chrome?.webview ? window.chrome.webview.postMessage({ type: 'gpokefarm:live-action', action: 'grid' }) : enterGridMode()} title="Mostrar contas em grade"><LayoutGrid size={16}/><span>Modo grade</span></button>
          {!IS_LIVE_WINDOW && <button type="button" className="gpm-top-tool"
            disabled={gridMode?accounts.length===0||accounts.every(a=>browserStates[a.id]?.state==='loading'):active == null || browserStates[active]?.state === 'loading'}
            onClick={() => {
              if(gridMode){window.chrome?.webview?.postMessage({type:'gpokefarm:reload-accounts',accounts:accounts.map(a=>a.id)})}
              else if(active)reloadAccount(active)
            }} title={gridMode?'Recarregar todas as contas da grade':'Recarregar apenas a conta selecionada'}>
            <RefreshCw size={16} className={browserStates[active]?.state === 'loading' ? 'gpm-spin' : ''}/><span>{gridMode?'Recarregar todas':'Recarregar jogo'}</span>
          </button>}
          {!IS_LIVE_WINDOW&&<button type="button" className="gpm-top-tool" aria-pressed={borderless} title="Alternar tela sem bordas (F11)" onClick={()=>window.chrome?.webview?.postMessage({type:'gpokefarm:toggle-borderless'})}><Maximize2 size={16}/><span>{borderless?'Restaurar janela':'Sem bordas'}</span></button>}
          {!IS_LIVE_WINDOW&&<AccountManager accounts={accounts} profiles={mergedProfiles} onAdd={addAccount}
            onRole={(id,position)=>{setAccounts(list=>{const from=list.findIndex(a=>a.id===id);return from<0||position<0||position>=list.length?list:arrayMove(list,from,position)});if(position===0)setActive(id)}}
            onLogout={id=>{setActive(id);setGridMode(false);setPage('home');window.chrome?.webview?.postMessage({type:'gpokefarm:logout-account',accountId:id})}}/>}
          <button type="button" className="gpm-top-tool" onClick={() => setSettingsOpen(true)} title="Configurações"><Settings size={16}/><span>Configurações</span></button>
        </div>
        {(gridMode||IS_LIVE_WINDOW)&&showMetrics&&<div className="grid-metrics"><Cpu size={12}/>{systemMetrics?.cpu==null?'?':`${Math.round(systemMetrics.cpu)}%`}<Monitor size={12}/>{systemMetrics?.gpu==null?'?':`~${Math.round(systemMetrics.gpu)}%`}<MemoryStick size={12}/>{systemMetrics?.ramUsedGb==null?'?':`${systemMetrics.ramUsedGb.toFixed(1)} GB`}</div>}
      </nav></>}

        {!IS_LIVE_WINDOW && <aside className="account-rail" aria-label="Contas e ferramentas" style={gridMode?{display:'none'}:undefined}>
          {navigationLinks}
          <div className="account-rail-heading">CONTAS <span>{accounts.length}/4</span></div>
          <AccountTabs accounts={accounts} profiles={mergedProfiles} active={active}
            onActive={id => { setActive(id); setPage('home') }} onRemove={removeAccount} onAdd={addAccount} onReorder={reorderAccounts}/>
        {showMetrics && <div className="system-metrics rail-metrics" aria-label="Uso do computador"><span title="Uso total da CPU do Windows"><Cpu size={13}/> CPU <b>{systemMetrics?.cpu == null ? 'N/D' : `${Math.round(systemMetrics.cpu)}%`}</b></span><span title="Uso aproximado por motores de GPU; N/D quando indisponível"><Monitor size={13}/> GPU <b>{systemMetrics?.gpu == null ? 'N/D' : `~${Math.round(systemMetrics.gpu)}%`}</b></span><span title="RAM física do computador em uso"><MemoryStick size={13}/> RAM <b>{systemMetrics?.ramUsedGb == null ? 'N/D' : `${systemMetrics.ramUsedGb.toFixed(1)}/${systemMetrics.ramTotalGb.toFixed(1)} GB`}</b></span></div>}
          <MobileAccess/>
        </aside>}


      {page === 'home' && <div className={`home-shell ${gridMode ? 'home-shell-grid' : ''}`}>
        <div className={`workspace ${gridMode ? 'workspace-grid-mode' : ''}`}>
          <main className={gridMode ? 'grid-game-area' : 'game-viewport'} data-pokemon-account-id={!gridMode && !showSingleAccountToolbar && active != null ? active : undefined}>
            {gridMode ? <>
              <div className="floating-grid-toolbar" role="toolbar" aria-label="Controle do modo grade">
                <span className="grid-toolbar-title"><LayoutGrid size={16}/> Modo grade <small>{accounts.length}/4</small></span>
                <button type="button" className="grid-ultra-toggle" aria-pressed={allUltra} disabled={ultraBusy||!accounts.length||!window.chrome?.webview} title={allUltra?'Desativar Ultra de todas as contas abertas':'Ativar Ultra de todas as contas abertas'} onClick={setAllUltra}><Moon size={14}/><span>{ultraBusy?'Aplicando...':'Ultra'}</span></button><span className="grid-toolbar-divider" /><button type="button" className="change-grid-layout" title="Alterar layout da grade" onClick={enterGridMode}><LayoutGrid size={14}/><span>Alterar layout</span></button>
                <button type="button" onClick={exitGridMode} title="Sair do modo grade" className="exit-grid-btn"><ArrowLeft size={15}/> Sair do modo grade</button>
              </div>
              {ultraNote&&<div className="grid-action-note" role="status">{ultraNote}<button title="Fechar aviso" onClick={()=>setUltraNote('')}><X size={12}/></button></div>}
              {accounts.length ? <div className={`pokemon-grid pokemon-grid-count-${accounts.length} layout-${gridLayout}`}>
                {(gridLayout==='focus'?[...accounts.filter(a=>a.id===active),...accounts.filter(a=>a.id!==active)]:accounts).map(account => <section className="pokemon-grid-card" data-account-id={account.id} key={account.id} aria-label={`Pokémon — ${accountTitle(account)}`}>
                  <div className="pokemon-grid-card-header">
                    <div className="pokemon-grid-account-title"><span className={`online-dot ${mergedProfiles[account.id]?.gameLoggedIn ? '' : 'not-logged'}`} /><strong>{accountTitle(account)}</strong><small>{accountLevel(account)}</small></div>
                    <button type="button" className="grid-reload-account" title={`Recarregar somente ${accountTitle(account)}`} aria-label={`Recarregar somente ${accountTitle(account)}`} disabled={browserStates[account.id]?.state==='loading'} onClick={()=>reloadAccount(account.id)}><RefreshCw size={13} className={browserStates[account.id]?.state==='loading'?'gpm-spin':''}/></button><GridPvpBadge snapshot={pvpStates[account.id]}/><div className="grid-zoom" role="group" aria-label={`Zoom da conta ${account.id}`}><button type="button" aria-label={`Diminuir zoom da conta ${account.id}`} disabled={(accountZoom[account.id]??100)<=50} onClick={()=>changeAccountZoom(account.id,(accountZoom[account.id]??100)-10)}>-</button><button type="button" className="grid-zoom-reset" title="Restaurar zoom para 100%" onClick={()=>changeAccountZoom(account.id,100)}>{accountZoom[account.id]??100}%</button><button type="button" aria-label={`Aumentar zoom da conta ${account.id}`} disabled={(accountZoom[account.id]??100)>=150} onClick={()=>changeAccountZoom(account.id,(accountZoom[account.id]??100)+10)}>+</button></div>
                    <button type="button" className="grid-open-account" title={`Abrir ${account.name} no modo normal`} onClick={() => openAccountNormal(account.id)}><Maximize2 size={14}/><span>Abrir</span></button>
                  </div>
                  <div className="pokemon-grid-game-surface" data-pokemon-account-id={account.id}>
                    <Gamepad2 size={33}/>
                    <strong>PokéIdle — {accountTitle(account)}</strong>
                    <span>{browserStates[account.id]?.state === 'error'
                      ? 'Falha ao carregar a sessão'
                      : 'Preparando navegador integrado...'}</span>
                  </div>
                </section>)}
              </div> : <div className="pokemon-grid-empty">Nenhuma conta adicionada. Volte ao modo normal para criar uma conta.</div>}
            </> : <>
              {/* Private account toolbar excluded. */}
              <div className="single-account-surface" data-pokemon-account-id={showSingleAccountToolbar && active != null ? active : undefined}>
              <div className="game-placeholder">
              <div className="placeholder-logo"><Gamepad2 size={38}/></div>
              <h2>{active ? `PokéIdle — ${accountTitle(accounts.find(a => a.id === active) || {id: active})}` : 'Nenhuma conta aberta'}</h2>
              <p>{!window.chrome?.webview
                  ? 'Prévia visual: abra o aplicativo Windows para carregar o Pokémon.'
                  : browserStates[active]?.state === 'error'
                    ? `Falha ao abrir o jogo: ${browserStates[active]?.detail || 'erro desconhecido'}`
                    : 'Preparando o navegador da conta selecionada...'}</p>
              <div className="placeholder-browser"><span className="blink-point"/>
                {browserStates[active]?.state === 'ready' ? 'Jogo carregado no navegador integrado' :
                 browserStates[active]?.state === 'error' ? 'Falha de carregamento' :
                 window.chrome?.webview ? 'Conectando ao WebView2...' : 'Modo prévia (sem Windows)'}
              </div>
              </div>
              </div>
            </>}
          </main>
          <StreamsDock settings={uiSettings} onChange={saveUiSettings}><MonitorSidebar excludedChannels={channelExclusions} accounts={accounts} enabledAccounts={liveEnabledAccounts} profiles={mergedProfiles} browserStates={browserStates} streamBoosts={streamBoosts} streams={streams} streamCheckedAt={streamCheckedAt} gameBonus={gameBonus} bonusClock={bonusClock} onOpenStream={openStreamInManager} onOpenKickRewards={(stream) => window.chrome?.webview?.postMessage({ type: 'gpokefarm:open-native-channel', accountId: Number(stream.accountId), platform: 'Kick', name: stream.name })} /></StreamsDock>
        </div>
      </div>}

      {!IS_LIVE_WINDOW&&page==='session'&&<CompleteSession accounts={accounts} profiles={mergedProfiles} onBack={()=>setPage('home')} onOpen={id=>{setActive(id);setPage('home')}}/>}

      {gridPickerOpen && <GridLayoutPicker onChoose={chooseGridLayout} onClose={()=>setGridPickerOpen(false)}/>}
      {settingsOpen && <SettingsPanel
        values={uiSettings}
        onClose={() => setSettingsOpen(false)}
        onSave={next => { saveUiSettings(next); setSettingsOpen(false) }}
        onReset={() => { saveUiSettings(UI_DEFAULTS); setSettingsOpen(false) }}
        canRefresh={Boolean(window.chrome?.webview)}
        onRefresh={refreshChannels}
      />}
      {(IS_LIVE_WINDOW || (page === 'live' && !window.chrome?.webview)) && <>
        {IS_LIVE_WINDOW && liveAccountId === (accounts[0]?.id ?? 1) &&
          <LiveAccountControl accounts={accounts} profiles={mergedProfiles}
            enabledAccounts={liveEnabledAccounts} ready={liveAccessReady}
            onChange={ids => {
              if (!liveAccessReady) return
              window.chrome?.webview?.postMessage({ type: 'gpokefarm:live-accounts-set', enabledAccounts: ids })
              // O C# devolve os valores aplicados; nao antecipar sucesso na interface.
            }} />}
        <LiveManager
        accounts={accounts}
        profiles={mergedProfiles}
        gameBonus={gameBonus}
        streams={channelExclusions?streams.filter(s=>!channelExclusions[s.accountId]?.has(`${s.platform}:${s.name.toLowerCase()}`)):window.chrome?.webview?[]:streams}
        streamCheckedAt={streamCheckedAt}
        manualLinks={manualLinks}
        selectedStreamId={selectedStreamId}
        refreshResult={liveRefreshResult}
        initialAccountId={liveAccountId}
        onChangeAccount={setLiveAccountId}
        onRefresh={(requestId) => window.chrome?.webview?.postMessage({
          type: IS_LIVE_WINDOW ? 'gpokefarm:live-action' : 'gpokefarm:streams-refresh',
          ...(IS_LIVE_WINDOW ? { action: 'refresh', requestId } : {}) })}
        onAddChannel={({ platform, name, accountId }) => {
          if (IS_LIVE_WINDOW && window.chrome?.webview) {
            window.chrome.webview.postMessage({ type: 'gpokefarm:live-action', action: 'add-channel', platform, name, accountId })
            return
          }
          setStreams(list => {
          const exists = list.some(s => s.platform === platform && s.name.toLowerCase() === name.toLowerCase() && Number(s.accountId) === accountId)
          return exists ? list : [...list, { id: `manual:${accountId}:${platform}:${name.toLowerCase()}`,
            name, platform, accountId, online: null, source: 'manual', statusError: 'Aguardando consulta' }]
          })
        }}
        onRemoveChannel={channel => {
          if (IS_LIVE_WINDOW && window.chrome?.webview) {
            window.chrome.webview.postMessage({ type: 'gpokefarm:live-action', action: 'remove-channel',
              platform: channel.platform, name: channel.name, accountId: channel.accountId })
          } else setStreams(list => list.filter(s => !(Number(s.accountId) === Number(channel.accountId) &&
            s.platform === channel.platform && s.name.toLowerCase() === channel.name.toLowerCase())))
        }}
        onSaveLinks={(accountId, links) => {
          if (IS_LIVE_WINDOW && window.chrome?.webview)
            window.chrome.webview.postMessage({ type: 'gpokefarm:live-action', action: 'save-links', accountId, links })
          else setManualLinks(previous => ({ ...previous, [accountId]: links }))
        }}
      /></>}
    </div>
  )
}
