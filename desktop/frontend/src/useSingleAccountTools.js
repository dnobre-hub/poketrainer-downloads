import { useEffect, useRef, useState } from 'react'

const empty = { ready: false, savedPvp: false, voteReminder: false, state: null, ultra: null, busy: false, note: '' }
export default function useSingleAccountTools(accountId) {
  const [data, setData] = useState(empty)
  const timer = useRef(null)
  useEffect(() => {
    setData(empty)
    const bridge = window.chrome?.webview
    if (!bridge || !accountId) return
    const receive = ({ data: message }) => {
      if (message?.type === 'gpokefarm:single-tools-state' && message.accountId === accountId) {
        if (typeof message.success === 'boolean' || !message.ready) clearTimeout(timer.current)
        setData(previous => ({ ...previous, ready: message.ready === true, savedPvp: message.savedPvp === true,
          voteReminder: message.voteReminder === true,
          state: message.state ?? null, ...(typeof message.success === 'boolean' || !message.ready ? { busy: false } : {}),
          ...(message.detail ? { note: message.detail } : !message.ready ? { note: '' } : {}) }))
      }
      if (message?.type === 'gpokefarm:ultra-state') {
        const row = message.states?.find(row => row.accountId === accountId)
        if (row) setData(previous => ({ ...previous, ultra: row.enabled }))
      }
      if (message?.type === 'gpokefarm:ultra-result') {
        const row = message.results?.find(row => row.accountId === accountId)
        if (!row) return
        clearTimeout(timer.current)
        setData(previous => ({ ...previous, busy: false, ultra: row.enabled,
          note: row.success ? `Ultra economia ${row.enabled ? 'ativado' : 'desativado'} nesta conta.` : row.error || 'O jogo não confirmou o Ultra.' }))
      }
    }
    bridge.addEventListener('message', receive)
    const read = () => bridge.postMessage({ type: 'gpokefarm:single-tools-get', accountId })
    read()
    const interval = setInterval(read, 12000)
    return () => { clearTimeout(timer.current); clearInterval(interval); bridge.removeEventListener('message', receive) }
  }, [accountId])
  const send = message => {
    if (data.busy || !data.ready || !window.chrome?.webview) return
    setData(previous => ({ ...previous, busy: true, note: 'Aguardando confirmação do jogo.' }))
    clearTimeout(timer.current)
    timer.current = setTimeout(() => setData(previous => ({ ...previous, busy: false, note: 'O jogo não respondeu. Confira a conexão e tente novamente.' })), 12000)
    window.chrome.webview.postMessage(message)
  }
  return { ...data,
    toggleUltra: () => send({ type: 'gpokefarm:ultra-set', accounts: [accountId], enabled: data.ultra !== true }),
    vote: () => send({ type: 'gpokefarm:single-tools-action', accountId, action: 'vote' }),
    openPass: () => send({ type: 'gpokefarm:single-tools-action', accountId, action: 'pass' }),
    toggleVoteReminder: () => send({ type: 'gpokefarm:single-tools-action', accountId, action: 'vote-reminder', enabled: !data.voteReminder }),
    togglePvp: () => send({ type: 'gpokefarm:single-tools-action', accountId, action: 'pvp', enabled: !(data.state?.auto ?? data.savedPvp) })
  }
}
