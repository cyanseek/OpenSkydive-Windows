#!/usr/bin/env node
// Accept local JSON or a compact replay. Never fetch or evaluate a submitted URL.
'use strict';
const {readFileSync,statSync}=require('node:fs');
const {join}=require('node:path');
const vm=require('node:vm');
for(const file of ['vendor/physics.js','simulation.js','challenge.js']){
  vm.runInThisContext(readFileSync(join(__dirname,file),'utf8'),{filename:file});
}

function readReplay(value){
  if(value.startsWith('1.'))return value;
  if(/^https?:\/\//i.test(value)){
    const url=new URL(value);
    return new URLSearchParams(url.hash.slice(1)).get('run');
  }
  const stat=statSync(value);
  if(!stat.isFile()||stat.size>1024*1024)return null;
  return ArmChallenge.fromExport(JSON.parse(readFileSync(value,'utf8').replace(/^\uFEFF/,'')));
}

if(process.argv.length!==3){
  console.error('Usage: node verify.cjs <robodive-sim.json | "replay URL" | replay-code>');
  process.exitCode=2;
}else{
  let code;
  try {code=readReplay(process.argv[2])}catch{code=null}
  const result=ArmChallenge.verify(code);
  console.log(JSON.stringify(result));
  process.exitCode=result.passed?0:result.reason==='invalid'?2:1;
}
