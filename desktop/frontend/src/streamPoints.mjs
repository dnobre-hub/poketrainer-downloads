import { canonicalChannelName, isExactPlatformChannel } from './streamChannels.mjs'
export function updateStreamPointReading(streams,{accountId,platform,name,points,approximate,observedAt}){
 if(!Number.isSafeInteger(points)||points<0)return streams
 const official=streams.some(s=>Number(s.accountId)===accountId&&s.platform===platform&&s.official===true&&s.name.toLowerCase()===String(name).trim().toLowerCase())
 if(!official&&!isExactPlatformChannel(platform,name))return streams
 name=official?String(name).trim():canonicalChannelName(platform,name)
 const matches=s=>Number(s.accountId)===accountId&&s.platform===platform&&(s.official===true?s.name:canonicalChannelName(s.platform,s.name)).toLowerCase()===name.toLowerCase()
 const apply=s=>Number(s.channelPointsAt||0)>observedAt? s:{...s,channelPoints:points,channelPointsAt:observedAt,channelPointsApproximate:approximate===true}
 return streams.some(matches)?streams.map(s=>matches(s)?apply(s):s):[...streams,apply({id:`native-points:${accountId}:${platform}:${name.toLowerCase()}`,accountId,platform,name,online:null,source:'native-points'})]
}
