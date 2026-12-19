// Edit-friendly dressing around the original walkable brushes. Never change BSP extents or starts.
import {readFileSync as read} from 'node:fs';
import {png} from './texture.mjs';
import assert from 'node:assert/strict';
export function dress({scene,create,assets,origin}){
  const index=JSON.parse(read(new URL('models.json',import.meta.url))).manifest;
  const find=stem=>{
    const m=index.find(x=>x.file.endsWith('/'+stem+'.mdl'));assert(m,stem);return m.path;
  };
  const white='materials/default/white.vmat';
  const ivory='0.94,0.85,0.63,1',blue='0.035,0.25,0.29,1',red='0.88,0.14,0.04,1',dark='0.08,0.13,0.15,1';
  function prop(name,model,x,y,z,scale=1,yaw=0,tint='1,1,1,1',flat=false){
    const renderer={__type:'Sandbox.ModelRenderer',Model:model,Tint:tint};
    if(flat)renderer.MaterialOverride=white;
    create(name,[x,y,origin+z],[renderer],Array.isArray(scale)?scale:[scale,scale,scale],'harbor_decor');
    const angle=yaw*Math.PI/360;
    if(yaw)scene.GameObjects.at(-1).Rotation=[0,0,Math.sin(angle),Math.cos(angle)].join(',');
  }
  const block=(key,x,y,z,w,h,d,c,yaw=0)=>prop(key,'models/dev/box.vmdl',x,y,z,[w/50,h/50,d/50],yaw,c,true);
  function light(key,x,y,z,radius){
    create(key,[x,y,origin+z],[{__type:'Sandbox.PointLight',Radius:radius,LightColor:'1.6,0.85,0.38,1',Shadows:false}],[1,1,1],'harbor_light');
  }
  // Quayside lamps and timber piles sit on the water side of the edge. Keep casting lanes clear.
  const pole=find('dockpole01a'),lamp=find('light_streetlight');
  for(const side of [-1,1]){
    for(const x of [307,526,733]){
      const key='Mooring '+side+' '+x,y=side*152;
      prop(key,pole,x,y,-78,[1.24,1.24,.46]);
      block(key+' cap',x,y,42,18,18,5,ivory);
      if(x!==733)prop(key+' cleat',find('dock01_cleat01a'),x,side*133,5,.46,90);
      if(x===307){
        prop(key+' lantern',lamp,x,y,106,.73,side*90);
        light(key+' pool',x,side*130,155,216);
      }
    }
    for(const x of [-648,-358]){
      const key='Entry '+side+' '+x,y=side*284;
      prop(key,pole,x,y,-87,[1.48,1.48,.48]);
      prop(key+' lamp',lamp,x,y,103,.78,side*90);
    }
    for(const x of [290,510,750]){
      prop('Outer piles '+side+' '+x,pole,x,side*664,-98,[1.5,1.5,.56]);
      prop('Inner piles '+side+' '+x,pole,x,side*425,-93,[1,1,.49]);
    }
    prop('Channel '+side,find('channelmarker01a'),1180,side*431,44,1.14,side*40);
    prop('Buoy '+side,find('buoy01'),1670,side*721,-13,1.02,45);
    prop('Skiff '+side,find('boat002b'),473,side*366,11,1.38,side*87);
    prop('Outer skiff '+side,find('boat002b'),53,side*738,13,1.62,side*91);
    for(const x of [290,508,726]){
      block('Edge stripe '+side+' '+x,x,side*115,1.14,78,3,.18,ivory);
      block('Edge dash '+side+' '+x,x+48,side*115,1.14,10,3,.18,red);
    }
  }
  // A two-tone canopy frames the existing quest marker. Supports sit outboard of the slab.
  const mx=-186,my=370;
  for(let j=-4;j<=4;j++){
    const col=j%2?ivory:blue;
    block('Market awning '+j,mx-27,my+j*18,130,152,18,7,col);
    block('Market valance '+j,mx+47,my+j*18,121,4,18,12,col);
    block('Market front '+j,mx-27+j*16,my-82,121,16,4,12,col);
  }
  for(const y of [303,433])prop('Market mast '+y,pole,-282,y,-1,[.86,.86,.52]);
  block('Market crossbar',-281,my,124,13,165,10,dark);
  prop('Market crate',find('wood_crate001a'),-289,379,25,.87,15);
  prop('Market cage',find('crabpot'),-288,379,53,.94,10);
  block('Market float',-302,371,1,65,155,9,blue);
  light('Warm light at the merchant',mx,my,106,188);
  // From the spawn area, follow the painted chevrons to the open central jetty.
  for(const [i,[x,y,angle]] of [[-427,-182,15],[-193,-117,24],[42,-30,13],[220,0,0]].entries()){
    for(const side of [-1,1])block('Wayfinding '+i+' '+side,x,y+side*9,1.26,35,6,.22,ivory,angle-side*32);
  }
  // Painted navigation tower, with a silhouette on the far side of the playable water.
  const baseX=16440,baseY=4790;
  for(const [n,[x,y,z,w,d,h]] of [[0,0,40,2070,2750,760],[222,1140,88,1600,2400,906],[-412,-850,32,1020,1750,550],[1365,2850,75,3200,3450,1020],[1290,-2210,10,2810,3260,630]].entries()){
    prop('Headland '+n,find('rock_forest01c'),baseX+x,baseY+y,z,[w/8.82,d/19.79,h/18.7],n*31,'0.64,0.76,0.76,1');
  }
  prop('North light • masonry','models/harbor/tower.vmdl',baseX,baseY,0);
  prop('North light • lens',find('lighthouse_fresnel_light'),baseX,baseY,2265,4.3,0,'2,1.42,0.48,1',true);
  for(const [j,angle] of [0,1.57,3.14,4.71].entries())
    block('Lantern mullion '+j,baseX+139*Math.cos(angle),baseY+139*Math.sin(angle),2265,28,28,295,dark);
  // Ring profile in Source units. A strip of solid colors gives the tower a single draw material.
  const rings=[[0,347],[410,347],[450,307],[540,307],[562,267],[985,232],[1370,209],[1730,182],[2025,159],[2060,212],[2120,212],[2130,156],[2130,0],[2400,0],[2400,202],[2440,202],[2586,33],[2680,11],[2680,0]];
  const colors=['253b42','a7aaa1','35434b','fff1d7','f6e8ce','cc3925','fff1d7','ce3928','212f38','263943','f1ead4','142e3b','152432','27383a','23353d','c23925','152b32','e0ae5c'];
  const W=64,H=512,pixels=Buffer.alloc((W*4+1)*H);
  for(let y=0;y<H;y++)for(let x=0;x<W;x++){
    const i=y*(W*4+1)+1+x*4;
    pixels.writeUInt32BE(parseInt(colors[Math.min(colors.length-1,Math.floor(y*colors.length/H))]+'ff',16),i);
  }
  const base='models/harbor/tower',obj=['mtllib tower.mtl','o tower','usemtl paint'];
  let id=0;
  for(let j=0;j<colors.length;j++){
    const [lo,r]=rings[j],[hi,R]=rings[j+1];if(!r&&!R)continue;
    for(let k=0;k<24;k++){
      const points=[];
      for(const [z,rad,n] of [[lo,r,k],[lo,r,k+1],[hi,R,k+1],[hi,R,k]]){
        const a=n*Math.PI/12;
        obj.push('v '+[rad*Math.cos(a),z,rad*Math.sin(a)].join(' '),'vt 0.5 '+(1-(j+.5)/colors.length));
        points.push(++id+'/'+id);
      }
      // OBJ Y is up. Reverse the strip so outside faces are front-facing.
      if(r)obj.push('f '+[points[0],points[2],points[1]].join(' '));
      if(R)obj.push('f '+[points[0],points[3],points[2]].join(' '));
    }
  }
  for(const [ext,content] of Object.entries({png:png(W,H,pixels),obj:obj.join('\n')+'\n',mtl:'newmtl paint\nKd 1 1 1\n',
    vmat:'Layer0\n{\n shader "shaders/complex.shader"\n TextureColor "'+base+'.png"\n}\n'}))assets.set('Assets/'+base+'.'+ext,content);
  const template=read(new URL('../Assets/'+pole,import.meta.url),'utf8');
  const vmdl=template.replaceAll(pole.slice(15,-5),'tower').replaceAll('models/fishing/tower.obj',base+'.obj')
    .replaceAll(/models\/fishing\/tex_\w+\.vmat/g,base+'.vmat').replaceAll('part0.vmat','paint.vmat');
  assert(vmdl.includes(base+'.obj')&&vmdl.includes(base+'.vmat'));assets.set('Assets/'+base+'.vmdl',vmdl);
}
