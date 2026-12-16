#!/usr/bin/env node
// Deterministic perturbations of Blue Rescue v1. Every distinct submitted
// action stream is independently replayed using the original two checkers.
'use strict';
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const {load} = require('../../docs/arm/baseline.cjs');
const {inspect} = require('../../docs/arm/route.cjs');
const core = load();
const results = new Map();
const queue = 'blue right then yellow left then red left';
const controls = [
  {id:'published', limit:8, shortQueue:true},
  {id:'automatic', limit:null},
  {id:'gemini', limit:3.8, floor:-3},
  {id:'selected', limit:4},
  {id:'gemini-memory', limit:3.8, floor:-3, memory:true},
  {id:'selected-memory', limit:4, memory:true}
];

// No elapsed time, perturbation labels or simulator access inside the policy.
function controller(p) {
  const seen = new Set();
  const sent = new Set();
  let started = false;
  return ({chosen, held, target, status, g}) => {
    if (held) seen.add(held);
    if (!started && held === 'blue' && target === 'left' && status === 'carry') {
      started = true;
      return p.shortQueue ? 'blue right then yellow left' : queue;
    }
    if (!started || p.limit === null || g === null || g > p.limit || g <= (p.floor ?? -Infinity)) return;
    if (p.colors && !p.colors.includes(chosen)) return;
    if (sent.has(chosen) || (p.memory && seen.has(chosen))) return;
    if (p.shortQueue && chosen === 'red' && !sent.has('yellow')) return;
    sent.add(chosen);
    return chosen === 'yellow' ? 'close then yellow left then red left' : 'close then red left';
  };
}

function scenarios(split) {
  const [periods, lags, phases, errors] = {
    development:[[1,4],[0,3],[0],[-4,0,4]],
    first:[[1,2,6],[0,1,2,3],[0],[-3.5,-1.5,1.5,3.5,'alternating']],
    transfer:[[3,5,7,8],[0,2,3],[0,1],[-4,4,3.5,'alternating']]
  }[split];
  const cases = [];
  for (const period of periods) for (const lag of lags)
    for (const phase of phases) for (const bias of errors)
      cases.push({period, lag, phase, bias});
  return cases;
}

function check(code) {
  if (!results.has(code)) {
    const review = inspect(core, code);
    if (review.v1.passed) assert.equal(review.canonical, code);
    const passed = review.v1.passed && review.checked;
    results.set(code, {
      passed, reason: passed ? null : review.v1.reason || review.reasons.join(','),
      cm: passed ? review.v1.travelCm : null, actions: passed ? review.v1.actions : null
    });
  }
  return results.get(code);
}

function simulate(policy, scenario) {
  const {period, lag, phase, bias} = scenario;
  const decide = controller(policy);
  const sim = new core.ArmLab.Simulation();
  assert(sim.command('blue left'));
  const pending = [], commands = [];
  let sample = 0;
  while (sim.tick < 7200 && !sim.failed && (sim.busy || pending.length)) {
    if (sim.tick >= phase && (sim.tick - phase) % period === 0) {
      const snapshot = sim.state();
      const {chosen, held, target, status, tool, cubes} = snapshot;
      const error = bias === 'alternating' ? (sample % 2 ? -4 : 4) : bias;
      sample++;
      const g = !held && status === 'lower' && (chosen === 'red' || chosen === 'yellow')
        ? 1000 * (tool[1] - cubes[chosen].p[1]) + error : null;
      const input = decide({chosen, held, target, status, g});
      if (input) {
        const message = {sent:sim.tick, applied:sim.tick + lag, input};
        commands.push(message);
        pending.push(message);
      }
    }
    while (pending.length && pending[0].applied === sim.tick) assert(sim.command(pending.shift().input));
    sim.step();
  }
  const code = sim.sequence();
  assert(code);
  const verdict = check(code);
  if (verdict.passed) assert.equal(sim.state().sorted, 3);
  return {...scenario, code, ...verdict, commands};
}

function evaluate(policy, split) {
  const rows = scenarios(split).map(s => simulate(policy, s));
  const passed = rows.filter(row => row.passed);
  const sum = key => passed.reduce((n, row) => n + row[key], 0);
  return {id:policy.id, n:rows.length, passed:passed.length, cm:sum('cm'), actions:sum('actions'), rows};
}

function search() {
  const candidates = [controls[1]];
  for (const colors of [['yellow'], ['red'], ['yellow','red']]) {
    for (let limit = 0; limit <= 10; limit++)
      candidates.push({id:colors.join('+') + '@' + limit, colors, limit});
  }
  let best;
  return candidates.map(candidate => {
    const entry = evaluate(candidate, 'development');
    const keep = !best || entry.passed > best.passed ||
      (entry.passed === best.passed && (entry.cm < best.cm ||
        (entry.cm === best.cm && entry.actions < best.actions)));
    if (keep) best = entry;
    return {...entry, keep};
  });
}

function run(split) {
  assert(['development','first','transfer'].includes(split));
  return split === 'development' ? search() : controls.map(p => evaluate(p, split));
}

if (require.main === module) {
  const args = process.argv.slice(2);
  if (args.length !== 2 || !['development','first','transfer'].includes(args[0]))
    throw new Error('Usage: node evaluate.cjs development|first|transfer new-output.json');
  const [split, out] = args;
  if (fs.existsSync(out)) throw new Error('Please choose a new output file');
  const rows = run(split);
  fs.writeFileSync(path.resolve(out), JSON.stringify(rows, null, 2) + '\n', {flag:'wx'});
  for (const r of rows)
    console.log(r.id, r.passed + '/' + r.n, 'mean cm', (r.cm / r.passed).toFixed(3),
                'mean actions', (r.actions / r.passed).toFixed(3), r.keep ? 'keep' : '');
}
module.exports = {controller, simulate, scenarios, controls, run};
