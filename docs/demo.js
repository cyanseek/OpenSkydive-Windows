(() => {
  'use strict';
  const quick = document.getElementById('quick');
  const voice = document.getElementById('voice');
  const speak = document.getElementById('speak');
  const short = document.getElementById('short');
  const previews = document.querySelectorAll('[data-preview]');
  const motion = matchMedia('(prefers-reduced-motion: reduce)');
  const started = new WeakSet();
  const play = video => video.play().catch(() => {});

  // Start each silent clip on first view. Native pause is respected on subsequent visits.
  if ('IntersectionObserver' in window && !navigator.connection?.saveData) {
    const observer = new IntersectionObserver(changes => {
      for (const {target,intersectionRatio} of changes) {
        if (target.hidden || motion.matches) continue;
        if (intersectionRatio >= 0.22 && !started.has(target)) {
          started.add(target);
          play(target);
        } else if (intersectionRatio === 0 && !target.paused) {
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
