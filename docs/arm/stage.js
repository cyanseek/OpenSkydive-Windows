'use strict';
function createStage(canvas, sim) {
  const T=Arm3D;
  const {tray,base,names,objects,trayX,links,clamp}=ArmLab;
  const renderer=new T.WebGLRenderer({canvas,antialias:true,alpha:true,powerPreference:'low-power'});
  renderer.setPixelRatio(Math.min(window.devicePixelRatio,2));
  renderer.shadowMap.enabled=true;
  renderer.shadowMap.type=T.PCFShadowMap;
  const scene=new T.Scene(), camera=new T.OrthographicCamera(-1,1,1,-1,.03,9);
  const vec = a => new T.Vector3(...a);
  const mat=(color,metalness=.08,roughness=.42)=>new T.MeshStandardMaterial({color,metalness,roughness});
  const white=mat(0xfcfdff,.1,.33), light=mat(0xbfc7d0,.36,.36), dark=mat(0x1b2330,.3,.32),
    rubber=mat(0x141a22,.03,.59), trim=mat(0x536070,.55,.36), orange=mat(0xf2542e,.14,.32),
    glow=new T.MeshBasicMaterial({color:0x40f4b3}), paper=mat(0xe6e9eb);
  const child=(parent,obj,p=[0,0,0])=>{parent.add(obj);obj.position.set(...p);return obj};
  const group=(parent,p)=>child(parent,new T.Group(),p);
  function shape(parent,geom,m,p,shadow=true) {
    const obj=child(parent,new T.Mesh(geom,m),p);
    obj.castShadow=shadow; obj.receiveShadow=true;
    return obj;
  }
  function box(parent,d,m,p,r=.004){
    return shape(parent,r?new T.RoundedBoxGeometry(...d,2,r):new T.BoxGeometry(...d),m,p);
  }
  function cylinder(parent,r,h,m,y=0,axis='y',r2=r){
    const obj=shape(parent,new T.CylinderGeometry(r,r2,h,48),m,[0,0,0]);
    obj.position[axis]=y;
    if(axis==='x') obj.rotation.z=Math.PI/2;
    if(axis==='z') obj.rotation.x=Math.PI/2;
    return obj;
  }
  function surface(width,height,draw){
    const c=document.createElement('canvas');
    c.width=width;c.height=height;draw(c.getContext('2d'),width,height);
    const tex=new T.CanvasTexture(c);tex.anisotropy=4;tex.colorSpace=T.SRGBColorSpace;
    return tex;
  }
  function plane(parent,width,height,map,p,lit=false) {
    const m=lit ? new T.MeshStandardMaterial({map,roughness:.82}):new T.MeshBasicMaterial({map,transparent:true,depthWrite:false});
    const obj=shape(parent,new T.PlaneGeometry(width,height),m,p,false);
    obj.rotation.x=-Math.PI/2;
    return obj;
  }
  function ink(parent,text,p,w,h,fg='#46505d') {
    const tex=surface(512,128,(g,x,y)=>{
      g.font='bold 84px Arial';g.textBaseline='middle';g.textAlign='center';g.fillStyle=fg;
      g.fillText(text,x/2,y/2+4,x-6);
    });
    return plane(parent,w,h,tex,p);
  }
  const ambient=new T.HemisphereLight(0xfffefa,0xdbe3fc,1.65);
  scene.add(ambient);
  const sun=child(scene,new T.DirectionalLight(0xfff8ed,1.79),[-.54,1.36,.74]);
  sun.castShadow=true; sun.shadow.mapSize.set(1536,1536);
  Object.assign(sun.shadow.camera,{left:-.73,right:.73,top:.73,bottom:-.73,near:.09,far:3.2});
  sun.shadow.normalBias=.0013;sun.shadow.bias=-.00016;sun.shadow.radius=3;
  child(scene,new T.DirectionalLight(0xe2edff,.75),[1,.6,-1]);
  // Contact shadows soften the workbench silhouette against the page.
  const shadow=surface(512,512,(g,w,h)=>{
    const ramp=g.createRadialGradient(w/2,h/2,15,w/2,h/2,w/2);
    ramp.addColorStop(0,'#14203269');ramp.addColorStop(.62,'#1f29453b');ramp.addColorStop(1,'#1b263900');
    g.fillStyle=ramp;g.fillRect(0,0,w,h);
  });
  plane(scene,1.33,1.11,shadow,[.008,-.063,.024]);
  box(scene,[.87,.036,.618],dark,[0,-.035,0],.014);
  box(scene,[.89,.035,.636],paper,[0,-.0176,0],.012);
  const deckMap=surface(1800,1280,(g,w,h)=>{
    g.fillStyle='#e1e5e8';g.fillRect(0,0,w,h);
    g.strokeStyle='#c8ced4';g.lineWidth=1.1;
    for(let i=-18;i<=18;i++){
      g.beginPath();g.moveTo(w/2+i*50,0);g.lineTo(w/2+i*50,h);g.stroke();
      g.beginPath();g.moveTo(0,h/2+i*50);g.lineTo(w,h/2+i*50);g.stroke();
    }
    g.fillStyle='#909ba6';
    for(let x=100;x<w;x+=100)for(let y=40;y<h;y+=100) {
      g.fillRect(x-1.5,y-1.5,3,3);
    }
    g.strokeStyle='#96a2ae';g.lineWidth=3;
    for(let i=0;i<=80;i++){
      const x=w/2+(i-40)*21;g.beginPath();g.moveTo(x,h-32);g.lineTo(x,h-32-(i%5===0?20:8));g.stroke();
    }
    g.fillStyle='#6e7883';g.font='bold 23px monospace';g.fillText('R O B O D I V E     /     0 1',68,79);
    g.strokeStyle='#a5b0bb';g.lineWidth=2;g.setLineDash([12,14]);
    for(const n of names) {
      const [x,,z]=objects[n].start;
      g.strokeRect(w*(.5+x/.87)-80,h*(.5+z/.616)-80,160,160);
    }
  });
  plane(scene,.87,.616,deckMap,[0,.00006,0],true);
  for(const x of [-.415,.415])for(const z of [-.287,.287]){
    const bolt=group(scene,[x,.001,z]);
    cylinder(bolt,.006,.002,trim);
    box(bolt,[.008,.001,.0015],rubber,[0,.0014,0],0);
  }
  const binHits={};
  for(const [i,side] of ['left','right'].entries()){
    const x=trayX(side),z=tray.z;
    const bin=binHits[side]=group(scene,[x,0,z]);
    const tint=i?0xc4d8f6:0xf6d4c6;
    const stripe=i?mat(0x2d74dc):orange;
    box(bin,[tray.w,tray.floor,tray.d],mat(tint),[0,.003,0],.002);
    for(const s of [-1,1]){
      box(bin,[.007,tray.h,tray.d],white,[s*(tray.w-.006)/2,tray.h/2,0],.002);
      box(bin,[tray.w,tray.h,.007],white,[0,tray.h/2,s*(tray.d-.006)/2],.002);
    }
    for(const dz of [0,-.106,.106]){
      const ring=shape(bin,new T.RingGeometry(.035,.0359,48),stripe,[0,.0062,dz],false);
      ring.rotation.x=-Math.PI/2;
    }
    box(bin,[.079,.003,.007],stripe,[0,.024,tray.d/2-.003],.001);
    ink(bin,i?'B   RIGHT':'A   LEFT',[0,.00045,.226],.128,.039,i?'#144e9e':'#a2371c');
  }
  const blocks={},shades={};
  for(const n of names) {
    const b=blocks[n]=group(scene);
    box(b,[.06,.06,.06],mat(objects[n].color,.02,.32),[0,0,0],.004);
    const glyph=surface(128,128,(g,w,h)=>{
      g.strokeStyle='rgba(255,255,255,.93)'; g.lineWidth=12;g.lineJoin='round';
      if(n==='red'){g.beginPath();g.arc(64,64,43,0,Math.PI*2);g.stroke()}
      else if(n==='yellow'){g.beginPath();g.moveTo(64,18);g.lineTo(115,105);g.lineTo(13,105);g.closePath();g.stroke()}
      else g.strokeRect(24,24,80,80);
    });
    plane(b,.031,.031,glyph,[0,.0302,0]);
    plane(b,.027,.027,glyph,[0,0,.0302]).rotation.x=0;
    shades[n]=plane(scene,.115,.115,shadow,[0,.00045,0]);
  }
  const pedestal=group(scene,[0,0,base[2]]);
  cylinder(pedestal,.087,.012,dark,.006);
  cylinder(pedestal,.073,.036,white,.028,'y',.085);
  cylinder(pedestal,.069,.01,dark,.051);
  cylinder(pedestal,.069,.004,orange,.057);
  cylinder(pedestal,.062,.03,white,.073,'y',.068);
  function joint(r,wide){
    const node=group(scene);
    cylinder(node,r,wide,dark,0,'x');
    for(const i of [-1,1]){
      cylinder(node,r*.94,.009,white,i*(wide/2-.002),'x');
      cylinder(node,r*.74,.006,trim,i*(wide/2+.004),'x');
      cylinder(node,r*.57,.007,rubber,i*(wide/2+.007),'x');
      cylinder(node,r*.39,.005,light,i*(wide/2+.011),'x');
      cylinder(node,r*.18,.004,dark,i*(wide/2+.014),'x');
      for(let k=0;k<6;k++){
        const pin=cylinder(node,r*.05,.003,dark,i*(wide/2+.008),'x');
        pin.position.y=r*.66*Math.cos(k*Math.PI/3);pin.position.z=r*.66*Math.sin(k*Math.PI/3);
      }
    }
    return node;
  }
  const joints=[joint(.056,.107),joint(.047,.092),joint(.034,.077)];
  function link(len,w){
    const link=group(scene);
    box(link,[w*.8,len-.014,w*.8],dark,[0,len/2,0],.017);
    cylinder(link,w*.475,len-.097,white,len*.5,'y',w*.53);
    for(const sign of [-1,1]){
      box(link,[w*.3,len-.034,w*.84],white,[sign*w*.329,len*.5,0],.014);
      box(link,[.006,len*.39,.013],trim,[sign*w*.477,len*.5,0],.003);
    }
    cylinder(link,w*.525,.012,orange,len-.066);
    cylinder(link,w*.526,.005,dark,len-.075);
    const path=new T.CatmullRomCurve3([[0,.02,-w*.43],[0,.06,-w*.62],[0,len*.7,-w*.6],[0,len-.026,-w*.43]].map(vec));
    shape(link,new T.TubeGeometry(path,22,.005,8,false),rubber);
    return link;
  }
  const limbs=[link(links[0],.089),link(links[1],.073)];
  const claw=group(scene);
  cylinder(claw,.026,.051,trim,.102);
  cylinder(claw,.033,.012,dark,.084);
  cylinder(claw,.032,.005,orange,.076);
  box(claw,[.121,.031,.064],white,[0,.056,0],.007);
  box(claw,[.111,.012,.053],rubber,[0,.037,0],.003);
  box(claw,[.029,.005,.003],glow,[0,.057,.032],.001);
  const fingers=[-1,1].map(s=>{
    const f=group(claw);
    box(f,[.013,.056,.031],trim,[s*.008,.008,0],.003);
    box(f,[.009,.039,.035],rubber,[s*.0045,.001,0],.002);
    box(f,[.015,.016,.04],dark,[s*.008,.032,0],.003);
    return f;
  });
  const reticle=shape(scene,new T.RingGeometry(.046,.049,50),new T.MeshBasicMaterial({color:0x14815c}),[0,0,0],false);
  reticle.rotation.x=-Math.PI/2;
  let theta=.41,phi=.52,zoom=1,w=0,h=0;
  const target=vec([0,.14,0]);
  function adjust(){
    w=canvas.clientWidth;h=canvas.clientHeight;
    if(!w||!h) return;
    renderer.setSize(w,h,false);
    const span=Math.max(1.18,.923*w/h)/zoom;
    camera.left=-span/2;camera.right=span/2;camera.top=span*h/w*.5;camera.bottom=-camera.top;
    camera.position.copy(target).add(vec([2*Math.sin(theta)*Math.cos(phi),2*Math.sin(phi),2*Math.cos(theta)*Math.cos(phi)]));
    camera.lookAt(target);camera.updateProjectionMatrix();camera.updateMatrixWorld();
  }
  function render(){
    const q=sim.q, ys=q.angles[0],p=[base,q.elbow,q.wrist];
    const axis=vec([Math.cos(ys),0,-Math.sin(ys)]);
    joints.forEach((j,i)=>{
      j.position.set(...p[i]);j.rotation.y=ys;
      if(i===2)return;
      const along=vec(p[i+1]).sub(vec(p[i])).normalize();
      limbs[i].position.copy(j.position);
      limbs[i].quaternion.setFromRotationMatrix(new T.Matrix4().makeBasis(axis,along,axis.clone().cross(along)));
    });
    claw.position.set(...q.tip);
    fingers.forEach((f,i)=>f.position.x=(i?1:-1)*sim.gap/2);
    for(const n of names) {
      const body=sim.cubes[n], [x,y,z]=sim.point(n);
      blocks[n].position.set(x,y,z);blocks[n].quaternion.copy(body.quaternion);
      const inside=Math.abs(Math.abs(x)-tray.x)<.072 && Math.abs(z-tray.z)<.169;
      shades[n].position.set(x,inside?.0063:.00031,z);
      shades[n].material.opacity=clamp(.15,1-(y-.03)*5,1);
    }
    reticle.visible=!!sim.plan;
    if(sim.plan)reticle.position.set(sim.plan[0],sim.plan[1]-.029,sim.plan[2]);
    glow.color.setHex(sim.paused?0xff652d:0x40f4b3);
    renderer.render(scene,camera);
  }
  function pick(x,y) {
    const rect=canvas.getBoundingClientRect();
    const ray=new T.Raycaster();
    ray.setFromCamera({x:(x-rect.left)/w*2-1,y:1-(y-rect.top)/h*2},camera);
    const roots={...blocks,...binHits};
    const hit=ray.intersectObjects(Object.values(roots),true)[0];
    if(!hit)return;
    let obj=hit.object;while(obj.parent && obj.parent!==scene)obj=obj.parent;
    return Object.keys(roots).find(k=>roots[k]===obj);
  }
  function orbit(dx,dy){theta-=dx*.008;phi=clamp(.24,phi+dy*.007,1.56);adjust()}
  function view(mode){
    theta=mode==='top'?0:.41; phi=mode==='top'?1.562:.52;zoom=1;adjust();
  }
  function magnify(f){zoom=clamp(.72,zoom*f,1.74);adjust()}
  adjust();
  return {adjust,render,orbit,view,pick,magnify};
}
