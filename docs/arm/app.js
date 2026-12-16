'use strict';
(() => {
  const $=id=>document.getElementById(id);
  const {Simulation,dt,objects,names,clamp}=ArmLab;
  const sim=new Simulation(), canvas=$('stage'), input=$('command');
  const params=new URLSearchParams(location.search);
  const challenge=params.get('task')===ArmChallenge.id;
  let zh=(params.get('lang')||navigator.language).startsWith('zh');
  const t=(en,cn)=>zh?cn:en;
  if(challenge){
    for(const key of ['rescue','rules','verifyFile'])$(key).hidden=false;
    for(const key of ['chips','sort'])$(key).hidden=true;
    $('tip').setAttribute('role','status');
    $('tip').className='cue';
    const texts={
      modeLink:['← Free play','← 自由练习'],
      taskHeading:['Blue Rescue','蓝块急转'],
      taskPrompt:['Blue is headed left. Redirect it mid-carry, then send red and yellow left. Shortest gripper path wins. See Guide for rules.',
        '机械臂会误把蓝块送往左边。中途改到右边，再把红黄送到左边。夹爪总路程越短越好。点指南查看规则。']
    };
    for(const [key,[en,cn]] of Object.entries(texts))Object.assign($(key).dataset,{en,zh:cn});
  }
  let stage;
  try { stage=createStage(canvas,sim) }
  catch(error){
    console.error(error);
    $('tip').textContent=t('3D requires WebGL 2. Enable graphics acceleration and reload.','3D 需要 WebGL 2，请启用图形加速并刷新。');
  }
  const colors={
    red:['Red','红色'],blue:['Blue','蓝色'],yellow:['Yellow','黄色'],
    left:['Left','左边'],right:['Right','右边'],start:['Center','原位']
  };
  const label=n=>colors[n]?t(...colors[n]):'';
  const phases={
    ready:['Ready','就绪'], approach:['Approaching','接近'], lower:['Lowering','下移'],
    pinch:['Closing grip','夹取'], lift:['Lifting','抬升'], carry:['Carrying','搬运'],
    open:['Opening','张开夹爪'], check:['Checking placement','检查放置'], holding:['Holding','已抓住'],
    done:['Complete','完成'], miss:['Grip missed','未夹到方块'], reach:['Out of reach','超出工作范围'],
    outside:['Placement missed','未落入托盘'],occupied:['Tray full','托盘已满'],home:['Returning','归位中'],
    paused:['Paused','已暂停']
  };
  const phrases={
    red:['Pick up the red block','拿起红色方块'],left:['Put it on the left','放到左边'],
    right:['Actually, right','不，改到右边'],sort:['Sort the blocks','全部分拣'],
    stop:['Stop','停止'],resume:['Resume','继续'],reset:['Reset','重置']
  };
  const axes=[['X',-.45,.45],['Y',0,.32],['Z',-.33,.33]];
  const rows={},meters=[];
  for(const name of names){
    const el=document.createElement('div'); el.className='row';
    el.innerHTML='<button class="color bare" data-name="'+name+'"><i></i><span></span></button>'+
      '<button class="dest"></button><button class="dest"></button>';
    $('rows').appendChild(el);
    const [block,left,right]=el.querySelectorAll('button');
    block.onclick=()=>choose(name);
    left.onclick=()=>place(name,'left');right.onclick=()=>place(name,'right');
    rows[name]={block,left,right};
  }
  for(const [axis] of axes){
    const node=document.createElement('div');
    node.className='axis';
    node.innerHTML=axis+'<div><i></i></div><span></span>';
    $('readings').appendChild(node);
    meters.push([node.querySelector('i'),node.querySelector('span')]);
  }
  function show(el,txt){if(el.textContent!==String(txt)) el.textContent=txt}
  function notice(txt){show($('feedback'),txt);$('feedback').title=txt}
  function resultText(result){
    if(result.passed)return '3 / 3 · '+result.travelCm+' cm · '+result.actions+t(' actions',' 个动作');
    return t(...({
      invalid:['Invalid replay file or unsupported action','回放格式或动作无效'],
      start:['Use Start challenge to begin.','请点「开始挑战」起步。'],
      window:['Redirect blue while it travels left.','请在蓝块向左搬运时改口。'],
      unfinished:['Finish all three placements.','还需完成三次放置。'],
      drops:['Use exactly three checked drops.','只允许三次完整放置。'],
      budget:['Over 32 actions or 60 simulation seconds.','超出 32 个动作或 60 秒仿真时间。'],
      miss:['The gripper missed. Try again.','夹取或放置失误，请重试。']
    })[result.reason]);
  }
  let lastCode, lastResult;
  function updateChallenge(state){
    const fresh=!sim.history.length&&!state.queued;
    const first=sim.history.length && sim.history[0].actions==='B1' && sim.history[0].tick===0;
    const ready=first&&ArmChallenge.windowOpen(sim)&&state.placed===0;
    const next=first&&!state.busy&&!state.held&&!state.paused&&!state.failed&&
      state.placed===1&&state.cubes.blue.where==='right';
    const done=!fresh&&!state.queued&&!state.busy&&!state.paused;
    let tip=t('Redirect blue mid-carry. Then sort the other two.','蓝块向左搬运途中改到右边，再分拣其余两块。');
    let passed=false;
    if(ready)tip=t('Now! Send blue to the right.','现在！把蓝块改到右边。');
    else if(next)tip=t('Both go left. Which block first?','两块都去左边。先搬哪个？');
    else if(done){
      const code=sim.sequence();
      if(code!==lastCode){lastCode=code;lastResult=ArmChallenge.verify(code)}
      tip=resultText(lastResult);passed=lastResult.passed;
    }else if(state.paused)tip=t('Paused · resume or give a command','已暂停 · 继续或输入新指令');
    else if(!fresh)tip=state.held==='blue'&&state.target==='right'?
      t('Redirected. Let blue land.','已改向，等蓝块落稳。'):
      state.placed||state.queued?t('Checking the route…','正在检查路线…'):t('Wait for blue to move left…','等待蓝块向左平移…');
    $('tip').dataset.ready=String(!!ready||passed);
    if(stage)show($('tip'),tip);
    $('startRun').classList.toggle('start',fresh);
    show($('startRun'),fresh?t('Start challenge','开始挑战'):t('Retry','重试'));
    $('sendBlue').hidden=!first||!!state.placed||state.target==='right'||done;
    $('sendBlue').disabled=!ready;
    $('yellowFirst').hidden=$('redFirst').hidden=!next;
    $('shareScore').hidden=!passed;
  }
  function renderInfo(){
    const state=sim.state();
    const phase=state.paused?'paused':state.status;
    const name=state.held || state.chosen;
    const task=(state.busy||state.held) && name?' · '+label(name)+(state.target?' → '+label(state.target):''):'';
    show($('phase'),t(...phases[phase])+task);
    $('state').dataset.mode=state.paused||['miss','outside','reach','occupied'].includes(phase)?'stop':'';
    $('stop').classList.toggle('resume',state.paused);
    show($('stop').querySelector('span'),state.paused?t('Resume','继续'):t('Stop','停止'));
    $('stop').querySelector('kbd').hidden=state.paused;
    show($('held'),state.held?label(state.held):Math.round(state.gap*1000)+' mm');
    show($('placed'),state.placed);show($('miss'),state.failed);
    show($('score'),state.sorted+' / 3');
    if(challenge)updateChallenge(state);
    for(const n of names){
      const result=state.cubes[n].where;
      for(const side of ['left','right']){
        const btn=rows[n][side], here=result===side;
        const aim=state.busy && state.chosen===n && state.target===side;
        btn.className='dest'+(here?(objects[n].target===side?' correct':' here'):aim?' aim':'');
        const txt=here && objects[n].target===side?'✓ ':'';
        show(btn,txt+(side==='left'?t('A · L','A · 左'):t('B · R','B · 右')));
      }
    }
    axes.forEach(([,lo,hi],i)=>{
      const [tick,number]=meters[i];
      tick.style.left=clamp(0,100*(state.tool[i]-lo)/(hi-lo),98).toFixed(1)+'%';
      show(number,Math.round(state.tool[i]*1000)+' mm');
    });
  }
  function translate(){
    document.documentElement.lang=zh?'zh-CN':'en';
    document.querySelectorAll('[data-en]').forEach(el=>show(el,t(el.dataset.en,el.dataset.zh)));
    $('lang').textContent=t('中文','EN');
    $('modeLink').href='?lang='+t('en','zh')+(challenge?'':'&task='+ArmChallenge.id);
    input.placeholder=t('Move blue to the right','把蓝色方块放到右边');
    for(const n of names){
      show(rows[n].block.querySelector('span'),label(n));
      rows[n].block.title=t('Pick up ','拿起')+label(n);
      for(const side of ['left','right']) rows[n][side].title=label(n)+' → '+label(side);
    }
    $('mic').title=t('Voice input','语音输入');$('reset').title=t('Reset','重置');
    $('submit').title=t('Run','执行'); $('top').title=t('Top view','俯视');$('orbit').title=t('3D view','立体视图');
    notice(t('Press / to type · Esc to pause','按 / 输入指令 · Esc 暂停'));
    renderInfo();
  }
  let listening=null, consent=false, manualRevision=0;
  function mute(){
    if(listening){const engine=listening;listening=null;engine.abort()}
    $('mic').setAttribute('aria-pressed','false');
  }
  function command(text,voice=false){
    if(typeof text!=='string'||!text.trim()||text.length>360)return false;
    if(!voice)manualRevision++;
    if (!/\b(?:stop|pause|halt|cancel)\b|停|取消/i.test(text)
        && /\b(?:how many|where|what|which|show me|status)\b|多少|几个|哪|什么|状态/i.test(text)) {
      const report=sim.state();
      const desc={held:t('held','抓取中'),moving:t('moving','运动中'),table:t('table','桌面')};
      const summary=names.map(n=>{
        const location=report.cubes[n].where;
        return label(n)+' '+(desc[location]||label(location));
      });
      notice(summary.join(' · ')+' · '+report.sorted+'/3');
      return true;
    }
    const ok=sim.command(text.trim());
    if(!ok){
      notice(t('Name a block and a tray, e.g. “Red left”','请说明方块和托盘，例如「红色放左边」'));
      return false;
    }
    if(sim.paused || !sim.history.length)mute();
    $('playShared').hidden=true;
    notice('“'+text.trim()+'”');renderInfo();
    return true;
  }
  const say=id=>command(t(...phrases[id]));
  const choose=n=>command(t('Pick up '+n,'拿起'+label(n)+'方块'));
  const place=(n,side)=>command(t(n+' to the '+side,label(n)+'放到'+label(side)));
  $('composer').onsubmit=e=>{
    e.preventDefault();
    if(command(input.value)) input.value='';
    else input.select();
  };
  $('reset').onclick=()=>{say('reset');input.value=''};
  $('stop').onclick=()=>say(sim.paused?'resume':'stop');
  $('sort').onclick=()=>say('sort');
  $('startRun').onclick=()=>{
    mute();sim.reset();input.value='';
    command(t('Blue left','蓝色去左边'));
  };
  $('sendBlue').onclick=()=>command(t('Actually, right','改到右边'));
  $('yellowFirst').onclick=()=>command(t('Yellow left, then red left','黄色放左边，然后红色放左边'));
  $('redFirst').onclick=()=>command(t('Red left, then yellow left','红色放左边，然后黄色放左边'));
  $('shareScore').onclick=()=>$('share').click();
  $('guide').onclick=()=>{mute();$('help').showModal()};
  $('lang').onclick=()=>{mute();zh=!zh;translate()};
  $('chips').querySelectorAll('button').forEach(btn=>btn.onclick=()=>say(btn.dataset.say));
  document.addEventListener('keydown',e=>{
    if (e.isComposing || e.ctrlKey || e.metaKey || e.altKey) return;
    if (e.key==='Escape'&&!document.querySelector('dialog[open]')) {
      e.preventDefault();
      say('stop');
    }
    if (e.key==='/'&&!document.querySelector('dialog[open]')){
      e.preventDefault();input.focus();input.select();
    }
  });
  function listen(){
    if(document.hidden)return;
    const Speech=window.SpeechRecognition || window.webkitSpeechRecognition;
    if(!Speech){notice(t('Try browser dictation or type a command.','可用系统听写或键入指令。'));return}
    const engine=new Speech(),partial=new Map();
    engine.lang=zh?'zh-CN':'en-US';engine.continuous=true;engine.interimResults=true;
    engine.onstart=()=>{
      if(listening!==engine)return;
      $('mic').setAttribute('aria-pressed','true');
      notice(t('Listening · tap the microphone to mute','收音中 · 点击麦克风静音'));
    };
    engine.onresult=e=>{
      if(listening!==engine)return;
      for(let i=e.resultIndex;i<e.results.length && listening===engine;i++){
        const result=e.results[i], text=result[0].transcript.trim();
        if(/\b(stop|pause|halt|cancel)\b|停|取消/i.test(text)){command('stop',true);break}
        const item=partial.get(i)||{revision:manualRevision};
        if(item.revision!==manualRevision)continue; // A newer keyboard command wins.
        const jobs=ArmLab.parse(text,null,null);
        const pick=jobs.length===1 && jobs[0].cmd==='take' && jobs[0].name;
        if(result.isFinal){
          if(pick && item.started===pick && !jobs[0].side)notice(text);
          else command(text,true);
          partial.delete(i);
        }else{
          // Begin only a stable, explicit pick. Wait for the final result to release.
          const explicit=/\b(pick|grab|lift|move|take|put)\b|拿|抓|夹|移|放/i.test(text);
          if(explicit && pick && pick===item.last && !item.started && !sim.paused){
            command('pick '+pick,true);item.started=pick;
          }
          item.last=pick;partial.set(i,item);notice(text);
        }
      }
    };
    engine.onerror=e=>{
      if(listening===engine) notice(t('Voice unavailable. Type instead. ','无法使用语音，可输入文字。')+e.error);
    };
    engine.onend=()=>{
      if(listening===engine){listening=null;$('mic').setAttribute('aria-pressed','false')}
    };
    listening=engine;
    try{engine.start()}catch{mute();notice(t('Speech could not start.','语音启动失败。'))}
  }
  $('mic').onclick=()=>{
    if(listening){mute();notice(t('Muted','已静音'));return}
    if(consent)listen();
    else {$('speech').returnValue='';$('speech').showModal()}
  };
  $('speech').onclose=()=>{if($('speech').returnValue==='yes'){consent=true;listen()}};
  function replay(code){
    if(!sim.replay(code))return false;
    mute();$('playShared').hidden=true;
    notice(t('Playing · Give a command to take over','回放中 · 随时可发指令接管'));
    renderInfo();dirty=true;
    return true;
  }
  let captured=null;
  $('share').onclick=()=>{
    captured=sim.sequence();
    if(!captured){
      notice(sim.history.length?t('This run is long. Export it as JSON.','操作较多，请导出 JSON。'):t('Move a block first.','请先操作方块。'));
      return;
    }
    mute();
    const base=location.protocol==='file:'?'https://cyanseek.github.io/OpenSkydive-Windows/arm/':location.origin+location.pathname;
    $('replayURL').value=base+(challenge?'?task='+ArmChallenge.id:'')+'#run='+captured;
    show($('copy'),t('Copy link','复制链接'));$('replay').showModal();
  };
  $('review').onclick=()=>{$('replay').close();replay(captured)};
  $('copy').onclick=async()=>{
    $('replayURL').select();
    try{
      await navigator.clipboard.writeText($('replayURL').value);
      show($('copy'),t('Copied','已复制'));
    }catch{show($('copy'),t('Use Ctrl+C','请按 Ctrl+C'))}
  };
  function checkHash(){
    const hash=new URLSearchParams(location.hash.slice(1));
    $('playShared').hidden=!ArmLab.unpack(hash.get('run'));
    $('playShared').onclick=()=>replay(hash.get('run'));
    const prefill=hash.get('cmd');
    if(prefill)input.value=prefill.slice(0,360);
  }
  window.addEventListener('hashchange',checkHash);
  $('verifyFile').onclick=()=>{mute();$('file').click()};
  $('file').onchange=async()=>{
    const file=$('file').files[0];
    $('file').value='';
    if(!file)return;
    let code;
    if(file.size<=1024*1024){
      try{code=ArmChallenge.fromExport(JSON.parse(await file.text()))}catch{}
    }
    const result=ArmChallenge.verify(code);
    show($('verdict'),resultText(result));
    $('watchFile').hidden=!result.passed;
    $('watchFile').onclick=()=>{$('verified').close();replay(code)};
    $('verified').showModal();
  };
  $('export').onclick=()=>{
    const data=JSON.stringify({schema:'robodive-sim/1',dt,events:sim.trace,commands:sim.history,state:sim.state()},null,2);
    const a=document.createElement('a');
    a.href=URL.createObjectURL(new Blob([data],{type:'application/json'}));a.download='robodive-sim.json';a.click();
    setTimeout(()=>URL.revokeObjectURL(a.href),1500);
  };
  let drag=null;
  canvas.onpointerdown=e=>{
    if(!stage)return;
    canvas.setPointerCapture(e.pointerId);
    drag={x:e.clientX,y:e.clientY,distance:0};
  };
  canvas.onpointermove=e=>{
    if(!drag)return;
    const dx=e.clientX-drag.x,dy=e.clientY-drag.y;
    drag.distance+=Math.hypot(dx,dy);drag.x=e.clientX;drag.y=e.clientY;
    if(drag.distance>4){stage.orbit(dx,dy);$('top').classList.remove('active');$('orbit').classList.add('active');dirty=true}
  };
  canvas.onpointerup=e=>{
    if(drag && drag.distance<=4) {
      const id=stage.pick(e.clientX,e.clientY);
      if(names.includes(id))choose(id);
      else if(id) say(id);
    }
    drag=null;
  };
  canvas.onpointercancel=()=>{drag=null};
  canvas.addEventListener('wheel',e=>{
    if(!stage || e.ctrlKey || e.metaKey)return;
    e.preventDefault();stage.magnify(Math.exp(-e.deltaY*.001));dirty=true;
  },{passive:false});
  for(const id of ['top','orbit']){
    $(id).onclick=()=>{
      stage?.view(id);dirty=true;
      for(const key of ['top','orbit'])$(key).classList.toggle('active',key===id);
    };
  }
  let dirty=true, last=performance.now(), accumulated=0,lastInfo=0,settle=.5;
  new ResizeObserver(()=>{stage?.adjust();dirty=true}).observe(canvas);
  document.addEventListener('visibilitychange',()=>{
    if(document.hidden)mute();
    last=performance.now();dirty=true;
  });
  function draw(time){
    const elapsed=clamp(0,(time-last)/1000,.12); last=time;
    if(sim.pending.length || sim.busy&&!sim.paused || sim.status==='ready' && sim.tick===0)settle=.65;
    if(settle>0){
      accumulated+=elapsed;
      while(accumulated>=dt){sim.step();accumulated-=dt}
      settle-=elapsed;dirty=true;
    }
    if(dirty){
      stage?.render();dirty=false;
      if(time-lastInfo>50 || !sim.busy){renderInfo();lastInfo=time}
    }
    requestAnimationFrame(draw);
  }
  window.roboDive=Object.freeze({command:text=>command(text),state:()=>sim.state(),replay,sequence:()=>sim.sequence()});
  translate();checkHash();
  if(matchMedia('(pointer:fine)').matches) input.focus({preventScroll:true});
  requestAnimationFrame(draw);
})();
