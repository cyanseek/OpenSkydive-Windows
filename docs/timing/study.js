'use strict';
// The visible counts and all replay links work without JavaScript.
for (const row of document.querySelectorAll('[data-outcomes]')) {
  for (const value of row.dataset.outcomes) {
    const mark = document.createElement('i');
    if (value === '0') mark.className = 'miss';
    row.append(mark);
  }
}
const language = document.getElementById('language');
language.addEventListener('click', () => {
  const target = new URL(language.href);
  target.search = location.search;
  language.href = target.href;
});
