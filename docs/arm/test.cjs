// Run with node test.cjs. No WebGL or package installation is needed.
'use strict';
const test=require('node:test');
const assert=require('node:assert/strict');
const {readFileSync}=require('node:fs');
const {join}=require('node:path');
const vm=require('node:vm');
for(const file of ['vendor/physics.js','simulation.js','challenge.js']){
  vm.runInThisContext(readFileSync(join(__dirname,file),'utf8'),{filename:file});
}
const {Simulation,solve,forward,dist,objects,parse,unpack,dt}=ArmLab;
function advance(s,n){for(let i=0;i<n;i++)s.step()}
function until(s,condition,limit=3500){
  let i=0;
  while(!condition() && i++<limit) s.step();
  assert.ok(condition(),JSON.stringify(s.state()));
}
function finish(s){
  until(s,()=>!s.pending.length && !s.busy);
  return s.state();
}
function run(s,text){
  assert.ok(s.command(text),text);
  return finish(s);
}

test('reachability and kinematics throughout a sort',()=>{
  const s=new Simulation();
  assert.equal(solve([.7,.4,.4]),null);
  assert.equal(solve([0,0,0]),null);
  assert.deepEqual(s.q.angles.length,5);
  s.command('Sort the blocks');
  let maxError=0;
  while(s.busy && s.tick<2500){
    s.step();
    maxError=Math.max(maxError,dist(forward(s.q.angles).tip,s.tool));
    assert.ok(Math.abs(s.q.yaw)<1e-8);
  }
  assert.ok(maxError<1e-10);
  assert.equal(s.state().sorted,3);
  assert.equal(s.moved,3);
  assert.equal(s.failed,0);
  const grabs=s.trace.filter(e=>e.kind==='touch');
  assert.equal(grabs.length,3);
  assert.ok(grabs.every(g=>g.contacts.every(Boolean)));
  for(const name of Object.keys(objects))assert.equal(s.where(name),objects[name].target);
  assert.equal(run(s,'全部分拣').placed,3,'already satisfied goals are skipped');
});
test('a wrong tray is a placement, not a sorting success',()=>{
  const s=new Simulation();
  const state=run(s,'Move the blue block to the left tray');
  assert.equal(state.placed,1);
  assert.equal(state.sorted,0);
  assert.equal(state.cubes.blue.where,'left');
  assert.equal(run(s,'Put it in the other tray').sorted,1);
});
test('three distinct slots and chained bilingual instructions',()=>{
  const s=new Simulation();
  run(s,'Put all blocks in the right tray');
  for(const name of ArmLab.names)assert.equal(s.where(name),'right');
  const slots=new Set(ArmLab.names.map(n=>Math.round(s.point(n)[2]*1000)));
  assert.equal(slots.size,3);
  run(s,'红色放到左边，然后黄色放左边');
  assert.equal(s.state().sorted,3);
  run(s,'Put the yellow cube back');
  assert.equal(s.where('yellow'),'start');
  run(s,'blue left, then red right');
  assert.equal(s.where('red'),'right');assert.equal(s.where('blue'),'left');
  run(s,'red left, actually right');
  assert.equal(s.where('red'),'right');assert.equal(s.failed,0);
});
test('redirect before, during and just after a release',()=>{
  const s=new Simulation();
  run(s,'red left'); const length=s.tick;
  // Test both sides of every phase transition, including free fall.
  for(let k=0;k<=length+2;k++){
    s.reset();s.command('red left');advance(s,k);
    const start=[...s.tool];
    s.command('不，改到右边');
    assert.deepEqual(s.tool,start);
    const state=finish(s);
    assert.equal(state.cubes.red.where,'right','redirect tick '+k);
    assert.equal(state.failed,0,'redirect tick '+k);
  }
});
test('pause keeps the grasp, and resuming finishes the interrupted goal',()=>{
  const s=new Simulation();
  s.command('red left');
  until(s,()=>s.status==='carry');
  s.command('stop');
  const commandPoint=[...s.tool],blockPoint=s.point('red');
  advance(s,120);
  assert.equal(s.held,'red');
  assert.deepEqual(s.tool,commandPoint);
  assert.deepEqual(s.point('red'),blockPoint);
  assert.equal(run(s,'继续').cubes.red.where,'left');
});
test('a dropped block accelerates downward and settles, an empty grip fails',()=>{
  const s=new Simulation();
  run(s,'pick up coral'); const y=s.point('red')[1];
  s.command('Release');
  advance(s,5);
  const fall=y-s.point('red')[1];
  assert.ok(fall>0 && fall<9.81*(5*dt)**2);
  finish(s);advance(s,50);assert.equal(s.where('red'),'start');
  assert.equal(run(s,'close').failed,1);
  assert.equal(s.status,'miss');assert.equal(s.held,null);
});
test('only the commanded object is picked, unsupported or negated speech is ignored',()=>{
  const s=new Simulation();
  assert.equal(s.command('right'),false);
  assert.equal(s.command('do not pick up the blue block'),false);
  assert.equal(s.command('where is the yellow block?'),false);
  assert.equal(s.command('orange blue right'),false);
  assert.equal(s.command('bananas'),false);
  assert.deepEqual(parse('arm pick up red'),[{cmd:'take',name:'red',side:undefined}]);
  run(s,'机械臂 拿起黄色方块');
  assert.equal(s.held,'yellow');
  run(s,'blue right');
  assert.equal(s.where('blue'),'right');assert.equal(s.where('yellow'),'start');
});
test('a replay carries actions without raw utterances and reproduces final physical state',()=>{
  const s=new Simulation(),replayed=new Simulation();
  advance(s,72);
  s.command('Pick up red please');advance(s,95);
  s.command('put it in the left tray');advance(s,122);
  s.command('pause');advance(s,22);
  s.command('actually, right');finish(s);
  run(s,'全部分拣');
  const code=s.sequence();
  assert.ok(code && !code.includes('please'));
  assert.ok(replayed.replay(code));
  finish(replayed);
  assert.deepEqual(replayed.state(),s.state());
  assert.deepEqual(replayed.trace,s.trace);
  assert.equal(replayed.sequence(),code);
  replayed.replay(code);advance(replayed,78);
  replayed.command('blue left');finish(replayed);
  assert.equal(replayed.where('blue'),'left');
  assert.equal(replayed.where('red'),'start');
});
test('untrusted or out-of-order links cannot create or reset a run',()=>{
  const s=new Simulation();run(s,'red left');
  const state=s.state();
  for(const code of ['',null,'1.0-','1.2-R4','1.0-PH','1.1-R1.0-B2','1.0-<script>', '1.zzzz-R0','2.0-B2','1.0-'+'R0'.repeat(193)]){
    assert.equal(unpack(code),null);
    assert.equal(s.replay(code),false);
  }
  assert.deepEqual(s.state(),state);
});

