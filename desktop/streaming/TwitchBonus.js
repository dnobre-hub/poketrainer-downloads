(() => {
  if(window.top!==window||!['www.twitch.tv','twitch.tv'].includes(location.hostname)||window.__spkBonus)return;
  const selector='[data-test-selector="claimable-bonus__icon"],[data-a-target="claimable-bonus__icon"],.claimable-bonus__icon,[data-test-selector="claimable-bonus"] button,[data-a-target="claimable-bonus"] button';
  const buttonFor=el=>el?.matches?.('button')?el:el?.closest?.('button')||el?.querySelector?.('button')||null;
  const channel=()=>{const p=location.pathname.split('/').filter(Boolean);return (p[0]==='popout'?p[1]:p[0])?.toLowerCase()||''};
  const safeName=v=>/^[a-z0-9_.-]{2,25}$/i.test(v||'')?v:null;
  const amount=v=>Number.isSafeInteger(v)&&v>=0&&v<=2147483647?v:null;
  const state={status:'waiting',pending:null,blockedUntil:0,lastAttempt:0,enabled:true};
  let tried=new WeakSet(),candidate=null,lastButton=null,balance=null,balanceAt=0,lastReport='',sequence=0;
  const retryCounts=new WeakMap();
  const post=m=>window.chrome?.webview?.postMessage(m);
  const visible=b=>b&&!b.disabled&&b.getAttribute('aria-disabled')!=='true'&&b.getClientRects().length&&getComputedStyle(b).display!=='none'&&getComputedStyle(b).visibility!=='hidden';
  function report(status){state.status=status;if(status!==lastReport){lastReport=status;post({type:'spk:bonus-health',state:status});}}
  function domBalance(freshOnly=false){
    const roots=document.querySelectorAll('[data-test-selector="community-points-summary"],[data-a-target="community-points-summary"]');
    for(const root of roots)for(const el of root.querySelectorAll('[data-test-selector="balance-string"],[data-a-target="balance-string"],[data-test-selector="community-points-balance"]')){
      for(const text of [el.getAttribute('title'),el.getAttribute('aria-label'),el.textContent]){
        const raw=String(text||'').trim();if(!/^(?:\d+|\d{1,3}(?:[.,\s]\d{3})+)$/.test(raw))continue;
        const n=amount(Number(raw.replace(/[.,\s]/g,'')));if(n!==null)return n;
      }
    }
    return !freshOnly&&Date.now()-balanceAt<60000?balance:null;
  }
  function finish(status,error,after){
    const p=state.pending;if(!p)return;
    state.pending=null;candidate=null;
    if(status==='confirmed'&&after!=null){balance=after;balanceAt=Date.now();state.blockedUntil=0;if(lastButton)retryCounts.delete(lastButton);}
    if(status==='unconfirmed'){
      if(lastButton)tried.delete(lastButton);
      const count=lastButton?(retryCounts.get(lastButton)||0)+1:1;
      if(lastButton)retryCounts.set(lastButton,count);
      state.blockedUntil=Date.now()+Math.min(300000,30000*2**Math.min(count-1,4));
      error=p.requestSeen?'Pedido enviado, mas a Twitch não confirmou o crédito. Nova tentativa após o intervalo.':p.clickSeen?'Clique entregue ao botão, sem pedido de resgate observado. Nova tentativa após o intervalo.':'O botão não recebeu o clique. Nova tentativa após o intervalo.';
    }
    if(status==='error'){state.blockedUntil=Date.now()+(/integrity/i.test(error||'')?120000:600000);}
    post({type:'spk:bonus-result',id:p.id,channel:p.channel,mode:p.mode,status,before:p.before,after:amount(after),clickDelivered:!!p.clickSeen,requestObserved:!!p.requestSeen,error:error||null,at:Date.now()});report(status);
  }
  function begin(button,mode){
    if(state.pending)return null;
    const name=safeName(channel());if(!name)return null;
    const id=`${Date.now().toString(36)}-${++sequence}-${Math.random().toString(36).slice(2,9)}`;
    state.pending={id,channel:name,mode,before:domBalance(),until:Date.now()+20000,requestSeen:false,clickSeen:mode==='manual'};state.lastAttempt=Date.now();tried.add(button);lastButton=button;candidate=null;
    post({type:'spk:bonus-result',id,channel:name,mode,status:'attempt',before:state.pending.before,after:null,error:null,at:Date.now()});report(mode+'-attempt');return id;
  }
  function errorCode(value){const code=typeof value?.code==='string'?value.code:typeof value?.message==='string'?value.message:null;return code&&/^[a-z0-9 _.:-]{1,100}$/i.test(code)?code:'A Twitch recusou o resgate.';}
  function inspect(payload,operation){
    if(!state.pending||!state.pending.requestSeen)return;
    const rows=Array.isArray(payload)?payload:[payload];
    for(let i=0;i<rows.length;i++){
      const row=rows[i],op=Array.isArray(operation)?operation[i]:operation;
      if(op!=='ClaimCommunityPoints')continue;
      if(Array.isArray(row?.errors)&&row.errors.length){finish('error',errorCode(row.errors[0]),null);return;}
      const result=row?.data?.claimCommunityPoints;if(!result)continue;
      if(result.error){finish('error',errorCode(result.error),null);return;}
      const after=amount(result.currentPoints??result.balance?.balance);
      // Only the explicit claim response confirms a chest. A rising DOM balance is insufficient.
      if(after!==null){finish('confirmed',null,after);return;}
    }
  }
  const originalFetch=window.fetch;
  if(typeof originalFetch==='function')window.fetch=function(...args){
    const promise=Reflect.apply(originalFetch,this,args);
    try{
      const url=new URL(typeof args[0]==='string'?args[0]:args[0]?.url,location.href);
      const body=args[1]?.body;
      if(url.protocol==='https:'&&url.hostname==='gql.twitch.tv'&&typeof body==='string'&&body.length<150000){
        const request=JSON.parse(body),operations=(Array.isArray(request)?request:[request]).map(r=>r?.operationName);
        if(operations.includes('ClaimCommunityPoints')&&state.pending){
          const expected=state.pending.id;state.pending.requestSeen=true;
          promise.then(async response=>{if(state.pending?.id!==expected)return;if(!response.ok){finish('error',`HTTP ${response.status}`,null);return;}
            if(Number(response.headers?.get('content-length'))>250000)return;
            const text=await response.clone().text();if(text.length<=250000&&state.pending?.id===expected)inspect(JSON.parse(text),Array.isArray(request)?operations:operations[0]);
          }).catch(()=>{if(state.pending?.id===expected)finish('error','Falha de rede ao resgatar.',null);});
        }
      }
    }catch{}
    return promise;
  };
  document.addEventListener('click',event=>{
    const button=buttonFor(event.target?.closest?.(selector))||[...document.querySelectorAll(selector)].map(buttonFor).find(b=>b?.contains(event.target));if(!button||!event.isTrusted)return;
    if(candidate===button&&state.pending?.mode==='automatic'){state.pending.clickSeen=true;return;}
    if(!state.pending)begin(button,'manual');
  },true);
  const api={state,configure(enabled){const wasEnabled=state.enabled;state.enabled=enabled!==false;if(state.enabled&&!wasEnabled)setTimeout(tick,200);},getBalance:domBalance,setBalance(value){if(amount(value)!==null){balance=value;balanceAt=Date.now();}},
    prepare(){
      const button=candidate;
      if(!button||!visible(button)||state.pending||!state.enabled||Date.now()<state.blockedUntil||window.__spkRewards?.pending)return null;
      const rect=button.getBoundingClientRect(),x=rect.left+rect.width/2,y=rect.top+rect.height/2;
      if(!(rect.width>0&&rect.height>0&&x>=0&&y>=0&&x<innerWidth&&y<innerHeight)){report('interaction-unavailable');return null;}
      const top=document.elementFromPoint(x,y);if(!top||!(top===button||button.contains(top))){report('interaction-unavailable');return null;}
      const id=begin(button,'automatic');candidate=button;return id?{id,x,y,channel:state.pending.channel,kind:'chest',before:state.pending.before}:null;
    },fail(id,message){if(state.pending?.id===id)finish('error',message||'A interação do navegador não pôde ser enviada.',null);},
  };
  Object.defineProperty(window,'__spkBonus',{value:api});
  function tick(){
    const now=Date.now();
    if(!state.enabled&&!state.pending){report('disabled');return;}
    if(state.pending){
      const text=[lastButton?.getAttribute('aria-label'),lastButton?.getAttribute('title'),lastButton?.textContent].join(' ');
      if(/erro|error|failed|falhou/i.test(text)){finish('error','A Twitch exibiu erro ao resgatar bônus.',null);return;}
      if(now>state.pending.until)finish('unconfirmed','A Twitch não confirmou o crédito do baú.',null);
      return;
    }
    if(now<state.blockedUntil)return;
    if(state.blockedUntil){state.blockedUntil=0;tried=new WeakSet();}
    const button=[...document.querySelectorAll(selector)].map(buttonFor).find(visible);
    if(!button||!visible(button)){
      candidate=null;
      // React can reuse the same DOM node for the next chest. Rearm only after it
      // really disappeared, with the attempt cooldown still protecting retries.
      if(lastButton)tried.delete(lastButton);
      report('waiting');return;
    }
    if(tried.has(button)||now-state.lastAttempt<60000)return;
    if(candidate===button||window.__spkRewards?.pending)return;
    candidate=button;post({type:'spk:bonus-click-request',channel:channel()});
    // Unavailable native interaction expires without repeatedly clicking.
    setTimeout(()=>{if(candidate===button&&!state.pending){candidate=null;state.lastAttempt=Date.now();report('interaction-unavailable');}},8000);
  }
  setInterval(tick,15000);
  setTimeout(tick,1500);
})();
