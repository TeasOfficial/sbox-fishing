// node --no-warnings Migration/import-save.mjs <garrysmod root> [--stage]
// Default is a validation-only dry run. Never run on a changing live DB for cutover.
import {DatabaseSync} from 'node:sqlite';
import {readFileSync,existsSync,writeFileSync,mkdirSync} from 'node:fs';
import {join} from 'node:path';
import {fileURLToPath} from 'node:url';
import assert from 'node:assert/strict';
const root=process.argv[2];
const catalog=JSON.parse(readFileSync(new URL('../Code/CatalogData.cs',import.meta.url),'utf8').split('"""')[1]);
const db=new DatabaseSync(join(root,'sv.db'),{readOnly:true});
const state={Version:1,Serial:0,NextId:1,Players:{},Market:[],Bottles:[]};
const report={profiles:0,bag:0,bait:0,lure:0,vault:0,temp:0,completed:0,archivedTasks:0,market:0,bottles:0};
function integer(x){x=Number(x??0);assert(Number.isSafeInteger(x)&&x>=0,'non-integer field');return x;}
const day=d=>/^\d{8}$/.test(d)?Math.floor(Date.UTC(+d.slice(0,4),+d.slice(4,6)-1,+d.slice(6))/86400000):0;
const item=x=>{
  if(!x || x==='_')return '';
  assert.equal(typeof x,'string');
  const def=catalog.Items[x.split('|')[0]];
  assert(def,'unknown class '+x.split('|')[0]);
  if(def.Uses>0&&!x.includes('|'))return x+'|'+def.Uses;
  return x;
};
function file(relative,fallback){
  const path=join(root,'data',relative);
  return existsSync(path)?JSON.parse(readFileSync(path,'utf8').replace(/^\uFEFF/,'')):fallback;
}
try{
  db.exec('BEGIN');
  const rows=db.prepare('select * from xdefm_profiles').all();
  const ids=Object.fromEntries(rows.map(r=>[r.sid,String(r.sid64)]));
  for(const r of rows){
    const id=ids[r.sid];
    assert(/^\d{17}$/.test(id)&&!state.Players[id]&&/^steam_\d+_\d+_\d+$/.test(r.sid),'unknown or duplicate identity');
    const get=t=>db.prepare('select * from xdefm_'+t+' where sid=?').get(r.sid);
    const raw=JSON.parse(r.data),sto=get('storage'),temp=JSON.parse(get('temp')?.data??'{}'),daily=get('daily')??{};
    const hunger=file('fishing/hunger_'+r.sid+'.txt',{value:100,last:0});
    assert(Array.isArray(raw.Items)&&raw.Items.length===21,'unexpected slot format');
    const task=Object.entries(raw.Tasks??{});
    const friend=JSON.parse(get('friends')?.data??'[]');
    const players=Array.isArray(friend)?friend:Object.keys(friend);
    const p=state.Players[id]={
      Nick:String(raw.Nick??r.nick),Bag:raw.Items.slice(0,20).map(item).filter(Boolean),Bait:item(raw.Items[20]),Lure:item(raw.Lure),
      Up:Array.from('ABCDEFGH',x=>integer(raw['Upd'+x])),Vault:JSON.parse(sto?.data??'[]').map(item).filter(Boolean),StorageUp:integer(sto?.upg),
      Temp:Object.values(temp.Items??{}).map(x=>({Item:item(x.s),Time:integer(x.t)})).filter(x=>x.Item),Pending:integer(temp.Money),
      Day:day(daily.day),Seconds:integer(daily.secs),LastClaim:day(daily.checked?daily.day:daily.last),Streak:integer(daily.streak),Quota:integer(daily.quota),Ex:integer(daily.ex),
      Hunger:Number(hunger.value),Last:integer(hunger.last),Friends:players.map(x=>ids[x]??String(x)),
      Active:task.filter(([k,v])=>catalog.Quests[k]&&[1,2].includes(v.St)).map(([k])=>k),
      Completed:task.filter(([k,v])=>v.St===3).map(([k])=>k),LegacyTasks:JSON.stringify(raw.Tasks??{}),
    };
    for(const k of ['Money','Level','Exp','Skp','TExp','TEarn','TCatch','TBuy','TCraft','TQuest']) p[k]=integer(raw[k]);
    assert(p.Hunger>=0&&p.Hunger<=100 && p.Level<=1000 && p.Vault.length<=210+p.StorageUp*70);
    assert(!p.Bait||catalog.Items[p.Bait.split('|')[0]].Type==='Bait');
    assert(!p.Lure||catalog.Items[p.Lure.split('|')[0]].Type==='Lure');
    report.profiles++;report.bag+=p.Bag.length;report.vault+=p.Vault.length;report.temp+=p.Temp.length;
    report.bait+=Number(!!p.Bait);report.lure+=Number(!!p.Lure);report.completed+=p.Completed.length;
    report.archivedTasks+=task.filter(([k])=>!catalog.Quests[k]).length;
  }
  for(const row of db.prepare('select * from xdefm_market_sales').all()){
    assert(ids[row.sid]&&row.price>0,'orphan listing');
    state.Market.push({Owner:ids[row.sid],Item:item(row.item),Id:integer(row.id),Price:integer(row.price),Time:integer(row.t)});
    state.NextId=Math.max(state.NextId,+row.id+1);report.market++;
  }
  assert.equal(db.prepare('select count(*) as n from xdefm_market_wants').get().n,0,'settle outstanding buy orders first');
  state.Bottles=Object.values(file('xdefishmod/bottles.txt',[])).map(x=>JSON.stringify(x));
  report.bottles=state.Bottles.length;
  db.exec('COMMIT');
} finally { db.close(); }
const staged=process.argv.includes('--stage');
if(staged){
  const dir=fileURLToPath(new URL('../../sbox dedicated server/data/local/fishing/',import.meta.url));
  mkdirSync(dir,{recursive:true});
  for(const f of ['0','1','import']) assert(!existsSync(join(dir,'fishing-'+f+'.json')),'existing save; will not overwrite');
  const dest=join(dir,'fishing-import.json');
  writeFileSync(dest,JSON.stringify(state),{flag:'wx'});
  assert.deepEqual(JSON.parse(readFileSync(dest,'utf8')),state);
}
console.log(JSON.stringify({...report,staged}));
