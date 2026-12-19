// Node 24. Read the three source trees as text and filenames. Never execute GLua.
import { readFileSync, readdirSync, statSync, writeFileSync } from 'node:fs';
import { basename, extname, join } from 'node:path';
import assert from 'node:assert/strict';
import { indexServer } from './content-index.mjs';

const [root, ...options] = process.argv.slice(2);
assert(root && options.every(x => ['--write', '--db', '--server', '--export'].includes(x)),
  'node audit.mjs <garrysmod directory> [--server] [--write] [--db] [--export]');
const code = join(root, 'addons', '钓鱼模组_代码_2909221398');
const assets = join(root, 'addons', '钓鱼模组_资源_2909221398');
const files = dir => readdirSync(dir, { recursive: true, withFileTypes: true })
  .filter(d => d.isFile()).map(d => join(d.parentPath, d.name).slice(dir.length + 1).replaceAll('\\', '/')).sort();
const unique = values => [...new Set(values)].sort();
const countBy = values => Object.fromEntries(Object.entries(Object.groupBy(values, x => x))
  .map(([name, group]) => [name, group.length]));
const captures = (str, re) => Array.from(str.matchAll(re), m => m[1]);
const lower = path => path.toLowerCase().replaceAll('\\', '/');
const lineAt = (str, index) => str.slice(0, index).split('\n').length;
const bundle = files(assets);
const included = new Set(bundle.map(lower));
const lua = dir => files(dir).filter(path => path.endsWith('.lua')).map(path => {
  const text = readFileSync(join(dir, path), 'utf8');
  // Preserve quoted paths and source lines while skipping comments in this addon.
  const source = text.replace(/"(?:\\.|[^"\\\n])*"|'(?:\\.|[^'\\\n])*'|--\[\[[\s\S]*?\]\]|--[^\n]*/g,
    x => x.startsWith('--') ? x.replace(/[^\n]/g, ' ') : x);
  return { path, source };
});
const addon = lua(join(code, 'lua'));
const mode = lua(join(root, 'gamemodes', 'fishing', 'gamemode'));
const sources = [...addon, ...mode];
const models = s => unique(captures(s, /["'](models\/[^"'\n]+\.mdl)["']/gi).map(lower));
const sounds = s => unique(captures(s, /["']([A-Za-z0-9_ ./\\-]+\.(?:wav|mp3))["']/gi)
  .map(p => 'sound/' + lower(p).replace(/^sound\//, '')));
const coverage = paths => ({ paths: paths.length, bundled: paths.filter(p => included.has(p)).length });
const stats = group => ({ files: group.length, lines: group.reduce((n, f) =>
  n + f.source.split('\n').length - Number(f.source.endsWith('\n')), 0) });

// The current source uses one local it per registration, plus the LURES loop.
const catalog = new Map();
function register(id, path, line, block) {
  assert(!catalog.has(id), 'Duplicate item ' + id);
  const base = block.match(/xdefm_ItemBased\(\s*"(\w+)"/)?.[1];
  const parent = catalog.get(base);
  if (base) assert(parent, 'Unknown base ' + base);
  const type = block.match(/\bType\s*=\s*"(\w+)"/)?.[1] ?? parent?.type ?? 'Useless';
  const modelField = block.match(/\bModel\s*=\s*(\{[^}]*\}|"[^"]+")/)?.[1];
  const paths = modelField ? models(modelField) : parent?.paths;
  assert(paths?.length, 'Check model expression for ' + id);
  const events = unique(captures(block, /function\s+ITEM:(On\w+)\s*\(/g));
  const callbacks = unique([...events, ...(parent?.callbacks ?? [])]);
  catalog.set(id, { id, type, base, block, source: basename(path) + ':' + line, paths, events, callbacks,
    missing: paths.filter(p => !included.has(p)) });
}
for (const { path, source } of addon) {
  if (path.endsWith('/lures.lua')) {
    const lures = source.match(/local LURES\s*=\s*\{([\s\S]*?)\n\}/);
    const body = source.match(/ipairs\( LURES \)([\s\S]*?)xdefm_ItemRegister/)[1];
    for (const m of lures[1].matchAll(/\{\s*"(lr_\w+)"/g))
      register(m[1], path, lineAt(source, source.indexOf(lures[1]) + m.index), body);
    continue;
  }
  const entries = [...source.matchAll(/\blocal it\s*=\s*"(\w+)"/g)];
  const calls = [...source.matchAll(/xdefm_Item(?:Based|Register)\(\s*(?:"\w+",\s*)?it,\s*ITEM\s*\)/g)];
  assert.equal(entries.length, calls.length, path);
  entries.forEach((m, index) => {
    const call = calls[index];
    assert(call.index > m.index && call.index < (entries[index + 1]?.index ?? Infinity), m[1]);
    register(m[1], path, lineAt(source, m.index), source.slice(m.index, call.index + call[0].length));
  });
}
const items = [...catalog.values()];
const docs = readFileSync(join(code, 'docs', '物品总表.md'), 'utf8').split('## 附')[0];
const names = new Map(Array.from(docs.matchAll(/^\|\s*\x60(\w+)\x60\s*\|\s*([^|\n]+)\|/gm),
  m => [m[1], m[2].trim()]));
const combined = addon.map(f => f.source).join('\n');
const pools = captures(combined, /xdefm_PoolAdd\(\s*\{\s*Items\s*=\s*(\{[^}]*\}|"[^"]+")/g);
assert.equal(pools.length, [...combined.matchAll(/xdefm_PoolAdd\(\s*\{/g)].length);
const appended = captures(combined, /table\.insert\(\s*xdefm\.pools\.[\w\[\] ]+\.Items,\s*"(\w+)"/g);
const targets = unique([...pools.flatMap(p => captures(p, /"(\w+)(?:\|[^"]*)?"/g)), ...appended]);
const crafts = captures(combined, /\bCrafts\s*=\s*(\{[^}]*\}|"[^"]+")/g)
  .flatMap(p => captures(p, /"(\w+(?:&\w+)+)"/g));
const extraCrafts = captures(combined, /\.Crafts\[[^\]]+\]\s*=\s*"(\w+(?:&\w+)+)"/g);
crafts.push(...extraCrafts);
const unknown = ids => unique(ids.filter(id => !catalog.has(id)));
const input = sources.map(f => f.source).join('\n');
if (options.includes('--export')) {
  const { exportCatalog } = await import('./export.mjs');
  exportCatalog({ root, items, names, addon, combined, crafts });
}
const report = {
  addon: stats(addon), mode: stats(mode), onyx: stats(mode.filter(f => f.path.startsWith('onyx/'))),
  addonNetworkNames: unique(captures(combined, /util\.AddNetworkString\(\s*"([^"]+)"/g)).length,
  items: items.length, derived: items.filter(i => i.base).length, types: countBy(items.map(i => i.type)),
  onlyInCatalog: items.filter(i => !names.has(i.id)).map(i => i.id), onlyInDocs: unknown([...names.keys()]),
  withOwnCallbacks: items.filter(i => i.events.length).length,
  withCallbacksIncludingBase: items.filter(i => i.callbacks.length).length,
  itemModels: coverage(unique(items.flatMap(i => i.paths))),
  itemCoverage: countBy(items.map(i => !i.missing.length ? 'all' : i.missing.length < i.paths.length ? 'partial' : 'none')),
  pools: pools.length, appended, poolTargets: targets.length, unknownPoolTargets: unknown(targets),
  craftEntries: crafts.length, extraCrafts, distinctCrafts: unique(crafts).length, unknownCraftIds: unknown(crafts.flatMap(c => c.split('&'))),
  wokRecipes: captures(combined, /Result\s*=\s*"(it_dish_\w+)"\s*,\s*Priority/g).length,
  assets: countBy(bundle.map(p => extname(p).toLowerCase())),
  assetBytes: bundle.reduce((total, p) => total + statSync(join(assets, p)).size, 0),
  literalModels: coverage(models(input)), literalSounds: coverage(sounds(input))
};
function writeCsv(filename, rows) {
  const cell = s => '"' + (s ?? '').replace(/^[=+@\-\t\r]/, "'$&").replaceAll('"', '""') + '"';
  const csv = rows.map(row => row.map(cell).join(',')).join('\n');
  writeFileSync(new URL(filename, import.meta.url), '\uFEFF' + csv + '\n');
}
if (options.includes('--server')) {
  const { sources: archives, summary } = indexServer(root);
  const classify = path => included.has(path) ? '资源包' : archives.has(path) ? '其他包索引' : '待定位';
  const metrics = paths => countBy(paths.map(classify));
  report.server = { ...summary, models: metrics(models(input)), sounds: metrics(sounds(input)),
    itemModels: metrics(unique(items.flatMap(i => i.paths))),
    itemsWithUnresolvedModels: items.filter(i => i.missing.some(p => !archives.has(p))).map(i => i.id) };
  if (options.includes('--write')) {
    const rows = [['Lua 静态引用路径', '定位结果', '其他包索引命中', '物品模型关联 ID']];
    for (const path of [...models(input), ...sounds(input)]) {
      rows.push([path, classify(path), [...(archives.get(path) ?? [])].join(' | '),
        items.filter(i => i.paths.includes(path)).map(i => i.id).join(' | ')]);
    }
    writeCsv('references.csv', rows);
  }
}
// Optional aggregate checks only. No names, Steam IDs, balances or save payloads in output.
if (options.includes('--db')) {
  const { DatabaseSync } = await import('node:sqlite');
  const db = new DatabaseSync(join(root, 'sv.db'), { readOnly: true });
  try {
    db.exec('BEGIN');
    const tables = unique(captures(combined, /CREATE TABLE IF NOT EXISTS (xdefm_[a-z_]+)\(/g));
    const counts = Object.fromEntries(tables.map(t => [t, db.prepare('SELECT count(*) AS n FROM ' + t).get().n]));
    const parse = t => db.prepare('SELECT data FROM xdefm_' + t).all().map(r => JSON.parse(r.data));
    const tasks = parse('tasks');
    const values = x => Object.values(x ?? {});
    const rewards = d => [...values(d.Rw?.Itm), ...values(d.Pool?.Rw)].map(s => s.split('|')[0]);
    const profiles = parse('profiles');
    const slots = [
      ...profiles.flatMap(p => [...values(p.Items), p.Lure ?? '_', ...values(p.Bnk)]),
      ...parse('storage').flatMap(values),
      ...parse('temp').flatMap(t => values(t.Items).map(item => item.s)),
      ...db.prepare('SELECT item FROM xdefm_market_sales').all().map(r => r.item)
    ];
    const invalidItem = s => typeof s !== 'string' || !catalog.has(s.split('|')[0]);
    const taskItems = tasks.flatMap(d => [...values(d.Go).map(g => g.Itm), ...values(d.Pool?.Itm), ...rewards(d)])
      .filter(s => s && s !== '_');
    report.database = {
      counts, validJson: Object.fromEntries(['profiles','storage','temp','friends'].map(t => [t, parse(t).length])),
      withSid64: db.prepare("SELECT count(*) AS n FROM xdefm_profiles WHERE length(sid64)=17 AND sid64 NOT GLOB '*[^0-9]*'").get().n,
      wrongBagSize: profiles.filter(p => values(p.Items).length !== 21).length,
      unknownSlotIds: slots.filter(s => s !== '_' && invalidItem(s)).length,
      unknownTaskItems: taskItems.filter(invalidItem).length,
      npcTasks: tasks.filter(d => d.NPC).length, npcCount: unique(tasks.map(d => d.NPC).filter(Boolean)).length,
      autoCoreTasks: tasks.filter(d => rewards(d).includes('it_autocore')).length,
      taskRepeat: countBy(tasks.map(d => d.Repeat)),
      missingPrerequisites: tasks.flatMap(d => values(d.Pre)).filter(id => !tasks.some(d => d.ID === id)).length
    };
  } finally { db.close(); }
}
console.log(JSON.stringify(report, null, 2));
if (options.includes('--write')) {
  const rows = [['物品 ID','总表中文名','类型','继承自','定义文件及行号','自身回调','含继承的回调','资源包内模型','资源包外模型']];
  for (const i of items) rows.push([i.id, names.get(i.id), i.type, i.base, i.source, i.events.join(' | '),
    i.callbacks.join(' | '), i.paths.filter(p => included.has(p)).join(' | '), i.missing.join(' | ')]);
  writeCsv('items.csv', rows);
}
