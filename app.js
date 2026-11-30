// Keep the displayed version in sync with the official update channel.
// The download always follows GitHub's latest release, even if this request fails.
fetch('https://github.com/dnobre-hub/super-pokeidle-downloads/releases/latest/download/update.json', { signal: AbortSignal.timeout(6000) })
  .then(response => { if (!response.ok) throw new Error('Manifest unavailable'); return response.json() })
  .then(manifest => {
    if (!/^\d+\.\d+\.\d+$/.test(manifest.version)) return;
    document.querySelectorAll('[data-version]').forEach(element => { element.textContent = manifest.version.startsWith('2.')?'V2':`V${manifest.version}` });
  })
  .catch(() => { /* The page and download remain available without the manifest. */ });

const gallery = [...document.querySelectorAll('[data-gallery]')];
const viewer = document.querySelector('.screenshot-dialog');
if (viewer && typeof viewer.showModal === 'function') {
  let current = 0;
  let trigger = null;
  const show = index => {
    current = (index + gallery.length) % gallery.length;
    const entry = gallery[current];
    const image = viewer.querySelector('.screenshot-full');
    image.src = entry.href;
    image.alt = entry.querySelector('img').alt;
    viewer.querySelector('#screenshot-title').textContent = entry.dataset.title;
    viewer.querySelector('.screenshot-counter').textContent = `${current + 1} / ${gallery.length}`;
  };
  gallery.forEach((entry, index) => entry.addEventListener('click', event => {
    event.preventDefault();
    trigger = entry;
    show(index);
    viewer.showModal();
  }));
  viewer.querySelector('.screenshot-close').addEventListener('click', () => viewer.close());
  viewer.querySelector('.screenshot-prev').addEventListener('click', () => show(current - 1));
  viewer.querySelector('.screenshot-next').addEventListener('click', () => show(current + 1));
  viewer.addEventListener('keydown', event => {
    if (event.key === 'ArrowLeft' || event.key === 'ArrowRight') {
      event.preventDefault();
      show(current + (event.key === 'ArrowRight' ? 1 : -1));
    }
  });
  viewer.addEventListener('click', event => {
    const bounds = viewer.getBoundingClientRect();
    if (event.target === viewer && (event.clientX < bounds.left || event.clientX > bounds.right || event.clientY < bounds.top || event.clientY > bounds.bottom)) viewer.close();
  });
  viewer.addEventListener('close', () => trigger?.focus({ preventScroll: true }));
}

// Motion belongs to the presentation only. No account or shop requests are made.
const reducedMotion=matchMedia('(prefers-reduced-motion: reduce)');
if('IntersectionObserver' in window&&!reducedMotion.matches){
 const revealTargets=[...document.querySelectorAll('.section-heading,.feature,.gallery figure,.requirements>div,.requirements dl,.faq>div,.download-panel,.mobile-story,.phone-theater')];
 document.documentElement.classList.add('motion-ready');
 const reveal=new IntersectionObserver(entries=>{for(const entry of entries)if(entry.isIntersecting){entry.target.classList.add('is-visible');reveal.unobserve(entry.target)}},{threshold:.09,rootMargin:'0px 0px -25px 0px'});
 revealTargets.forEach((element,index)=>{element.classList.add('scroll-reveal');element.style.setProperty('--reveal-delay',`${element.matches('.feature,.gallery figure')?(index%3)*65:0}ms`);reveal.observe(element)});
 reducedMotion.addEventListener('change',event=>{if(event.matches){reveal.disconnect();revealTargets.forEach(element=>element.classList.add('is-visible'))}});
}
const readingProgress=document.querySelector('.reading-progress');let progressQueued=false;
const paintReadingProgress=()=>{const height=document.documentElement.scrollHeight-innerHeight;if(readingProgress)readingProgress.style.transform=`scaleX(${height>0?Math.min(1,scrollY/height):0})`;progressQueued=false};
addEventListener('scroll',()=>{if(!progressQueued){progressQueued=true;requestAnimationFrame(paintReadingProgress)}},{passive:true});addEventListener('resize',paintReadingProgress);paintReadingProgress();
const phoneVideo=document.querySelector('#phone-demo'),playButton=document.querySelector('#demo-play'),chapters=[...document.querySelectorAll('[data-demo-jump]')];
if(phoneVideo&&playButton){
 let visible=false,userPaused=false;
 const updatePlayLabel=()=>{playButton.textContent=phoneVideo.paused?'Reproduzir demonstração':'Pausar demonstração';playButton.setAttribute('aria-label',playButton.textContent)};
 const play=()=>phoneVideo.play().catch(updatePlayLabel);
 const autoPlayback=()=>{if(visible&&!document.hidden&&!reducedMotion.matches&&!userPaused)void play();else phoneVideo.pause()};
 const syncChapters=()=>{const t=phoneVideo.currentTime,active=t<5?0:t<14?1:2,starts=[0,5,14],ends=[5,14,18];chapters.forEach((button,index)=>{button.classList.toggle('active',index===active);button.setAttribute('aria-pressed',String(index===active));button.style.setProperty('--chapter-progress',String(index===active?Math.max(0,Math.min(1,(t-starts[index])/(ends[index]-starts[index]))):0))})};
 phoneVideo.addEventListener('play',updatePlayLabel);phoneVideo.addEventListener('pause',updatePlayLabel);phoneVideo.addEventListener('timeupdate',syncChapters);phoneVideo.addEventListener('loadedmetadata',syncChapters);
 const togglePlayback=()=>{if(phoneVideo.paused){userPaused=false;void play()}else{userPaused=true;phoneVideo.pause()}};playButton.addEventListener('click',togglePlayback);phoneVideo.addEventListener('click',togglePlayback);phoneVideo.addEventListener('keydown',event=>{if(event.key===' '||event.key==='Enter'){event.preventDefault();togglePlayback()}});
 chapters.forEach(button=>button.addEventListener('click',()=>{userPaused=false;if(innerWidth<=700)document.querySelector('.phone-theater').scrollIntoView({behavior:reducedMotion.matches?'instant':'smooth',block:'center'});const seek=()=>{phoneVideo.currentTime=Number(button.dataset.demoJump);syncChapters();void play()};if(phoneVideo.readyState>=1)seek();else{phoneVideo.addEventListener('loadedmetadata',seek,{once:true});phoneVideo.load()}}));
 if('IntersectionObserver' in window)new IntersectionObserver(entries=>{visible=entries[0].isIntersecting;autoPlayback()},{threshold:.2}).observe(phoneVideo);
 document.addEventListener('visibilitychange',autoPlayback);reducedMotion.addEventListener('change',autoPlayback);updatePlayLabel();syncChapters();
}
