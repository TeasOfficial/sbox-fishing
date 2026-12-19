// Rebuild the embedded definitions without evaluating server Lua or shipping sv.db.
import { DatabaseSync } from 'node:sqlite';
import { join } from 'node:path';
import { readFileSync, writeFileSync } from 'node:fs';
import assert from 'node:assert/strict';
import {resolveModel} from './model-links.mjs';

const numbers = s => Object.fromEntries(Array.from(s.matchAll(/\b(\w+)\s*=\s*(-?[0-9.]+)/g), m=>[m[1], Number(m[2])]));
const captures = (s,re) => Array.from(s.matchAll(re),m=>m[1]);
const values = o => Object.values(o ?? {});
export function exportCatalog({root, items, names, addon, combined, crafts}) {
  const get = file => addon.find(f=>f.path==='xdefishmod/'+file+'.lua').source;
  const defs = {};
  const {manifest}=JSON.parse(readFileSync(new URL('models.json',import.meta.url),'utf8'));
  const converted=new Map(manifest.map(m=>[m.file,m.path]));
  const translations = new Map();
  for (const {source} of addon) {
    const chinese = source.match(/langs\[\s*"zh-cn"\s*\]\s*=\s*\{([\s\S]*?)\n\s*\}/)?.[1] ?? '';
    for (const [,id,label] of chinese.matchAll(/\[\s*"(d\w+)"\s*\]\s*=\s*"([^"]*)"/g)) translations.set(id,label);
  }
  for (const {id,type,base,block,paths} of items) {
    const props = block.split(/function\s+ITEM/)[0];
    const d = defs[id] = {...defs[base], Id:id, Type:type, Name:names.get(id), Hint:translations.get('d'+id)??'', Models:paths};
    d.Sources=paths.map(p=>converted.get(resolveModel(p.toLowerCase(),converted))).filter(Boolean);
    const hp=block.match(/:SetMaxHealth\(\s*(\d+)\s*\)/)?.[1]??props.match(/\bHealth\s*=\s*(\d+)/)?.[1];
    if(hp)d.HitPoints=Number(hp);
    if(!d.Sources.length && base) d.Sources=defs[base]?.Sources??[];
    const shop=props.match(/ITEM.Shop\s*=\s*\{([\s\S]*?)\}\s*\}/)?.[1];
    if(shop) d.Stock=Object.fromEntries(Array.from(shop.matchAll(/\[\s*"([\w|]+)"\s*\]\s*=\s*\{\s*(\d+),\s*(\d+)/g), ([,k,v,l])=>[k,[+v,+l]]));
    for(const [key,v] of Object.entries(numbers(props))) {
      if(['Price','Rarity','MinSize','MaxSize','Durability','Level','Consume','Forced','Uses','Hunger','Amount','BaitSlots','SType','Money','Exp','Duration','HungerAdd'].includes(key)) d[key]=v;
    }
    for(const [,key,v] of props.matchAll(/\b(NoSell|Secret|Carryable|KillInWater|Cookable|CantCook)\s*=\s*(true|false)/g)) d[key]=v==='true';
    const loot=block.match(/(?:local lt|Constants\.Loot)\s*=\s*\{([^}]+)\}/)?.[1]??block.match(/xdefm_LootDrop\(\s*\{([^}]+)\}/)?.[1]??'';
    const chances=Object.fromEntries([...loot.matchAll(/\[\s*"(\w+)"\s*\]\s*=\s*(\d+)/g)].map(m=>[m[1],Number(m[2])]));
    if (Object.keys(chances).length) {
      d.Loot=chances;
      if(chances.it_plastic3) { chances.it_plastic2=(chances.it_plastic2??0)+chances.it_plastic3; delete chances.it_plastic3; }
      const count=block.match(/for i\s*=\s*(\d+),\s*(?:math\.random\(\s*(\d+),\s*(\d+)\s*\)|(\d+))\s*do\s+xdefm_LootDrop/);
      d.Rolls=count?+(count[2]??count[4])-count[1]+1:1;
      d.MaxRolls=count?+(count[3]??count[4])-count[1]+1:1;
    }
    const recipes=captures(props.match(/Crafts\s*=\s*\{([^}]*)\}/)?.[1]??'',/"(\w+(?:&\w+)+)"/g);
    if(recipes.length) d.Crafts=recipes;
    d.Rarity??=1;
  }
  for (const [,id,level,cost] of combined.matchAll(/xdefm_AddShop\(\s*"(\w+)",\s*(\d+),\s*(\d+)/g)) {
    Object.assign(defs[id], {ShopLevel:+level, Cost:+cost});
  }
  for(const [,id,r,cost,effect] of get('lures').matchAll(/\{\s*"(lr_\w+)",\s*(\d+),\s*(\d+),\s*Color\([^)]+\),\s*(.+)/g)) {
    Object.assign(defs[id], {Price:+cost,Cost:+cost,Rarity:+r,Bonus:numbers(effect),Boost:+(effect.match(/\[\s*(\d+)\s*\]/)?.[1]??0)});
  }
  defs.it_crafting1.Crafts.push(crafts.at(-1));
  const kitchen=get('kitchen');
  for(const [,id,tags] of kitchen.matchAll(/\b(it_\w+)\s*=\s*\{([^{}\n]+)\}/g)) {
    if(defs[id]) defs[id].Tags=numbers(tags);
  }
  const wok=[...kitchen.matchAll(/Result\s*=\s*"(\w+)",\s*Priority\s*=\s*(\d+),\s*(Exact|Need)\s*=\s*\{([^}]+)\}/g)]
    .map(([,Result,p,k,expr])=>({Result, Priority:+p, [k]:numbers(expr)})).sort((a,b)=>b.Priority-a.Priority);
  const pools={};
  let bait;
  for (const line of get('baits').split('\n')) {
    if(line.includes('local ba =')) bait=line.match(/local ba = "([^"]+)"/)[1];
    if(!line.includes('xdefm_PoolAdd('))continue;
    const Items=captures(line,/"([^"]+)"/g);
    // Resolve two stale class names; retain repeated entries as extra weight.
    const aliases={it_balloox:'it_gballoox',cr_golden:'cr_seagull2'};
    const Chance=Number(line.match(/\[ba\]\s*=\s*(\d+)/)[1]);
    (pools[bait]??=[]).push({Items:Items.map(x=>aliases[x]??x),Chance,...numbers(line),GroundOnly:/GroundOnly\s*=\s*true/.test(line)});
  }
  pools.ba_bread[0].Items.push('it_sugar','it_coconut');
  const db = new DatabaseSync(join(root,'sv.db'),{readOnly:true});
  const quests = {};
  try {
    for(const row of db.prepare('SELECT data FROM xdefm_tasks ORDER BY id').all()) {
      const t=JSON.parse(row.data);
      quests[t.ID]={Id:t.ID,Name:t.Name,Description:t.Desc??'',Npc:t.NPC,Level:t.Lv,Repeat:t.Repeat,Pre:values(t.Pre),Goals:values(t.Go),Money:t.Rw.Mon,Exp:t.Rw.Exp,Rewards:values(t.Rw.Itm),Pool:values(t.Pool?.Itm),Prizes:values(t.Pool?.Rw),Count:t.PoolCnt,PrizeCount:t.RwCnt,Double:t.Dbl};
    }
  } finally { db.close(); }
  const all=Object.values(defs);
  assert.equal(all.length,313);
  assert.equal(all.filter(d=>d.Cost!=null).length,26);
  assert.equal(all.filter(d=>d.Stock).length,4);
  assert.deepEqual(all.flatMap(d=>d.Crafts??[]).sort(),[...crafts].sort());
  assert.equal(wok.length,11);
  assert.equal(Object.values(pools).flat().length,119);
  for (const p of Object.values(pools).flat()) {
    assert(p.Items.length && p.Chance>0);
    for(const i of p.Items) assert(defs[i.split('|')[0]],i);
  }
  for (const d of all) {
    assert(d.Name && d.Rarity>=1 && d.Rarity<=6,d.Id);
    for(const k of Object.keys(d.Loot??{})) assert(defs[k],k);
    for(const k of Object.keys(d.Stock??{})) assert(defs[k.split('|')[0]],k);
    for(const recipe of d.Crafts??[]) for(const k of recipe.split('&')) assert(defs[k],k);
    if(d.Type==='Recipe') assert(d.Durability && d.Crafts.length,d.Id);
    if(d.Type==='Creature') assert(d.MinSize && d.MaxSize,d.Id);
  }
  const data={Items:defs,Pools:pools,Wok:wok,Quests:quests};
  const json=JSON.stringify(data).replaceAll('},{','},\n{');
  assert.deepEqual(JSON.parse(json),JSON.parse(JSON.stringify(data)));
  writeFileSync(new URL('../Code/CatalogData.cs',import.meta.url),
    '// Generated by Migration/audit.mjs --export. Do not edit manually.\nnamespace Fishing;\ninternal static class CatalogData\n{\n    internal const string Source = """\n'+json+'\n""";\n}\n');
}
