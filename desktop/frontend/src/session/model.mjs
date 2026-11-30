const numeric=v=>typeof v==='number'&&Number.isFinite(v)&&v>=0?v:null;
export function validSnapshot(s){return s?.version===1&&typeof s.trainer==='string'&&s.trainer.length<=80&&s.session&&typeof s.session==='object'}
export function sessionState(s,receivedAt,now=Date.now()){
  if(!validSnapshot(s))return 'waiting';
  if(!s.connected)return 'disconnected';
  if(!receivedAt||now-receivedAt>18000||now-(numeric(s.sourceAt)||0)>45000)return 'stale';
  return ['hunting','center','fainted','idle'].includes(s.status)?s.status:'idle';
}
export function aggregateSessions(accounts,entries,now=Date.now()){
  const rows=accounts.map(a=>({account:a,...entries[a.id]}));
  const known=rows.filter(r=>validSnapshot(r.snapshot)),live=known.filter(r=>!['stale','disconnected','waiting'].includes(sessionState(r.snapshot,r.receivedAt,now)));
  const sum=(list,read)=>{const values=list.map(r=>numeric(read(r.snapshot))).filter(v=>v!==null);return {value:values.length?values.reduce((a,b)=>a+b,0):null,read:values.length,total:accounts.length}};
  return {online:live.length,accounts:accounts.length,xp:sum(known,s=>s.session.xpTrainer),earnedGold:sum(known,s=>s.session.gold),xpH:sum(live,s=>s.session.xpTrainerH),goldH:sum(live,s=>s.session.goldH),gold:sum(live,s=>s.gold),gems:sum(live,s=>s.gems)};
}
