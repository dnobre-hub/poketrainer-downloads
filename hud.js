// The showcase is decorative. It never connects to game accounts.
const specimens = {
  charizard: { name: 'Charizard', id: '006', types: ['FOGO', 'VOADOR'] },
  eevee: { name: 'Eevee', id: '133', types: ['NORMAL'] },
  gengar: { name: 'Gengar', id: '094', types: ['FANTASMA', 'VENENO'] },
  snorlax: { name: 'Snorlax', id: '143', types: ['NORMAL'] }
};
const dex = document.querySelector('.pokedex-display');
if (dex) {
  const buttons = [...dex.querySelectorAll('[data-specimen]')];
  const portrait = dex.querySelector('.hud-portrait');
  buttons.forEach(button => button.addEventListener('click', () => {
    const key = button.dataset.specimen, pokemon = specimens[key];
    if (!pokemon) return;
    portrait.src = `assets/pokemon/${key}.webp`;
    portrait.alt = `Ilustração de ${pokemon.name}`;
    dex.querySelector('.dex-name').textContent = pokemon.name;
    dex.querySelector('.dex-id').textContent = pokemon.id;
    dex.querySelector('.dex-number').textContent = `Nº ${pokemon.id}`;
    dex.dataset.pokemon = key;
    dex.querySelector('.dex-types').replaceChildren(...pokemon.types.map(type => {
      const element = document.createElement('span'); element.textContent = type; return element;
    }));
    buttons.forEach(entry => entry.setAttribute('aria-pressed', String(entry === button)));
    portrait.classList.remove('specimen-arrive');
    void portrait.offsetWidth;
    portrait.classList.add('specimen-arrive');
  }));
}
document.querySelectorAll('[data-open-panel]').forEach(link => link.addEventListener('click', event => {
  const button = document.querySelectorAll('.gallery-tabs button')[Number(link.dataset.openPanel)];
  if (!button) return;
  event.preventDefault();
  button.click();
  document.querySelector('#prints').scrollIntoView({ behavior: matchMedia('(prefers-reduced-motion: reduce)').matches ? 'instant' : 'smooth', block: 'start' });
}));

// One current navigation state; no polling or per-frame work.
const sections = [...document.querySelectorAll('main section[id]')];
const navigation = [...document.querySelectorAll('.header nav a')];
if ('IntersectionObserver' in window) {
  const visible = new Map();
  const observer = new IntersectionObserver(entries => {
    entries.forEach(entry => { if (entry.isIntersecting) visible.set(entry.target.id, true); else visible.delete(entry.target.id); });
    const current = sections.find(section => visible.has(section.id))?.id;
    navigation.forEach(link => {
      const active = link.hash === `#${current}`;
      link.classList.toggle('current', active);
      if (active) link.setAttribute('aria-current', 'location'); else link.removeAttribute('aria-current');
    });
  }, { rootMargin: '-12% 0px -35% 0px', threshold: 0 });
  sections.forEach(section => observer.observe(section));
}