test('Blue Rescue compares physical path length, not how the actions were grouped',()=>{
  const {verify}=ArmChallenge;
  const result=verify('1.0-B1.7s-B2Y1R1');
  assert.deepEqual(result,{task:'blue-rescue-v1',passed:true,sorted:3,travelCm:321,actions:3});
  assert.deepEqual(verify('1.0-B1.7s-B2.1b0-Y1R1'),result);
  assert.equal(verify('1.0-B1.7s-B2R1Y1').travelCm,345);
  assert.deepEqual(verify('1.0-B1.7s-P.8y-B2Y1R1'),{...result,actions:4});
});

test('the correction window opens at carry and closes at release',()=>{
  const {verify,windowOpen}=ArmChallenge;
  const s=new Simulation();s.command('blue left');
  const at=tick=>'1.0-B1.'+tick.toString(36)+'-B2Y1R1';
  until(s,()=>windowOpen(s));
  assert.equal(verify(at(s.tick-1)).reason,'window');
  assert.equal(verify(at(s.tick)).passed,true);
  until(s,()=>!windowOpen(s));
  assert.equal(verify(at(s.tick-1)).passed,true);
  assert.equal(verify(at(s.tick)).reason,'window');
});

test('a 3/3 final pose alone cannot pass Blue Rescue',()=>{
  const invalid={
    '1.0-R1Y1B2':'start',
    '1.0-B1B2Y1R1':'start',
    '1.0-B1.0-B2Y1R1':'window',
    '1.0-B1.7s-B2R2Y1R1':'drops',
    '1.0-B1.7s-B2GR1Y1':'miss',
    '1.0-B1.7s-B2Y1R1.1b0-P':'unfinished',
    '1.0-B1.7s-B2Y1R1.5jr-H':'budget',
    '1.0-B1.7s-B2.4-R1':'invalid'
  };
  for(const [code,reason] of Object.entries(invalid))assert.equal(ArmChallenge.verify(code).reason,reason,code);
  assert.equal(ArmChallenge.verify('1.0-B1.7s-B2'+'H'.repeat(32)).reason,'budget');
});

test('export verification discards claimed scores, states and events',()=>{
  const {fromExport,verify}=ArmChallenge;
  const s=new Simulation();
  assert.ok(s.replay('1.0-B1.7s-B2Y1R1'));finish(s);
  const fake={schema:'robodive-sim/1',state:{sorted:0},events:[],travelCm:0,commands:s.history};
  assert.equal(verify(fromExport(fake)).travelCm,321);
  fake.state.sorted=3;fake.commands[1].actions='B2R2Y1';
  assert.equal(verify(fromExport(fake)).passed,false);
  for(const item of [null,{tick:0.5,actions:'B1'},{tick:0,actions:'B1.7s-B2Y1R1'},
    {tick:'0',actions:'B1'},{tick:0,actions:'__proto__'}]){
    assert.equal(fromExport({...fake,commands:[item]}),null);
  }
});
