'use strict';
const assert = require('node:assert/strict');
const test = require('node:test');
const {controller,controls,simulate,scenarios} = require('./evaluate.cjs');
const fs = require('node:fs');
const path = require('node:path');

test('development, first evaluation and transfer use disjoint perturbations', () => {
  const groups = ['development','first','transfer'].map(scenarios);
  assert.deepEqual(groups.map(g => g.length), [12,60,96]);
  assert.equal(new Set(groups.flat().map(c => JSON.stringify(c))).size, 168);
});
test('the released block has the same instantaneous reading as a new pickup', () => {
  const p = controller(controls.find(c => c.id === 'selected-memory'));
  const q = controller(controls.find(c => c.id === 'selected-memory'));
  for (const f of [p,q]) f({held:'blue',target:'left',status:'carry',g:null});
  p({held:'red',chosen:'red',status:'carry',g:null});
  const reading = {held:null,chosen:'red',status:'lower',g:3.5};
  assert.equal(p(reading), undefined);
  assert.equal(q(reading), 'close then red left');
});
test('the late command alone changes the recorded outcome', () => {
  const scene = {period:6,lag:2,phase:0,bias:3.5};
  const original = simulate(controls.find(c => c.id === 'selected'), scene);
  const revised = simulate(controls.find(c => c.id === 'selected-memory'), scene);
  assert.equal(original.reason, 'miss');
  assert.deepEqual(original.commands.at(-1), {sent:1248, applied:1250, input:'close then red left'});
  assert.deepEqual(original.commands.slice(0,-1), revised.commands);
  assert.equal(original.code, revised.code + '.yq-GR1');
  assert.equal(revised.code, '1.0-B1.6k-B2Y1R1.g8-GY1R1');
  assert.deepEqual([revised.passed, revised.cm, revised.actions], [true,287,6]);
});
test('snapshot retains every score and keeps the two evaluations separate', () => {
  const text = fs.readFileSync(path.join(__dirname, '../../docs/timing/runs.tsv'), 'utf8');
  const [header, ...lines] = text.trimEnd().split('\n');
  const keys = header.split('\t');
  const rows = lines.map(line => Object.fromEntries(line.split('\t').map((v, i) => [keys[i], v])));
  assert.equal(rows.length, 1344);
  const dev = rows.filter(r => r.split === 'development');
  assert.equal(dev.length, 408);
  assert.equal(dev.filter(r => r.keep === 'true').at(-1).policy, 'yellow+red@4');
  for (const [s, n, totals] of [['first', 60, [50,60,59,59,60,60]], ['transfer', 96, [90,96,94,90,96,96]]]) {
    for (const [i,control] of controls.entries()) {
      const group = rows.filter(r => r.split === s && r.policy === control.id);
      assert.equal(group.length, n);
      assert.equal(group.filter(r => r.passed === 'true').length, totals[i]);
    }
  }
});
