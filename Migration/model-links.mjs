import {readFileSync as read,writeFileSync as write,existsSync,statSync,copyFileSync} from 'node:fs';
import {pathToFileURL} from 'node:url';
import assert from 'node:assert/strict';

const chair='models/props_interiors/toilet.mdl';
const aliases=new Map([
  [chair,'models/props_c17/furnituretoilet001a.mdl'],
  ['models/foodnhouseholditems/chipsfritoshoups.mdl','models/foodnhouseholditems/chipsfritoshoops.mdl']
]);
export function resolveModel(key,lookup){return lookup.has(key)?key:aliases.get(key)??key;}

// Copy only referenced sources from a completed stage, while the editor is closed.
function bind(){
  const stage=new URL('../../.sbox/fishing-dev/import/',import.meta.url);
  const assets=new URL('../Assets/',import.meta.url);
  const defs=new URL('../Code/CatalogData.cs',import.meta.url);
  const src=read(defs,'utf8'),catalog=JSON.parse(src.split('"""')[1]);
  const manifest=read(new URL('models.json',stage),'utf8'),models=JSON.parse(manifest).manifest;
  const byFile=new Map(models.map(m=>[m.file,m]));
  const files=new Set(),items=Object.values(catalog.Items);
  const prior=new URL('unmatched-215.json',import.meta.url);
  const gaps=existsSync(prior)?JSON.parse(read(prior)):items.filter(d=>!d.Sources.length).map(d=>d.Id);
  assert.equal(new Set(gaps).size,215);
  assert.equal(items.length,313);assert.equal(byFile.size,models.length);
  const rows=[['物品 ID','名称','本次补齐','类型','原版路径','实际路径','来源包','材质槽','本地模型']];
  for(const m of models){
    const kv=read(new URL(m.path,stage),'utf8');
    for(const ext of ['vmdl','obj','mtl'])files.add(m.path.replace(/vmdl$/,ext));
    for(const [,path] of kv.matchAll(/"(models\/fishing\/[^"]+\.vmat)"/g)){
      files.add(path);files.add(path.replace(/vmat$/,'png'));
    }
  }
  let exact=0;
  for(const d of items){
    const sources=[];
    for(const path of d.Models){
      const key=resolveModel(path,byFile),m=byFile.get(key);
      assert(m,d.Id+' '+path);
      sources.push(m.path);
      rows.push([d.Id,d.Name,gaps.includes(d.Id)?'是':'否',path===key?'原路径':path===chair?'同类替代':'拼写修正',path,key,m.source,m.materials+'/'+m.slots,m.path]);
    }
    if(d.Models.some(k=>byFile.has(k)))exact++;
    assert(sources.length && d.Sources.every(path=>sources.includes(path)),d.Id);
    d.Sources=sources;
  }
  for(const file of files){
    assert(/^models\/fishing\/[a-z0-9_]+\.(vmdl|obj|mtl|vmat|png)$/.test(file),file);
    assert(statSync(new URL(file,stage)).size>0,file);
  }
  let changed=0;
  for(const file of files){
    const from=new URL(file,stage),to=new URL(file,assets);
    if(existsSync(to) && read(from).equals(read(to)))continue;
    copyFileSync(from,to);changed++;
  }
  write(prior,JSON.stringify(gaps,null,2)+'\n');
  write(new URL('models.json',import.meta.url),manifest);
  const csv=rows.map(row=>row.map(s=>'"'+s.replaceAll('"','""')+'"').join(',')).join('\r\n');
  write(new URL('model-matches.csv',import.meta.url),'\ufeff'+csv+'\r\n');
  const json=JSON.stringify(catalog).replaceAll('},{','},\n{');
  write(defs,src.replace(src.split('"""')[1],()=>'\n'+json+'\n'));
  const multi=items.filter(x=>x.Sources.length>1);
  console.log({exact,covered:items.length,multi:multi.length,variants:multi.reduce((n,d)=>n+d.Sources.length,0),
    files:files.size,changed,models:models.length,textured:models.filter(x=>x.materials).length});
}
if(process.argv[1] && import.meta.url===pathToFileURL(process.argv[1]).href)bind();
