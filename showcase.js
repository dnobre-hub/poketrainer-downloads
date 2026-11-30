const supportDialog = document.querySelector('.support-dialog');
if (supportDialog && typeof supportDialog.showModal === 'function') {
  let supportTrigger;
  document.querySelectorAll('[data-support-open]').forEach(button => button.addEventListener('click', () => {
    supportTrigger = button;
    supportDialog.querySelector('.copy-status').textContent = '';
    supportDialog.showModal();
  }));
  supportDialog.querySelector('.support-close').addEventListener('click', () => supportDialog.close());
  supportDialog.addEventListener('click', event => {
    if (event.target !== supportDialog) return;
    const bounds = supportDialog.getBoundingClientRect();
    if (event.clientX < bounds.left || event.clientX > bounds.right || event.clientY < bounds.top || event.clientY > bounds.bottom) supportDialog.close();
  });
  supportDialog.addEventListener('close', () => supportTrigger?.focus({ preventScroll: true }));
  supportDialog.querySelectorAll('[data-copy-support]').forEach(button => button.addEventListener('click', async () => {
    const status = supportDialog.querySelector('.copy-status');
    try {
      if (!navigator.clipboard?.writeText) throw new Error('Clipboard unavailable');
      await navigator.clipboard.writeText(button.dataset.copySupport);
      status.textContent = button.classList.contains('gold-copy') ? 'Nick dzk011 copiado!' : 'Carteira de gema rosa copiada!';
      status.dataset.state = 'success';
      button.classList.add('copy-done');
      setTimeout(() => button.classList.remove('copy-done'), 1500);
    } catch {
      status.textContent = 'Não foi possível copiar automaticamente. Selecione e copie o destino acima.';
      status.dataset.state = 'error';
    }
  }));
}

// One small canvas, capped at 24 fps. No pointer tracking or network activity.
const starCanvas = document.querySelector('#starfield');
const starContext = starCanvas?.getContext('2d');
if (starContext) {
  const motionPreference = matchMedia('(prefers-reduced-motion: reduce)');
  let stars = [], width = 0, height = 0, frame = null, previous = 0;
  const draw = time => {
    starContext.clearRect(0, 0, width, height);
    for (const star of stars) {
      const phase = motionPreference.matches ? 0 : time * .00025 + star.phase;
      const y = (star.y - (motionPreference.matches ? 0 : time * star.speed)) % height;
      starContext.globalAlpha = star.opacity * (.7 + Math.sin(phase) * .25);
      starContext.fillStyle = star.gold ? '#ffcf75' : '#f8dde7';
      starContext.fillRect(star.x, y < 0 ? y + height : y, star.size, star.size);
    }
    starContext.globalAlpha = 1;
  };
  const tick = time => {
    if (document.hidden || motionPreference.matches) { frame = null; return; }
    if (time - previous >= 1000 / 24) { draw(time); previous = time; }
    frame = requestAnimationFrame(tick);
  };
  const sync = () => {
    if (frame !== null) cancelAnimationFrame(frame);
    frame = null; previous = 0;
    if (!document.hidden) {
      draw(0);
      if (!motionPreference.matches) frame = requestAnimationFrame(tick);
    }
  };
  const resize = () => {
    width = innerWidth; height = innerHeight;
    const ratio = Math.min(devicePixelRatio || 1, 1.5);
    starCanvas.width = Math.round(width * ratio); starCanvas.height = Math.round(height * ratio);
    starCanvas.style.width = `${width}px`; starCanvas.style.height = `${height}px`;
    starContext.setTransform(ratio, 0, 0, ratio, 0, 0);
    stars = Array.from({ length: width < 700 ? 35 : 85 }, () => ({
      x: Math.random() * width, y: Math.random() * height,
      size: Math.random() > .85 ? 1.8 : 1, opacity: .2 + Math.random() * .5,
      phase: Math.random() * 6, speed: .001 + Math.random() * .002, gold: Math.random() > .65
    }));
    sync();
  };
  let resizeTimer;
  addEventListener('resize', () => { clearTimeout(resizeTimer); resizeTimer = setTimeout(resize, 150); });
  document.addEventListener('visibilitychange', sync);
  motionPreference.addEventListener('change', sync);
  resize();
}
