// Without JavaScript, both sets of original exports and both commands stay visible.
'use strict';
(() => {
  const viewer = document.querySelector('.viewer');
  const language = document.getElementById('language');
  const other = language.href;
  const controls = viewer.querySelector('.controls');
  const all = selector => viewer.querySelectorAll(selector);

  function render() {
    const url = new URL(location.href);
    const app = url.searchParams.get('app') === 'powerpoint' ? 'powerpoint' : 'excel';
    const step = url.searchParams.get('step') === '2' ? 2 : 1;
    for (const button of all('button')) {
      button.setAttribute('aria-pressed', String(button.dataset.app === app || Number(button.dataset.step) === step));
    }
    for (const pair of all('[data-window]')) {
      pair.hidden = pair.dataset.window !== app;
    }
    for (const frame of all('[data-frame]')) {
      const index = Number(frame.dataset.frame);
      frame.hidden = index !== step - 1 && index !== step;
    }
    for (const phrase of all('[data-say]')) phrase.hidden = Number(phrase.dataset.say) !== step;
    const next = new URL(other);
    if (app === 'powerpoint') next.searchParams.set('app', app);
    if (step === 2) next.searchParams.set('step', '2');
    language.href = next.href;
  }

  controls.addEventListener('click', event => {
    const button = event.target.closest('button');
    if (!button || button.getAttribute('aria-pressed') === 'true') return;
    const url = new URL(location.href);
    for (const key of ['app', 'step']) {
      if (!button.dataset[key]) continue;
      if (['excel', '1'].includes(button.dataset[key])) url.searchParams.delete(key);
      else url.searchParams.set(key, button.dataset[key]);
    }
    history.pushState(null, '', url.href);
    render();
  });
  window.addEventListener('popstate', render);
  render();
  controls.hidden = false;
})();
