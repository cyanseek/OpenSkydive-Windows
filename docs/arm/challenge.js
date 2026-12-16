/* Shared by the offline verifier and the browser. Only the action stream is evidence. */
'use strict';
const ArmChallenge=(()=>{
  const {Simulation,dist,unpack,names,objects}=ArmLab;
  const id='blue-rescue-v1', limit=60*120, maxActions=32;
  const windowOpen=s=>s.held==='blue' && s.target==='left' &&
    (s.status==='carry'||s.status==='lower');

  function fromExport(data){
    if(data?.schema!=='robodive-sim/1'||!Array.isArray(data.commands)||
       !data.commands.length||data.commands.length>96)return null;
    const parts=['1'];
    for(const entry of data.commands) {
      if(!Number.isSafeInteger(entry?.tick)||entry.tick<0||typeof entry.actions!=='string'||
         entry.actions.length>384||!/^(?:[PCDGH]|[RYB][0-3])+$/.test(entry.actions))return null;
      parts.push(entry.tick.toString(36)+'-'+entry.actions);
    }
    const code=parts.join('.');
    return unpack(code)?code:null;
  }

  function verify(code){
    const fail=reason=>({task:id,passed:false,reason});
    const events=unpack(code);
    if(!events)return fail('invalid');
    if(events[0].tick!==0 || ArmLab.encode(events[0].jobs)!=='B1')return fail('start');
    const actions=events.reduce((n,event)=>n+event.jobs.length,0)-1;
    if(actions>maxActions||events.at(-1).tick>=limit)return fail('budget');

    const s=new Simulation();
    let index=0, redirected=false, travel=0;
    while(s.tick<limit){
      while(index<events.length && events[index].tick===s.tick){
        const jobs=events[index++].jobs, first=jobs[0];
        if(index>1 && !redirected && first.cmd!=='stop' && first.cmd!=='resume'){
          if(!windowOpen(s) || first.cmd!=='take'||first.name!=='blue'||first.side!=='right')
            return fail('window');
          redirected=true;
        }
        s.execute(jobs);
      }
      const before=s.tool;
      s.step();
      travel+=dist(before,s.tool);
      if(s.failed)return fail('miss');
      if(!redirected && s.trace.some(e=>e.kind==='release'))return fail('window');
      if(index===events.length){
        if(s.paused)return fail('unfinished');
        if(!s.busy)break;
      }
    }
    if(s.busy || index<events.length)return fail('budget');
    if(!redirected||s.held||s.state().sorted!==3)return fail('unfinished');
    const drops=s.trace.filter(e=>e.kind==='release');
    const placements=s.trace.filter(e=>e.kind==='placement');
    // All three check phases must complete, even if a premature drop happens to land inside.
    if(drops.length!==3||drops[0].name!=='blue'||placements.length!==3||
      !names.every(n=>placements.some(e=>e.name===n&&e.result===objects[n].target)))
      return fail('drops');
    return {task:id,passed:true,sorted:3,travelCm:Math.round(travel*100),actions};
  }
  return Object.freeze({id,windowOpen,verify,fromExport});
})();
