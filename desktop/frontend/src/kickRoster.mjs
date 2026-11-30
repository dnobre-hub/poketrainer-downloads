import { canonicalChannelName, normalizeStreamChannels } from './streamChannels.mjs'

// Literal list supplied by the user: 10 online + 14 offline in the screenshots.
// Those statuses change; the 24 identities do not come from status/exclusion filters.
export const KICK_ROSTER = Object.freeze([
  'AxT', 'surskity', 'Biscoitao', 'Rodil', 'tftoddy', 'PatoPapao2',
  'FaturetoSL', 'matta', 'ookina8', 'LuccaTV', 'yetz', 'clovaobengalalol',
  'cogu', 'techzz', 'Guaxilol1', 'dersin2k', 'mecmeno', 'DenisSnider',
  'Revolta', 'daniels', 'YoDa', 'fnblol', 'Kennzy', 'brtt'
])
const names = new Set(KICK_ROSTER.map(name => name.toLowerCase()))
export const isKickRosterChannel = name => names.has(canonicalChannelName('Kick', name).toLowerCase())
export const TWITCH_ROSTER = Object.freeze([
  'Rodil', 'Kennzy', 'TFToddy', 'PatoPapao', 'Surskity11', 'FaturetoSL',
  'matta', 'Guaxilol1', 'ookina', 'LuccaTV', 'aXtLOL', 'ClovaoBengala',
  'Biscoitao', 'cogu', 'Techzz', 'dersin2k', 'DenisSniderTV', 'mecmeno',
  'yeTz', 'revolta', 'Daniels', 'fnblol9', 'brtt'
])
const twitchNames = new Set(TWITCH_ROSTER.map(name => name.toLowerCase()))
export const isTwitchRosterChannel = name => twitchNames.has(canonicalChannelName('Twitch', name).toLowerCase())
function completeRoster(streams, accountId, platform, roster, excluded = new Set()) {
  const existing = new Map(normalizeStreamChannels(streams)
    .filter(row => row.platform === platform && Number(row.accountId) === Number(accountId))
    .map(row => [row.name.toLowerCase(), row]))
  return roster.map(name => ({
    accountId, platform, online: null, channelPoints: null,
    ...existing.get(name.toLowerCase()), name,
    channelDisabled: excluded.has(`${platform}:${name.toLowerCase()}`)
  }))
}
export const completeKickRoster = (streams, accountId, excluded) => completeRoster(streams, accountId, 'Kick', KICK_ROSTER, excluded)
export const completeTwitchRoster = (streams, accountId, excluded) => completeRoster(streams, accountId, 'Twitch', TWITCH_ROSTER, excluded)
