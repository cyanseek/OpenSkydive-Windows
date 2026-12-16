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
      languageLink();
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
    const toggle = document.querySelector('.film header a[lang]');
    const otherLanguage = toggle && toggle.getAttribute('href');
    const languageLink = () => {
      if (toggle) toggle.setAttribute('href', otherLanguage + (offset ? '?t=' + offset : ''));
    };
    if (offset) movie.currentTime = offset;
    languageLink();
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

  // These are ordinary links without JavaScript. On the homepage visitors
  // can switch tasks without opening another page or granting any permission.
  const alternate = document.getElementById('alternative');
  const choices = Array.from(document.querySelectorAll('#demo [data-demo]'));
  if (!alternate || !choices.length) return;
  const note = document.querySelector('#demo .alt-note');
  const details = document.querySelector('#demo figcaption .textlink');
  const share = document.querySelector('#demo [data-copy]');
  const sound = document.getElementById('alt-sound');
  const title = document.querySelector('.hero h1');
  const lead = document.querySelector('.hero .lead');
  const locale = document.querySelector('header nav a[lang]');
  const other = locale.getAttribute('href');
  const chart = {
    heading: title.cloneNode(true), lead: lead.textContent,
    link: details.getAttribute('href'), label: details.textContent, share: share.dataset.copy
  };
  const zh = document.documentElement.lang.startsWith('zh');
  const demos = zh ? {
    installed: ['一句话，打开再读。', '说“读取字符映射表窗口文字”。先核对要启动的程序，再允许本机识别。Windows 读到 19 行，搜出了一行标题。', '11 秒 · 合成普通话 · 脚本确认和搜索', '看启动和读取步骤'],
    cursor: ['点击这里。', '两个按钮都叫“预览”。鼠标停在南区，说“点击这里”。标记出现后移到北区，再确认。结果只有南区收到点击。', '8 秒 · 合成普通话 · 真实点击', '看确认步骤'],
    window: ['读取窗口文字。', '图表最小化了。说出这句指令，原窗口就会恢复。确认后在本机识别，搜索 1048 就能找到那一行。', '9 秒 · 合成普通话 · 本机识别', '看窗口恢复步骤'],
    region: ['指出图例。', '框选一张图，核对后只发送选区和这句提问。看看指针落在哪里。需要配置视觉模型，点击还要单独确认。', '7.5 秒 · 合成普通话 · 模型答复回放', '看框选步骤']
  } : {
    installed: ['Start it by voice.', 'Character Map is closed. Ask to read its window, check the path and approve launch. Allow a local read and search 19 lines for the title.', '11s · Synthetic Mandarin · Scripted approvals and search', 'See each step'],
    cursor: ['Click here.', 'Two buttons say “Preview.” Press Enter with the mouse over South, then move to North. Only South gets the click after approval.', '8s · Typed input · One real click', 'See how it works'],
    window: ['Read window text.', 'The chart is minimized. Type this command to bring it back. Approve one local read, then search for 1048 in the result.', '9s · Typed input · Local OCR', 'See how it works'],
    region: ['Show me the legend.', 'Select a chart and review the image before sharing it with a vision model. See where the pointer lands. A click needs a separate approval.', '7.5s · Typed input · Recorded reply', 'See the replay']
  };
  const base = new URL('.', document.querySelector('#point source').src);
  const home = document.querySelector('link[rel="canonical"]').href;
  function choose(link, user) {
    const id = link.dataset.demo;
    const isChart = id === 'chart';
    for (const el of choices) {
      if (el === link) el.setAttribute('aria-current','true');
      else el.removeAttribute('aria-current');
    }
    for (const v of [voice, quick, alternate]) v.pause();
    quick.hidden = !isChart;
    alternate.hidden = isChart;
    voice.hidden = true;
    cue.hidden = !isChart;
    note.hidden = isChart;
    speak.hidden = !isChart;
    short.hidden = true;
    const hasVoice = id === 'installed' || (zh && (id === 'cursor' || id === 'window'));
    if (sound) sound.hidden = !hasVoice;
    const suffix = isChart ? '' : '?demo=' + id;
    locale.setAttribute('href', other + suffix);
    if (isChart) {
      title.replaceChildren(...chart.heading.cloneNode(true).childNodes);
      lead.textContent = chart.lead;
      details.textContent = chart.label;
      details.setAttribute('href', chart.link);
      share.dataset.copy = chart.share;
      quick.currentTime = 0;
      cue.removeAttribute('data-index');
      sync(quick);
    } else {
      const [heading, text, caption, call] = demos[id];
      title.textContent = heading;
      lead.textContent = text;
      note.textContent = caption;
      details.textContent = call;
      details.setAttribute('href', link.getAttribute('href'));
      share.dataset.copy = new URL(link.getAttribute('href'), home).href;
      const stem = new URL(id + (zh ? '.zh' : '.en'), base).href;
      alternate.muted = true;
      alternate.loop = true;
      alternate.dataset.clip = id;
      alternate.width = id === 'installed' ? 1120 : id === 'window' ? 1280 : 1440;
      alternate.height = id === 'installed' ? 1176 : id === 'window' ? 1312 : 1296;
      alternate.setAttribute('aria-label', text);
      alternate.poster = stem + '-cover.jpg';
      const track = document.createElement('track');
      track.kind = hasVoice ? (zh ? 'captions' : 'subtitles') : 'descriptions';
      track.srclang = zh ? 'zh' : 'en';
      track.label = zh ? '简体中文' : 'English';
      track.src = stem + '.vtt';
      alternate.replaceChildren(track);
      alternate.src = stem + '.mp4';
    }
    if (user && location.protocol !== 'file:') history.replaceState(null, '', location.pathname + suffix);
    if (user || !conserve) play(isChart ? quick : alternate);
  }
  if (sound) sound.addEventListener('click', () => {
    alternate.loop = false;
    alternate.muted = false;
    alternate.currentTime = 0;
    play(alternate);
  });
  motion.addEventListener('change', e => { if (e.matches) alternate.pause(); });
  if ('IntersectionObserver' in window) {
    new IntersectionObserver(entries => {
      for (const entry of entries) {
        if (!entry.isIntersecting && !alternate.hidden && alternate.muted) alternate.pause();
      }
    }).observe(alternate);
  }
  for (const link of choices) link.addEventListener('click', e => {
    if (e.ctrlKey || e.metaKey || e.altKey || e.shiftKey) return;
    e.preventDefault();
    choose(link, true);
  });
  const requested = new URLSearchParams(location.search).get('demo');
  const initial = choices.find(link => link.dataset.demo === requested);
  if (initial && requested !== 'chart') choose(initial, false);
})();
