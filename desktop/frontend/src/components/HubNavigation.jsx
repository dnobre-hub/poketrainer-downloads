export default function HubNavigation({ hunt, prey, market, sniper, price, evo, session, live, settings, extensions }) {
  const groups = [
    { id: 'hunt', title: 'Onde caçar', controls: <>{hunt}{prey}</> },
    { id: 'shopping', title: 'Compras', controls: <>{market}{sniper}</> },
    { id: 'pokemon', title: 'Pokes', controls: <>{price}{evo}</> },
    { id: 'other', title: 'Outros', controls: <>{session}{live}{settings}{extensions}</> },
  ]
  return <nav className="hub-navigation" aria-label="Funções do hub">
    <div className="hub-function-groups">
      {groups.map(group => <section className="hub-function-group" key={group.id} aria-labelledby={`hub-group-${group.id}`}>
        <h2 id={`hub-group-${group.id}`}>{group.title}</h2>
        <div className="hub-function-items">{group.controls}</div>
      </section>)}
    </div>
  </nav>
}
