#!/usr/bin/env node
// Additional route audit. Official v1 results are preserved, including older replays.
'use strict';
const {readFileSync,statSync}=require('node:fs');
const {load}=require('./baseline.cjs');

function read(core,value){
  if(value.startsWith('1.'))return value;
  if(/^https?:\/\//i.test(value))return new URLSearchParams(new URL(value).hash.slice(1)).get('run');
  const stat=statSync(value);
  if(!stat.isFile()||stat.size>1024*1024)return null;
  return core.ArmChallenge.fromExport(JSON.parse(readFileSync(value,'utf8').replace(/^\uFEFF/,'')));
}

function inspect(core,code){
  const v1=core.ArmChallenge.verify(code);
  if(!v1.passed)return {v1,checked:false};
  const s=new core.ArmLab.Simulation();
  s.replay(code);
  const reasons=new Set(),drops=[];
  let open=null,scheduledCheck=null;
  while((s.pending.length||s.busy)&&s.tick<7200){
    const held=s.held, traceStart=s.trace.length;
    s.step();
    for(const event of s.trace.slice(traceStart)){
      if(event.kind==='release'){
        // A scheduled lower runs its release callback AFTER this tick's physics.
        // Manual open commands run in the input phase BEFORE the step.
        if(open || event.tick!==s.tick || held!==event.name || s.status!=='lower' ||
           s.held || s.chosen!==event.name || s.target!==core.ArmLab.objects[event.name].target)
          reasons.add('release-outside-planned-descent');
        open={name:event.name,release:event.tick};
        scheduledCheck=s.steps.find(x=>x.id==='check');
        if(!scheduledCheck)reasons.add('no-planned-check');
      }else if(event.kind==='placement'){
        if(open?.name!==event.name||event.result!==core.ArmLab.objects[event.name].target)
          reasons.add('unmatched-placement');
        drops.push({...open,check:event.tick});open=null;scheduledCheck=null;
      }
    }
    if(open && scheduledCheck && s.segment!==scheduledCheck&&!s.steps.includes(scheduledCheck))
      reasons.add('abandoned-planned-check');
  }
  if(open||drops.length!==3||s.state().sorted!==3||s.pending.length||s.busy)
    reasons.add('incomplete');
  return {v1,checked:!reasons.size,reasons:[...reasons],ticks:s.tick,
          simulationHz:120,placements:drops,canonical:s.sequence()};
}

if(require.main===module){
  const core=load();
  let code;
  if(process.argv.length===3){
    try{code=read(core,process.argv[2])}catch{code=null}
  }
  const audit=inspect(core,code);
  console.log(JSON.stringify(audit,null,2));
  process.exitCode=audit.checked?0:audit.v1.reason==='invalid'?2:1;
}
module.exports={read,inspect};
