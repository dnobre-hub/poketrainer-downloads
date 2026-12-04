import { Bell, BellOff, Check, Gift, Moon, Swords, Vote } from 'lucide-react'
import useSingleAccountTools from '../useSingleAccountTools'
import './SingleAccountToolbar.css'


export default function SingleAccountToolbar({ account, profile = {} }) {
  const tools = useSingleAccountTools(account?.id)
  if (!account) return null
  const name = profile.trainer || account.name || `Conta ${account.id}`
  const pvp = tools.state?.auto ?? tools.savedPvp
  const passAvailable = tools.ready && tools.state?.pass?.available === true
  const vote = tools.state?.vote
  const voteAvailable = vote?.available === true && tools.voteReminder && !vote.pending
  const waitMinutes = vote?.nextAt ? Math.max(0, Math.ceil((vote.nextAt - Date.now()) / 60000)) : 0
  const voteHint = vote?.pending ? 'Resolva o CAPTCHA na página oficial. O jogo confirmará o voto.'
    : vote?.available ? 'Voto disponível. Abrir votação dentro do hub.'
    : waitMinutes ? `Próximo voto em aproximadamente ${waitMinutes} min, conforme o jogo.` : 'Abrir a votação oficial desta conta.'
  return <header className="single-account-toolbar" aria-label={`Menu de ${name}`}>
    <div className="single-account-controls" role="toolbar" aria-label={`Ações de ${name}`}>
      <div className="single-account-identity"><i className={`online-dot ${profile.gameLoggedIn ? '' : 'not-logged'}`} aria-hidden="true"/>
        <strong title={name}>{name}</strong><small>Conta {account.id}</small>
      </div>
      <button type="button" className="account-tool ultra-tool" aria-label="Ultra economia" aria-pressed={tools.ultra === true} disabled={!tools.ready || tools.busy}
        title="Ligar ou desligar Ultra economia apenas nesta conta" onClick={tools.toggleUltra}>
        <Moon size={12}/><span>Ultra</span><i aria-hidden="true" className={`tool-state ${tools.ultra ? 'on' : ''}`}/>
      </button>
      
      <button type="button" className={`account-tool pass-tool ${passAvailable ? 'pass-available' : ''}`}
        aria-label={passAvailable ? 'Passe de batalha: recompensa disponível' : 'Passe de batalha'}
        disabled={!tools.ready || tools.busy} title={passAvailable ? 'Recompensa do passe disponível. Abrir o passe para resgatar.' : 'Abrir o passe de batalha desta conta'} onClick={tools.openPass}>
        <Gift size={13}/><span>Passe</span>{passAvailable && <b className="pass-ready-badge" aria-hidden="true">!</b>}
      </button>
      <span className="pass-announcement" role="status">{passAvailable ? 'Recompensa do passe disponível nesta conta.' : ''}</span>
      <div className={`vote-tools ${voteAvailable ? 'vote-ready' : ''}`}>
        <button type="button" className="account-tool vote-tool" aria-label="Votar" disabled={!tools.ready || tools.busy} title={voteHint} onClick={tools.vote}>
          <Vote size={12}/><span>Votar</span>{voteAvailable && <i className="vote-ready-dot" aria-hidden="true"/>}
        </button>
        <button type="button" className="vote-reminder-tool" aria-label="Avisos de voto" aria-pressed={tools.voteReminder}
          disabled={!tools.ready || tools.busy} title={tools.voteReminder ? 'Pausar avisos de voto deste treinador' : 'Ativar avisos de voto deste treinador'} onClick={tools.toggleVoteReminder}>
          {tools.voteReminder ? <Bell size={11}/> : <BellOff size={11}/>}
        </button>
      </div>
      <button type="button" className="account-tool pvp-tool" aria-label="PvP automático" aria-pressed={pvp === true} disabled={!tools.ready || tools.busy}
        title="Usar a fila automática oficial e lembrar a preferência deste treinador ao entrar. Respeita os requisitos do jogo." onClick={tools.togglePvp}>
        <Swords size={12}/><span>PvP</span><i aria-hidden="true" className={`tool-state ${pvp ? 'on' : ''}`}/>
      </button>
      {tools.savedPvp && <span className="single-account-saved" title="PvP automático salvo para reativar ao entrar"><Check size={11}/><span className="sr-only">PvP salvo ao entrar</span></span>}
    </div>
    {voteAvailable && <div className="single-vote-notice" role="status"><span>Voto disponível · CAPTCHA manual</span><button type="button" disabled={tools.busy || !tools.ready} onClick={tools.vote}>Votar no hub</button></div>}
    {(vote?.pending || vote?.confirmedAt) && <p className="single-vote-status" role="status">{vote.pending ? 'Página aberta: conclua o CAPTCHA e o voto. Aguardando confirmação do jogo.' : '✓ Voto confirmado pelo jogo.'}</p>}
    {(tools.note || !tools.ready) && <p className="single-account-note" role="status">{tools.busy ? 'Aplicando… ' : ''}{tools.note || 'Aguardando identificação desta conta no jogo.'}</p>}
  </header>
}
