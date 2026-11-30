import { canonicalChannelName, isExactPlatformChannel } from './streamChannels.mjs'
export function updateStreamPointReading(streams,{accountId,platform,name,points,approximate,observedAt}){
 if(!Number.isSafeInteger(points)||points<0)return streams
 if(!isExactPlatformChannel(platform,name))return streams
 name=canonicalChannelName(platform,name)
 const matches=s=>Number(s.accountId)===accountId&&s.platform===platform&&canonicalChannelName(s.platform,s.name).toLowerCase()===name.toLowerCase()
 const apply=s=>Number(s.channelPointsAt||0)>observedAt? s:{...s,channelPoints:points,channelPointsAt:observedAt,channelPointsApproximate:approximate===true}
 return streams.some(matches)?streams.map(s=>matches(s)?apply(s):s):[...streams,apply({id:`native-points:${accountId}:${platform}:${name.toLowerCase()}`,accountId,platform,name,online:null,source:'native-points'})]
}
