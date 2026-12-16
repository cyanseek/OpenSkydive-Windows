#!/usr/bin/env node
// Zero-install reference controller for Blue Rescue v1. Only the public simulation
// state and command methods are visible to the controller. Scripts are not human runs.
'use strict';
const fs=require('node:fs'), path=require('node:path'), vm=require('node:vm');
const assert=require('node:assert/strict');

const coreDir=__dirname;
function load(directory=coreDir){
  const context=vm.createContext({});
  for(const file of ['vendor/physics.js','simulation.js','challenge.js']){
    vm.runInContext(fs.readFileSync(path.join(directory,file),'utf8'),context,{filename:file});
  }
  return vm.runInContext('({ArmLab,ArmChallenge})',context);
}

// Read the last observation once per physics tick. Never inspect simulator internals.
function policy(){
  let phase='start';
  return state=>{
    if(phase==='start'){
      phase='blue';
      return 'blue left';
    }
    if(phase==='blue' && state.held==='blue' && state.status==='carry' && state.target==='left'){
      phase='yellow';
      return 'blue right then yellow left';
    }
    if(!['yellow','red'].includes(phase) || state.status!=='lower' || state.held)return;
    if(state.chosen!==phase || state.tool[1]-state.cubes[phase].p[1]>.008)return;
    if(phase==='yellow'){phase='red';return 'close then yellow left then red left'}
    phase='done';
    return 'close then red left';
  };
}

function run(core,decide){
  const s=new core.ArmLab.Simulation(),log=[];
  for(let i=0;i<7200;i++){
    const action=decide(s.state());
    if(action){
      assert.ok(s.command(action),'unsupported command');
      log.push({tick:i,action});
    }
    s.step();
    if(s.failed || !s.busy&&!s.paused)break;
  }
  const code=s.sequence();
  const verdict=core.ArmChallenge.verify(code);
  return {code,...verdict,ticks:s.tick,commands:log};
}
if(require.main===module){
  const outcome=run(load(),policy());
  console.log(JSON.stringify(outcome,null,2));
  process.exitCode=outcome.passed?0:1;
}
module.exports={load,policy,run,coreDir};
