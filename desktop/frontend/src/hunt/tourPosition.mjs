const clamp=(v,min,max)=>Math.max(min,Math.min(max,v))
export function placeHuntTour(target,bounds,size,preferred='right'){
  const width=Math.min(size.width,bounds.right-bounds.left-24),height=Math.min(size.height,bounds.bottom-bounds.top-24)
  const center=target.left+(target.right-target.left-width)/2
  const candidates={
    right:{left:target.right+12,top:target.top+12},
    left:{left:target.left-width-12,top:target.top+12},
    bottom:{left:center,top:target.bottom+12},
    top:{left:center,top:target.top-height-12}
  }
  const order=[preferred,...['right','left','bottom','top'].filter(s=>s!==preferred)]
  const side=order.find(s=>{const p=candidates[s];return p.left>=bounds.left+12&&p.top>=bounds.top+12&&p.left+width<=bounds.right-12&&p.top+height<=bounds.bottom-12})||preferred
  const p=candidates[side]
  return {left:clamp(p.left,bounds.left+12,bounds.right-width-12),top:clamp(p.top,bounds.top+12,bounds.bottom-height-12),side,width,maxHeight:bounds.bottom-bounds.top-24}
}
