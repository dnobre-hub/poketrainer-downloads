import { useEffect, useState } from 'react'
import { Clock3, MessageSquare } from 'lucide-react'
import './BoostTimersPanel.css'
import { BoostIcon } from './PlatformBoosts'

const platforms = ['Twitch', 'Kick']
const slots = [1, 2, 3]
const noReadings = []

function remaining(expiresAt, now) {
  if (!Number.isFinite(expiresAt)) return '—:—'
  const seconds = Math.max(0, Math.ceil((expiresAt - now) / 1000))
  const minutes = Math.floor(seconds / 60)
  return minutes >= 60
    ? `${Math.floor(minutes / 60)}:${String(minutes % 60).padStart(2, '0')}:${String(seconds % 60).padStart(2, '0')}`
    : `${String(minutes).padStart(2, '0')}:${String(seconds % 60).padStart(2, '0')}`
}

// Uses only confirmed deadlines; expired/unknown boosts have no visual footprint.
export default function BoostTimersPanel({ readings = noReadings }) {
  const [now, setNow] = useState(Date.now)
  const activeReadings = readings.filter(reading => platforms.includes(reading.platform) && slots.includes(reading.slot) && Number.isFinite(reading.expiresAt) && reading.expiresAt > now)
  const ticking = activeReadings.length > 0

  useEffect(() => {
    if (!ticking) return
    const timer = window.setInterval(() => setNow(Date.now()), 1000)
    return () => window.clearInterval(timer)
  }, [ticking])

  useEffect(() => {
    const frame = window.requestAnimationFrame(() => setNow(Date.now()))
    return () => window.cancelAnimationFrame(frame)
  }, [readings])

  if (!ticking) return null

  return <section className="boost-timers-panel" aria-label="Tempos dos boosts">
    <div className="boost-timers-heading"><h2>Boosts</h2><Clock3 size={12} aria-hidden="true"/></div>
    {platforms.filter(platform => activeReadings.some(reading => reading.platform === platform)).map(platform => <div className={`boost-platform boost-platform-${platform.toLowerCase()}`} key={platform}>
      <div className="boost-platform-label">
        {platform === 'Twitch' ? <MessageSquare size={12} aria-hidden="true"/> : <b className="boost-kick-mark" aria-hidden="true">K</b>}
        <span>{platform}</span>
      </div>
      <div className="boost-timer-slots">
        {slots.map(slot => {
          const reading = activeReadings.filter(item => item.platform === platform && item.slot === slot).sort((a, b) => b.expiresAt - a.expiresAt)[0]
          if (!reading) return null
          return <div key={slot} className="boost-timer-slot is-active"
            aria-label={`${platform}, ${reading.name || `boost ${slot}`}, ${remaining(reading.expiresAt, now)}`}>
            <span className="boost-slot-label" title={reading.name}>{reading.icon ? <BoostIcon boost={reading}/> : `Boost ${slot}`}</span>
            <time>{remaining(reading?.expiresAt, now)}</time>
          </div>
        })}
      </div>
    </div>)}
  </section>
}
