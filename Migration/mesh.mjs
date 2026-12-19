// Convert the first skin, first body group option and LOD0 to a static mesh.
// Output is staged outside Assets and imported by the editor. No installed game mounts are read.
import {readFileSync as diskRead,mkdirSync,writeFileSync as write,readdirSync} from 'node:fs';
import {archives} from './archives.mjs';
function read(file,encoding){
  if(typeof file?.load!=='function')return diskRead(file,encoding);
  const data=file.load();
  return encoding?data.toString(encoding):data;
}
import {join,relative,dirname} from 'node:path';
import {fileURLToPath} from 'node:url';
import assert from 'node:assert/strict';
import {createHash} from 'node:crypto';
import {vtf} from './texture.mjs';
const root=process.argv[2], stage=fileURLToPath(new URL('../../.sbox/fishing-dev/import',import.meta.url));
const norm=s=>s.replaceAll('\\','/').toLowerCase().replace(/\/+/g,'/').replace(/^\/+/,'');
const files=new Map(readdirSync(root,{recursive:true,withFileTypes:true}).filter(x=>x.isFile()).map(x=>{
  const file=join(x.parentPath,x.name);
  return [norm(relative(root,file)),file];
}));
const wanted=new Set([...files.keys()].filter(k=>k.endsWith('.mdl')));
const supplied=process.argv[3];
const extra=[
  'models/props_c17/furnituretoilet001a.mdl','models/foodnhouseholditems/chipsfritoshoops.mdl',
  'models/props_docks/dockpole01a.mdl','models/props_docks/dock01_cleat01a.mdl',
  'models/props_docks/channelmarker01a.mdl','models/props_wasteland/buoy01.mdl',
  'models/props_canal/boat002b.mdl','models/props/de_inferno/light_streetlight.mdl',
  'models/props_wasteland/lighthouse_fresnel_light.mdl','models/props_junk/meathook001a.mdl',
  'models/props_c17/lamp001a.mdl','models/props_junk/wood_crate001a.mdl'
];
if(supplied){
  const server=archives(supplied);
  const defs=JSON.parse(read(new URL('../Code/CatalogData.cs',import.meta.url),'utf8').split('"""')[1]).Items;
  for(const key of [...Object.values(defs).flatMap(i=>i.Models),...extra])if(server.has(key))wanted.add(key);
  for(const [key,entry] of server){
    if(!files.has(key))files.set(key,entry);
    else if(key.endsWith('.mdl')&&!files.has(key.slice(0,-4)+'.vvd')&&server.has(key.slice(0,-4)+'.vvd')){
      for(const ext of ['.mdl','.vvd','.dx90.vtx','.vtx']){
        const other=key.slice(0,-4)+ext;if(server.has(other))files.set(other,server.get(other));
      }
    }
  }
}
const output=(path,data)=>{
  assert(/^models\/fishing\/[a-z0-9_.]+$/.test(path));
  mkdirSync(dirname(join(stage,path)),{recursive:true});write(join(stage,path),data);
};
const readbuf=(file)=>{
  const b=read(file);
  b.i=k=>b.readInt32LE(k);
  b.u=k=>b.readUInt16LE(k);
  b.f=k=>Number(b.readFloatLE(k).toFixed(6));
  b.str=k=>b.toString('utf8',k,b.indexOf(0,k));
  return b;
};
const prefix='models/fishing/';
const textures=new Map();
const failedTextures=new Set();
function material(m,n){
  let index=m.u(m.i(228)+n*2);
  if(index>=m.i(204))return '';
  let t=m.i(208)+64*index;
  const name=norm(m.str(t+m.i(t)));
  for(let i=0;i<m.i(212);i++){
    const path=norm('materials/'+m.str(m.i(m.i(216)+i*4))+'/'+name+'.vmt');
    const vmt=files.get(path);
    if(!vmt)continue;
    const base=read(vmt,'utf8').match(/\$basetexture"?\s+(?:"([^"]+)"|([^\s"]+))/i)?.slice(1).find(Boolean);
    if(!base)continue;
    const key=norm('materials/'+base.replace(/\.vtf$/i,'')+'.vtf');
    if(textures.has(key))return textures.get(key);
    if(!files.has(key))continue;
    try{
      const p=prefix+'tex_'+createHash('sha256').update(key).digest('hex').slice(0,12);
      output(p+'.png',vtf(read(files.get(key))));
      output(p+'.vmat','Layer0\n{\n shader "shaders/complex.shader"\n TextureColor "'+p+'.png"\n g_flRoughnessScale 0.75\n}\n');
      textures.set(key,p+'.vmat');return p+'.vmat';
    } catch(e){failedTextures.add(e.message.slice(0,64));}
  }
  return '';
}
function geometry(file){
  const base=file.slice(0,-4);
  const vvd=files.get(base+'.vvd'),vtx=files.get(base+'.dx90.vtx')??files.get(base+'.vtx');
  if(!vvd || !vtx) throw Error('no companion files');
  const m=readbuf(files.get(file)),v=readbuf(vvd),x=readbuf(vtx);
  assert(m.i(8)===v.i(8) && v.i(8)===x.i(16),'checksum');
  const verts=[],faces=[];
  const lookup=[];
  for(let i=0;i<v.i(48);i++){
    const p=v.i(52)+i*12;
    for(let j=0;j<v.i(p+8);j++)lookup.push(v.i(p+4)+j);
  }
  const stride=m.i(4)>=49?33:25;
  for(let b=0;b<m.i(232);b++){
    const bp=m.i(236)+b*16, model=bp+m.i(bp+12);
    const bx=x.i(32)+b*8, mx=bx+x.i(bx+4), lod=mx+x.i(mx+4);
    if(m.i(model+80)===0)continue;
    assert.equal(m.i(model+72),x.i(lod),'mesh count');
    for(let k=0;k<m.i(model+72);k++){
      const mesh=model+m.i(model+76)+116*k;
      const meshX=lod+x.i(lod+4)+9*k;
      const slot=m.i(mesh);
      const global=m.i(model+84)/48 + m.i(mesh+12);
      for(let sg=0;sg<x.i(meshX);sg++){
        const group=meshX+x.i(meshX+4)+sg*stride;
        const start=verts.length;
        for(let i=0;i<x.i(group);i++){
          const vi=x.u(group+x.i(group+4)+i*9+4);
          assert(vi<m.i(mesh+8),'mesh index');
          const actual=lookup[global+vi]??(global+vi);
          const off=v.i(56)+48*actual+16;
          const a=Array.from({length:8},(_,j)=>v.f(off+4*j));
          assert(a.every(Number.isFinite),'non-finite position');
          verts.push(a);
        }
        for(let i=0;i<x.i(group+16);i++){
          const strip=group+x.i(group+20)+i*(stride+2);
          const list=x[strip+18]&1;
          const at=j=>x.u(group+x.i(group+12)+(x.i(strip+4)+j)*2)+start;
          for(let j=0;j+2<x.i(strip);j+=list?3:1){
            const a=at(j),b=at(j+1),c=at(j+2);
            if(a===b||b===c||c===a)continue;
            assert([a,b,c].every(i=>i>=start && i<verts.length),'invalid index');
            const [u,v,w]=[verts[a],verts[b],verts[c]];
            const du=v.slice(0,3).map((x,i)=>x-u[i]),dv=w.slice(0,3).map((x,i)=>x-u[i]);
            const dot=du.reduce((s,x,i)=>s+u[i+3]*(du[(i+1)%3]*dv[(i+2)%3]-du[(i+2)%3]*dv[(i+1)%3]),0);
            faces.push([slot,a,dot>=0?b:c,dot>=0?c:b]);
          }
        }
      }
    }
  }
  if(!faces.length) throw Error('no triangles');
  return {verts,faces,m};
}
function convert(file){
  const {verts,faces,m}=geometry(file);
  const id=file.split('/').at(-1).slice(0,-4).replace(/\W/g,'_')+'_'+createHash('sha256').update(file).digest('hex').slice(0,6);
  const p=prefix+id;
  const slots=[...new Set(faces.map(x=>x[0]))], mats=slots.map(s=>material(m,s));
  const obj=['mtllib '+id+'.mtl','o '+id];
  const bounds=[0,1,2].map(i=>verts.reduce(([a,b],v)=>[Math.min(v[i],a),Math.max(v[i],b)],[Infinity,-Infinity]));
  const origin=bounds.map(([a,b])=>(a+b)/2);
  for(const v of verts){
    const [x,y,z]=v.slice(0,3).map((t,k)=>Number((t-origin[k]).toFixed(5)));
    obj.push('v '+x+' '+z+' '+(-y),'vt '+v[6]+' '+(1-v[7]),'vn '+v[3]+' '+v[5]+' '+(-v[4]));
  }
  let last;
  for(const [slot,...tri] of faces){
    if(slot!==last){obj.push('usemtl part'+slot);last=slot;}
    obj.push('f '+tri.map(i=>[i+1,i+1,i+1].join('/')).join(' '));
  }
  output(p+'.obj',obj.join('\n')+'\n');
  output(p+'.mtl',slots.map(x=>'newmtl part'+x+'\nKd 1 1 1\n').join('\n'));
  const group={_class:"DefaultMaterialGroup",remaps:slots.map((s,i)=>({from:"part"+s+".vmat",to:mats[i]||"materials/default/white.vmat"})),
     use_global_default:slots.length===1,global_default_material:mats[0]||"materials/default/white.vmat"};
  const mesh={_class:"RenderMeshFile",name:id,filename:p+'.obj',import_scale:1.0,import_filter:{exclude_by_default:false,exception_list:[]}};
  const desc={rootNode:{_class:"RootNode",children:[{_class:"MaterialGroupList",children:[group]},{_class:"RenderMeshList",children:[mesh]}]}};
  const kv=JSON.stringify(desc,null,2).replace(/"(\w+)": /g,'$1 = ').replace(/,\n(\s+\w+ = )/g,'\n$1');
  output(p+'.vmdl','<!-- kv3 encoding:text:version{e21c7f3c-8a33-41c5-9977-a76d3a32aa0d} format:modeldoc29:version{3cec427c-1b0e-4d48-a90a-0436f33a6041} -->\n'+kv+'\n');
  return {file,path:p+'.vmdl',triangles:faces.length,materials:mats.filter(Boolean).length,slots:mats.length,
    source:files.get(file).pack??'addon 2909221398',size:bounds.map(([a,b])=>+(b-a).toFixed(3))};
}
const manifest=[],failed=[];
for(const key of [...wanted].sort()){
  try{manifest.push(convert(key));}
  catch(e){failed.push({key,error:e.message.slice(0,80)});}
}
const index=JSON.stringify({manifest,failed},null,2);
write(join(stage,'models.json'),index);
if(supplied && !process.argv.includes('--stage-only'))write(new URL('models.json',import.meta.url),index);
console.log({meshes:manifest.length,triangles:manifest.reduce((s,x)=>s+x.triangles,0),textures:textures.size,errors:[...failedTextures].slice(0,4),missing:failed.length,reasons:[...new Set(failed.map(x=>x.error))].slice(0,4)});
