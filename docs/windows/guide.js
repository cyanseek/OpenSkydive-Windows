'use strict';
(() => {
  const byId = id => document.getElementById(id);
  const zh = document.documentElement.lang === 'zh-CN';
  const text = (en, cn) => zh ? cn : en;
  const video = byId('button-test');
  if (!matchMedia('(prefers-reduced-motion: reduce)').matches && !navigator.connection?.saveData) {
    video.play().catch(() => {});
  }
  const hear = byId('listen');
  if (hear) {
    hear.hidden = false;
    hear.addEventListener('click', () => {
      video.currentTime = 0;
      video.muted = false;
      video.play().catch(() => { video.controls = true; });
    });
  }
  const language = byId('language');
  const original = language.href;
  const languageLink = () => {
    language.href = original + (['#speech', '#verify', '#apps', '#installed', '#store'].includes(location.hash) ? location.hash : '');
  };
  languageLink();
  window.addEventListener('hashchange', languageLink);

  async function sha256(bytes) {
    const hashed = await crypto.subtle.digest('SHA-256', bytes);
    return Array.from(new Uint8Array(hashed), byte => byte.toString(16).padStart(2, '0')).join('');
  }

  // Only reveal the copy button after loading the reviewed plain-text check.
  const script = byId('script');
  const copy = byId('copy');
  const response = byId('copied');
  const snippet = byId('snippet');
  let loading = false;
  const sourceHash = '96e19c92fa2019fd1c1e56779c24c17d3d7f3172388c02566a0c220b2e96f37e';
  script.addEventListener('toggle', async () => {
    if (!script.open || loading || snippet.textContent) return;
    loading = true;
    try {
      const r = await fetch(byId('raw').href, {credentials: 'omit', redirect: 'error'});
      if (!r.ok) throw new Error();
      const bytes = await r.arrayBuffer();
      if (await sha256(bytes) !== sourceHash) throw new Error();
      snippet.textContent = new TextDecoder().decode(bytes);
      snippet.parentElement.hidden = false;
      response.textContent = '';
      copy.hidden = !navigator.clipboard?.writeText;
    } catch {
      response.textContent = text('Read the plain text file.', '请用纯文本链接查看命令。');
    } finally {
      loading = false;
    }
  });
  copy.addEventListener('click', async () => {
    if (!snippet.textContent || !script.open) return;
    try {
      await navigator.clipboard.writeText(snippet.textContent);
      response.textContent = text('Copied', '已复制');
    } catch {
      response.textContent = text('Select the text and copy it manually.', '请手动选中并复制命令。');
    }
  });

  // No form, upload, or file parsing. Compare one local buffer to the pinned release.
  const check = byId('choose');
  const picker = byId('zip');
  const status = byId('status');
  const expected = byId('expected');
  const idle = status.textContent;
  let serial = 0;
  if (!window.crypto?.subtle || !window.Blob?.prototype.arrayBuffer) return;
  check.hidden = false;
  picker.addEventListener('change', async () => {
    const attempt = ++serial;
    const file = picker.files[0];
    delete status.dataset.matched;
    status.textContent = idle;
    if (!file) return;
    const mismatch = text('Different file. Check the release version before opening it.',
      '文件不一致。请先核对发行版本，暂时不要打开。');
    if (!/\.zip$/i.test(file.name) || file.size !== Number(expected.dataset.bytes)) {
      status.dataset.matched = 'false';
      status.textContent = mismatch;
      return;
    }
    status.textContent = text('Checking on this device…', '正在本机核对…');
    try {
      const match = await sha256(await file.arrayBuffer()) === expected.textContent.trim();
      if (serial !== attempt) return;
      status.dataset.matched = String(match);
      status.textContent = match
        ? text('SHA-256 matches the v0.12.0 release.', 'SHA-256 一致，与 0.12.0 发行包相同。')
        : mismatch;
    } catch {
      if (serial === attempt) status.textContent = text('Could not read this file. Check manually.',
        '无法读取文件，请手工核对校验值。');
    }
  });
})();
