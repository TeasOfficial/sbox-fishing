// Offline asset/reference check: no engine processes or rendering.
import {readFileSync as read,statSync,readdirSync} from 'node:fs';
import {resolveModel} from './model-links.mjs';
import assert from 'node:assert/strict';
const root=new URL('../Assets/',import.meta.url);
const {manifest,failed}=JSON.parse(read(new URL('./models.json',import.meta.url)));
const catalog=JSON.parse(read(new URL('../Code/CatalogData.cs',import.meta.url),'utf8').split('"""')[1]);
const valid=path=>assert(statSync(new URL(path,root)).size>0,path);
const byPath=new Map(manifest.map(m=>[m.path,m]));
const textures=new Set();
for(const m of manifest){
  assert(m.triangles>0 && m.path.startsWith('models/fishing/'));
  valid(m.path);
  valid(m.path.replace('.vmdl','.mtl'));
  const kv=read(new URL(m.path,root),'utf8');
  const mesh=kv.match(/filename = "([^"]+)"/)?.[1];
  assert.equal(mesh,m.path.replace('.vmdl','.obj'));
  valid(mesh);
  for(const [,path] of kv.matchAll(/"(models\/fishing\/[^"]+\.vmat)"/g)) {
    valid(path);textures.add(path);
  }
}
for(const mat of textures){
  const texture=read(new URL(mat,root),'utf8').match(/TextureColor "([^"]+)"/)?.[1];
  assert(texture);valid(texture);
}
const items=Object.values(catalog.Items);
for(const d of items) for(const path of d.Sources)assert(byPath.has(path),d.Id);
const variants=items.filter(d=>d.Sources.length>1);
assert.equal(variants.length,40);
assert.equal(variants.reduce((n,d)=>n+d.Sources.length,0),247);
const byFile=new Map(manifest.map(m=>[m.file,m]));
const gaps=JSON.parse(read(new URL('./unmatched-215.json',import.meta.url)));
assert.equal(new Set(gaps).size,215);
assert.equal(gaps.filter(id=>catalog.Items[id].Models.some(p=>byFile.has(p))).length,214);
assert.equal(items.filter(d=>d.Models.some(p=>byFile.has(p))).length,312);
for(const d of items){
  assert(d.Sources.length>0 && d.Sources.length===d.Models.length,d.Id);
  d.Models.forEach((path,n)=>{
    const m=byFile.get(resolveModel(path,byFile));assert.equal(d.Sources[n],m.path,d.Id);
    assert(m.materials>0,d.Id+' missing texture');
  });
  const icon=read(new URL('ui/fishing/'+d.Id+'.png',root));
  assert(icon.length>150 && icon.readUInt32BE(16)===160 && icon.readUInt32BE(20)===160,d.Id);
}
// OBJ X becomes the engine's Y axis. At each end the broad head is opposite the flat tail fin.
for(const [id,head] of Object.entries({cr_fish:1,cr_gold:1,cr_perch:-1,cr_perch2:-1})){
  const obj=catalog.Items[id].Sources[0].replace('.vmdl','.obj');
  const points=read(new URL(obj,root),'utf8').split('\n').filter(s=>s.startsWith('v ')).map(s=>s.split(' ').slice(1).map(Number));
  const length=Math.max(...points.map(([x])=>Math.abs(x)));
  const width=sign=>Math.max(0,...points.filter(([x])=>x*sign>.58*length).map(([,,z])=>Math.abs(z)));
  assert(width(head)>width(-head),id+' facing direction changed');
}
const audio=readdirSync(new URL('sounds/fishing/',root)).filter(x=>x.endsWith('.wav'));
for(const s of audio)valid('sounds/fishing/'+s);
assert.equal(manifest.length,455);
assert.equal(textures.size,378);
const rod=manifest.find(m=>m.file==='models/oc_diving/rod.mdl');
assert.equal(rod.materials,1);
assert(read(new URL(rod.path,root),'utf8').includes('models/fishing/tex_'));
const view=read(new URL('../Code/TackleView.cs',import.meta.url),'utf8');
assert(view.includes('models/tackle/pole{i}.vmdl') && view.includes('models/tackle/crank.vmdl'));
const original=read(new URL(rod.path,root),'utf8').match(/to = "([^"]+)"/)[1];
function geometry(path){
  const src=read(new URL(path,root),'utf8').split(/\r?\n/);
  const points=src.filter(l=>l.startsWith('v ')).map(l=>l.split(' ').slice(1).map(Number));
  let area=0;
  for(const face of src.filter(l=>l.startsWith('f '))){
    const [a,b,c]=face.split(' ').slice(1).map(i=>points[parseInt(i)-1]);
    const [x,y,z]=b.map((n,i)=>n-a[i]), [u,v,w]=c.map((n,i)=>n-a[i]);
    area+=Math.hypot(y*w-z*v,z*u-x*w,x*v-y*u)/2;
  }
  assert(area>0,path);
  return {points,area};
}
const cuts=[-26,-15,-4,7,18,29,40];
let previous,area=0;
for(let i=0;i<9;i++){
  const name='models/tackle/'+(i===8?'crank':'pole'+i);
  const doc=read(new URL(name+'.vmdl',root),'utf8');
  assert(doc.includes(name+'.obj') && doc.includes(original),name);
  const part=geometry(name+'.obj');
  area+=part.area;
  if(i>0 && i<8){
    const edge=m=>new Set(m.points.filter(p=>p[1]===cuts[i-1]).map(p=>p.join(',')));
    assert(edge(part).size>=8,name);
    assert.deepEqual(edge(part),edge(previous),name+' joint');
  }
  previous=part;
}
assert(Math.abs(area/geometry(rod.path.replace('.vmdl','.obj')).area-1)<.00001,'rod surface changed');
console.log('PASS 8 rod sections, 7 matched seams, rotating crank and original material');
const guide=read(new URL(rod.path.replace('.vmdl','.obj'),root),'utf8').split('\n')
  .filter(s=>s.startsWith('v ')).map(s=>s.split(' ').slice(1).map(Number))
  .filter(([x,y])=>Math.abs(y-47.27)<.05 && x>-1.66);
