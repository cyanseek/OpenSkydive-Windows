// Check public demos without network access or a browser.
'use strict';
const assert = require('node:assert/strict');
const fs = require('node:fs');
const crypto = require('node:crypto');
const path = require('node:path');
const docs = path.join(__dirname, '..', 'docs');
const root = 'https://cyanseek.github.io/OpenSkydive-Windows/';
const read = file => fs.readFileSync(path.join(docs, file), 'utf8');
const sitemap = read('sitemap.xml');
const seen = new Set();
const urls = Array.from(sitemap.matchAll(/<loc>([^<]+)<\/loc>/g), m => m[1]);
// The release archive is built from the tagged source before updating the web
// verifier. Pass that exact ZIP to independently check both pins before pushing.
const releaseZip = process.argv[2] ? fs.readFileSync(process.argv[2]) : null;

for (const url of urls) {
  assert(url.startsWith(root) && !seen.has(url), url);
  seen.add(url);
  if (url.endsWith('.pdf')) {
    assert.equal(fs.readFileSync(path.join(docs, url.slice(root.length))).subarray(0, 5).toString(), '%PDF-');
    continue;
  }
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
  if (url.includes('/watch/') || url.endsWith('/timing/')) {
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
  for (const name of ['gemini', 'voice', 'point', 'cursor', 'region', 'window', 'installed', 'robot']) {
    assert(home.includes('href="watch/' + name + '/"'));
    assert(seen.has(root + lang + 'watch/' + name + '/'));
  }
  // Without JavaScript each choice still opens a real video page.
  const choices = Array.from(home.matchAll(/<a href="watch\/(\w+)\/" data-demo="(\w+)"/g), m => [m[1], m[2]]);
  assert.deepEqual(choices, [['voice','chart'], ['cursor','cursor'], ['region','region'], ['window','window'], ['installed','installed']]);
  assert(home.includes('id="alternative"'));
  assert(home.includes('id="alt-sound"'));
  const schema = JSON.parse(home.match(/<script type="application\/ld\+json">(.+?)<\/script>/)[1]);
  assert.equal(schema.url, root + lang);
  assert.equal(schema.image, root + 'clips/' + (lang ? 'cursor.zh-cover.jpg' : 'quick.en-cover.jpg'));
  assert(home.includes('property="og:image" content="' + schema.image + '"'));
  assert(home.includes('name="description" content="' + schema.description + '"'));
  assert(home.includes('href="timing/"'));
  assert(seen.has(root + lang + 'timing/'));
  const timing = read(lang + 'timing/index.html');
  const bands = Array.from(timing.matchAll(/data-outcomes="([01]+)"/g), m => m[1]);
  assert.deepEqual(bands.map(x => x.length), [96, 96, 96, 96, 96]);
  assert.deepEqual(bands.map(x => x.split('1').length - 1), [90, 96, 94, 96, 96]);
  assert.equal((timing.match(/class="pair"/g) || []).length, 8);
  assert.match(home, /<video id="quick" data-preview muted loop playsinline controls/);
  assert(home.includes(lang ? 'src="../voice-quick.mp4"' : 'src="./clips/quick.en.mp4"'));
  if (!lang) assert(!home.includes('src="./voice-quick.mp4"'));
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
  const suffix = zh ? '.zh-CN' : '';
  const office = read(lang + 'office/index.html');
  const routes = [source, read('../manual/windows' + suffix + '.md'), read(lang + 'llms.txt')];
  for (const route of routes) {
    for (const term of ['element_ref', 'effect_verified']) assert(route.includes(term), file + ' is missing ' + term);
  }
  assert(routes[0].includes('manual/windows' + suffix + '.md#element-actions'));
  assert(routes[1].includes(zh ? 'name="element-actions"' : '### Element actions'));
  for (const term of ['controls_only', 'outcome_unknown', 'uniform_client', 'scroll_steps']) assert(routes[1].includes(term));
  const version = JSON.parse(read('../package.json')).version;
  assert(source.includes('v' + version) && read(lang + 'index.html').includes('v' + version));
  assert.equal(JSON.parse(read('../gemini-extension.json')).version, version);
  assert.equal(JSON.parse(read('../integrations/antigravity/plugin.json')).version, version);
  for (const route of [source, routes[2]]) assert(route.includes(root + lang + '?demo=cursor'));
  assert(source.includes(zh ? '中文语音控制电脑' : 'voice control without sharing a screenshot'));
  const other = zh ? '' : 'zh/';
  const guideUrl = root + lang + 'windows/';
  const guide = read(lang + 'windows/index.html');
  // Keep both recordings, their results and all seven plain-text commands
  // accessible without scripts. Only the copy buttons depend on JavaScript.
  const commandsPage = read(lang + 'apps/index.html');
  const appsUrl = root + lang + 'apps/';
  assert(seen.has(appsUrl));
  assert(read(lang + 'index.html').includes('href="apps/"'));
  assert(guide.includes('href="../apps/"'));
  for (const route of [source, routes[2]]) {
    assert(route.includes('](' + appsUrl + ')'));
    for (const name of ['calculator', 'wechat', 'qq']) {
      assert(route.includes('](' + appsUrl + '#' + name + ')'));
      assert(commandsPage.includes('id="' + name + '"'));
    }
  }
  const commandsMeta = JSON.parse(commandsPage.match(/<script type="application\/ld\+json">(.+?)<\/script>/)[1]);
  assert.equal(commandsMeta.url, appsUrl);
  assert.deepEqual(commandsMeta.hasPart.map(part => part.url), ['window','installed'].map(id => root + lang + 'watch/' + id + '/'));
  assert(commandsPage.includes('hreflang="' + (zh ? 'en' : 'zh-CN') + '" href="' + root + other + 'apps/"'));
  assert(commandsPage.includes('href="../watch/window/?t=7"'));
  assert(commandsPage.includes('href="../watch/installed/?t=8.25"'));
  assert.equal((commandsPage.match(/playsinline controls muted/g) || []).length, 2);
  assert(commandsPage.includes("connect-src 'none'"));
  for (const page of [commandsPage, guide, read(lang + 'index.html'), ...routes]) {
    assert(page.includes(zh ? '打开后读字' : 'Read text after opening'));
  }
  assert(guide.includes('PID 1234') && guide.includes('guide.js?v=140'));
  const phrases = Array.from(commandsPage.matchAll(/<code>([^<>]+)<\/code><button class="copy-line" type="button" hidden/g), m => m[1]);
  assert.deepEqual(phrases, zh ?
    ['读取窗口文字','读取字符映射表窗口文字','读取计算器文字','查看微信群名','查看 QQ 群名','把时钟打开','打开应用列表'] :
    ['Read window text','Read Character Map window text','Read Calculator text','Read WeChat group names','Read QQ group names','Open Clock','Show apps']);
  const copyScript = read('apps/apps.js');
  assert(copyScript.includes('clipboard.writeText(command.textContent)'));
  assert(!copyScript.includes('clipboard.read'));
  const prep = read('windows/guide.js');
  const snippet = fs.readFileSync(path.join(docs, 'windows/speech.txt'));
  const checksum = crypto.createHash('sha256').update(snippet).digest('hex');
  assert(seen.has(guideUrl));
  assert(read(lang + 'index.html').includes('href="windows/#speech"'));
  for (const route of [source, routes[2]]) assert(route.includes('](' + guideUrl + ')'));
  assert.equal(JSON.parse(guide.match(/<script type="application\/ld\+json">(.+?)<\/script>/)[1]).url, guideUrl);
  assert(guide.includes('using-skydive-on-your-mac'));
  assert(guide.includes('id="apps"') && guide.includes('--app qq --pid 1234'));
  assert(guide.includes(zh ? '打开微信' : 'Open WeChat'));
  assert(read(lang + 'index.html').includes('href="windows/#apps"'));
  assert(guide.includes('id="store"') && prep.includes("'#store'"));
  assert(guide.includes(zh ? '把时钟打开' : 'Open Clock'));
  assert(guide.includes(zh ? '快捷方式' : 'shortcut'));
  assert(prep.includes("'#apps'") && prep.includes('v0.14.0'));
  assert(guide.includes('clips/cursor.' + (zh ? 'zh' : 'en') + '.mp4'));
  assert.equal(guide.includes('id="listen"'), zh);
  assert(guide.includes('hreflang="' + (zh ? 'en' : 'zh-CN') + '" href="' + root + other + 'windows/"'));
  assert(guide.includes('v0.14.0/OpenSkydive-Windows.zip.sha256'));
  const pin = guide.match(/id="expected" data-bytes="([1-9][0-9]*)">([a-f0-9]{64})<\/code>/);
  assert(pin, 'Missing release byte count or SHA-256');
  assert.equal(Number(pin[1]), 4856616);
  assert.equal(pin[2], 'dc8def5958fd7599719c613d1f8f9c173c95e60a1ca369f86f93a998499db769');
  if (releaseZip) {
    assert.equal(Number(pin[1]), releaseZip.length);
    assert.equal(pin[2], crypto.createHash('sha256').update(releaseZip).digest('hex'));
  }
  assert(!guide.includes('<form') && !guide.includes(' autoplay'));
  if (!zh) assert.doesNotMatch(guide.replace('简体中文', ''), /\p{Script=Han}/u);
  assert(prep.includes("const sourceHash = '" + checksum + "'"));
  assert.match(snippet.toString(), /InstalledRecognizers\(\)/);
  assert.match(snippet.toString(), /GetInstalledVoices/);
  assert(source.includes('](' + root + lang + 'llms.txt)'), file + ' needs its own agent guide');
  assert(!source.includes('](' + root + other + 'llms.txt)'), file + ' links to the wrong language');
  assert(routes[2].includes('](' + root + other + 'llms.txt)'), 'Agent guides need a language switch');
  const region = read(lang + 'watch/region/index.html');
  const tag = zh ? 'zh' : 'en';
  for (const route of routes) assert(route.includes(root + lang + 'watch/region/'));
  if (!zh) assert.doesNotMatch(routes[2].replace('[简体中文]', ''), /\p{Script=Han}/u);
  assert(region.includes('clips/region.' + tag + '.mp4'));
  assert(region.includes('clips/region.' + tag + '-crop.png'));
  assert(region.includes(zh ? '(475, 935)' : '(477, 936)'));
  const installed = read(lang + 'watch/installed/index.html');
  for (const route of routes) assert(route.includes(root + lang + 'watch/installed/'));
  assert(guide.includes('id="installed"') && prep.includes("'#installed'"));
  assert(read(lang + 'index.html').includes('href="windows/#installed"'));
  for (const file of [guide, installed]) {
    assert(file.includes('clips/installed.' + tag + '.mp4'));
    assert(file.includes('clips/installed.' + tag + '.vtt'));
    assert(file.includes('width="1120" height="1176"'));
  }
  assert.equal((installed.match(/class="moment"/g) || []).length, 5);
  assert(guide.includes('watch/installed/?t=8.25') && installed.includes('data-offset="8.25"'));
  assert(installed.includes('id="hear"'));
  const restore = read(lang + 'watch/window/index.html');
  for (const route of routes) assert(route.includes(root + lang + 'watch/window/'));
  assert(restore.includes('clips/window.' + tag + '.mp4'));
  assert(restore.includes('clips/window.' + tag + '.vtt'));
  assert.equal(restore.includes('id="hear"'), zh);
  assert.equal((restore.match(/class="moment"/g) || []).length, 5);
  assert.equal(restore.includes('1048'), true);
  assert(guide.includes('href="../watch/window/"'));
  const cursor = read(lang + 'watch/cursor/index.html');
  for (const route of routes) assert(route.includes(root + lang + 'watch/cursor/'));
  assert(cursor.includes('clips/cursor.' + tag + '.mp4'));
  assert(cursor.includes('clips/cursor.' + tag + '.vtt'));
  assert.equal(cursor.includes('id="hear"'), zh);
  assert.equal((cursor.match(/class="moment"/g) || []).length, 5);
  const crop = fs.readFileSync(path.join(docs, 'clips', 'region.' + tag + '-crop.png'));
  assert.equal(crypto.createHash('sha256').update(crop).digest('hex'), zh
    ? '04a46b0db63b5a5e0f52a4b5e5aceed7be3899ca745c0ac01273806b7769fbe0'
    : '7d8e964d9da294bfdcaba4c1a09a1f1075eb029505ff51e3c22f8ea5512228e6');
  assert(seen.has(root + lang + 'office/'));
  assert(read(lang + 'index.html').includes('href="office/"'));
  assert(source.includes(root + lang + 'office/'));
  assert.equal((office.match(/<figure data-frame=/g) || []).length, 6);
  assert.equal(JSON.parse(office.match(/<script type="application\/ld\+json">(.+?)<\/script>/)[1]).mainEntityOfPage,
    root + lang + 'office/');
  for (const app of ['excel', 'powerpoint']) {
    for (const state of ['before', 'right', 'bottom']) {
      assert(office.includes('office/' + (zh ? 'zh' : 'en') + '/' + app + '-' + state + '.png'));
    }
  }
  for (const part of ['practice' + suffix + '.xlsx', 'practice' + suffix + '.pptx', 'commands' + suffix + '.pdf']) {
    const fileLink = 'samples/' + part;
    if (part.endsWith('.pdf')) assert(seen.has(root + fileLink));
    assert(office.includes(fileLink) && read(lang + 'index.html').includes(fileLink));
    for (const route of routes) assert(route.includes(root + fileLink), fileLink);
  }
  assert(source.includes(root + lang + 'watch/gemini/'));
  assert(routes[2].includes(root + lang + 'watch/gemini/'));
  assert(source.includes(root + lang + 'watch/point/'));
  assert(source.includes(root + lang + 'watch/voice/'));
  for (const asset of [clip + '.gif', clip + '-cover.jpg', 'cursor.' + tag + '.gif', 'cursor.' + tag + '-cover.jpg', 'gemini.' + tag + '.gif', 'gemini.' + tag + '-cover.jpg']) {
    const local = 'docs/clips/' + asset;
    assert(source.includes('"' + local + '"'), file + ' needs its own preview');
    assert(fs.existsSync(path.join(docs, '..', local)), local);
  }
  assert(source.includes('/releases/latest/download/OpenSkydive-Windows.zip'));
}
// The published chart comparisons correspond to these reviewed, macro-free files.
// Recheck native exports and metadata when deliberately replacing a sample.
const samples = {
  'practice.xlsx': 'a119c4434ccc101e4051630cee6d95c986b3eaa67c426958d8f60e5e76f2e58e',
  'practice.zh-CN.xlsx': 'ca3e1dc98d7c27baab698c299c2271241e1a097170f819ae1693b4b41f5c61bb',
  'practice.pptx': '6f9d7c63f9b06c3fc2926a4302e450f6a46d06d9f0e2cadb38f48a1303c175b0',
  'practice.zh-CN.pptx': 'b812712ff0c39c77bed5fa657e53d1f9a86940443923514a32f8929c8fd2bca8',
};
for (const [name, digest] of Object.entries(samples)) {
  const bytes = fs.readFileSync(path.join(docs, 'samples', name));
  assert.equal(crypto.createHash('sha256').update(bytes).digest('hex'), digest, name);
}
console.log('Verified ' + seen.size + ' public URLs, bilingual video metadata, clips and captions.');
