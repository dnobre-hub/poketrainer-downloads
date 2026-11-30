import {useEffect,useLayoutEffect,useId,useRef} from 'react'
const EVENT='superpokeidle:panel-open';
export default function useExclusivePanel(open,onClose){
 const id=useId(),close=useRef(onClose);close.current=onClose;
 useEffect(()=>{const receive=e=>{if(e.detail!==id)close.current?.()};window.addEventListener(EVENT,receive);return()=>window.removeEventListener(EVENT,receive)},[id]);
 useLayoutEffect(()=>{if(open)window.dispatchEvent(new CustomEvent(EVENT,{detail:id}))},[open,id]);
}
