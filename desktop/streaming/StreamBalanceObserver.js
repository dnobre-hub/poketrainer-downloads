(() => {
 if(window.top!==window||!['www.twitch.tv','twitch.tv'].includes(location.hostname)||window.__spkBalanceObserver)return;
 window.__spkBalanceObserver=true;let root=null,observer=null,timer=null,last=null,lastAt=0;
 function publish(points){
    window.__spkBonus?.setBalance(points);
    const parts=location.pathname.split('/').filter(Boolean),channel=parts[0]==='popout'?parts[1]:parts[0];if(!/^[a-z0-9_-]{2,25}$/i.test(channel||''))return;
    if(last!==points||Date.now()-lastAt>45000){last=points;lastAt=Date.now();const image=document.querySelector('a[href="/'+channel+'"] img');let avatar=null;try{const url=new URL(image?.src||'');if(url.protocol==='https:'&&url.hostname==='static-cdn.jtvnw.net'&&url.pathname.includes('jtv_user_pictures'))avatar=url.href}catch{}window.chrome?.webview?.postMessage({type:'spk:stream-balance',channel,points,avatar,observedAt:Date.now()});}
 }
 function read(){
  if(!root?.isConnected)return;
  if(typeof window.__spkReadChannelPoints==='function'){
    const result=window.__spkReadChannelPoints();if(result&&!result.approximate&&Number.isSafeInteger(result.points)&&result.points>=0&&result.points<=2147483647)publish(result.points);return;
  }
  for(const node of [root,...root.querySelectorAll('[data-test-selector="balance-string"],[data-a-target="balance-string"],[data-test-selector="community-points-balance"]')]){
   for(const value of [node.getAttribute('title'),node.getAttribute('aria-label'),node===root?null:node.textContent]){
    const text=String(value||'').replace(/[\u00a0\u202f]/g,' ').trim().replace(/^(?:saldo(?: de)?|balance(?: of)?|pontos?(?: do canal)?|channel[ -]?points?|community[ -]?points?)\s*[:\-]?\s*/i,'').replace(/\s*(?:pontos?(?: do canal)?|channel[ -]?points?|community[ -]?points?|points?|pts)\s*$/i,'').trim();if(!/^(?:\d+|\d{1,3}(?:[.,\s]\d{3})+)$/.test(text))continue;
    const points=Number(text.replace(/[.,\s]/g,''));if(!Number.isSafeInteger(points)||points<0||points>2147483647)continue;
    publish(points);return;
   }
  }
 }
 function attach(){const next=document.querySelector('[data-test-selector="community-points-summary"],[data-a-target="community-points-summary"],.community-points-summary,[data-test-selector="channel-points-summary"],[data-a-target="channel-points-summary"],[data-test-selector="community-points-balance"],[data-a-target="community-points-balance"],[data-test-selector="channel-points-button"],[data-a-target="channel-points-button"],button[aria-label*="Channel Points" i],button[aria-label*="Pontos do Canal" i]');
  if(next!==root){observer?.disconnect();root=next;last=null;if(root){observer=new MutationObserver(()=>{clearTimeout(timer);timer=setTimeout(read,200)});observer.observe(root,{subtree:true,childList:true,characterData:true,attributes:true,attributeFilter:['title','aria-label']});}}
  read();
 }
 setInterval(attach,10000);if(document.readyState==='loading')document.addEventListener('DOMContentLoaded',attach,{once:true});else attach();
})();
