// Compare only resource names. Do not copy player, machine or account data from the engine log.
import {readFileSync as read,writeFileSync as write} from 'node:fs';
import assert from 'node:assert/strict';
const scene=JSON.parse(read(new URL('../Assets/scenes/gm_water.scene',import.meta.url)));
const refs=new Map();
for(const o of scene.GameObjects.filter(o=>o.Tags==='harbor_decor')){
  const path=o.Components[0].Model;
  if(!path.startsWith('models/fishing/') && !path.startsWith('models/harbor/'))continue;
  refs.set(path,o.Name);
  const kv=read(new URL('../Assets/'+path,import.meta.url),'utf8');
  for(const [,v] of kv.matchAll(/"(models\/[^"]+\.vmat)"/g))refs.set(v,o.Name);
}
const prior=read(new URL('resource-lifetime.csv',import.meta.url),'utf8').trim().split(/\r?\n/).slice(1).map(l=>l.split('","'));
const rows=new Map(prior.map(([t,path,group,n,r])=>[path,{type:t.slice(1),group,n:+n,r:parseInt(r),count:0}]));
const log=read(process.argv[2],'utf8');
for(const [,type,path] of log.matchAll(/Resource still alive during shutown, this can indicate a leak: (Material|Model) \[\d+\] .*? \(([^)]+)\) will be force destroyed/g)){
  if(!rows.has(path))rows.set(path,{type,group:refs.has(path)?'harbor':'unclassified',n:0,r:0,count:0});
  rows.get(path).count++;
}
const all=Array.from(rows.values()),sum=k=>all.reduce((a,b)=>a+b[k],0);
assert.equal(sum('count'),Number(log.match(/NativeResourceCache: Total leaks: (\d+)/)?.[1]));
assert.equal(sum('n'),34);assert.equal(sum('r'),35);
const csv=[['Resource','Path','Group','Original','Retest','Harbor','Example scene user']];
for(const [path,v] of rows)csv.push([v.type,path,v.group,v.n,v.r,v.count,refs.get(path)??'']);
write(new URL('harbor-lifetime.csv',import.meta.url),'\ufeff'+csv.map(r=>r.map(x=>'"'+String(x).replaceAll('"','""')+'"').join(',')).join('\r\n')+'\r\n');
console.log({previous:sum('r'),now:sum('count'),decor:all.filter(x=>x.group==='harbor').length,extra:csv.slice(1).filter(r=>r[2]!=='harbor' && r[3]!==r[5]).map(r=>r.slice(1,6))});
