namespace G_Pokefarm;

internal static class LiveChatPresentation
{
    internal const string Script = """
(() => {
  if(window.top!==window||window.__ptLiveChat||!/(^|\.)(twitch\.tv|kick\.com)$/i.test(location.hostname))return;
  const twitch=/(^|\.)twitch\.tv$/i.test(location.hostname);
  const selectors=twitch?['.channel-root__right-column','.right-column','[data-a-target="right-column-chat-bar"]']:
    ['#channel-chatroom','#chatroom','[data-testid="channel-chatroom"]','[data-testid="chatroom"]','[data-testid="chatroom-container"]','.chatroom-container'];
  let hidden=false,interactions=0,roots=[],layouts=[],timer=0,style,resizeObserver;
  function sizePlayer(){
    if(!hidden||!twitch)return;
    const slot=document.querySelector('.channel-root .channel-page__video-player');
    const player=document.querySelector('.persistent-player');
    if(!slot||!player)return;
    const rect=slot.getBoundingClientRect();if(rect.width<=0||rect.height<=0)return;
    player.setAttribute('data-pt-live-player','');
    document.documentElement.style.setProperty('--pt-live-width',rect.width+'px');
    document.documentElement.style.setProperty('--pt-live-height',rect.height+'px');
    if(!resizeObserver){resizeObserver=new ResizeObserver(sizePlayer);resizeObserver.observe(slot)}
  }
  function flag(){if(!document.documentElement)return;document.documentElement.dataset.ptHideChats=String(hidden);document.documentElement.dataset.ptChatAction=String(interactions>0)}
  function expand(){
    const buttons=[...document.querySelectorAll('button[aria-label],button[title],[data-a-target="right-column__toggle-collapse-btn"],[data-testid="chat-toggle"]')];
    const button=buttons.find(node=>/^(?:expand (?:the )?(?:stream )?chat|show chat|abrir (?:o )?chat|expandir (?:o )?chat|mostrar (?:o )?chat)$/i.test((node.getAttribute('aria-label')||node.getAttribute('title')||'').trim())||node.getAttribute('aria-expanded')==='false'&&(node.getAttribute('data-a-target')==='right-column__toggle-collapse-btn'||node.getAttribute('data-testid')==='chat-toggle'));
    button?.click();
  }
  function discover(){
    if(!hidden||!document.documentElement)return;
    if(!style?.isConnected){
      style=document.createElement('style');style.id='poketrainer-chat-presentation';
      // Keep the official controls mounted for channel points and their confirmation events.
      style.textContent=`html[data-pt-hide-chats="true"] [data-pt-chat-panel]{position:fixed!important;left:auto!important;right:0!important;top:0!important;bottom:auto!important;width:340px!important;min-width:340px!important;height:100vh!important;transform:none!important;opacity:0!important;pointer-events:none!important;z-index:2147483000!important}
html[data-pt-hide-chats="true"][data-pt-chat-action="true"] [data-pt-chat-panel]{pointer-events:auto!important}
html[data-pt-hide-chats="true"] [data-pt-chat-layout="grid"]{grid-template-columns:minmax(0,1fr)!important}
html[data-pt-hide-chats="true"] .channel-root__player--with-chat,html[data-pt-hide-chats="true"] .channel-root .channel-info-content{width:100%!important;max-width:none!important}
html[data-pt-hide-chats="true"] [data-pt-live-player]{width:var(--pt-live-width)!important;height:var(--pt-live-height)!important}
html[data-pt-hide-chats="true"] .channel-root__info--with-chat{margin-top:var(--pt-live-height)!important}`;
      document.documentElement.append(style);
    }
    roots=roots.filter(node=>node.isConnected);layouts=layouts.filter(node=>node.isConnected);
    if(!roots.length){
      // Chat can contain video ads. Only match known chat containers, never infer
      // that a chat subtree containing a video is the main broadcast player.
      const primary=twitch?[...document.querySelectorAll('.channel-root__right-column')]:[];
      const found=primary.length?primary:selectors.flatMap(selector=>[...document.querySelectorAll(selector)]);
      roots=[...new Set(found)].filter(node=>node!==document.body&&node!==document.documentElement);
      roots=roots.filter(node=>!roots.some(other=>other!==node&&other.contains(node)));
      for(const root of roots){
        root.setAttribute('data-pt-chat-panel','');
        const parent=root.parentElement;
        if(parent&&getComputedStyle(parent).display==='grid'&&parent.children.length===2&&parent.querySelector('video')){
          parent.setAttribute('data-pt-chat-layout','grid');layouts.push(parent);
        }
      }
    }
    flag();sizePlayer();
  }
  function schedule(){if(!hidden||timer)return;timer=setTimeout(()=>{timer=0;discover()},300)}
  const observer=new MutationObserver(schedule);
  function ready(){observer.observe(document.documentElement,{childList:true,subtree:true});if(hidden)discover();else expand()}
  if(document.documentElement)ready();else document.addEventListener('DOMContentLoaded',ready,{once:true});
  window.addEventListener('resize',sizePlayer);
  window.__ptLiveChat={configure(value){hidden=value===true;flag();if(hidden)discover();else{resizeObserver?.disconnect();resizeObserver=null;expand();window.dispatchEvent(new Event('resize'))}},beginInteraction(){interactions++;flag()},endInteraction(){interactions=Math.max(0,interactions-1);flag();if(hidden)discover()},get hidden(){return hidden}};
})();
""";
}
