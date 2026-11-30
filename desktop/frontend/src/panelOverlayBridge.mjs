// The original v2 host already provides an exact, rounded overlay slot.
// Share that rendering contract without requiring any change to the native host.
const ROUNDED_SLOT='gpokefarm:evo-overlay'
const roundedPanels=new Set(['gpokefarm:evo-overlay','gpokefarm:accounts-overlay','gpokefarm:live-dropdown-overlay','gpokefarm:auto-market-overlay','gpokefarm:sniper-overlay','gpokefarm:market-overlay','gpokefarm:hunt-overlay','gpokefarm:settings-overlay','gpokefarm:grid-overlay'])

export function createPanelOverlayBridge(send){
  const owners=new Map()
  let front=null,last=''
  const emit=payload=>{const json=JSON.stringify(payload);if(json!==last){last=json;send(payload)}}
  return (owner,payload)=>{
    if(!roundedPanels.has(payload.type)){send(payload);return}
    if(payload.visible){
      if(owners.has(owner)&&front!==owner){owners.set(owner,payload);return}
      owners.delete(owner);owners.set(owner,payload);front=owner
      emit({...payload,type:ROUNDED_SLOT,sourcePanel:payload.type,cornerRadius:15})
    }else{
      const wasFront=front===owner
      owners.delete(owner)
      if(!wasFront)return
      const remaining=[...owners.entries()].at(-1)
      if(remaining){front=remaining[0];emit({...remaining[1],type:ROUNDED_SLOT,sourcePanel:remaining[1].type,cornerRadius:15})}
      else{front=null;emit({type:ROUNDED_SLOT,visible:false})}
    }
  }
}

export const publishPanelOverlay=createPanelOverlayBridge(payload=>window.chrome?.webview?.postMessage(payload))
