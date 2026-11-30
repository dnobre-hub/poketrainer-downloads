// Drops especiais escolhidos para os avisos; pedras evolutivas comuns ficam fora.
export function isSpecialDrop(name,itemId=null) {
  const value=String(name||'').normalize('NFD').replace(/[\u0300-\u036f]/g,'').toLowerCase().replace(/[^a-z0-9]+/g,' ').trim()
  return [70000,70011,70012,70013,70014,70015,70017,70018,59194,40530].includes(Number(itemId)) || /^(?:aoe tm disk piece|(?:key|bicycle|shiny stone|mega stone|mega shiny stone|shiny egg|z move|elemental tm disk) fragment|sacrifice bone|osso (?:de|do) sacrificio|fragmento de (?:bicicleta|chave|mega shiny stone|mega stone|ovo shiny|shiny stone|z move|disco tm elemental)|(?:bronze|silver|gold|golden|platinum|diamond) boss token)$/.test(value)
}
