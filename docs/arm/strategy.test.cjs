// No browser or packages required. The optional route audit leaves v1 intact.
'use strict';
const {test}=require('node:test'),assert=require('node:assert/strict');
const {execFileSync}=require('node:child_process'),path=require('node:path');
const {load,policy,run,coreDir}=require('./baseline.cjs');
const {inspect,read}=require('./route.cjs');
const core=load();
const fast='1.0-B1.6e-B2Y1.fq-GY1R1.rn-GR1';
test('the controller uses state and ordinary commands only',()=>{
  const outcome=run(core,policy());
  assert.deepEqual([outcome.code,outcome.actions,outcome.ticks,outcome.travelCm],[fast,7,1301,284]);
  assert.deepEqual(outcome.commands.map(e=>e.tick),[0,230,566,995]);
});
test('the original verifier and extended review agree on clean reference runs',()=>{
  for(const [code,cm]of [
    ['1.0-B1.7s-B2Y1R1',321],['1.0-B1.7s-B2R1Y1',345],['1.0-B1.6e-B2Y1R1',287],
    ['1.0-B1.6e-B2Y1R1.ry-GR1',285],[fast,284],['1.0-B1.7s-P.8y-B2Y1R1',321]
  ]){
    const original=JSON.parse(execFileSync(process.execPath,[path.join(coreDir,'verify.cjs'),code],{encoding:'utf8'}));
    const result=inspect(core,code);
    assert.equal(result.checked,true);assert.equal(result.v1.travelCm,cm);assert.equal(result.canonical,code);
    assert.equal(result.placements.length,3);
    assert.deepEqual(JSON.parse(JSON.stringify(result.v1)),original);
  }
});
test('one tick before the grip window misses the cube',()=>{
  assert.equal(inspect(core,fast.replace('.fq-','.fp-')).v1.reason,'miss');
  assert.equal(inspect(core,fast.replace('.rn-','.rm-')).v1.reason,'miss');
});
test('pauses may separate a scheduled release and its check',()=>{
  const paused='1.0-B1.6e-B2Y1R1.9o-P.ap-C';
  assert.equal(inspect(core,paused).checked,true);
});
test('manual release and a later check can be separated in v1',()=>{
  const result=inspect(core,'1.0-B1.6e-B2.88-D.89-G.8a-H.8a-B2Y1R1');
  assert.equal(result.v1.passed,true);
  assert.equal(result.checked,false);
  assert.ok(result.reasons.includes('release-outside-planned-descent'));
});
test('a cancelled check cannot be replaced with a new one in the side audit',()=>{
  const result=inspect(core,'1.0-B1.6e-B2.9n-G.9o-H.9o-B2Y1R1');
  assert.equal(result.v1.passed,true);assert.equal(result.checked,false);
  assert.ok(result.reasons.includes('abandoned-planned-check'));
});
test('canonical action streams remove redundant tick padding and ignore score claims',()=>{
  const code='1.0000-B1.006e-B2Y1R1';
  const result=inspect(core,read(core,'https://example.invalid/?score=1#run='+code));
  assert.equal(result.canonical,'1.0-B1.6e-B2Y1R1');
  assert.equal(result.v1.travelCm,287);
  assert.equal(inspect(core,'1.0-B1.0-B2Y1R1').v1.reason,'window');
});
