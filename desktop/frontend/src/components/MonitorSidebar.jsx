import StreamChannelList from './StreamChannelList'
import { completeKickRoster, isKickRosterChannel, completeTwitchRoster, isTwitchRosterChannel } from '../kickRoster.mjs'
import PlatformBoosts from './PlatformBoosts'
import { LockKeyhole, LoaderCircle } from 'lucide-react'
import './MonitorSidebar.css'

function Badge({ platform }) {
  return <span className={`gm-platform ${platform === 'Twitch' ? 'tw' : 'kick'}`}>
    {platform === 'Twitch' ? 'TW' : 'KICK'}
  </span>
}

function SummaryRow({ label, value }) {
  return <div className="gm-summary-row"><span>{label}</span><strong>{value}</strong></div>
}

function AccountStreamCard({ account, streams=[],gameBonus,bonusClock, streamBoosts,excludedChannels,onOpenStream,onOpenKickRewards }) {
  const profile = account.profile ?? { gameLoggedIn: null, twitchUser: null, kickUser: null }
  const channelList=platform=>{
    const rows=streams.filter(s=>Number(s.accountId)===Number(account.id)&&s.platform===platform)
    const snapshot=gameBonus?.[account.id]?.[platform]
    if(snapshot&&bonusClock>=snapshot.observedAt&&bonusClock-snapshot.observedAt<90000){
      for(const row of snapshot.rows||[]){if(!row.online||!row.name)continue;const existing=rows.find(s=>s.name.toLowerCase()===row.name.toLowerCase());if(existing){if(existing.online==null)rows[rows.indexOf(existing)]={...existing,online:true}}else rows.push({...row,accountId:account.id,platform,online:true})}
    }
    if(platform==='Kick')return completeKickRoster(rows,account.id,excludedChannels?.[account.id])
    return completeTwitchRoster(rows,account.id,excludedChannels?.[account.id])
  }
  return <article className="gm-account-card">
    <div className="gm-account-heading">
      <i className={`gm-status-dot ${profile.gameLoggedIn ? 'connected' : 'disconnected'}`} />
      <strong>{profile.trainer || `Conta ${account.id}`}</strong>
      <span>{profile.gameLoggedIn === true ? (profile.trainerLevel != null ? `Lv ${profile.trainerLevel}` : 'Nível não identificado') : profile.gameLoggedIn === false ? 'Não logado' : 'Verificando sessão'}</span>
    </div>
    {profile.gameLoggedIn ? <>
      <p className="gm-pokemon"><b>{profile.pokemon || 'Pokémon não identificado'}</b>{profile.pokemonLevel != null ? ` · Lv ${profile.pokemonLevel}` : ''}</p>
    </> : <>
      <p className="gm-pokemon gm-muted">{profile.gameLoggedIn === false ? 'Aguardando login no PokéIdle' : 'Verificando conta e carregando...'}</p>
    </>}

    <div className="gm-platform-block">
      <div className="gm-platform-header"><Badge platform="Twitch"/><span title={profile.twitchUserFromBrowser ? 'Login identificado no navegador do Live Manager (não confirma o vínculo no PokéIdle)' : 'Nome exibido no jogo ou informado nas configurações'}>{profile.twitchUser || (profile.gameLoggedIn === false ? 'Não logado' : 'Nick não identificado')}</span></div>
      <PlatformBoosts entry={streamBoosts?.[account.id]?.Twitch} now={bonusClock} platform="Twitch"/>
      <StreamChannelList accountId={account.id} platform="Twitch" streams={channelList('Twitch')} onOpenStream={onOpenStream} onOpenKickRewards={onOpenKickRewards}/>
    </div>

    <div className="gm-platform-block">
      <div className="gm-platform-header"><Badge platform="Kick"/><span title={profile.kickUserFromBrowser ? 'Login identificado no navegador do Live Manager (não confirma o vínculo no PokéIdle)' : 'Nome exibido no jogo ou informado nas configurações'}>{profile.kickUser || (profile.gameLoggedIn === false ? 'Não logado' : 'Nick não identificado')}</span></div>
      <PlatformBoosts entry={streamBoosts?.[account.id]?.Kick} now={bonusClock} platform="Kick"/>
      <StreamChannelList accountId={account.id} platform="Kick" streams={channelList('Kick')} onOpenStream={onOpenStream} onOpenKickRewards={onOpenKickRewards}/>
    </div>
  </article>
}

