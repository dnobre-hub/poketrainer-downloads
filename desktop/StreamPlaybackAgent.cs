namespace G_Pokefarm;
internal static class StreamPlaybackAgent
{
    internal const string Script="""
(() => {
  if(window.top!==window||!/(^|\.)(twitch\.tv|kick\.com)$/i.test(location.hostname)||window.__superPlaybackAgent)return;
  const state={enabled:true,audioEnabled:false,lastTime:null,lastAdvance:Date.now(),lastPlay:0,lastReload:0,lastMessage:'',lastSent:0,wasOffline:false};
  window.__superPlaybackAgent=state;
  const visible=e=>e&&e.getClientRects().length&&getComputedStyle(e).display!=='none'&&getComputedStyle(e).visibility!=='hidden';
  const offline=()=>[...document.querySelectorAll('[data-a-target="player-overlay-offline"],.offline-player-overlay,[data-testid="offline-channel"]')].some(visible);
  function tick(){
    if(!document.body)return;
    const now=Date.now(),videos=[...document.querySelectorAll('video')];
    const video=videos.sort((a,b)=>(b.clientWidth*b.clientHeight)-(a.clientWidth*a.clientHeight))[0];
    const isOffline=offline();let status=isOffline?'offline':!video?'no-player':video.error?'error':video.paused?'paused':video.readyState<3?'buffering':'playing';
    let reload=false;
    if(isOffline){state.wasOffline=true;state.lastAdvance=now;state.lastTime=null;}
    if(video&&!isOffline){
      if(state.enabled&&state.audioEnabled){video.muted=false;if(video.volume===0)video.volume=0.1;}
      if(state.lastTime===null||Math.abs(video.currentTime-state.lastTime)>0.05){state.lastAdvance=now;state.lastTime=video.currentTime;}
      if(state.enabled&&video.paused&&!video.ended&&now-state.lastPlay>=10000){state.lastPlay=now;try{const p=video.play();p?.catch?.(()=>{state.playBlocked=true;});}catch{state.playBlocked=true;}}
      if(!video.paused)state.playBlocked=false;
      if(state.playBlocked&&video.paused)status='interaction-required';
      if(state.wasOffline&&!video.paused&&video.readyState>=2){reload=true;state.wasOffline=false;}
      if(now-state.lastAdvance>180000&&!state.playBlocked){status='stalled';reload=true;}
    }
    if(!state.enabled)reload=false;
    if(reload&&state.lastReload&&now-state.lastReload<180000)reload=false;
    if(reload){state.lastReload=now;state.lastAdvance=now;}
    const payload={type:'spk:playback-health',state:status,muted:video?video.muted:null,volume:video?video.volume:null,reload};
    const encoded=JSON.stringify(payload);
    if(encoded!==state.lastMessage||now-state.lastSent>=15000){state.lastMessage=encoded;state.lastSent=now;window.chrome?.webview?.postMessage(payload);}
  }
  setInterval(tick,10000);setTimeout(tick,1500);
})();
""";
}
