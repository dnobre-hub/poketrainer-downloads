import gold from '../assets/session-gold.png'
import './GoldAmount.css'
export default function GoldAmount({value,className=''}){
  const text=Number.isFinite(value)?value.toLocaleString('pt-BR'):'—'
  return <span className={`prey-gold-amount ${className}`} aria-label={`${text} gold`}><img src={gold} alt=""/><span>{text}</span></span>
}
