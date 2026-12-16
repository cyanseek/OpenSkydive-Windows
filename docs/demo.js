(() => {
  'use strict';
  const quick = document.getElementById('quick');
  const voice = document.getElementById('voice');
  const speak = document.getElementById('speak');
  const short = document.getElementById('short');
  const movie = document.getElementById('movie');
  const hear = document.getElementById('hear');
  const moments = Array.from(document.querySelectorAll('a.moment'));
  const copies = document.querySelectorAll('button.copy');
  const motion = matchMedia('(prefers-reduced-motion: reduce)');
  const conserve = motion.matches || navigator.connection?.saveData;
  const selectedTime = Number(new URLSearchParams(location.search).get('t'));
  const findTime = t => moments.find(a => Number(a.dataset.offset) === t);
  let offset = findTime(selectedTime) ? selectedTime : 0;

  copies.forEach(button => {
    if (!navigator.clipboard?.writeText) return;
    button.hidden = false;
    const original = button.textContent;
    let reset;
    button.addEventListener('click', async () => {
      const link = button.dataset.copy + (movie && offset > 0 ? '?t=' + offset : '');
      try {
        await navigator.clipboard.writeText(link);
        button.textContent = button.dataset.ok;
        clearTimeout(reset);
        reset = setTimeout(() => { button.textContent = original; }, 1800);
      } catch {
        location.assign(link);
      }
    });
  });

  if (movie) {
    function jump(time) {
      offset = time;
      movie.currentTime = time;
      if (hear) movie.muted = false;
      movie.play().catch(() => movie.focus());
      if (location.protocol !== 'file:') {
        history.replaceState(null, '', location.pathname + (time ? '?t=' + time : ''));
      }
      if (movie.getBoundingClientRect().bottom < innerHeight * .25) {
        movie.scrollIntoView({block: 'center'});
      }
    }
    if (hear) {
      hear.hidden = false;
      hear.addEventListener('click', () => jump(0));
      if (!conserve) {
        movie.muted = true;
        movie.dataset.preview = '';
      }
    }
    if (offset) movie.currentTime = offset;
    for (const a of moments) {
      a.addEventListener('click', e => {
        if (e.ctrlKey || e.metaKey || e.shiftKey || e.altKey) return;
        e.preventDefault();
        jump(Number(a.dataset.offset));
      });
    }
    function markMoment() {
      let current = moments[0];
      for (const a of moments) {
        if (Number(a.dataset.offset) <= movie.currentTime + .01) current = a;
      }
      for (const a of moments) {
        if (a === current) a.setAttribute('aria-current','time');
        else a.removeAttribute('aria-current');
      }
    }
    movie.addEventListener('timeupdate', markMoment);
    markMoment();
  }
  const previews = document.querySelectorAll('[data-preview]');
  const started = new WeakSet();
  const play = video => video.play().catch(() => {});

  // Start each silent clip on first view. Native pause is respected on subsequent visits.
  if ('IntersectionObserver' in window && !navigator.connection?.saveData) {
    const observer = new IntersectionObserver(changes => {
      for (const {target,intersectionRatio} of changes) {
        if (target.hidden || motion.matches) continue;
        if (intersectionRatio >= 0.22 && !started.has(target)) {
          started.add(target);
          if (target.muted) play(target);
        } else if (intersectionRatio === 0 && !target.paused && target.muted) {
          target.pause();
          started.delete(target);
        }
      }
    }, {threshold: [0, 0.22]});
    previews.forEach(video => observer.observe(video));
    motion.addEventListener('change', e => {
      if (e.matches) previews.forEach(video => video.pause());
    });
  }
  if (!quick || !voice || !speak || !short) return;
  const cue = document.querySelector('.cue');
  const commands = document.documentElement.lang.startsWith('zh')
    ? ['把图表改成柱状图', '图例放右边', '图例放到底部', '打开深色模式']
    : ['Make it a column chart.', 'Move the legend to the right.', 'Put the legend at the bottom.', 'Turn on dark mode.'];
  function sync(video) {
    if (video.hidden || !cue) return;
    const changes = video === quick ? [1.5, 3.25, 4.95] : [4.957, 8.162, 11.655];
    const index = changes.filter(time => video.currentTime >= time).length;
    if (cue.dataset.index !== String(index)) {
      cue.dataset.index = String(index);
      cue.querySelector('span').textContent = (index + 1) + ' / 4';
      cue.querySelector('strong').textContent = commands[index];
      cue.hidden = false;
    }
  }
  for (const video of [quick,voice]) {
    video.addEventListener('timeupdate', () => sync(video));
    video.addEventListener('play', () => sync(video));
  }
  sync(quick);
  speak.hidden = false;
  speak.addEventListener('click', () => {
    quick.pause();
    quick.hidden = true;
    speak.hidden = true;
    voice.hidden = false;
    short.hidden = false;
    voice.muted = false;
    voice.currentTime = 0;
    voice.play().catch(() => voice.focus());
    short.focus({preventScroll:true});
  });
  short.addEventListener('click', () => {
    voice.pause();
    voice.hidden = true;
    short.hidden = true;
    speak.hidden = false;
    quick.hidden = false;
    quick.currentTime = 0;
    play(quick);
    speak.focus({preventScroll:true});
  });
})();
