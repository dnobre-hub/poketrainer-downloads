(() => {
  if (window.top !== window || !['pokeidle.io','www.pokeidle.io'].includes(location.hostname) || window.__spkMarket) return;
  let pending=null, sequence=1000000000, lastStart=0;
  const offers=new Map();
  const post=value=>window.chrome?.webview?.postMessage({type:'spk:market-snapshot',...value});
  const safe=(v,n=100)=>typeof v==='string'?v.slice(0,n):null;
  const num=v=>typeof v==='number'&&Number.isFinite(v)?v:null;
  function ficha(p) {
    if(!p||typeof p!=='object')return null;
    return {speciesId:num(p.speciesId),name:safe(p.nome??p.name),level:num(p.level??p.nivel),
      shiny:typeof p.shiny==='boolean'?p.shiny:null,power:num(p.potencia),quality:num(p.quality??p.qualidade),
      iv:typeof (p.iv??p.ivTotal)==='number'?num(p.iv??p.ivTotal):p.ivs&&Object.values(p.ivs).length===6&&Object.values(p.ivs).every(v=>typeof v==='number')?Object.values(p.ivs).reduce((a,b)=>a+b,0):null,
      zMove:Object.hasOwn(p,'tmElemental')?!!p.tmElemental:null,aoe:Object.hasOwn(p,'tmAoe')?!!p.tmAoe:null};
  }
  function row(l,kind) {
    if(!l||l.tipo!=='pokemon'||!l.ficha)return null;
    const pokemon=ficha(l.ficha),price=num(kind==='sale'?l.bruto:l.preco),currency=l.moeda==='orb'?'gems':l.moeda==='gold'?'gold':null;
    const raw=l.em,at=typeof raw==='number'?raw:typeof raw==='string'?Date.parse(raw):null;
    if(!pokemon||!currency||!(price>0)||kind==='sale'&&!(at>0))return null;
    const name=pokemon.name||safe(l.descricao)||'Pokemon';
    // No account names, purchaser, seller, credentials or session data leave the game.
    return {id:kind+':'+(l.id??[raw,l.pokemonId??l.ficha.id??name,currency,price].join(':')),kind,pokemon:{...pokemon,name},price,currency,
      at:kind==='sale'?at:Date.now(),observedAt:Date.now()};
  }
  function finish(error) {
    const p=pending;if(!p)return;pending=null;clearTimeout(p.timer);clearTimeout(p.next);
    post({requestId:p.id,error:error||null,snapshot:{version:1,source:'game-market',sales:p.rows,offers:[...offers.values()].filter(r=>Date.now()-r.observedAt<300000).slice(-2000),updatedAt:Date.now(),
      coverage:{complete:p.complete&&!error,nextPage:p.page,pages:p.pages,query:p.query,canContinue:!p.complete&&p.page<=40,
        reason:error||(p.complete?'':p.page>40?'Limite da tabela do jogo atingido (41 paginas). Busque uma especie ou importe o CSV (ate 5.000 linhas).':'Leitura parcial; continue para ampliar a amostra.')}}});
  }
  function ask() {
    const p=pending;if(!p)return;
    if(p.socket.readyState!==1){finish('A conexao do jogo foi interrompida.');return;}
    p.seq=++sequence;
    clearTimeout(p.timer);p.timer=setTimeout(()=>finish('O mercado nao respondeu. A amostra recebida foi preservada.'),12000);
    try{p.socket.send(JSON.stringify({t:'market.historicoGlobal',tipo:'pokemon',pagina:p.page,seq:p.seq,...(p.query?{busca:p.query}:{})}));}
    catch{finish('Nao foi possivel consultar o mercado.');}
  }
  function capture(m,socket) {
    const p=pending;
    if(m?.t==='market'&&m.aba==='vitrine'&&Array.isArray(m.linhas)) {
      for(const l of m.linhas.slice(0,1000)){const r=row(l,'offer');if(r)offers.set(r.id,r);}
      if(offers.size>2000)for(const id of [...offers.keys()].slice(0,offers.size-2000))offers.delete(id);
    }
    if(!p||socket!==p.socket||m?.t!=='market'||m.aba!=='historicoGlobal'||m.seq!==p.seq)return;
    clearTimeout(p.timer);
    if(!Array.isArray(m.linhas)||m.linhas.length>1000){finish('Formato do mercado mudou. Atualize o leitor.');return;}
    p.rows.push(...m.linhas.map(l=>row(l,'sale')).filter(Boolean));p.pages++;p.page++;
    p.complete=m.temMais===false&&p.page<=40;
    if(p.complete||p.page>40||p.pages>=15||p.rows.length>=5000||m.linhas.length===0){finish();return;}
    if(m.temMais!==true){finish('O jogo nao informou a paginacao. Leitura parcial.');return;}
    post({requestId:p.id,progress:true,pages:p.pages,rows:p.rows.length});
    // Sequential reads only. No buying, listing, CSV quota or game UI navigation.
    p.next=setTimeout(ask,500);
  }
  function read(id,socket,options={}) {
    if(typeof id!=='string'||id.length>100)return;
    if(pending){post({requestId:id,error:'Aguarde a leitura em andamento.'});return;}
    if(!socket||socket.readyState!==1){post({requestId:id,error:'Entre na conta do jogo antes de atualizar o mercado.'});return;}
    if(Date.now()-lastStart<5000){post({requestId:id,error:'Aguarde cinco segundos entre consultas.'});return;}
    lastStart=Date.now();
    pending={id,socket,query:typeof options.query==='string'?options.query.trim().slice(0,80):'',page:Number.isInteger(options.page)?Math.max(0,Math.min(40,options.page)):0,seq:0,pages:0,rows:[],complete:false};
    // Two public listing pages, sampled separately from completed sales.
    try{socket.send(JSON.stringify({t:'market.listar',tipo:'pokemon',moeda:'gold',pagina:0,especieId:0,busca:pending.query}));
      socket.send(JSON.stringify({t:'market.listar',tipo:'pokemon',moeda:'orb',pagina:0,especieId:0,busca:pending.query}));}catch{}
    ask();
  }
  function cancel(id){if(pending?.id===id)finish('Leitura interrompida; amostra preservada.');}
  function disconnect(socket){if(pending?.socket===socket)finish('A conta desconectou. Atualize apos entrar novamente.');}
  Object.defineProperty(window,'__spkMarket',{value:Object.freeze({capture,read,cancel,disconnect}),configurable:false});
})();
