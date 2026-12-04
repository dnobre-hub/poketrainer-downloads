import { normalizeStreamChannels, streamChannelKey } from './streamChannels.mjs'

const automatic = row => row.official === true || ['lista-inicial', 'Bônus PokéIdle', 'PokéIdle', 'catálogo-oficial'].includes(row.source) || /^(catalog:|pokebonus:)/.test(String(row.id))

// Only a complete official list can remove channels. Partial/status reads cannot.
export function applyOfficialCatalog(streams, { accountId, platform, channels, authoritative }) {
  if (authoritative !== true || ![1, 2, 3, 4].includes(accountId) || !['Twitch', 'Kick'].includes(platform) || !Array.isArray(channels)) return streams
  const current = new Map(channels.filter(row => /^[a-z0-9_.-]{2,25}$/i.test(row?.name || '')).slice(0, 500).map(row => [row.name.toLowerCase(), row]))
  const matches = row => Number(row.accountId) === accountId && row.platform === platform
  const retained = streams.filter(row => !matches(row) || !automatic(row) || current.has(row.name.toLowerCase()))
  const result = [...retained]
  for (const [login, channel] of current) {
    const index = result.findIndex(row => matches(row) && row.name.toLowerCase() === login)
    const previous = index >= 0 ? result[index] : null
    const row = { ...previous, id: previous?.id || `official:${accountId}:${platform}:${login}`, accountId, platform,
      name: channel.name, official: true, source: previous && !automatic(previous) ? previous.source : 'catálogo-oficial',
      online: channel.online === true, statusError: null }
    if (index >= 0) result[index] = row
    else result.push(row)
  }
  return normalizeStreamChannels(result)
}

export function accountChannelRows(streams, accountId, platform, excluded = new Set()) {
  return normalizeStreamChannels(streams).filter(row => Number(row.accountId) === Number(accountId) && row.platform === platform)
    .map(row => ({ ...row, channelDisabled: excluded.has(streamChannelKey(row)) }))
}
