export const DAY=86400000;
export const emptyMarket=()=>({version:1,sales:[],offers:[],updatedAt:null,coverage:{complete:false,nextPage:0,query:''}});
const finite=v=>typeof v==='number'&&Number.isFinite(v)?v:null;
export const keyName=v=>String(v||'').normalize('NFD').replace(/[\u0300-\u036f]/g,'').toLowerCase().replace(/\s*\b(nv|nivel|level)\.?\s*[\d.,]+.*$/i,'').trim();
const text=v=>typeof v==='string'?v.slice(0,100):'';
export function pokemon(p={}) {
  const ivs=p.ivs&&typeof p.ivs==='object'?Object.values(p.ivs):[];
  return {id:p.id!=null?String(p.id).slice(0,100):'',speciesId:finite(p.speciesId),name:text(p.name||p.nome),
    level:finite(p.level),quality:finite(p.quality??p.qualidade),power:finite(p.power??p.potencia),
    iv:finite(p.iv??p.ivTotal)??(ivs.length===6&&ivs.every(v=>finite(v)!==null)?ivs.reduce((a,b)=>a+b,0):null),
    shiny:typeof p.shiny==='boolean'?p.shiny:null,
    zMove:typeof p.zMove==='boolean'?p.zMove:Object.hasOwn(p,'tmElemental')?!!p.tmElemental:null,
    aoe:typeof p.aoe==='boolean'?p.aoe:Object.hasOwn(p,'tmAoe')?!!p.tmAoe:null,
    sprite:typeof p.sprite==='string'&&p.sprite.length<32000&&(/^(https:\/\/pokeidle\.io\/|data:image\/png;base64,)/.test(p.sprite))?p.sprite:null};
}
export function normalizeRow(r,now=Date.now()) {
  if(!r||!['sale','offer'].includes(r.kind)||!['gold','gems'].includes(r.currency)||!(finite(r.price)>0)||r.price>Number.MAX_SAFE_INTEGER||!(finite(r.at)>0)||r.at>now+DAY)return null;
  const p=pokemon(r.pokemon);if(!p.name)return null;
  const id=text(r.id)||[r.kind,r.at,p.speciesId||keyName(p.name),r.currency,r.price].join(':');
  return {id,kind:r.kind,currency:r.currency,price:r.price,at:r.at,observedAt:finite(r.observedAt)||now,pokemon:p};
}
export function mergeMarket(old,data,now=Date.now()) {
  const map=new Map();
  const fingerprints=new Map();
  for(const raw of [...(old?.sales||[]),...(data?.sales||[])]){const r=normalizeRow(raw,now);if(r?.kind==='sale'&&r.at>=now-31*DAY){
    const p=r.pokemon,key=[Math.floor(r.at/60000),keyName(p.name),r.currency,r.price,p.level,p.iv,p.quality,p.power,p.shiny].join('|');
    const previous=fingerprints.get(key);
    // CSV dates have minute precision and no transaction ID. Match conservatively; keep distinct network IDs.
    if(previous&&(r.id.startsWith('csv:')||previous.startsWith('csv:'))){if(r.id.startsWith('csv:'))continue;map.delete(previous);}
    fingerprints.set(key,r.id);map.set(r.id,r);
  }}
  const sales=[...map.values()].sort((a,b)=>b.at-a.at).slice(0,50000);
  const offers=(data?.offers||old?.offers||[]).map(r=>normalizeRow(r,now)).filter(r=>r?.kind==='offer'&&r.observedAt>=now-300000).slice(-2000);
  const c=data?.coverage;
  return {version:1,sales,offers,updatedAt:finite(data?.updatedAt)||old?.updatedAt||now,
    coverage:c?{complete:c.complete===true,canContinue:c.complete!==true&&Number.isInteger(c.nextPage)&&c.nextPage>0&&c.nextPage<=40,nextPage:Number.isInteger(c.nextPage)?c.nextPage:0,pages:Number.isInteger(c.pages)?c.pages:0,query:text(c.query),reason:text(c.reason)}:old?.coverage||emptyMarket().coverage};
}
export function quantile(list,q){if(!list.length)return null;const a=[...list].sort((x,y)=>x-y),i=(a.length-1)*q,k=Math.floor(i);return a[k]+(a[Math.min(k+1,a.length-1)]-a[k])*(i-k);}
export const sameSpecies=(a,b)=>a.speciesId&&b.speciesId?a.speciesId===b.speciesId:keyName(a.name)===keyName(b.name);
function similarity(target,p) {
  if(!sameSpecies(target,p))return {reason:'species'};
  if(target.shiny!==null&&p.shiny!==target.shiny)return {reason:'shiny'};
  if(target.power!==null&&p.power!==target.power)return {reason:'power'};
  let score=1,known=0,unknownExtras=false;
  for(const field of ['zMove','aoe'])if(target[field]!==null){if(p[field]===null&&target[field]===false){score*=.7;unknownExtras=true;continue;}if(p[field]!==target[field])return {reason:field};known++;}
  for(const [field,tolerance]of [['level',Math.max(30,(target.level||1)*.3)],['iv',32],['quality',.25]]){
    if(target[field]===null)continue;
    if(p[field]===null){score*=.7;continue;}
    const d=Math.abs(target[field]-p[field])/tolerance;if(d>1)return {reason:field};score*=1-d*.25;known++;
  }
  return {score,known,unknownExtras};
}
export function pricePokemon(raw,data,currency='gold',days=30,now=Date.now()) {
  const target=pokemon(raw),all=(data?.sales||[]).filter(r=>r.currency===currency&&r.at>=now-days*DAY&&r.at<=now);
  const comparable=all.map(r=>{const match=similarity(target,r.pokemon);return match.reason?null:{...r,...match}}).filter(Boolean).sort((a,b)=>b.score-a.score||b.at-a.at).slice(0,500);
  const prices=comparable.map(r=>r.price),median=quantile(prices,.5),q1=quantile(prices,.25),q3=quantile(prices,.75),spread=q3-q1;
  // Remove gross outliers only when there is enough evidence; keep the original table auditable.
  const used=comparable.length>=8?comparable.filter(r=>r.price>=Math.max(0,q1-1.5*spread)&&r.price<=q3+1.5*spread):comparable;
  // Sparse markets still have a useful observed reference. Do not invent a premium for extras.
  const general=used.length?[]:all.filter(r=>sameSpecies(target,r.pokemon)&&target.shiny!==null&&r.pokemon.shiny===target.shiny&&target.power!==null&&r.pokemon.power===target.power)
    .map(r=>({...r,referenceOnly:true,score:1/(1+Math.abs((r.pokemon.level||0)-(target.level||0))/Math.max(1,target.level||1))}))
    .sort((a,b)=>b.score-a.score||b.at-a.at).slice(0,20);
  const basis=used.length?'comparable':'species-reference',pricingRows=used.length?used:general;
  const enough=pricingRows.length>0&&target.shiny!==null&&target.power!==null,values=pricingRows.map(r=>r.price),fair=quantile(values,.5),quick=quantile(values,.2),wait=quantile(values,.8);
  const midpoint=now-days*DAY/2,recent=used.filter(r=>r.at>=midpoint),previous=used.filter(r=>r.at<midpoint);
  const trend=recent.length>=3&&previous.length>=3?(quantile(recent.map(r=>r.price),.5)/quantile(previous.map(r=>r.price),.5)-1)*100:null;
  const meanScore=used.length?used.reduce((sum,r)=>sum+r.score,0)/used.length:0;
  const spreadRatio=fair>0?(quantile(values,.75)-quantile(values,.25))/fair:1;
  const unknownExtras=basis==='species-reference'||target.zMove===null||target.aoe===null||used.some(r=>r.unknownExtras);
  const attributesComplete=['level','iv','quality','power','shiny'].every(k=>target[k]!==null)&&!unknownExtras;
  const confidence=attributesComplete&&used.length>=25&&meanScore>.8&&spreadRatio<.5?'Alta':attributesComplete&&used.length>=8&&spreadRatio<1?'Moderada':'Baixa';
  const offers=(data?.offers||[]).filter(r=>r.currency===currency&&r.observedAt>=now-300000&&!similarity(target,r.pokemon).reason);
  return {target,comparable,used,pricingRows,pricingCount:pricingRows.length,basis,preliminary:used.length<3,excluded:comparable.length-used.length,enough,quick:enough?Math.round(quick):null,fair:enough?Math.round(fair):null,wait:enough?Math.round(wait):null,
    medianObserved:median,confidence,trend,offers,sourceCount:all.length,
    unknownExtras,chart:dailySeries(pricingRows,days,now)};
}
export function comparisonDiagnostics(raw,data,currency='gold',days=30,now=Date.now()) {
  const target=pokemon(raw),speciesRows=(data?.sales||[]).filter(r=>r.at>=now-days*DAY&&r.at<=now&&sameSpecies(target,r.pokemon));
  const counts={gold:0,gems:0},rejected={};for(const r of speciesRows)counts[r.currency]++;
  const rows=speciesRows.filter(r=>r.currency===currency).sort((a,b)=>b.at-a.at);
  for(const r of rows){const reason=similarity(target,r.pokemon).reason;if(reason)rejected[reason]=(rejected[reason]||0)+1;}
  return {counts,rows,rejected,total:speciesRows.length,missingIdentity:target.shiny===null||target.power===null};
}
export function dailySeries(sales,days,now=Date.now()) {
  const groups=new Map();for(const r of sales){const day=new Date(r.at).toISOString().slice(0,10);const list=groups.get(day)||[];list.push(r.price);groups.set(day,list);}
  return [...groups].sort(([a],[b])=>a.localeCompare(b)).map(([date,prices])=>({date,median:quantile(prices,.5),count:prices.length,volume:prices.reduce((a,b)=>a+b,0)})).slice(-days-1);
}
export function marketRadar(data,currency='gold',days=7,now=Date.now()) {
  const sales=(data?.sales||[]).filter(r=>r.currency===currency&&r.at>=now-days*DAY&&r.at<=now);
  const groups=new Map();for(const r of sales){const id=keyName(r.pokemon.name);const g=groups.get(id)||{id,name:r.pokemon.name,pokemon:r.pokemon,rows:[]};if(!g.pokemon.speciesId&&r.pokemon.speciesId)g.pokemon=r.pokemon;g.rows.push(r);groups.set(id,g);}
  const top=[...groups.values()].map(g=>{const mid=now-days*DAY/2,a=g.rows.filter(r=>r.at>=mid).map(r=>r.price),b=g.rows.filter(r=>r.at<mid).map(r=>r.price);
    return {...g,rows:undefined,count:g.rows.length,median:quantile(g.rows.map(r=>r.price),.5),volume:g.rows.reduce((s,r)=>s+r.price,0),trend:a.length>=3&&b.length>=3?(quantile(a,.5)/quantile(b,.5)-1)*100:null};}).sort((a,b)=>b.count-a.count||b.volume-a.volume).slice(0,10);
  return {count:sales.length,volume:sales.reduce((s,r)=>s+r.price,0),median:quantile(sales.map(r=>r.price),.5),top,chart:dailySeries(sales,days,now),
    offers:(data?.offers||[]).filter(r=>r.currency===currency&&r.observedAt>=now-300000).length};
}
// RFC-style CSV parsing, including quoted semicolons and line breaks. The game exports localized headings.
export function parseMarketCsv(input,now=Date.now()) {
  if(typeof input!=='string'||input.length>20000000)throw Error('CSV ausente ou maior que 20 MB.');
  const first=input.replace(/^\uFEFF/,'').split(/\r?\n/)[0],sep=first.split(';').length>first.split(',').length?';':',';
  const rows=[];let row=[],cell='',quoted=false;
  for(let i=0;i<input.length;i++){const c=input[i];if(c==='"'){if(quoted&&input[i+1]==='"'){cell+='"';i++;}else quoted=!quoted;}else if(!quoted&&(c===sep||c==='\n')){row.push(cell.replace(/\r$/,''));cell='';if(c==='\n'){rows.push(row);row=[];}}else cell+=c;}
  if(quoted)throw Error('CSV com aspas incompletas.');if(cell||row.length){row.push(cell);rows.push(row);}if(rows.length<2)throw Error('CSV sem vendas.');
  const header=rows.shift().map(keyName),column=(names,required=false)=>{const index=header.findIndex(h=>names.some(n=>h===n));if(index<0&&required)throw Error('Coluna obrigatoria ausente: '+names[0]);return index;};
  const columns={date:column(['data','date'],true),type:column(['tipo','type'],true),name:column(['item','pokemon','descricao'],true),currency:column(['moeda','currency'],true),price:column(['valor total','total','valor bruto','total amount'],true),level:column(['nivel','level']),shiny:column(['shiny']),iv:column(['iv','iv total','total iv']),power:column(['potencia','power','power tier']),quality:column(['qualidade','quality'])};
  function number(v){if(v==null||String(v).trim()==='')return null;let s=String(v).trim().replace(/\s/g,'');if(sep===';')s=s.replace(/\./g,'').replace(',','.');else if(s.includes(','))s=s.replace(/\./g,'').replace(',','.');const n=Number(s);return Number.isFinite(n)?n:null;}
  function date(v){const m=String(v).match(/^(\d{2})[/-](\d{2})[/-](\d{4})(?:[,\s]+(\d{2}):(\d{2})(?::(\d{2}))?)?/);return m?new Date(+m[3],+m[2]-1,+m[1],+(m[4]||0),+(m[5]||0),+(m[6]||0)).getTime():Date.parse(v);}
  const result=[];for(const values of rows.slice(0,100000)){const get=k=>columns[k]>=0?values[columns[k]]:null;if(!/pok[eé]mon/i.test(get('type')||''))continue;
    const at=date(get('date')),price=number(get('price')),unit=keyName(get('currency')).replace(/^em /,''),currency=['gold','coins','coin','ouro'].includes(unit)?'gold':['orb','gemas','gema','gems'].includes(unit)?'gems':null;
    const name=String(get('name')||'').replace(/^shiny\s+/i,'').replace(/\s*\bNv\.?\s*[\d.,]+.*$/i,'').trim();
    const r=normalizeRow({kind:'sale',id:['csv',at,keyName(name),currency,price,number(get('level')),number(get('iv')),number(get('quality'))].join(':'),at,price,currency,pokemon:{name,level:number(get('level')),iv:number(get('iv')),power:number(get('power')),quality:number(get('quality')),shiny:/^(sim|yes|true|1)$/i.test(get('shiny')||'')||/^shiny\s/i.test(get('name')||''),zMove:null,aoe:null}},now);if(r)result.push(r);}
  if(!result.length)throw Error('Nenhuma venda de Pokemon valida. Use o CSV da Tabela de precos do jogo.');
  return {version:1,sales:result,updatedAt:now,coverage:{complete:false,nextPage:0,query:'',reason:'CSV importado; cobertura global e extras nao confirmados.'}};
}
