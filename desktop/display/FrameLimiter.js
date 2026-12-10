(() => {
  if (window.top !== window || window.__ptFrames) return;
  const raf = window.requestAnimationFrame.bind(window), cancel = window.cancelAnimationFrame.bind(window);
  let fps = 0, nextId = 0, handle = 0, last = -Infinity;
  const callbacks = new Map(), inFlight = new Set();
  function tick(time) {
    handle = 0;
    if (!fps || time - last >= 1000 / fps - 0.5) {
      last = time;
      const batch = [...callbacks]; callbacks.clear();
      for (const [id] of batch) inFlight.add(id);
      for (const [id, fn] of batch) {
        inFlight.delete(id);
        if (cancelled.delete(id)) continue;
        try { fn(time); } catch (error) { setTimeout(() => { throw error; }, 0); }
      }
      cancelled.clear();
    }
    if (callbacks.size && !handle) handle = raf(tick);
  }
  const cancelled = new Set();
  window.requestAnimationFrame = fn => {
    if (typeof fn !== 'function') throw new TypeError('Callback must be a function');
    const id = ++nextId; callbacks.set(id, fn);
    if (!handle) handle = raf(tick);
    return id;
  };
  window.cancelAnimationFrame = id => { callbacks.delete(id); if(inFlight.has(id))cancelled.add(id); if (!callbacks.size && handle) { cancel(handle); handle = 0; } };
  window.__ptFrames = { configure(value) { fps = [0, 15, 30, 60].includes(value) ? value : 0; last = -Infinity; }, get fps() { return fps; } };
})();
