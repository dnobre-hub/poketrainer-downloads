import identities from './streamerIdentities.json' with {type:'json'}
export const channelExclusionKey=(platform,name)=>`${platform}:${String(name).toLowerCase()}`
export function exclusionCatalog(streams,excluded=[]){
 const rows=new Map()
 for(const s of streams||[]){if(!['Twitch','Kick'].includes(s.platform)||!/^[a-z0-9_.-]{2,25}$/i.test(s.name||''))continue;const key=channelExclusionKey(s.platform,s.name),old=rows.get(key);rows.set(key,{key,platform:s.platform,name:old?.name||s.name,online:old?.online===true||s.online===true})}
 for(const key of excluded){const [platform,name]=String(key).split(':');if(['Twitch','Kick'].includes(platform)&&/^[a-z0-9_.-]{2,25}$/i.test(name||'')&&!rows.has(key))rows.set(key,{key,platform,name,online:false})}
 return [...rows.values()].sort((a,b)=>a.platform.localeCompare(b.platform)||a.name.localeCompare(b.name,'pt-BR'))
}
const identityNames=person=>new Set([person.name,person.Twitch,person.Kick,...person.aliases].filter(Boolean).map(n=>n.toLowerCase()))
export const identityKeys=person=>[...identityNames(person)].flatMap(name=>['Twitch','Kick'].map(platform=>channelExclusionKey(platform,name)))
export function expandedExclusions(excluded=[]){const hidden=new Set(excluded);for(const person of identities){for(const platform of ['Twitch','Kick']){const keys=identityKeys(person).filter(key=>key.startsWith(platform+':'));if(keys.some(key=>hidden.has(key)))keys.forEach(key=>hidden.add(key))}}return hidden}
export function streamerCatalog(streams,excluded=[]){
 const groups=new Map(),hidden=expandedExclusions(excluded)
 for(const row of exclusionCatalog(streams,excluded)){
  const person=identities.find(p=>identityNames(p).has(row.name.toLowerCase())),id=person?.id||row.name.toLowerCase()
  if(!groups.has(id))groups.set(id,{id,name:person?.name||row.name,keys:person?identityKeys(person):[],channels:[],person})
  const group=groups.get(id);if(!group.keys.includes(row.key))group.keys.push(row.key)
  if(!group.channels.some(c=>c.platform===row.platform))group.channels.push({...row,name:person?.[row.platform]||row.name})
 }
 return [...groups.values()].map(({person,...row})=>({
  ...row,
  channels:row.channels.map(c=>({...c,enabled:!row.keys.some(key=>key.startsWith(c.platform+':')&&hidden.has(key))})),
  enabled:!row.keys.some(key=>hidden.has(key))
 })).sort((a,b)=>a.name.localeCompare(b.name,'pt-BR'))
}

export function accountExclusions(message){return Object.fromEntries([1,2,3,4].map(id=>[id,expandedExclusions(message.excludedByAccount?.[id]||message.excluded||[])]))}
