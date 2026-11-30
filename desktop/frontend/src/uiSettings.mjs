export const UI_SETTINGS_KEY = 'superpokeidle:ui-settings:v1'
export const UI_DEFAULTS = Object.freeze({
  darkMode: true, showMetrics: true, showPoints: true, toolbarLabels: true,
  streamsWidth: 238, streamsCollapsed: false, streamsLocked: true,
})
export function normalizeUiSettings(value) {
  const input = value && typeof value === 'object' ? value : {}
  const result = { ...UI_DEFAULTS }
  for (const key of Object.keys(UI_DEFAULTS)) {
    if (typeof UI_DEFAULTS[key] === 'boolean' && typeof input[key] === 'boolean') result[key] = input[key]
  }
  if (Number.isFinite(input.streamsWidth)) result.streamsWidth = Math.round(Math.max(176, Math.min(360, input.streamsWidth)))
  return result
}
export function readUiSettings() {
  try { return normalizeUiSettings(JSON.parse(localStorage.getItem(UI_SETTINGS_KEY) || '{}')) }
  catch { return { ...UI_DEFAULTS } }
}
export function streamPanelWidth(preferred, available, collapsed) {
  if (collapsed) return 30
  const max = Math.max(176, Math.min(360, (Number.isFinite(available) ? available : 1000) - 320))
  return Math.round(Math.max(176, Math.min(max, Number.isFinite(preferred) ? preferred : 238)))
}