assert(guide.length>=8,'missing rod tip guide');
for(const [axis,center] of [[0,-1.174],[2,-1.1834]]){
  const values=guide.map(p=>p[axis]);
  assert(Math.abs((Math.min(...values)+Math.max(...values))/2-center)<.01,'rod line attachment changed');
}
for(const m of manifest.filter(m=>/\/(ore_)?(amethyst|diamond|emerald|ruby|sapphire)\.mdl$/.test(m.file)))
  assert.equal(m.materials,m.file.includes('/ore_')?2:1,m.path);
assert.equal(audio.length,32);
for(const name of ['cast_air','drag_stop','bob_water','reel']){
  const wave=read(new URL('sounds/fishing/'+name+'.wav',root));
  assert.equal(wave.toString('ascii',0,4),'RIFF');
  assert.equal(wave.toString('ascii',8,12),'WAVE');
  assert.equal(wave.readUInt32LE(4)+8,wave.length);
}
const count=items.filter(x=>x.Sources.length>0).length;
console.log('PASS '+manifest.length+' models, '+textures.size+' base textures, '+audio.length+' WAV files, '+count+' items displayed (312 exact, 1 declared substitute), 313 icons. '+failed.length+' MDL files lack mesh companions.');

// Independent check of baked scene coordinates, without the source server or the s&box runtime.
const project=JSON.parse(read(new URL('../fishing.sbproj',import.meta.url)));
assert.equal(project.Metadata.StartupScene,'scenes/gm_water.scene');
const scene=JSON.parse(read(new URL(project.Metadata.StartupScene,root)));
const source=JSON.parse(read(new URL('./gm-water.json',import.meta.url)));
const objects=scene.GameObjects;
const guids=objects.flatMap(o=>[o.__guid,...o.Components.map(c=>c.__guid)]);
assert.equal(guids.length,new Set(guids).size);
const vec=s=>s.split(',').map(Number);
const placed=name=>objects.find(o=>o.Name===name);
const solids=objects.filter(o=>o.Tags==='solid');
const expected=source.brushes.filter(x=>x.top===0||x.top===1).concat(source.bed);
assert.equal(solids.length,26);assert.equal(solids.length,expected.length);
for(const [n,o] of solids.entries()){
  const pos=vec(o.Position),scale=vec(o.Scale);
  const box=o.Components.find(c=>c.__type==='Sandbox.BoxCollider');
  const draw=o.Components.find(c=>c.__type==='Sandbox.ModelRenderer');
  assert(box.Static && draw.Model==='models/dev/box.vmdl');
  assert.deepEqual(vec(box.Center),[0,0,0]);
  for(let i=0;i<3;i++){
    const half=vec(box.Scale)[i]*scale[i]/2;
    assert(Math.abs(pos[i]-half-expected[n].min[i])<1e-5,o.Name);
    assert(Math.abs(pos[i]+half-expected[n].max[i])<1e-5,o.Name);
  }
  if(o.Name.startsWith('Pier ')){
    valid(draw.MaterialOverride);
    const vmat=read(new URL(draw.MaterialOverride,root),'utf8');
    valid(vmat.match(/TextureColor "([^"]+)"/)[1]);
  }
}
const ocean=placed('Ocean'),body=ocean.Components[0],water=source.brushes.find(b=>b.contents&32);
assert(body.__type==='Sandbox.WaterBody' && body.Ocean===false);
assert.deepEqual(vec(ocean.Position),[0,0,water.max[2]]);
assert.deepEqual(vec(body.Size),[water.max[0]-water.min[0],water.max[1]-water.min[1]]);
assert.equal(body.Depth,water.max[2]-water.min[2]);
assert.deepEqual(objects.filter(o=>o.Tags==='spawnpoint').map(o=>vec(o.Position)),source.starts);
assert.equal(source.starts.length,30);
const decor=objects.filter(o=>o.Tags==='harbor_decor');
assert(decor.length>=65);
for(const o of decor){
  const model=o.Components[0].Model;
  if(!model.startsWith('models/dev/'))valid(model);
  assert(vec(o.Position).every(Number.isFinite) && vec(o.Scale).every(v=>Number.isFinite(v)&&v>0));
}
for(const asset of ['vmdl','obj','mtl','png','vmat'])valid('models/harbor/tower.'+asset);
assert.equal(objects.filter(o=>o.Tags==='harbor_light').length,3);
assert.deepEqual(vec(placed('Camera').Position),[...source.starts[0].slice(0,2),6142]);
assert.equal(objects.flatMap(o=>o.Components).filter(c=>c.__type==='Fishing.Harbor').length,1);
valid(placed('Merchant test1').Components[0].Model);
assert.equal(placed('Sun').Components[0].__type,'Sandbox.DirectionalLight');
console.log('PASS gm_water startup scene, 26 BSP collision bounds, water volume, 30 spawns, merchant, camera and '+guids.length+' unique object/component IDs');
