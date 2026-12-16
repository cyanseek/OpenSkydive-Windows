/* SI units. X points right, Y up and Z toward the operator. */
'use strict';
const ArmLab = (() => {
  const {World, Body, Box, Vec3} = ArmPhysics;
  const dt = 1/120, gapOpen = .094, gapClosed = .059, lift = .153;
  const base = [0, .113, -.206], links = [.284, .264], offset = .126;
  const tray = {x: .292, z: .012, w: .154, d: .35, floor: .006, wall: .006, h: .024};
  const half = .030, home = [-.125, .177, .091];
  const objects = {
    red:    {color: 0xf05738, start: [-.136,.030,.102], target:'left'},
    yellow: {color: 0xf7ae21, start: [0,.030,.155], target:'left'},
    blue:   {color: 0x2377e4, start: [.136,.030,.102], target:'right'},
  };
  const names = Object.keys(objects);
  const trayX = side => (side === 'left' ? -1 : 1) * tray.x;
  const dist = (a,b) => Math.hypot(...a.map((x,i)=>x-b[i]));
  const mix = (a,b,f) => a.map((x,i)=>x+(b[i]-x)*f);
  const above = p => [p[0], Math.max(lift,p[1]), p[2]];
  const clamp = (a,v,b) => Math.max(a, Math.min(b,v));

  // Yaw, shoulder pitch, elbow pitch, wrist pitch and anti-yaw. The tool stays vertical.
  function forward(q) {
    const [yaw,a,b,c,r] = q;
    const point = (p, len, pitch) => [
      p[0]+len*Math.cos(pitch)*Math.sin(yaw),
      p[1]+len*Math.sin(pitch),
      p[2]+len*Math.cos(pitch)*Math.cos(yaw)
    ];
    const elbow = point(base, links[0],a), wrist = point(elbow, links[1],a+b);
    return {elbow,wrist,tip:point(wrist,offset,a+b+c),yaw:yaw+r};
  }
  function solve(p) {
    const dx=p[0]-base[0], dz=p[2]-base[2], h=p[1]+offset-base[1];
    const [a,b]=links, r=Math.hypot(dx,dz), yaw=Math.atan2(dx,dz);
    const cos=(r*r+h*h-a*a-b*b)/(2*a*b);
    if (Math.abs(cos)>1+1e-10 || r<.098 || Math.abs(yaw)>1.72 || p[1]<.024) return null;
    const bend=-Math.acos(clamp(-1,cos,1));
    const up=Math.atan2(h,r)-Math.atan2(b*Math.sin(bend),a+b*Math.cos(bend));
    const angles=[yaw,up,bend,-Math.PI/2-up-bend,-yaw];
    return {angles,...forward(angles)};
  }

  function parse(input, current, previousSide) {
    const s = input.trim().toLowerCase().replace(/^(?:arm\b|机械臂)[\s:,，：]*/,'');
    if (/\b(stop|pause|freeze|halt|cancel)\b|停|取消/.test(s)) return [{cmd:'stop'}];
    if (/\b(?:don't|don’t|do not|never|not|where|how many|what|which|show me|status)\b|不要|别|不能|多少|几个|哪|什么|状态/.test(s)) return [];
    if (/^(reset|restart|start over)\b|重置|重新开始|复位/.test(s)) return [{cmd:'reset'}];
    if (/\b(resume|continue)\b|继续/.test(s)) return [{cmd:'resume'}];
    if (/\bsort\b|\borganize\b|分拣|分类|整理/.test(s))
      return names.map(name=>({cmd:'take',name,side:objects[name].target}));
    const jobs=[];
    let name=current, side=previousSide;
    for (const part of s.split(/\b(?:and then|then|next|after that)\b|;|；|然后|接着|再把|(?:\band\b|,|，|、|。)(?=\s*(?:put|move|grab|pick|red|yellow|blue|红|蓝|黄|把|将))/)) {
      if (!part.trim()) continue;
      const matches = names.filter(n=>({
        red:/\b(?:red|coral|orange|pink)\b|红|橙/,
        yellow:/\b(?:yellow|lemon|gold|amber)\b|黄|金/,
        blue:/\b(?:blue|cyan|sky|teal)\b|蓝|青/,
      })[n].test(part));
      if (matches.length>1) return [];
      const color=matches[0];
      // A spoken correction can arrive within the very same recognition result.
      const destinations=part.match(/\b(?:left|right|(?:tray|bin) [ab]|other|opposite|center|centre|middle|back|start)\b|左|右|另一|另外|原位|中间|中央|放回/g);
      const last=destinations?.[destinations.length-1];
      let dest;
      if(last){
        if (/other|opposite|另一|另外/.test(last)) dest=side==='left'?'right':'left';
        else if (/left| a$|左/.test(last)) dest='left';
        else if (/right| b$|右/.test(last)) dest='right';
        else dest='start';
      }
      if (dest && /\b(all|everything)\b|全部|所有/.test(part)) {
        jobs.push(...names.map(name=>({cmd:'take',name,side:dest})));
      } else if (color || dest || /\b(pick|grab|hold|lift|take)\b|拿|抓|夹起/.test(part)) {
        if (color) name=color;
        if (!name) return [];
        // "Actually, the blue one" can replace the object of a pending movement.
        if (color && !dest && /\b(instead|actually)\b|不对|改成|换成/.test(part)) dest=side;
        jobs.push({cmd:'take',name,side:dest});
      } else if (/\b(release|drop|open)\b|松开|放下|张开/.test(part)) jobs.push({cmd:'release'});
      else if (/\b(close|grip)\b|夹紧|闭合/.test(part)) jobs.push({cmd:'close'});
      else if (/\bhome\b|归位|待机/.test(part)) jobs.push({cmd:'home'});
      else return [];
      side=dest;
    }
    return jobs;
  }

  // Shared runs contain only simulation ticks and a small action vocabulary.
  const controls={P:'stop',C:'resume',D:'release',G:'close',H:'home'};
  const destinations=[undefined,'left','right','start'];
  function encode(jobs){
    return jobs.map(job=>job.cmd==='take' ? job.name[0].toUpperCase()+destinations.indexOf(job.side || undefined)
      : Object.keys(controls).find(k=>controls[k]===job.cmd)).join('');
  }
  function unpack(code) {
    if(typeof code!=='string'||!code.length||code.length>1500)return null;
    const parts=code.split('.');
    if(parts.shift()!=='1' || !parts.length || parts.length>96)return null;
    let last=0, count=0;
    const events=[];
    for(const part of parts) {
      if(!/^[0-9a-z]{1,4}-(?:[PCDGH]|[RYB][0-3])+$/.test(part))return null;
      const [time,raw]=part.split('-');
      const tick=parseInt(time,36);
      if(tick<last || tick>21600)return null;
      const jobs=raw.match(/[PCDGH]|[RYB][0-3]/g).map(key=>controls[key]?
        {cmd:controls[key]} : {cmd:'take',name:names.find(n=>n[0]===key[0].toLowerCase()),side:destinations[+key[1]]});
      count+=jobs.length;
      if(count>192 || (jobs.length>1 && jobs.some(job=>['stop','resume'].includes(job.cmd))))return null;
      events.push({tick,jobs});last=tick;
    }
    return events;
  }

  class Simulation {
    constructor() {this.reset()}
    reset(){
      this.world = new World({gravity:new Vec3(0,-9.81,0),allowSleep:true});
      this.world.solver.iterations=20;
      this.world.defaultContactMaterial.friction=.65;
      this.world.defaultContactMaterial.restitution=.025;
      this.world.defaultContactMaterial.contactEquationStiffness=1e7;
      this.tool=[...home]; this.gap=gapOpen; this.q=solve(this.tool);
      this.chosen=null; this.target=null; this.paused=false; this.held=null;
      this.jobs=[]; this.steps=[]; this.segment=null; this.status='ready';
      this.tick=0; this.moved=0; this.failed=0; this.trace=[]; this.history=[];this.pending=[];
      this.cubes={}; this.staticBoxes=[]; this.plan=null;
      const box = (p,size,mass=0,type=mass?Body.DYNAMIC:Body.STATIC) => {
        const b=new Body({mass,type,position:new Vec3(...p),shape:new Box(new Vec3(...size.map(v=>v/2)))});
        this.world.addBody(b);
        return b;
      };
      const fixed = (p,size) => {box(p,size); this.staticBoxes.push({p,size})};
      fixed([0,-.018,0],[.89,.036,.636]);
      const {floor,wall,w,h,d,z}=tray;
      for(const x of [-tray.x,tray.x]){
        fixed([x,floor/2,z],[w,floor,d]);
        for(const sign of [-1,1]){
          fixed([x+sign*(w-wall)/2,h/2,z],[wall,h,d]);
          fixed([x,h/2,z+sign*(d-wall)/2],[w,h,wall]);
        }
      }
      for(const n of names){
        const body=box(objects[n].start,[half*2,half*2,half*2],.072);
        body.sleepSpeedLimit=.04;
        body.sleepTimeLimit=.18;
        this.cubes[n]=body;
      }
      // Sensor pads report the two contacts, without imparting artificial squeeze impulses.
      this.pads=[-1,1].map(()=>{
        const body=box(this.tool,[.009,.039,.035],0,Body.KINEMATIC);
        body.collisionResponse=false;
        return body;
      });
      this.sync();
    }
    point(name) {return this.cubes[name].position.toArray()}
    where(name) {
      if (this.held===name) return 'held';
      const [x,y,z]=this.point(name);
      const b=this.cubes[name];
      if(b.velocity.length()>.035 || b.angularVelocity.length()>.5) return 'moving';
      for(const side of ['left','right']){
        // All eight transformed corners must fit inside the tray.
        if (Math.abs(y-tray.floor-half)>.003) continue;
        let inside=true;
        for(const i of [-half,half]) for(const j of [-half,half]) for(const k of [-half,half]) {
          const v=b.quaternion.vmult(new Vec3(i,j,k));
          if (Math.abs(x+v.x-trayX(side))>tray.w/2-tray.wall+.0001 ||
              Math.abs(z+v.z-tray.z)>tray.d/2-tray.wall+.0001) inside=false;
        }
        if(inside) return side;
      }
      return dist(this.point(name),objects[name].start)<.006?'start':'table';
    }
    record(kind, info={}) {
      this.trace.push({tick:this.tick,kind,...info});
      if(this.trace.length>240) this.trace.shift();
    }
    state(){
      return {tick:this.tick, status:this.status, paused:this.paused, busy:this.busy, held:this.held,
        chosen:this.chosen,target:this.target,placed:this.moved,failed:this.failed,queued:this.pending.length,
        sorted:names.filter(n=>this.where(n)===objects[n].target).length,
        tool:[...this.tool], gap:this.gap, angles:[...this.q.angles], error:dist(this.q.tip,this.tool),
        cubes:Object.fromEntries(names.map(n=>[n,{p:this.point(n),where:this.where(n)}]))};
    }
    get busy() {return !!(this.segment || this.steps.length || this.jobs.length)}
    cancel() {this.steps=[]; this.segment=null; this.jobs=[]; this.plan=null; this.paused=false}
    fail(reason){
      this.cancel(); this.failed++; this.status=reason;
      this.record('failure',{reason});
    }
    command(text){
      const jobs=parse(text, this.held || this.chosen, this.target);
      if(!jobs.length) return false;
      this.pending=[];
      this.execute(jobs);
      return true;
    }
    sequence(){
      const code='1.'+this.history.map(e=>e.tick.toString(36)+'-'+e.actions).join('.');
      return unpack(code)?code:null;
    }
    replay(code){
      const events=unpack(code);
      if(!events)return false;
      this.reset();this.pending=events;
      return true;
    }
    execute(jobs){
      const act=jobs[0].cmd;
      if(act==='reset') {this.reset(); return true}
      this.history.push({tick:this.tick,actions:encode(jobs)});
      if(act==='stop'){
        this.paused=true; this.record('stop'); return true;
      }
      if(act==='resume'){
        this.paused=false; this.record('resume'); return true;
      }
      // Keep a grasp that is already under way. Replace just the destination
      // segment if an operator finishes speaking while the fingers are closing.
      const liftAt=this.steps.findIndex(s=>s.id==='lift');
      if(act==='take' && jobs[0].name===this.chosen && !this.held &&
        liftAt>=0 && (this.status==='pinch' || this.steps.some(s=>s.id==='pinch'))){
        const {name,side}=jobs[0], slot=side?this.slot(name,side):null;
        if(side && !slot){this.fail('occupied');return}
        this.steps.length=liftAt+1;
        this.paused=false; this.jobs=jobs.slice(1);
        this.target=side || null;this.plan=slot;
        if(side)this.dropPlan(name,side,slot);
        return;
      }
      this.cancel();
      this.jobs=jobs;
      this.startNext();
      return true;
    }
    slot(name,side) {
      if(side==='start') return [...objects[name].start];
      const x=trayX(side);
      for(const dz of [0,-.106,.106]){
        const z=tray.z+dz;
        if (names.every(n=>n===name || Math.hypot(this.point(n)[0]-x,this.point(n)[2]-z)>.09)) {
          return [x,half+tray.floor,z];
        }
      }
      return null;
    }
    sync(){
      const [x,y,z]=this.tool;
      this.pads.forEach((b,i)=>{
        b.position.set(x+(i?1:-1)*(this.gap/2+.0045),y+.001,z);
        b.aabbNeedsUpdate=true;
      });
      if(this.held){
        const b=this.cubes[this.held];
        b.position.set(x+this.shift[0],y+this.shift[1],z+this.shift[2]);
        b.velocity.setZero(); b.angularVelocity.setZero(); b.aabbNeedsUpdate=true;
      }
    }
    grasp(name){
      const b=this.cubes[name];
      const contacts=this.pads.map(pad=>this.world.contacts.some(c=>
        (c.bi===pad && c.bj===b)||(c.bj===pad && c.bi===b)));
      const shift=this.point(name).map((v,i)=>v-this.tool[i]);
      this.record('touch',{name,contacts,shift});
      if(!contacts.every(Boolean) || Math.hypot(...shift)>.008){
        this.fail('miss'); return;
      }
      this.held=name; this.shift=shift; b.type=Body.KINEMATIC;
      b.wakeUp(); b.updateMassProperties(); this.sync();
    }
    release(){
      if(this.held){
        const b=this.cubes[this.held];
        b.type=Body.DYNAMIC; b.updateMassProperties(); b.wakeUp();
        this.record('release',{name:this.held,p:this.point(this.held)});
        this.held=null;
      }
    }
    add(id,to,gap,sec,atEnd) {
      this.steps.push({id,to,gap,sec,atEnd});
    }
    dropPlan(name,side,slot){
      this.add('carry',above(slot));
      this.add('lower',[slot[0],slot[1]+.016,slot[2]],null,null,()=>this.release());
      this.add('open',null,gapOpen,.26);
      this.add('check',above(slot),null,null,()=>{
        const result=this.where(name);
        const error=dist(this.point(name),slot);
        this.record('placement',{name,side,result,error});
        if(result===side) this.moved++;
        else this.fail('outside');
      });
    }
    startNext(){
      while(this.jobs.length){
        const job=this.jobs.shift();
        const {name,side,cmd}=job;
        const add=this.add.bind(this);
        if(cmd==='release'){
          this.release(); add('open',null,gapOpen,.23); return;
        }
        if(cmd==='close'){
          const nearest=names.find(n=>dist(this.tool,this.point(n))<.09) || this.chosen || 'red';
          add('pinch',null,gapClosed,.32,()=>this.grasp(nearest)); return;
        }
        if(cmd==='home'){
          add('lift',above(this.tool)); add('home',home); return;
        }
        if(this.held && this.held!==name){
          this.jobs.unshift({cmd:'take',name:this.held,side:'start'},job);
          continue;
        }
        this.chosen=name; this.target=side || null;
        if(side && this.where(name)===side) continue;
        const p=this.point(name);
        const slot=side?this.slot(name,side):null;
        if(side && !slot){this.fail('occupied');return}
        this.plan=slot;
        if(!this.held) {
          add('approach',above(this.tool),gapOpen);
          // Re-sample after approach if the request arrived just after a release.
          // The cube may still have been falling when the command came in.
          add('approach',above(p)); add('lower',()=>this.point(name));
          add('pinch',null,gapClosed,.31,()=>this.grasp(name));
          add('lift',above(p));
        } else add('lift',above(this.tool));
        if(side)this.dropPlan(name,side,slot);
        return;
      }
      this.status=this.held?'holding':'done'; this.plan=null;
    }
    step(){
      while(this.pending.length && this.pending[0].tick===this.tick){
        this.execute(this.pending.shift().jobs);
      }
      this.tick++;
      if(!this.paused && this.busy){
        if(!this.segment && !this.steps.length) this.startNext();
        while(!this.segment && this.steps.length){
          const task=this.steps.shift();
          task.begin=[...this.tool]; task.from=this.gap; task.elapsed=0;
          if(typeof task.to==='function') task.to=task.to();
          task.to=task.to || task.begin; task.gap=task.gap ?? task.from;
          const d=dist(task.to,task.begin);
          if(d<1e-6 && task.gap===task.from && !task.atEnd) continue;
          task.sec=task.sec || Math.max(.22,.27+d*1.52);
          this.segment=task;
          this.status=task.id;
        }
        const t=this.segment;
        if(t){
          t.elapsed+=dt;
          const u=clamp(0,t.elapsed/t.sec,1),f=u*u*u*(10-15*u+6*u*u);
          const next=mix(t.begin,t.to,f), q=solve(next);
          if(!q) this.fail('reach');
          else {this.tool=next;this.q=q;this.gap=t.from+(t.gap-t.from)*f}
        }
      }
      this.sync();
      if (this.status==='pinch') {
        for (const n of names) if (dist(this.point(n),this.tool)<.09) this.cubes[n].wakeUp();
      }
      this.world.step(dt);
      if (!this.paused && this.segment && this.segment.elapsed>=this.segment.sec){
        const cb=this.segment.atEnd; this.segment=null;
        cb?.();
        if(!this.busy && !['miss','outside','reach','occupied'].includes(this.status)){
          this.status=this.held?'holding':'done'; this.plan=null;
        }
      }
    }
  }
  return {Simulation,solve,forward,parse,encode,unpack,base,links,half,tray,names,objects,trayX,dt,dist,clamp};
})();
