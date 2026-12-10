// Progressive enhancement: without JavaScript the panels remain a normal gallery.
const panelGallery = document.querySelector('#prints .gallery');
if (panelGallery) {
  const slides = [...panelGallery.children];
  const motion = matchMedia('(prefers-reduced-motion: reduce)');
  const carousel = document.createElement('div');
  carousel.className = 'gallery-carousel';
  carousel.setAttribute('role', 'region');
  carousel.setAttribute('aria-roledescription', 'carrossel');
  carousel.setAttribute('aria-label', 'Painéis do PokeTrainer para PC');
  panelGallery.before(carousel);
  const viewport = document.createElement('div');
  viewport.className = 'gallery-viewport';
  panelGallery.classList.add('gallery-track');
  panelGallery.id = 'pc-panels';
  viewport.append(panelGallery);
  const controls = document.createElement('div');
  controls.className = 'gallery-controls';
  controls.innerHTML = '<div class="gallery-navigation"><button type="button" class="panel-prev" aria-label="Painel anterior" aria-controls="pc-panels">←</button><span class="panel-counter" aria-live="polite" aria-atomic="true"></span><button type="button" class="panel-next" aria-label="Próximo painel" aria-controls="pc-panels">→</button></div><span class="gallery-hint">Explore cada parte da sua jornada</span><button type="button" class="panel-pause" aria-controls="pc-panels">Pausar animação</button>';
  const tabs = document.createElement('div');
  tabs.className = 'gallery-tabs';
  tabs.setAttribute('role', 'group');
  tabs.setAttribute('aria-label', 'Escolher painel');
  slides.forEach((slide, index) => {
    slide.setAttribute('role', 'group');
    slide.setAttribute('aria-roledescription', 'slide');
    const title = slide.querySelector('h3').textContent;
    slide.setAttribute('aria-label', `${index + 1} de ${slides.length}: ${title}`);
    slide.querySelector('figcaption').insertAdjacentHTML('afterbegin', `<span class="panel-number" aria-hidden="true">DIÁRIO DE CAMPO / ${String(index + 1).padStart(2, '0')}</span>`);
    const button = document.createElement('button');
    button.type = 'button';
    button.setAttribute('aria-label', `Mostrar ${title}`);
    button.setAttribute('aria-controls', 'pc-panels');
    const number = document.createElement('span');
    number.textContent = String(index + 1).padStart(2, '0');
    const icon = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
    icon.setAttribute('class', 'hud-icon'); icon.setAttribute('viewBox', '0 0 24 24'); icon.setAttribute('aria-hidden', 'true');
    const use = document.createElementNS('http://www.w3.org/2000/svg', 'use');
    use.setAttribute('href', '#hud-' + ['ball','map','screen','bag','code','grid','bell','code'][index % 8]);
    icon.append(use);
    button.append(number, icon, document.createTextNode(title));
    button.addEventListener('click', () => show(index, true));
    tabs.append(button);
  });
  const peeks = ['before','after'].map(side => {
    const peek = document.createElement('div'); peek.className = `panel-peek peek-${side}`;
    peek.setAttribute('aria-hidden', 'true'); peek.inert = true;
    peek.innerHTML = '<img alt=""><strong></strong>';
    carousel.append(peek); return peek;
  });
  carousel.append(tabs, viewport, controls);

  const buttons = [...tabs.children];
  const pause = controls.querySelector('.panel-pause');
  const counter = controls.querySelector('.panel-counter');
  let current = 0, elapsed = 0, previousTime = null, frame = null;
  let visible = false, userPaused = false, hovered = false, focused = false, explicitPlayback = false;
  const duration = 6500;
  const canPlay = () => visible && !userPaused && (explicitPlayback || (!hovered && !focused)) && !motion.matches && !document.hidden && !document.querySelector('.screenshot-dialog[open],.support-dialog[open]');
  const stop = () => { if (frame !== null) cancelAnimationFrame(frame); frame = null; previousTime = null; };
  const show = (index, announce = false) => {
    current = (index + slides.length) % slides.length;
    elapsed = 0;
    carousel.style.setProperty('--panel-index', current);
    carousel.style.setProperty('--panel-progress', '0');
    carousel.dataset.activePanel = String(current);
    slides.forEach((slide, i) => {
      slide.inert = i !== current;
      slide.setAttribute('aria-hidden', String(i !== current));
      slide.classList.toggle('is-current', i === current);
    });
    buttons.forEach((button, i) => button.setAttribute('aria-pressed', String(i === current)));
    peeks.forEach((peek, i) => {
      const next = slides[(current + (i === 0 ? -1 : 1) + slides.length) % slides.length];
      peek.querySelector('img').src = next.querySelector('img').getAttribute('src');
      peek.querySelector('strong').textContent = next.querySelector('h3').textContent;
    });
    // Automatic changes do not interrupt a screen reader.
    counter.setAttribute('aria-live', announce ? 'polite' : 'off');
    counter.textContent = `${String(current + 1).padStart(2, '0')} / ${String(slides.length).padStart(2, '0')}`;
  };
  const tick = time => {
    frame = null;
    if (!canPlay()) { previousTime = null; return; }
    if (previousTime !== null) elapsed += Math.min(time - previousTime, 100);
    previousTime = time;
    if (elapsed >= duration) show(current + 1);
    carousel.style.setProperty('--panel-progress', String(elapsed / duration));
    frame = requestAnimationFrame(tick);
  };
  const sync = () => {
    stop();
    pause.hidden = motion.matches;
    pause.textContent = userPaused ? 'Continuar animação' : 'Pausar animação';
    pause.setAttribute('aria-label', userPaused ? 'Continuar troca automática dos painéis' : 'Pausar troca automática dos painéis');
    if (canPlay()) frame = requestAnimationFrame(tick);
  };
  controls.querySelector('.panel-prev').addEventListener('click', () => show(current - 1, true));
  controls.querySelector('.panel-next').addEventListener('click', () => show(current + 1, true));
  pause.addEventListener('click', () => { userPaused = !userPaused; explicitPlayback = !userPaused; sync(); });
  carousel.addEventListener('keydown', event => {
    if (event.altKey || event.ctrlKey || event.metaKey || event.shiftKey) return;
    if (!['ArrowLeft', 'ArrowRight', 'Home', 'End'].includes(event.key)) return;
    event.preventDefault();
    show(event.key === 'Home' ? 0 : event.key === 'End' ? slides.length - 1 : current + (event.key === 'ArrowRight' ? 1 : -1), true);
  });
  carousel.addEventListener('pointerenter', event => { if (event.pointerType === 'mouse') { hovered = true; explicitPlayback = false; sync(); } });
  carousel.addEventListener('pointerleave', event => { if (event.pointerType === 'mouse') { hovered = false; explicitPlayback = false; sync(); } });
  carousel.addEventListener('focusin', event => { focused = event.target !== pause; if (focused) explicitPlayback = false; sync(); });
  carousel.addEventListener('focusout', () => queueMicrotask(() => { focused = carousel.contains(document.activeElement) && document.activeElement !== pause; sync(); }));
  let touch = null, suppressClick = false;
  viewport.addEventListener('pointerdown', event => { if (event.pointerType === 'touch' && event.isPrimary) touch = { x: event.clientX, y: event.clientY }; });
  viewport.addEventListener('pointerup', event => {
    if (!touch || event.pointerType !== 'touch') return;
    const dx = event.clientX - touch.x, dy = event.clientY - touch.y;
    touch = null;
    if (Math.abs(dx) > 45 && Math.abs(dx) > Math.abs(dy) * 1.25) { show(current + (dx < 0 ? 1 : -1), true); suppressClick = true; setTimeout(() => { suppressClick = false; }, 300); }
  });
  viewport.addEventListener('pointercancel', () => { touch = null; });
  viewport.addEventListener('click', event => { if (suppressClick) { event.preventDefault(); event.stopImmediatePropagation(); suppressClick = false; } }, true);
  if ('IntersectionObserver' in window) new IntersectionObserver(entries => { visible = entries[0].isIntersecting; sync(); }, { threshold: .18 }).observe(viewport);
  // Without an observer, manual browsing still works and no invisible animation runs.
  document.addEventListener('visibilitychange', sync);
  motion.addEventListener('change', sync);
  document.querySelectorAll('.screenshot-dialog,.support-dialog').forEach(dialog => {
    new MutationObserver(sync).observe(dialog, { attributes: true, attributeFilter: ['open'] });
  });
  show(0);
  sync();
}
