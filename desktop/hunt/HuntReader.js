(() => {
  if (window.top !== window || !['pokeidle.io', 'www.pokeidle.io'].includes(location.hostname) || window.__spkHunt) return;
  const types = new Set('NORMAL FIRE WATER GRASS ELECTRIC ICE FIGHTING POISON GROUND FLYING PSYCHIC BUG ROCK GHOST DRAGON DARK STEEL FAIRY'.split(' '));
  const sessionNotify=(method,...args)=>{try{window.__spkSession?.[method]?.(...args)}catch{}};
  const scalar = v => typeof v === 'string' ? v.slice(0, 120) : typeof v === 'number' && Number.isFinite(v) ? v : typeof v === 'boolean' || v === null ? v : undefined;
  const pick = (o, keys) => Object.fromEntries(keys.filter(k => o && Object.hasOwn(o, k)).map(k => [k, scalar(o[k])]).filter(([, v]) => v !== undefined));
  const numeric = o => Object.fromEntries(Object.entries(o || {}).filter(([k, v]) => /^[a-zA-Z]+$/.test(k) && typeof v === 'number' && Number.isFinite(v)).slice(0, 30));
  const quantities=o=>o&&typeof o==='object'?Object.fromEntries(Object.entries(o).filter(([k,v])=>/^\d+$/.test(k)&&Number.isSafeInteger(v)&&v>=0).slice(0,5000)):null;
  const safeTypes = list => [...new Set((Array.isArray(list) ? list : []).map(t => String(t).toUpperCase()).filter(t => types.has(t)))].slice(0, 2);
  const pokemon = (p,previous={}) => {
    const result={...previous,...pick(p,['id','speciesId','nome','level','hp','maxHp','poder','shiny','slot','quality','qualidade','potencia','xp','xpNivel','xpProximo','tmElemental','tmFisico','tmAoe'])};
    if(Object.hasOwn(p,'tipos'))result.tipos=safeTypes(p.tipos);
    for(const key of ['stats','ivs','refino'])if(Object.hasOwn(p,key))result[key]=p[key]===null?{}:{...previous[key],...numeric(p[key])};
    result.observedAt=Date.now();
    return result;
  };
  const species = new Map(), rawSpecies=new Map(), owned = new Map(), catalogueSeen=new Set();
  let player = {}, hunts = [], table = {}, capturedAt = null, receivedWelcome = false;
  let xpBonusSignature='';
  let boostTypes = [], farmEventoPct = 0, amplification = null, catalogueError = null;
  let reading = false, liveSocket = null, pendingTravel = null;
  const readRequests=new Set(),evolutionQueries=new Map();
  let alertEpoch='',alertSequence=0,lastAlertStatus=0;
  const itemNames=new Map();let marketItemIds=null;
  const dropFallbackNames=new Map([[70000,'Bronze Boss Token'],[70011,'Key Fragment'],[70012,'Shiny Stone Fragment'],[70013,'Bicycle Fragment'],[70014,'Mega Stone Fragment'],[70015,'Mega Shiny Stone Fragment'],[70017,'Shiny Egg Fragment'],[70018,'Sacrifice Bone'],[59194,'Elemental TM Disk Fragment'],[40530,'AoE TM Disk Piece']]);
  const sessionItemIcons=new Map();
  const partnerSignatures=new Map();
  const boostSignatures=new Map();
  const boostValues=new Map();
  function publishBoosts(e){
    for(const[field,platform]of [['twitch','Twitch'],['kick','Kick']]){
      if(!Object.hasOwn(e,field))continue;
      const value=e[field],known=!!value&&Object.hasOwn(value,'bonus');
      if(known)boostValues.set(field,Object.fromEntries(Object.entries(value.bonus||{}).filter(([key,until])=>/^[a-zA-Z0-9_-]{1,32}$/.test(key)&&Number.isFinite(until)&&until>=0).slice(0,16)));
      const bonuses=known?Object.entries(value.bonus||{}).filter(([key,until])=>/^[a-zA-Z0-9_-]{1,32}$/.test(key)&&Number.isFinite(until)&&until>=0).slice(0,16).map(([kind,until])=>({kind,expiresAt:until>0?until+serverOffset:0})):[];
      const signature=JSON.stringify({known,bonuses});if(boostSignatures.get(platform)===signature)continue;boostSignatures.set(platform,signature);
      window.chrome?.webview?.postMessage({type:'spk:stream-boosts',platform,known,bonuses,observedAt:Date.now()});
    }
  }
  function publishPartners(e){
    for(const [field,platform,login]of [['twitch','Twitch','login'],['kick','Kick','slug']]){
      if(!Array.isArray(e[field]?.oficiais))continue;
      const channels=[...new Map(e[field].oficiais.slice(0,500).filter(c=>c&&typeof c[login]==='string'&&/^[a-z0-9_.-]{2,25}$/i.test(c[login])).map(c=>[c[login].toLowerCase(),{name:c[login].toLowerCase(),online:c.aoVivo===true}])).values()];
      const signature=JSON.stringify(channels);if(partnerSignatures.get(platform)===signature)continue;partnerSignatures.set(platform,signature);
      window.chrome?.webview?.postMessage({type:'spk:official-partners',platform,channels});
    }
  }
  const wildSlots=new Map();
  let lastIdentity = null, markers = null, cataloguePrepared = false;
  let combatRules = {}, tmFactory = null, statsFactory=null, hpFactory=null, serverOffset=0, measurement=null, requestSequence=0;
  const serverNow=()=>Date.now()-serverOffset;
  function resetMeasurement(){measurement={pokemonId:player.activeId??null,huntSlug:player.huntSlug??null,startedAt:Date.now(),kills:0,xpPokemon:0,xpTreinador:0,gold:0};}
  function finishTravel(success,error){
    if(!pendingTravel)return;
    const request=pendingTravel;pendingTravel=null;clearTimeout(request.timer);
    window.chrome?.webview?.postMessage({type:'spk:hunt-travel',requestId:request.id,slug:request.slug,success,error});
  }
  function currentBonus(){
    const b=player.bonusXp;if(!b||!(b.tr>0)||!(b.pk>0))return null;
    const product=(list,key)=>list.reduce((value,p)=>value*(Number(p[key])||1),1);
    const parts=b.partes||[],live=parts.filter(p=>!(p.ate>0)||p.ate>serverNow());
    return {tr:b.tr/product(parts,'tr')*product(live,'tr'),pk:b.pk/product(parts,'pk')*product(live,'pk'),observedAt:Date.now(),source:'total-servidor',partes:[...live.map(p=>({...p,expiresAt:p.ate>0?p.ate+serverOffset:0})),...(Math.abs(b.tr/product(parts,'tr')-1)>0.0001||Math.abs(b.pk/product(parts,'pk')-1)>0.0001?[{id:'outros',tr:b.tr/product(parts,'tr'),pk:b.pk/product(parts,'pk'),expiresAt:0}]:[])],residual:{tr:b.tr/product(parts,'tr'),pk:b.pk/product(parts,'pk')}};
  }
  function shinyEvent(kind,pk,origin,actorNick,id,eventId) {
    if(!actorNick)return;
    const speciesId=Number(pk?.speciesId??pk?.pokeId);
    const name=[pk?.nome,pk?.name,pk?.n,species.get(speciesId)?.name,rawSpecies.get(speciesId)?.name].find(v=>typeof v==='string'&&v.trim());
    window.chrome?.webview?.postMessage({type:'spk:shiny-event',kind,origin,actorNick,
      pokemon:name?name.trim().slice(0,80):'Pokémon não identificado',
      level:Number.isInteger(pk?.level??pk?.nv)?(pk.level??pk.nv):null,
      pokemonId:pk?.id!=null?String(pk.id).slice(0,100):id!=null?String(id).slice(0,100):null,eventId});
  }
  function rememberWild(p){
    const slot=p?.slot??p?.s;if(slot==null)return;
    const key=String(slot),previous=wildSlots.get(key)||{};
    const value={...previous,seenAt:Date.now()};
    for(const [field,v]of Object.entries({nome:p.nome??p.n??p.name,level:p.level??p.nv,speciesId:p.speciesId??p.pokeId}))
      if(v!==undefined)value[field]=scalar(v);
    wildSlots.set(key,value);
    for(const [id,row]of wildSlots)if(Date.now()-row.seenAt>120000)wildSlots.delete(id);
    if(wildSlots.size>512)wildSlots.delete(wildSlots.keys().next().value);
  }

  function catalogue(data,path) {
    if(path)catalogueSeen.add(path);
    cataloguePrepared = false;
    for (const row of (data?.creatures || []).slice(0, 5000)) {
      if (!Number.isInteger(row.pokeId)) continue;
      rawSpecies.set(row.pokeId, {
        ...pick(row, ['pokeId', 'name', 'type1', 'type2', 'looktype', 'huntLevel', 'baseHp', 'baseAtk', 'baseDef', 'baseSpAtk', 'baseSpDef', 'baseSpeed', 'experience', 'sellValue', 'evolvesToId', 'evolveLevel']),
        attacks: (row.attacks || []).slice(0, 40).map(a => pick(a, ['name', 'type', 'learnLevel', 'power', 'category', 'cooldownMs', 'categoriaFixa'])),
      });
    }
    for(const [id,row]of rawSpecies)species.set(id,row);
    try{window.__spkSniper?.species(species)}catch{}
  }

  // Observacao passiva: devolve exatamente a mesma resposta e nao altera os pedidos.
  const fetchOriginal = window.fetch;
  const cataloguePaths = new Set(['/assets/creatures.json', '/assets/creatures-novos.json', '/assets/creatures-outland-novos.json', '/assets/creatures-formas.json']);
  window.fetch = function (...args) {
    const result = Reflect.apply(fetchOriginal, this, args);
    try {
      const uri = new URL(typeof args[0] === 'string' || args[0] instanceof URL ? args[0] : args[0].url, location.href);
      if (uri.origin === location.origin && cataloguePaths.has(uri.pathname))
        result.then(r => { if (r.ok) return r.clone().json().then(data=>catalogue(data,uri.pathname)); }).catch(() => { catalogueError = 'Catalogo parcial'; });
    } catch {}
    return result;
  };

  function capture(message, socket) {
    if(message?.t!=='welcome'&&(!liveSocket||socket!==liveSocket))return;
    try{window.__spkSales?.capture(message,socket,lastIdentity)}catch{}
    try{window.__spkPvp?.capture(message,socket)}catch{}
    try{window.__spkPrey?.capture(message,socket)}catch{}
    try{window.__spkPersonalTools?.capture(message,socket)}catch{}
    sessionNotify('touch');
    if(message?.t==='orbs'&&typeof message.saldo==='number'&&Number.isFinite(message.saldo))player.orbs=message.saldo;
    if(message?.t==='market')window.__spkMarket?.capture(message,socket);
    if(message?.t==='campo.init'||message?.t==='campo'){
      sessionNotify('field',message);
      if(message.t==='campo.init')wildSlots.clear();
      if(message.centro!==true)for(const mob of (Array.isArray(message.mobs)?message.mobs:[]).slice(0,512))rememberWild(mob);
      // Keep recently fallen slots briefly: a late capture result can arrive after 'fora'.
      return;
    }
    if(message?.t==='erro'&&pendingTravel?.sent&&/(hunt|mapa|centro|combate|nivel|safari|arena)/i.test(String(message.chave||'')+' '+String(message.msg||''))){
      finishTravel(false,typeof message.msg==='string'?message.msg.slice(0,180):'O jogo recusou a troca de hunt. Confira o nível e a espera de combate.');return;
    }
    if(message?.t==='shiny.captura'&&message.pokemon) {
      shinyEvent('shiny-captured',message.pokemon,'announcement',typeof message.nick==='string'?message.nick.trim():null);
      return;
    }
    if(message?.t==='batalha'&&Array.isArray(message.ev)) {
      const events=message.ev.filter(e=>e&&typeof e==='object').slice(0,500);
      sessionNotify('battle',events);
      const packetId=alertEpoch+':'+(++alertSequence);
      events.forEach((e,index)=>{
        if(!lastIdentity||!((e.k==='morte'&&e.quem==='selvagem')||e.k==='bossMorto'))return;
        for(const [dropIndex,d]of (Array.isArray(e.drops)?e.drops:[]).slice(0,200).entries()){
          if(!d||typeof d!=='object')continue;
          const qty=d.qtd===undefined?1:Number(d.qtd);
          if(!Number.isSafeInteger(qty)||qty<1||qty>1000000)continue;
          const name=typeof d.nome==='string'?d.nome:typeof d.name==='string'?d.name:itemNames.get(Number(d.itemId))||dropFallbackNames.get(Number(d.itemId))||`Item #${Number(d.itemId)||'?'}`;
          window.chrome?.webview?.postMessage({type:'spk:item-event',eventId:`${packetId}:${index}:drop:${dropIndex}`,actorNick:lastIdentity,
            marketEligible:marketItemIds?marketItemIds.has(Number(d.itemId)):null,item:name.slice(0,100),icon:sessionItemIcons.get(Number(d.itemId))??null,itemId:Number.isSafeInteger(Number(d.itemId))&&Number(d.itemId)>0?Number(d.itemId):null,quantity:qty,origin:'battle',outland:/outland/i.test(String(hunts.find(h=>h.slug===player.huntSlug)?.regiao??hunts.find(h=>h.slug===player.huntSlug)?.region??'')+' '+String(player.huntSlug??''))});
        }
      });
      for(const e of events){
        if(lastIdentity&&['twitchBonus','kickBonus'].includes(e.k)&&typeof e.tipo==='string'&&/^[a-zA-Z0-9_-]{1,32}$/.test(e.tipo)&&Number.isFinite(e.ate)){
          const field=e.k==='twitchBonus'?'twitch':'kick';publishBoosts({[field]:{bonus:{...boostValues.get(field),[e.tipo]:e.ate}}});
        }
        if(e.k==='spawn'||e.k==='morte')rememberWild(e.pokemon?{...e,...e.pokemon}:e);
        if(e.k==='evento')farmEventoPct=Number(e.evento?.farmPct)||0;
        if(e.k==='hunt'&&Number.isFinite(e.trocaLivreEm))player.trocaLivreEm=e.trocaLivreEm;
        if(e.k==='morte'&&e.quem==='selvagem'&&measurement&&player.huntSlug&&!player.noCentro&&!player.boss?.arena&&!player.mistico&&!player.safari?.dentro){
          measurement.kills++;for(const [key,value]of Object.entries({xpTreinador:e.xpTreinador??e.xp,xpPokemon:e.xpPokemon??e.xp,gold:e.ouro})){if(Number.isFinite(value)&&value>=0)measurement[key]+=value;}
        }
      }
      for(const [index,e] of events.entries()) {
        if((e.k==='capturado'||e.k==='ovoChocou')&&e.pokemon?.shiny===true)
          shinyEvent('shiny-captured',e.pokemon,'battle',lastIdentity,null,`${packetId}:${index}:captured`);
        else if(e.k==='bola'&&e.shiny===true&&e.sucesso!==true)
          shinyEvent('shiny-seen',{...wildSlots.get(String(e.slot)),...e,...(e.pokemon||{})},'battle',lastIdentity,e.slot,`${packetId}:${index}:seen`);
      }
      return;
    }
    if (!message || !['welcome', 'estado'].includes(message.t)) return;
    if (message.t === 'welcome') {
      finishTravel(false,'A sessão reconectou. Atualize a leitura e tente novamente.');
      liveSocket = socket;
      wildSlots.clear();
      partnerSignatures.clear();
      boostSignatures.clear();
      boostValues.clear();
      alertEpoch=Date.now().toString(36)+'-'+Math.random().toString(36).slice(2,10);alertSequence=0;
      marketItemIds=Array.isArray(message.mercado?.catalogo)?new Set(message.mercado.catalogo.map(i=>i.id)):null;
      try{window.__spkSniper?.catalog(message.mercado?.catalogo||[]);window.__spkSniper?.updateState(message.estado);window.__spkSniper?.mergeCatalog(message.mercado?.catalogo)}catch{}
      itemNames.clear();sessionItemIcons.clear();for(const item of [...(message.itensNossos||[]),...(message.mercado?.catalogo||[])].slice(0,10000))if(Number.isSafeInteger(item.id)){
        if(typeof(item.nome??item.name)==='string')itemNames.set(item.id,(item.nome??item.name).slice(0,100));
        if(typeof item.icon==='string'&&item.icon.length<200&&/^[\w/.-]+$/.test(item.icon)&&!item.icon.includes('..'))sessionItemIcons.set(item.id,item.icon.startsWith('/')?item.icon:'/assets/'+(item.icon.startsWith('site/')?item.icon:'site/assets/items/'+item.icon));
      }
      sessionItemIcons.set(70070,'/img/itens/golden-potion.png');
      lastIdentity=null;
      window.chrome?.webview?.postMessage({type:'spk:account-identity',nick:null});
      receivedWelcome = true;
      owned.clear(); player = {};measurement=null;serverOffset=0;
      hunts = (Array.isArray(message.hunts) ? message.hunts : []).slice(0, 3000).map(h => ({
        ...pick(h, ['id', 'slug', 'nome', 'name', 'nivel', 'level', 'regiao', 'region', 'area', 'xp', 'gold', 'ouro']),
        especies: (h.especies || []).slice(0, 100).map(e => pick(e, ['pokeId', 'pontos', 'nome']))
      }));
      table = {};
      for (const attack of types) {
        const row = message.tabelaTipos?.[attack];
        if (!row || typeof row !== 'object') continue;
        table[attack] = {};
        for (const defend of types) if ([0, 0.25, 0.5, 1, 2, 4].includes(row[defend])) table[attack][defend] = row[defend];
      }
      boostTypes = (message.tiposBoost || []).slice(0, 30).map(b => pick(b, ['chave', 'mult']));
      amplification = typeof message.ampliacaoHunt === 'number' ? message.ampliacaoHunt : null;
      combatRules = {
        amplification: Number(message.ampliacaoHunt)||1.5,
        wildHp: Number(message.multHpSelvagem)||5,
        wildDamage: Number(message.multDanoSelvagem)||1.8
      };
      farmEventoPct = Number(message.evento?.farmPct) || 0;
    }
    const e = message.estado;
    if (!e || typeof e !== 'object') return;
    publishPartners(e);
    if (e.cheio) { owned.clear(); player = {}; }
    Object.assign(player, pick(e, ['nome', 'nick', 'level','xp','xpNivel','xpProximo', 'activeId', 'huntSlug', 'gold','orbs', 'guildBonusPct','centroLivreEm','trocaLivreEm','ondaSeq','combateOndaSeq']));
    for(const field of ['items','balls'])if(Object.hasOwn(e,field))player[field]=quantities(e[field]);
    if(Object.hasOwn(e,'automation')){
      player.automation=pick(e.automation,['autoPotion','autoBall','autoBallSemParar','autoBallAteCapturar']);
      for(const field of ['potionIds','ballIds'])player.automation[field]=(Array.isArray(e.automation?.[field])?e.automation[field]:[]).filter(v=>Number.isSafeInteger(v)&&v>0).slice(0,20);
    }
    if(Number.isFinite(e.servidorAgora))serverOffset=Date.now()-e.servidorAgora;
    publishBoosts(e);
    if(Object.hasOwn(e,'bonusXp')){
      player.bonusXp=e.bonusXp?{...numeric(pick(e.bonusXp,['tr','pk'])),partes:(e.bonusXp.partes||[]).slice(0,60).map(p=>({...pick(p,['id']),...numeric(pick(p,['tr','pk','ate']))}))}:null;
    }
    const xpSignature=JSON.stringify(player.bonusXp??null);
    if(xpSignature!==xpBonusSignature){xpBonusSignature=xpSignature;window.chrome?.webview?.postMessage({type:'spk:hunt-xp-changed'});}
    const nick=typeof player.nick==='string'?player.nick:typeof player.nome==='string'?player.nome:null;
    if(nick&&nick!==lastIdentity){lastIdentity=nick;window.chrome?.webview?.postMessage({type:'spk:account-identity',nick});}
    window.__spkGameEventsReady=!!lastIdentity;
    if(Date.now()-lastAlertStatus>=30000){lastAlertStatus=Date.now();window.chrome?.webview?.postMessage({type:'gpokefarm:alert-monitor-status',state:lastIdentity?'ready':'limited',source:'sessao-eventos',detail:lastIdentity?'Fluxo da conta conectado: drops e shinies acompanhados.':'Aguardando identificação da conta.'});}
    if (Object.hasOwn(e, 'safari')) player.safari = pick(e.safari, ['dentro']);
    if (Object.hasOwn(e, 'boss')) player.boss = pick(e.boss, ['arena']);
    if (Object.hasOwn(e, 'mistico')) player.mistico = !!e.mistico;
    if (Object.hasOwn(e, 'noCentro')) player.noCentro = !!e.noCentro;
    if (Object.hasOwn(e, 'loja')) player.loja = { ...pick(e.loja, ['vipAte']), boosts: numeric(e.loja?.boosts) };
    if (Object.hasOwn(e, 'guild')) player.guild = pick(e.guild, ['boostAte']);
    if (Array.isArray(e.pokemons)) { owned.clear(); for (const p of e.pokemons.slice(0, 5000)) owned.set(String(p.id), pokemon(p)); }
    for (const p of (Array.isArray(e.pkMud) ? e.pkMud : []).slice(0, 5000)) owned.set(String(p.id), pokemon(p,owned.get(String(p.id))));
    for (const id of (Array.isArray(e.pkFora) ? e.pkFora : []).slice(0, 5000)) owned.delete(String(id));
    capturedAt = Date.now();
    if(!measurement||String(measurement.pokemonId)!==String(player.activeId)||measurement.huntSlug!==player.huntSlug||player.noCentro||player.boss?.arena||player.mistico||player.safari?.dentro)resetMeasurement();
    if(pendingTravel&&player.huntSlug===pendingTravel.slug&&!player.noCentro)finishTravel(true);
    sessionNotify('update',player,owned,hunts,itemNames,sessionItemIcons,serverOffset);
    try{window.__spkSniper?.updateState(e)}catch{}

  }
  const WebSocketOriginal = window.WebSocket;
  window.WebSocket = new Proxy(WebSocketOriginal, {
    construct(Target, args, NewTarget) {
      const socket = Reflect.construct(Target, args, NewTarget);
      socket.addEventListener('message', event => {
        try { if (typeof event.data === 'string' && event.data.length < 12000000) capture(JSON.parse(event.data), socket); } catch {}
      });
      socket.addEventListener('close',()=>{
        if(socket!==liveSocket)return;
        window.__spkMarket?.disconnect(socket);
        try{window.__spkPvp?.disconnect()}catch{}
        try{window.__spkPersonalTools?.disconnect()}catch{}
        sessionNotify('disconnect');
        liveSocket=null;lastIdentity=null;wildSlots.clear();window.__spkGameEventsReady=false;receivedWelcome=false;measurement=null;finishTravel(false,'A conexão do jogo foi interrompida.');
        window.chrome?.webview?.postMessage({type:'spk:account-identity',nick:null});
      });
      return socket;
    }
  });

  async function evolutionSnapshot() {
    const edges=[],warnings=[];
    const deadline=async(p,ms)=>{let timer;try{return await Promise.race([p,new Promise((_,reject)=>{timer=setTimeout(()=>reject(new Error('timeout')),ms)})]);}finally{clearTimeout(timer);}};
    let branches=null,megas=null,stones=null;
    try{[branches,megas,stones]=await deadline(Promise.all([import('/shared/evolucoes-ramificadas.mjs'),import('/shared/megas.mjs'),import('/shared/pedras-evolucao.mjs')]),6000);}
    catch{warnings.push('Regras complementares indisponíveis nesta leitura. Busque novamente para tentar atualizar.');}
    // Clones de Orre sao especies de combate distintas, nao novas etapas da linhagem comum.
    const catalogue=new Map([...species].filter(([id])=>!(id>=13000&&id<14000)));
    const item=name=>name?{name}:null;
    if(branches)branches.alinharNivelPadraoRamificado([...catalogue.values()]);
    for(const source of catalogue.values()){
      if(source.pokeId>=2001&&source.pokeId<3000)continue;
      const destinations=branches?branches.destinosDeEvolucao(source,id=>catalogue.get(id)):
        source.evolvesToId&&catalogue.has(source.evolvesToId)?[{pokeId:source.evolvesToId,nivel:source.evolveLevel,especie:catalogue.get(source.evolvesToId),temArte:null}]:[];
      for(const target of destinations){
        const type=branches?.tipoDaPedraDeEvolucao(source,target.especie),stone=stones?.PEDRA_POR_TIPO?.[type];
        edges.push({from:source.pokeId,to:target.pokeId,kind:'evolution',level:Number.isFinite(target.nivel)?target.nivel:null,hasArt:target.temArte,
          item:item(stone),shinyItem:item(stone?type.charAt(0)+type.slice(1).toLowerCase()+' Shiny Stone':null)});
      }
      for(const meta of megas?.megasDaEspecie(source.pokeId)||[]){
        const target=megas.pokeIdDaMega(meta);if(!catalogue.has(target))continue;
        edges.push({from:source.pokeId,to:target,kind:'mega',level:null,hasArt:branches?.temArteJogavel(catalogue.get(target))??null,shinyAllowed:megas.megaTemShiny(meta),
          item:item(meta.pedra),shinyItem:megas.megaTemShiny(meta)?item('Shiny '+meta.pedra):null});
      }
    }
    const evoRequest=[...readRequests].find(id=>id.startsWith('evo:'));
    const normalize=value=>String(value||'').normalize('NFD').replace(/[\u0300-\u036f]/g,'').toLowerCase().replace(/[^a-z0-9]/g,'');
    const query=evolutionQueries.get(evoRequest);
    const selectedSpecies=query?[...catalogue.values()].find(s=>normalize(s.name)===normalize(query))?.pokeId??null:Number(evoRequest?.split(':').at(-1))||null;
    const family=new Set(catalogue.has(selectedSpecies)?[selectedSpecies]:[]),queue=[...family];
    while(queue.length&&family.size<40){const id=queue.shift();for(const edge of edges){const other=edge.from===id?edge.to:edge.to===id?edge.from:null;if(other&&!family.has(other)&&family.size<40){family.add(other);queue.push(other);}}}
    const portraits=new Map();
    try{
      const sprites=await deadline(import('/sprites.mjs'),3000);
      let bytes=0;
      await deadline(Promise.all([...family].slice(0,24).map(async id=>{
        const look=species.get(id)?.looktype;if(!Number.isInteger(look)||look<=1)return;
        try{const outfit=await sprites.carregarOutfit(look),frame=(outfit?.byDir?.[3]||Object.values(outfit?.byDir||{})[0])?.[0];if(!frame)return;
          const canvas=document.createElement('canvas');canvas.width=96;canvas.height=96;
          const ctx=canvas.getContext('2d');if(!ctx)return;ctx.imageSmoothingEnabled=false;
          const scale=Math.min(88/frame.w,88/frame.h);ctx.drawImage(outfit.imagens[frame.pagina||0],frame.x,frame.y,frame.w,frame.h,(96-frame.w*scale)/2,(96-frame.h*scale)/2,frame.w*scale,frame.h*scale);
          const image=canvas.toDataURL('image/png');if(image.length<24000&&bytes+image.length<384000){portraits.set(id,image);bytes+=image.length;}
        }catch{}
      })),4000);
    }catch{warnings.push('Algumas imagens podem não estar disponíveis.');}
    return {edges:edges.slice(0,10000),selectedSpecies,readAt:Date.now(),warnings,
      species:[...catalogue.values()].map(s=>({...pick(s,['pokeId','name','type1','type2','baseHp','baseAtk','baseDef','baseSpAtk','baseSpDef','baseSpeed','huntLevel']),sprite:portraits.get(s.pokeId)||null}))};
  }

  async function read(requestId,options) {
    if(typeof requestId!=='string'||requestId.length>160)return;
    if(readRequests.size>=8){window.chrome?.webview?.postMessage({type:'spk:hunt-snapshot',requestId,error:'Muitas leituras simultâneas. Aguarde e tente novamente.'});return;}
    if(requestId.startsWith('evo:')&&typeof options?.name==='string')evolutionQueries.set(requestId,options.name.slice(0,80));
    readRequests.add(requestId);
    if (reading) return;
    reading = true;
    const post = payload => {
      for(const id of readRequests){
        const value=id.startsWith('evo:')&&payload.snapshot?{snapshot:{version:1,source:'catalogo-publico',readAt:payload.snapshot.readAt,evolution:payload.snapshot.evolution,cataloguePrepared:payload.snapshot.cataloguePrepared,catalogueError:payload.snapshot.catalogueError}}:payload;
        window.chrome?.webview?.postMessage({type:'spk:hunt-snapshot',requestId:id,...value});evolutionQueries.delete(id);
      }
      readRequests.clear();
    };
    try {
      // Catalogo publico: so busca se nao foi observado no carregamento do jogo.
      if (catalogueSeen.size<cataloguePaths.size && (receivedWelcome||[...readRequests].some(id=>id.startsWith('evo:')))) {
        await Promise.all([...cataloguePaths].filter(path=>!catalogueSeen.has(path)).map(async path => {
          try { const r = await fetchOriginal(path, { signal: AbortSignal.timeout(6000) }); if (r.ok) catalogue(await r.json(),path); }
          catch { catalogueError = 'Catalogo parcial'; }
        }));
      }
      if (!receivedWelcome && ![...readRequests].every(id=>id.startsWith('evo:'))) { post({ error: 'Aguardando dados da sessão. Recarregue o jogo desta conta, entre e tente novamente.' }); return; }
      if (!tmFactory) {
        try {
          let timer;
          const module=await Promise.race([import('/shared/tm-elemental.mjs'),new Promise((_,reject)=>{timer=setTimeout(()=>reject(new Error('timeout')),4000)})]).finally(()=>clearTimeout(timer));
          tmFactory=module.golpeTmElemental;
        } catch {}
      }
      if (!cataloguePrepared && species.size) {
        try {
          let timer;
          const [moves,sheets,adjustments,outland,evolutions,megas,remapping,gym,overrideResponse] = await Promise.race([
            Promise.all([import('/shared/golpes-especiais.mjs'),import('/shared/golpes-planilhas.mjs'),import('/shared/ajustes-especie-espelho.mjs'),import('/shared/herdar-base-outland.mjs'),import('/shared/evolucoes-cruzadas.mjs'),import('/shared/megas.mjs'),import('/shared/outland.mjs'),import('/shared/ginasios.mjs'),fetchOriginal('/assets/creatures-audit-overrides.json',{signal:AbortSignal.timeout(6000)})]),
            new Promise((_,reject)=>{timer=setTimeout(()=>reject(new Error('timeout')),7000)})
          ]).finally(()=>clearTimeout(timer));
          const list=[...rawSpecies.values()].map(s=>({...s,attacks:s.attacks.map(a=>({...a}))}));
          remapping.aplicarRemapOutlandLista(list);
          if(overrideResponse.ok)for(const o of (await overrideResponse.json()).overrides||[]) {
            const s=list.find(s=>s.pokeId===o.pokeId);if(!s)continue;
            Object.assign(s,numeric(Object.fromEntries(['baseHp','baseAtk','baseDef','baseSpAtk','baseSpDef','baseSpeed'].map(k=>[k,o[k]]))));
            if(Array.isArray(o.attacks))s.attacks=o.attacks.slice(0,40).map(a=>pick(a,['name','type','learnLevel','power','category','cooldownMs','categoriaFixa']));
          }
          adjustments.aplicarAjustesTipos(id=>list.filter(c=>c.pokeId===id));
          sheets.aplicarGolpesDasPlanilhas(id=>list.filter(c=>c.pokeId===id));
          outland.herdarBaseOutland(list);
          evolutions.aplicarCadeiasTruncadas(list);evolutions.normalizarEvolveLevel600(list);
          for(const s of list)s.attacks=moves.golpesDaFicha(s);
          evolutions.aplicarEvolucoesEntreGeracoes(list);
          evolutions.corrigirNiveisDeEvolucao(list);
          list.push(...megas.criarEspeciesMega(list));
          species.clear();for(const s of list)species.set(s.pokeId,s);
          statsFactory=gym.statsNoNivel;
          hpFactory=gym.hpDeCombateGinasio;
          catalogueError=catalogueSeen.size===cataloguePaths.size?null:'Catálogo incompleto: aguardando arquivos públicos do jogo.';
          cataloguePrepared=true;
          try{window.__spkSniper?.species(species,true)}catch{}
        } catch (failure) { catalogueError='Catálogo parcial: '+String(failure?.message||'não foi possível aplicar todas as bases e golpes atuais do jogo').slice(0,180); }
      }
      if([...readRequests].some(id=>id.startsWith('evo:'))){
        const evolution=await evolutionSnapshot();
        if([...readRequests].every(id=>id.startsWith('evo:'))){
          post({snapshot:{version:1,source:'sessao-pokeidle',readAt:Date.now(),evolution,cataloguePrepared,catalogueError}});return;
        }
      }
      if (!markers) {
        try {
          const r=await fetchOriginal('/assets/world/map-markers.json',{signal:AbortSignal.timeout(6000)});
          if(r.ok)markers=(await r.json()).hunts || [];
        } catch {}
      }
      for(const h of hunts) {
        const marker=markers?.find(m=>m.slug===h.slug);
        if(marker?.area)h.area=scalar(marker.area);
      }
      let rates = [], estimateError = null, rateBonus=null;
      try {
        let timer;
        const module = await Promise.race([import('/hunt-analyser.mjs'), new Promise((_, reject) => { timer = setTimeout(() => reject(new Error('timeout')), 8000); })])
          .finally(() => clearTimeout(timer));
        const bonus=currentBonus(),now=serverNow();rateBonus=bonus;
        rates = hunts.map(h => {
          if (!h.especies.length || h.especies.some(e => !species.has(e.pokeId))) return null;
          try {
            const media=module.mediaPorKill(h,species,module.bonusLootPct(player,now,boostTypes,farmEventoPct));
            const tr=bonus?.tr??module.multXpTreinador(player,now,boostTypes),pk=bonus?.pk??module.multXpPokemon(player,now,boostTypes);
            const killsH=module.killsPorHora(h);
            return {slug:h.slug,killsH,baseXpPerKill:media.xp,xpTreinadorPerKill:media.xp*tr,xpPokemonPerKill:media.xp*pk,goldPerKill:media.gold,
              xpTreinadorH:media.xp*tr*killsH,xpPokemonH:media.xp*pk*killsH,goldH:media.gold*killsH,
              bonusSource:bonus?'total-servidor':'legado-parcial',xpTrainerMultiplier:tr,xpPokemonMultiplier:pk};
          } catch { return null; }
        }).filter(Boolean);
        if(!bonus)estimateError='O servidor não forneceu o bônus total de XP nesta leitura. A estimativa usa somente os bônus disponíveis.';
      } catch { estimateError = 'O módulo de estimativas do jogo não ficou disponível.'; }
      const renderedLevels = new Map([...document.querySelectorAll('.poke-linha[data-id]')].map(row => {
        const text = row.querySelector('.pl-lv')?.textContent || '';
        const value = Number(text.match(/(?:Nv|Lv|Level|Nível)\.?\s*([\d.,]+)/i)?.[1]?.replace(/\D/g, ''));
        return [row.dataset.id, Number.isFinite(value) && value > 0 ? value : null];
      }));
      const sprites = new Map();
      let spriteBytes=0;
      const portraitRows=[...document.querySelectorAll('.poke-linha[data-id]')].slice(0,80)
        .sort((a,b)=>Number(b.dataset.id===String(player.activeId))-Number(a.dataset.id===String(player.activeId)));
      for (const row of portraitRows) {
        try {
          const canvas = row.querySelector('canvas');
          if (canvas?.width > 0 && typeof canvas.toDataURL === 'function') {
            const image = canvas.toDataURL('image/png');
            if (image.length < 24000&&spriteBytes+image.length<=96000) {sprites.set(row.dataset.id,image);spriteBytes+=image.length;}
          }
          if (!sprites.has(row.dataset.id)) {
            const image = row.querySelector('img');
            const uri = new URL(image?.getAttribute?.('src') || '',location.href);
            if (uri.origin === location.origin && /\.(png|gif|webp|svg)$/i.test(uri.pathname))
              sprites.set(row.dataset.id,uri.origin+uri.pathname);
          }
        } catch {}
      }
      const pokemonSnapshot = [...owned.values()].map(p => {
        const level = Number(p.level);
        const calculated=statsFactory&&(!p.stats||Object.keys(p.stats).length<6)&&p.ivs&&Object.keys(p.ivs).length===6&&Number.isFinite(p.quality??p.qualidade)&&Number.isFinite(p.potencia)?statsFactory(p,species.get(p.speciesId),level):null;
        const stats=calculated||p.stats;
        return { ...p, sprite:sprites.get(String(p.id)) || null, level: Number.isFinite(level) && level > 0 ? level : renderedLevels.get(String(p.id)) ?? null,
          ...(p.tmElemental&&tmFactory?{tmMove:tmFactory(p.tmElemental,p.tmFisico===true)}:{}),
          ...(calculated?{stats:calculated,statsSource:'calculado-modulo-jogo'}:{}),
          ...(!(p.maxHp>0)&&hpFactory&&stats?.hp>0?{maxHp:hpFactory(stats.hp)}:{}),
          movesSource:'catalogo-atual-nivel-e-tm' };
      });
      const evolution=[...readRequests].some(id=>id.startsWith('evo:'))?await evolutionSnapshot():undefined;
      post({ snapshot: {
        version: 1, capturedAt, readAt: Date.now(), source: 'sessao-pokeidle',
        player, pokemons: pokemonSnapshot, hunts, species: [...species.values()], table, rates, evolution,
        amplification, combatRules, cataloguePrepared, catalogueError, estimateError, bonusXp:rateBonus??currentBonus(),
        measurement:measurement?{...measurement,elapsedMs:Math.max(0,Date.now()-measurement.startedAt)}:null,
        coverage: { pokemonCount: owned.size, huntCount: hunts.length, speciesCount: species.size, missingSpeciesIds:[...new Set(pokemonSnapshot.filter(p=>!species.has(p.speciesId)).map(p=>p.speciesId))], catalogueFiles:catalogueSeen.size }
      } });
    } catch { post({ error: 'Não foi possível ler os dados de hunt nesta sessão.' }); }
    finally { reading = false;for(const id of readRequests)evolutionQueries.delete(id);readRequests.clear(); }
  }
  // Dados explicitamente permitidos; viagem apenas sob pedido do usuario. Nenhum cookie/token/chat e exportado.
  function goToHunt(slug, requestId) {
    const post = (success,error) => window.chrome?.webview?.postMessage({type:'spk:hunt-travel',requestId,slug,success,error});
    const hunt = hunts.find(h=>h.slug===slug);
    if (!hunt || !liveSocket || liveSocket.readyState !== WebSocketOriginal.OPEN) { post(false,'Entre no jogo e atualize a leitura antes de ir para a hunt.'); return; }
    if (!Number.isFinite(Number(player.level)) || !Number.isFinite(Number(hunt.nivel)) || Number(player.level) < Number(hunt.nivel)) {
      post(false,'Seu treinador ainda não tem nível confirmado para esta hunt.'); return;
    }
    if ((player.safari?.dentro && !player.noCentro) || player.boss?.arena || player.mistico) {
      post(false,'Saia do Safari ou da arena pelo próprio jogo antes de trocar de hunt.'); return;
    }
    if (pendingTravel) { post(false,'Aguarde a confirmação da viagem anterior.'); return; }
    if (player.huntSlug === slug&&!player.noCentro) { post(true); return; }
    const deadline=Date.now()+25000;
    pendingTravel={slug,id:requestId,timer:null,sent:false,sequence:++requestSequence};
    function attempt(){
      if(!pendingTravel||pendingTravel.id!==requestId)return;
      if(!liveSocket||liveSocket.readyState!==WebSocketOriginal.OPEN){finishTravel(false,'A conexão do jogo foi interrompida.');return;}
      if((player.safari?.dentro&&!player.noCentro)||player.boss?.arena||player.mistico){finishTravel(false,'A conta entrou em Safari ou arena. Saia pelo próprio jogo antes de trocar de hunt.');return;}
      if(player.huntSlug===slug&&!player.noCentro){finishTravel(true);return;}
      if(Date.now()>=deadline){finishTravel(false,pendingTravel.sent?'O jogo não confirmou a viagem. Atualize a leitura.':'O combate não liberou a troca. Aguarde uma pausa entre ondas ou saia pelo Centro no próprio jogo.');return;}
      if(!pendingTravel.sent){
        const combat=!player.noCentro&&Number(player.centroLivreEm)>serverNow();
        const gate=Number(player.trocaLivreEm)>serverNow();
        if(!combat&&!gate){
          pendingTravel.sent=true;
          try{liveSocket.send(JSON.stringify({t:'hunt.select',slug}));}catch{finishTravel(false,'A conexão do jogo foi interrompida.');return;}
        }
      }
      if(pendingTravel)pendingTravel.timer=setTimeout(attempt,200);
    }
    attempt();
  }
  function sessionProfile() {
    if(!receivedWelcome||!lastIdentity||!liveSocket||liveSocket.readyState!==WebSocketOriginal.OPEN)return null;
    if((player.nick||player.nome)!==lastIdentity)return null;
    const active=owned.get(String(player.activeId));
    return {trainer:lastIdentity,trainerLevel:Number.isFinite(player.level)?player.level:null,
      pokemon:typeof active?.nome==='string'?active.nome:null,pokemonLevel:Number.isFinite(active?.level)?active.level:null};
  }
  function readMarket(id,options){window.__spkMarket?.read(id,liveSocket,options);}
  Object.defineProperty(window, '__spkHunt', { value: Object.freeze({ read, goToHunt, sessionProfile, readMarket, prepareSniper:()=>{if(!cataloguePrepared&&!reading)return read('sniper-catalog');} }), configurable: false });
})();
