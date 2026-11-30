(() => {
  if(window.top!==window||!['pokeidle.io','www.pokeidle.io'].includes(location.hostname)||window.__spkSession)return;
  const fields=['xpTrainer','xpPokemon','gold','kills','shinySeen','shinyCaught','rareDrops'];
  let context=null,connected=false,heardAt=0,segment=0,elapsed=0,owner='',totals=null,lastSave=0,portrait=null,portraitId=null,portraitReadAt=0;
  let recentCaptures=[],recentDrops=[],lastBattleAt=0,battleSequence=0;
  const supplies=[['b1','Poke Ball',5,'balls',1],['b2','Great Ball',20,'balls',2],['b3','Super Ball',50,'balls',3],['b4','Ultra Ball',130,'balls',4],['i200','Small Potion',50,'items',200],['i201','Great Potion',150,'items',201],['i202','Ultra Potion',400,'items',202],['i203','Hyper Potion',800,'items',203],['i204','Ultimate Potion',1500,'items',204],['i70070','Golden Potion',2500,'items',70070],['i205','Revive',600,'items',205],['i206','Max Revive',2500,'items',206]];
  const historyKey=()=> 'poketrainer:mobile-history:v1:'+owner.toLowerCase();
  function saveHistory(){if(!owner)return;try{localStorage.setItem(historyKey(),JSON.stringify({owner,captures:recentCaptures.slice(0,30),drops:recentDrops.slice(0,30)}))}catch{}}
  const finite=v=>typeof v==='number'&&Number.isFinite(v)&&v>=0?v:null;
  const label=v=>typeof v==='string'?v.slice(0,80):null;
  const duration=()=>elapsed+(connected?Math.max(0,Date.now()-segment):0);
  const epoch=String(window.__spkSessionEpoch||'page:'+Date.now());
  let revision='',seenShinies=new Set(),caughtShinies=new Set(),slotGeneration=new Map();
  const storageKey=()=> 'poketrainer:current-session:v2:'+owner.toLowerCase();
  function fresh(){elapsed=0;segment=Date.now();revision=epoch+':'+Date.now()+':'+Math.random().toString(36).slice(2,9);totals={startedAt:Date.now(),...Object.fromEntries(fields.map(k=>[k,0]))};seenShinies.clear();caughtShinies.clear();slotGeneration.clear();recentDrops=[];lastSave=0;}
  function save(force=false){if(!owner||!totals||!force&&Date.now()-lastSave<10000)return;lastSave=Date.now();try{localStorage.setItem(storageKey(),JSON.stringify({version:2,epoch,revision,owner,startedAt:totals.startedAt,elapsedMs:duration(),seen:[...seenShinies].slice(-2000),caught:[...caughtShinies].slice(-2000),...Object.fromEntries(fields.map(k=>[k,totals[k]]))}))}catch{}}
  function start(nick){
    if(owner&&owner!==nick){save(true);saveHistory();connected=false;portrait=null;portraitId=null;}
    if(owner!==nick||!totals){owner=nick;fresh();recentCaptures=[];recentDrops=[];lastBattleAt=0;
      try{const stored=JSON.parse(localStorage.getItem(storageKey())||'null');if(stored?.version===2&&stored.epoch===epoch&&stored.owner===nick&&typeof stored.revision==='string'&&finite(stored.elapsedMs)!==null&&stored.elapsedMs<1e12&&fields.every(k=>finite(stored[k])!==null)){elapsed=stored.elapsedMs;revision=stored.revision;totals={startedAt:finite(stored.startedAt)??Date.now(),...Object.fromEntries(fields.map(k=>[k,stored[k]]))};seenShinies=new Set((stored.seen||[]).filter(v=>typeof v==='string').slice(-2000));caughtShinies=new Set((stored.caught||[]).filter(v=>typeof v==='string').slice(-2000))}}catch{}
      try{const h=JSON.parse(localStorage.getItem(historyKey())||'null');if(h?.owner===nick){recentCaptures=(Array.isArray(h.captures)?h.captures:[]).filter(c=>c&&typeof c.id==='string'&&typeof c.name==='string'&&finite(c.at)!==null).slice(0,30);recentDrops=(Array.isArray(h.drops)?h.drops:[]).filter(c=>c&&c.sessionId===revision&&typeof c.id==='string'&&typeof c.name==='string'&&finite(c.at)!==null).slice(0,30)}}catch{}
    }
    if(!connected){segment=Date.now();connected=true;}
  }
  function reset(nick,expected){if(!connected||owner!==nick||expected!==revision)return{ok:false,detail:'A sessão mudou. Atualize a conta antes de zerar.'};fresh();save(true);saveHistory();return{ok:true,detail:'Sessão zerada. Os novos ganhos começam agora.',sessionId:revision};}
  function encounter(event){const slot=event.slot??event.s;const wave=context?.player?.ondaSeq??context?.player?.combateOndaSeq??0;return slot!=null?wave+':'+String(slot)+':'+(slotGeneration.get(String(slot))||0):'id:'+(event.pokemon?.id??event.id??'unknown:'+wave);}
  function observeShiny(event){const id=encounter(event);if(!seenShinies.has(id)){seenShinies.add(id);totals.shinySeen++;if(seenShinies.size>2000)seenShinies.delete(seenShinies.values().next().value)}}
  function field(message){if(!connected||!totals||message?.centro===true)return;for(const mob of (Array.isArray(message?.mobs)?message.mobs:[]))if(mob?.shiny===true||mob?.pokemon?.shiny===true)observeShiny(mob);save();}
  function update(player,owned,hunts,items,icons=new Map(),serverOffset=0){
    const nick=label(player.nick||player.nome);context={player,owned,hunts,items,icons,serverOffset};if(nick)start(nick);else disconnect();heardAt=Date.now();
  }
  function touch(){if(connected)heardAt=Date.now()}
  function disconnect(){if(connected){elapsed=duration();connected=false;}save(true);portrait=null;portraitId=null;}
  function special(name,id){return [70000,70011,70012,70013,70014,70015,70017,70018,59194,40530].includes(Number(id))|| /^(?:aoe tm disk piece|(?:key|bicycle|shiny stone|mega stone|mega shiny stone|shiny egg|z move|elemental tm disk) fragment|sacrifice bone|osso (?:de|do) sacrificio|fragmento de (?:bicicleta|chave|mega shiny stone|mega stone|ovo shiny|shiny stone|z move|disco tm elemental)|(?:bronze|silver|gold|golden|platinum|diamond) boss token)$/.test(String(name).normalize('NFD').replace(/[\u0300-\u036f]/g,'').toLowerCase().replace(/[^a-z0-9]+/g,' ').trim())}
  function battle(events){
    if(!connected||!totals)return;
    if(events.length)lastBattleAt=Date.now();let changed=false;
    for(const e of events){
      if(e.k==='morte'&&e.quem==='selvagem'||e.k==='bossMorto'){
        totals.kills++;
        for(const [key,value]of Object.entries({xpTrainer:e.xpTreinador??e.xp,xpPokemon:e.xpPokemon??e.xp,gold:e.k==='bossMorto'?e.valor??e.ouro:e.ouro}))if(finite(value)!==null)totals[key]+=value;
        for(const d of (Array.isArray(e.drops)?e.drops:[])){if(!d||typeof d!=='object')continue;const qty=d.qtd??1,name=d.nome??d.name??context?.items?.get(d.itemId);if(Number.isSafeInteger(qty)&&qty>0&&special(name,d.itemId)){totals.rareDrops+=qty;recentDrops.unshift({id:Date.now()+':'+(++battleSequence),name:label(name)||({70000:'Bronze Boss Token',70011:'Fragmento de Chave',70012:'Fragmento de Shiny Stone',70013:'Fragmento de Bicicleta',70018:'Osso do Sacrificio'}[Number(d.itemId)]||'Drop raro'),sessionId:revision,quantity:qty,itemId:finite(d.itemId),hunt:label(context?.hunts?.find(h=>h.slug===context?.player?.huntSlug)?.nome)||label(context?.player?.huntSlug),at:Date.now()});changed=true;}}
      }
      if((e.k==='bola'||e.k==='spawn')&&(e.shiny===true||e.pokemon?.shiny===true))observeShiny(e);
      if(e.k==='morte'&&e.quem==='selvagem'&&(e.slot??e.s)!=null){const slot=String(e.slot??e.s);slotGeneration.set(slot,(slotGeneration.get(slot)||0)+1);}
      if((e.k==='capturado'||e.k==='ovoChocou')&&e.pokemon?.shiny===true){const id=String(e.pokemon.id??encounter(e));if(!caughtShinies.has(id)){caughtShinies.add(id);totals.shinyCaught++;}}
      if((e.k==='capturado'||e.k==='ovoChocou')&&e.pokemon&&e.pokemon.id!=null){const p=e.pokemon,id=String(p.id).slice(0,80);if(!recentCaptures.some(c=>c.id===id)){recentCaptures.unshift({id,name:label(p.nome??p.name)||'Pokémon',speciesId:finite(p.speciesId),level:finite(p.level),shiny:p.shiny===true,source:e.k==='ovoChocou'?'egg':'hunt',at:Date.now()});changed=true;}}
    }
    if(changed){recentCaptures=recentCaptures.slice(0,30);recentDrops=recentDrops.slice(0,30);saveHistory();}
    save();
  }
  function stock(kind){
    const p=context.player,a=p.automation,ids=[...new Set(a?.[kind==='ball'?'ballIds':'potionIds']||[])],map=p[kind==='ball'?'balls':'items'];
    const enabled=kind==='ball'?!!(a?.autoBall||a?.autoBallSemParar||a?.autoBallAteCapturar):a?.autoPotion===true;
    const configured=ids.length>0;
    const balls={1:'/assets/site/assets/ui/ball-poke.png',2:'/assets/site/assets/ui/ball-great.png',3:'/img/ball-super.png',4:'/assets/site/assets/ui/ball-ultra.png',5:'/img/ball-beast.png'};
    const selectedItems=ids.map(id=>({id,name:kind==='ball'?({1:'Poké Ball',2:'Great Ball',3:'Super Ball',4:'Ultra Ball',5:'Beast Ball'}[id]||'Ball #'+id):label(context.items.get(id))||'Item #'+id,quantity:map?finite(map[id])??0:null,icon:(kind==='ball'?balls[id]:context.icons.get(id))||null}));
    return {configured,enabled,quantity:configured&&map?ids.reduce((total,id)=>total+(finite(map[id])??0),0):null,selected:ids.length,items:selectedItems};
  }
  function progress(p){
    if(!p||[p.xp,p.xpNivel,p.xpProximo].some(v=>finite(v)===null)||p.xpProximo<=p.xpNivel)return null;
    const current=Math.min(p.xpProximo-p.xpNivel,Math.max(0,p.xp-p.xpNivel)),total=p.xpProximo-p.xpNivel;
    return {current,total,remaining:Math.max(0,p.xpProximo-p.xp),percent:current/total*100};
  }
  function bonuses(){
    const b=context.player.bonusXp;if(!b||!(b.tr>0)||!(b.pk>0))return null;
    const parts=b.partes||[],now=Date.now()-context.serverOffset,live=parts.filter(x=>!(x.ate>0)||x.ate>now),product=(list,k)=>list.reduce((v,x)=>v*(x[k]>0?x[k]:1),1);
    const rest={id:'outros',tr:b.tr/product(parts,'tr'),pk:b.pk/product(parts,'pk')};
    if(Math.abs(rest.tr-1)>1e-4||Math.abs(rest.pk-1)>1e-4)live.push(rest);
    return {tr:b.tr/product(parts,'tr')*product(live.filter(x=>x!==rest),'tr'),pk:b.pk/product(parts,'pk')*product(live.filter(x=>x!==rest),'pk'),parts:live.filter(x=>(x.tr>0&&Math.abs(x.tr-1)>1e-4)||(x.pk>0&&Math.abs(x.pk-1)>1e-4)).map(x=>({id:label(x.id),tr:x.tr>0?x.tr:1,pk:x.pk>0?x.pk:1,remainingMs:x.ate>0?Math.max(0,x.ate-now):null}))};
  }
  function image(p){
    if(!p)return null;if(portraitId===[p.id,p.speciesId,p.nome,p.shiny].join(':')&&Date.now()-portraitReadAt<(portrait?30000:2000))return portrait;
    portraitId=[p.id,p.speciesId,p.nome,p.shiny].join(':');portrait=null;portraitReadAt=Date.now();
    try{const id=String(p.id),row=/^[a-zA-Z0-9_-]{1,100}$/.test(id)&&document.querySelector?document.querySelector('.poke-linha[data-id=\"'+id+'\"]'):[...document.querySelectorAll('.poke-linha[data-id]')].find(r=>r.dataset.id===id),canvas=row?.querySelector('canvas');if(canvas?.width>0){const ctx=canvas.getContext?.('2d');if(ctx){const pixels=ctx.getImageData(0,0,canvas.width,canvas.height).data;let visible=false;for(let i=3;i<pixels.length;i+=4)if(pixels[i]>0){visible=true;break}if(!visible)return null;}const png=canvas.toDataURL('image/png');if(png.length>=300&&png.length<24000)portrait=png;}}catch{}
    return portrait;
  }
  function summary(){
    if(!context||!owner||!totals)return null;
    const p=context.player,active=context.owned.get(String(p.activeId)),hunt=context.hunts.find(h=>h.slug===p.huntSlug);
    const ms=duration();save();
    const mode=document.documentElement?.classList?.contains('modo-ultra')===true;
    return {version:1,connected,sourceAt:heardAt,readAt:Date.now(),trainer:owner,trainerLevel:finite(p.level),
      gold:finite(p.gold),gems:finite(p.orbs),boost:bonuses()?.tr??null,bonuses:bonuses(),trainerProgress:progress(p),ultra:mode,
      status:!connected?'disconnected':p.noCentro?'center':active?.hp===0?'fainted':p.huntSlug?'hunting':'idle',
      hunt:label(hunt?.nome||hunt?.name)||label(p.huntSlug),
      pokemon:active?{id:String(active.id),name:label(active.nome),speciesId:finite(active.speciesId),level:finite(active.level),hp:finite(active.hp),maxHp:finite(active.maxHp),progress:progress(active),shiny:active.shiny===true,sprite:image(active)}:null,
      potion:stock('potion'),ball:stock('ball'),
      session:{...totals,id:revision,epoch,elapsedMs:ms,xpTrainerH:totals.xpTrainer*3600000/Math.max(1000,ms),xpPokemonH:totals.xpPokemon*3600000/Math.max(1000,ms),goldH:totals.gold*3600000/Math.max(1000,ms)}};
  }
  window.addEventListener?.('pagehide',()=>save(true));
  function mobile(){if(!context||!owner)return null;const p=context.player,h=context.hunts.find(h=>h.slug===p.huntSlug);return{lastBattleAt,region:label(h?.regiao??h?.region),outland:/outland/i.test(String(h?.regiao??h?.region??'')+' '+String(p.huntSlug??'')),captures:recentCaptures.slice(0,30),drops:recentDrops.slice(0,30),inventory:supplies.map(([key,name,price,map,id])=>({key,name,price,quantity:p[map]?finite(p[map][id])??0:null})),gold:finite(p.gold),trainer:owner};}
  Object.defineProperty(window,'__spkSession',{value:Object.freeze({update,touch,battle,field,reset,disconnect,summary,mobile}),configurable:false});
})();
