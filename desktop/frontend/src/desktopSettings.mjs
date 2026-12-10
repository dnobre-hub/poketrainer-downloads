const noticeKeys=['shiny-seen','shiny-captured','market-sale','rare-drops']
export const DESKTOP_DEFAULTS = Object.freeze({fps:0,startWithWindows:false,startMinimized:true,closeToTray:false,autoStartLives:false,keepLivesInBackground:true,startupLiveDelayMinutes:1,reloadMinutes:0,saleCurrency:'all',
  mobileNotifications:Object.freeze(Object.fromEntries(noticeKeys.map(key=>[key,true]))),
  desktopNotifications:Object.freeze(Object.fromEntries(noticeKeys.map(key=>[key,true])))})
export const NOTICE_OPTIONS = [
  ['shiny-captured','Shiny capturado','Captura confirmada pelo jogo.'],
  ['shiny-seen','Shiny visto','Um shiny apareceu na sessão de uma das suas contas.'],
  ['rare-drops','Drops raros','Fragmentos, Boss Tokens, Osso do Sacrifício e os demais itens raros.'],
  ['market-sale','Venda no mercado','Vendas confirmadas no Market ou RMT, com valor, moeda e horário.'],
]
export const EXTENSIONS = [
  {id:'ajopnjidmegmdimjlfnijceegpefgped',name:'BetterTTV',author:'NightDev',image:'betterttv.svg',liveOnly:true,description:'Bônus de pontos da Twitch: instale nos perfis das lives e ative Auto-claim Bonus Channel Points no menu BetterTTV.',storeUrl:'https://chromewebstore.google.com/detail/betterttv/ajopnjidmegmdimjlfnijceegpefgped'},
]
export function normalizeDesktopSettings(value={}) {
  return {fps:[0,15,30,60].includes(value.fps)?value.fps:0,
    startWithWindows:value.startWithWindows===true,startMinimized:value.startMinimized!==false,closeToTray:value.closeToTray===true,
    autoStartLives:value.autoStartLives===true,keepLivesInBackground:value.keepLivesInBackground!==false,
    startupLiveDelayMinutes:[1,2].includes(value.startupLiveDelayMinutes)?value.startupLiveDelayMinutes:1,
    reloadMinutes:[0,15,30,60,120,180,360,720,1440].includes(value.reloadMinutes)?value.reloadMinutes:0,
    saleCurrency:['all','gold','gems'].includes(value.saleCurrency)?value.saleCurrency:'all',
    mobileNotifications:normalizeNotices(value.mobileNotifications),desktopNotifications:normalizeNotices(value.desktopNotifications)}
}
function normalizeNotices(input={}){
  const result=Object.fromEntries(noticeKeys.map(key=>[key,typeof input?.[key]==='boolean'?input[key]:true]))
  if(!Object.hasOwn(input||{},'rare-drops'))result['rare-drops']=['boss-token','key-fragment','shiny-stone','bike-fragment','sacrifice-bone','other-drops'].some(key=>input?.[key]!==false)
  return result
}