import identities from './streamerIdentities.json' with { type: 'json' }
const direct = new Map(), aliases = new Map()
for (const person of identities) for (const platform of ['Twitch', 'Kick']) {
  if (person[platform]) direct.set(`${platform}:${person[platform].toLowerCase()}`, person)
}
for (const person of identities) for (const platform of ['Twitch', 'Kick']) {
  if (!person[platform]) continue
  for (const name of [person.name, person.Twitch, person.Kick, ...(person.aliases || [])].filter(Boolean)) {
    const key = `${platform}:${name.toLowerCase()}`
    if (direct.has(key)) continue
    aliases.set(key, aliases.has(key) && aliases.get(key) !== person ? null : person)
  }
}
export function canonicalChannelName(platform, value) {
  const name = String(value || '').trim(), key = `${platform}:${name.toLowerCase()}`
  return (direct.get(key) || aliases.get(key))?.[platform] || name
}
export const streamChannelKey = row => `${row.platform}:${(row.official === true ? String(row.name).trim() : canonicalChannelName(row.platform, row.name)).toLowerCase()}`
export const isExactPlatformChannel = (platform, name) => String(name || '').trim().toLowerCase() === canonicalChannelName(platform, name).toLowerCase()
const validPoints = row => Number.isSafeInteger(row.channelPoints) && row.channelPoints >= 0
export function normalizeStreamChannels(streams) {
  const result = [], positions = new Map()
  let changed = false
  for (const original of streams) {
    const name = original.official === true ? String(original.name).trim() : canonicalChannelName(original.platform, original.name)
    const person = direct.get(`${original.platform}:${name.toLowerCase()}`)
    if (original.official !== true && person?.listed === false && (original.source === 'lista-inicial' || String(original.id).startsWith('catalog:'))) { changed = true; continue }
    const exact = original.official === true || isExactPlatformChannel(original.platform, original.name)
    // A label using the other platform's login cannot carry its balance/status.
    const row = name === original.name ? original : { ...original, name,
      ...(!exact ? { online: null, statusError: 'Aguardando consulta', channelPoints: null, channelPointsAt: null } : {}) }
    if (row !== original) changed = true
    const key = `${Number(row.accountId)}:${streamChannelKey(row)}`
    if (!positions.has(key)) { positions.set(key, result.length); result.push(row); continue }
    changed = true
    const index = positions.get(key), old = result[index]
    const status = typeof row.online === 'boolean' && (typeof old.online !== 'boolean' || row.online === true) ? row : old
    const points = validPoints(row) && (!validPoints(old) || Number(row.channelPointsAt || 0) > Number(old.channelPointsAt || 0)) ? row : old
    result[index] = { ...old, ...status, id: old.id || row.id, name,
      channelPoints: validPoints(points) ? points.channelPoints : null,
      channelPointsAt: points.channelPointsAt ?? null, channelPointsApproximate: points.channelPointsApproximate === true }
  }
  return changed ? result : streams
}
export function canonicalStatusMap(channels, streams = []) {
  const result = new Map()
  const exactLogins = new Set(streams.filter(row => row.official === true).map(streamChannelKey))
  for (const row of channels) {
    const exactKey = `${row.platform}:${String(row.name || '').trim().toLowerCase()}`
    if (!exactLogins.has(exactKey) && !isExactPlatformChannel(row.platform, row.name)) continue
    const key = exactLogins.has(exactKey) ? exactKey : streamChannelKey(row), old = result.get(key)
    if (!old || row.online === true || old.online !== true) result.set(key, row)
  }
  return result
}