function StreamsPanel({ accounts, profiles, streams, onOpenStream, onOpenKickRewards, gameBonus, bonusClock, streamBoosts, streamCheckedAt, excludedChannels }) {
  const availableStreams = streams.filter(s => !excludedChannels?.[s.accountId]?.has(`${s.platform}:${s.name.toLowerCase()}`))
  const online = availableStreams.filter(s => s.online === true)
  const awaiting = availableStreams.filter(s => s.online == null)
  const failed = awaiting.filter(s => s.statusError &&
    !/^(?:Aguardando consulta|Status consultado no jogo)$/i.test(s.statusError))
  const pending = awaiting.length > 0 && failed.length === 0
  const confirmed = accounts.filter(a => profiles[a.id]?.gameLoggedIn === true &&
    /B[oô]nus\s*Twitch\s*\+?\s*\d{1,3}(?:[.,]\d{1,2})?\s*%/i.test(profiles[a.id]?.twitchBonus || '')).length
  return <>
    <section className="gm-summary">
      <SummaryRow label="Twitch online" value={availableStreams.some(s => s.platform === 'Twitch' && s.online == null) && !availableStreams.some(s => s.platform === 'Twitch' && s.online !== null) ? '—' : online.filter(s => s.platform === 'Twitch').length}/>
      <SummaryRow label="Kick online" value={!availableStreams.some(s => s.platform === 'Kick') ? '0' : availableStreams.some(s => s.platform === 'Kick' && s.online == null) && !availableStreams.some(s => s.platform === 'Kick' && s.online !== null) ? '—' : online.filter(s => s.platform === 'Kick').length}/>
      <SummaryRow label="Bônus Twitch detectado" value={confirmed}/>
      <SummaryRow label="Contas abertas" value={`${accounts.length}/4`}/>
    </section>
    {pending && <div className="gm-v2-status-pending" role="status">
      Consultando {awaiting.length} canais…
    </div>}
    <div className="gm-list-scroll gm-account-cards">
      {accounts.length ? accounts.map(account => <AccountStreamCard key={account.id} account={{ ...account, profile: profiles[account.id] }} streams={streams} gameBonus={gameBonus} bonusClock={bonusClock} streamBoosts={streamBoosts} excludedChannels={excludedChannels} streamCheckedAt={streamCheckedAt} onOpenStream={onOpenStream} onOpenKickRewards={onOpenKickRewards}/>) : <p className="gm-empty">Adicione uma conta Pokémon para visualizar o monitoramento.</p>}
    </div>
  </>
}

export default function MonitorSidebar({ accounts: allAccounts, enabledAccounts = [1,2,3,4], excludedChannels, profiles = {}, browserStates = {}, streams: allStreams = [], streamCheckedAt = null, gameBonus = {}, bonusClock = Date.now(), streamBoosts = {}, onOpenStream, onOpenKickRewards }) {
  const enabled = new Set(enabledAccounts.map(Number))
  const accounts = allAccounts.filter(a=>enabled.has(Number(a.id)))
  const streams = allStreams.filter(s=>enabled.has(Number(s.accountId))&&(s.platform==='Kick'
    ?isKickRosterChannel(s.name):isTwitchRosterChannel(s.name)))
  const hasAuthenticatedAccount = accounts.some(a => profiles[a.id]?.gameLoggedIn === true)
  const isChecking = accounts.some(a => profiles[a.id]?.gameLoggedIn == null &&
    browserStates[a.id]?.state !== 'error')
  const hasRecentChannels = accounts.some(a=>['Twitch','Kick'].some(platform=>{
    const snapshot=gameBonus?.[a.id]?.[platform]
    return snapshot && bonusClock>=snapshot.observedAt && bonusClock-snapshot.observedAt<90000 && snapshot.rows?.some(row=>row.online)
  }))

  return <aside className="monitor-sidebar gm-monitor" aria-label="Monitoramento de streams">
    <div className="gm-streams-heading">
      <div className="gm-streams-heading-title"><i className="gm-streams-live-dot"/><strong>STREAMS</strong></div>
      <span>{streamCheckedAt ? `Atualizado ${new Date(streamCheckedAt * 1000).toLocaleTimeString("pt-BR", {hour: "2-digit", minute: "2-digit"})}` : "Monitoramento ao vivo"}</span>
    </div>
    {!accounts.length ? <p className="gm-empty">Nenhuma conta habilitada no Live Manager.</p> : !hasAuthenticatedAccount && !hasRecentChannels && !streams.some(s=>s.online===true) ? <div className="gm-login-empty" role="status" aria-live="polite">
      <div className={`gm-login-icon ${isChecking ? 'is-checking' : ''}`}>
        {isChecking ? <LoaderCircle size={26} className="gm-loading-spin"/> : <LockKeyhole size={24}/>}
      </div>
      <strong>{isChecking ? 'Verificando conta e carregando...' : 'Entre na sua conta do PokéIdle'}</strong>
      <p>{isChecking ? 'Estamos aguardando a identificação do treinador, nível e Pokémon. A central será preenchida automaticamente após o login.' : 'Os canais e o bônus confirmado pelo jogo aparecerão quando uma conta estiver autenticada.'}</p>
      {isChecking && <div className="gm-loading-track" aria-hidden="true"><div className="gm-loading-bar"/></div>}
      <div className="gm-loading-accounts">{accounts.map(a => <span key={a.id}>
        <i className={profiles[a.id]?.gameLoggedIn === true ? 'is-on' : 'is-waiting'}/>
        Conta {a.id} · {profiles[a.id]?.gameLoggedIn === false ? 'Aguardando login' : browserStates[a.id]?.state === 'error' ? 'Falha ao abrir' : 'Verificando...'}
      </span>)}</div>
    </div> : <StreamsPanel accounts={accounts} profiles={profiles} streams={streams} gameBonus={gameBonus} bonusClock={bonusClock} streamBoosts={streamBoosts} excludedChannels={excludedChannels} streamCheckedAt={streamCheckedAt} onOpenStream={onOpenStream} onOpenKickRewards={onOpenKickRewards}/>}
    <div className="gm-streams-footnote">Saldo dos canais na Twitch e Kick. Canais excluídos não abrem novas guias.</div>
  </aside>
}
