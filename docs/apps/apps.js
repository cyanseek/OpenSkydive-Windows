'use strict';
(() => {
  const zh = document.documentElement.lang === 'zh-CN';
  const link = document.getElementById('language');
  const language = link.href;
  const anchors = new Set(Array.from(document.querySelectorAll('main [id]'), el => '#' + el.id));
  function syncLink() {
    link.href = language + (anchors.has(location.hash) ? location.hash : '');
  }
  syncLink();
  window.addEventListener('hashchange', syncLink);

  // Copy just the visible phrase. The page never reads the clipboard.
  if (navigator.clipboard && navigator.clipboard.writeText) {
    document.querySelectorAll('.copy-line').forEach(button => {
      const caption = button.querySelector('span');
      const command = button.parentElement.querySelector('code');
      const original = caption.textContent;
      let timer;
      button.hidden = false;
      button.addEventListener('click', async () => {
        clearTimeout(timer);
        try {
          await navigator.clipboard.writeText(command.textContent);
          button.dataset.done = '1';
          caption.textContent = zh ? '已复制' : 'Copied';
        } catch {
          delete button.dataset.done;
          const select = window.getSelection();
          const range = document.createRange();
          range.selectNodeContents(command);
          select.removeAllRanges();
          select.addRange(range);
          caption.textContent = zh ? '手动复制' : 'Select text';
        }
        timer = setTimeout(() => {
          delete button.dataset.done;
          caption.textContent = original;
        }, 2200);
      });
    });
  }

  const clips = Array.from(document.querySelectorAll('video'));
  clips.forEach(clip => {
    clip.addEventListener('volumechange', () => {
      if (!clip.muted) clips.forEach(other => {
        if (other !== clip) other.muted = true;
      });
    });
  });
  // Play each clip once, quietly. Do not resume after a visitor pauses it.
  if (!('IntersectionObserver' in window) ||
      matchMedia('(prefers-reduced-motion: reduce)').matches ||
      (navigator.connection && navigator.connection.saveData)) return;
  const observer = new IntersectionObserver(entries => {
    entries.forEach(entry => {
      const clip = entry.target;
      if (entry.intersectionRatio < .45 || !entry.isIntersecting) return;
      observer.unobserve(clip);
      if (clip.paused && !clip.currentTime && clip.muted) clip.play().catch(() => {});
    });
  }, {threshold: .45});
  clips.forEach(clip => observer.observe(clip));
})();
