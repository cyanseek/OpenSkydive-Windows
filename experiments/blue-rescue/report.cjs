#!/usr/bin/env node
'use strict';
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const {scenarios, controls} = require('./evaluate.cjs');
const keys = ['split','policy','period','lag','phase','bias','passed','reason','cm','actions','code','keep'];
function table(directory) {
  const lines = [keys.join('\t')];
  const unique = new Set();
  for (const split of ['development','first','transfer']) {
    const data = JSON.parse(fs.readFileSync(path.join(directory, split + '.json'), 'utf8'));
    const expected = scenarios(split);
    assert.equal(data.length, split === 'development' ? 34 : 6);
    if (split !== 'development') assert.deepEqual(data.map(x => x.id), controls.map(x => x.id));
    const n = new Set();
    for (const entry of data) {
      assert(!n.has(entry.id));
      n.add(entry.id);
      assert.equal(entry.rows.length, expected.length);
      const passed = entry.rows.filter(r => r.passed);
      assert.equal(passed.length, entry.passed);
      assert.equal(passed.reduce((sum, r) => sum + r.cm, 0), entry.cm);
      assert.equal(passed.reduce((sum, r) => sum + r.actions, 0), entry.actions);
      for (const [i,row] of entry.rows.entries()) {
        const {period,lag,phase,bias} = row;
        assert.deepEqual({period,lag,phase,bias},expected[i]);
        assert.equal(row.passed, row.reason === null);
        assert.equal(row.passed, Number.isInteger(row.cm) && Number.isInteger(row.actions));
        const item = {...row, split, policy:entry.id, keep:entry.keep ?? '-'};
        const key = [split, entry.id, period, lag, phase, bias].join('/');
        assert(!unique.has(key));
        unique.add(key);
        lines.push(keys.map(k => item[k] ?? '').join('\t'));
      }
    }
  }
  assert.equal(unique.size, 1344);
  return lines.join('\n') + '\n';
}

if (require.main === module) {
  const [directory] = process.argv.slice(2);
  if (!directory) throw new Error('Usage: node report.cjs directory-with-three-results');
  const actual = table(directory);
  const snapshot = fs.readFileSync(path.join(__dirname, '../../docs/timing/runs.tsv'), 'utf8');
  const a = actual.split('\n'), b = snapshot.split('\n');
  assert.equal(a.length, b.length);
  for (let i = 0; i < b.length; i++) assert.equal(a[i], b[i], 'Mismatch at line ' + (i + 1));
  console.log('Matched 1,344 runs including all action streams, scores and selection decisions.');
}
module.exports = {table};
