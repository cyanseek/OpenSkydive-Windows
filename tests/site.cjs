// Check public demos without network access or a browser.
'use strict';
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const docs = path.join(__dirname, '..', 'docs');
const root = 'https://cyanseek.github.io/OpenSkydive-Windows/';
const read = file => fs.readFileSync(path.join(docs, file), 'utf8');
const sitemap = read('sitemap.xml');
const seen = new Set();
const urls = Array.from(sitemap.matchAll(/<loc>([^<]+)<\/loc>/g), m => m[1]);

for (const url of urls) {
  assert(url.startsWith(root) && !seen.has(url), url);
  seen.add(url);
  const file = url.slice(root.length) + 'index.html';
  const page = read(file);
  assert(page.includes('<link rel="canonical" href="' + url + '">'), file);
  for (const [, value] of page.matchAll(/\s(?:href|src|poster)="([^"]+)"/g)) {
    const resolved = new URL(value.replaceAll('&amp;', '&'), url);
    if (!resolved.href.startsWith(root)) continue;
    const rel = resolved.pathname.slice(new URL(root).pathname.length);
    assert(fs.existsSync(path.join(docs, rel, rel.endsWith('/') || !rel ? 'index.html' : '')), file + ' → ' + value);
    if (value.startsWith('#')) assert(page.includes('id="' + value.slice(1) + '"'), value);
    if (rel.endsWith('.vtt')) assert(read(rel).startsWith('WEBVTT'), rel);
  }
  if (url.includes('/watch/')) {
    const raw = page.match(/<script type="application\/ld\+json">(.+?)<\/script>/)[1];
    const data = JSON.parse(raw);
    assert.equal(data['@type'], 'VideoObject');
    assert.equal(data.url, url);
    assert.equal(new URL(page.match(/<source src="([^"]+)"/)[1], url).href, data.contentUrl);
    assert.equal(new URL(page.match(/poster="([^"]+)"/)[1], url).href, data.thumbnailUrl);
    assert.equal(data.hasPart.length, (page.match(/class="moment"/g) || []).length);
    for (const [i, clip] of data.hasPart.entries()) {
      assert.equal(clip.url, url + '?t=' + clip.startOffset);
      assert.equal(clip.startOffset, i ? data.hasPart[i - 1].endOffset : 0);
      assert(clip.startOffset < clip.endOffset);
      assert(page.includes('data-offset="' + clip.startOffset + '"'));
    }
    assert.equal(data.hasPart.at(-1).endOffset, Number(data.duration.slice(2, -1)));
    assert.match(data.duration, /^PT[\d.]+S$/);
    assert.match(page, /<video [^>]*playsinline controls/);
  }
}
for (const lang of ['', 'zh/']) {
  const home = read(lang + 'index.html');
  for (const name of ['voice', 'point', 'robot']) {
    assert(home.includes('href="watch/' + name + '/"'));
    assert(seen.has(root + lang + 'watch/' + name + '/'));
  }
  assert.match(home, /<video id="quick" data-preview muted loop playsinline controls/);
  assert.match(home, /<noscript>.*voice\.mp4/);
  assert.doesNotMatch(home, /<video [^>]*autoplay/);
}
// GitHub renders the default README before a visitor can switch languages.
for (const zh of [false, true]) {
  const file = zh ? 'README.zh-CN.md' : 'README.md';
  const source = read('../' + file);
  const toggle = zh ? '[English](README.md)' : '[简体中文](README.zh-CN.md)';
  assert(source.includes(toggle), file + ' is missing the language switch');
  if (!zh) assert.doesNotMatch(source.replace(toggle, ''), /\p{Script=Han}/u, file);
  const lang = zh ? 'zh/' : '';
  const clip = zh ? 'guide.zh' : 'guide';
  assert(source.includes(root + lang + 'watch/point/'));
  assert(source.includes(root + lang + 'watch/voice/'));
  for (const asset of [clip + '.gif', clip + '-cover.jpg']) {
    const local = 'docs/clips/' + asset;
    assert(source.includes('"' + local + '"'), file + ' needs its own preview');
    assert(fs.existsSync(path.join(docs, '..', local)), local);
  }
  assert(source.includes('/releases/latest/download/OpenSkydive-Windows.zip'));
}
console.log('Verified ' + seen.size + ' public pages, bilingual video metadata, clips and captions.');
