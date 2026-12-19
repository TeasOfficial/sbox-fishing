// Index archive names only. An index hit does not establish mount order, fidelity or portability.
import { closeSync, existsSync, openSync, readSync, readdirSync } from 'node:fs';
import { basename, dirname, join } from 'node:path';
import assert from 'node:assert/strict';

function readPart(path, length, offset = 0) {
  const fd = openSync(path, 'r');
  try {
    const bytes = Buffer.alloc(length);
    return bytes.subarray(0, readSync(fd, bytes, 0, length, offset));
  } finally { closeSync(fd); }
}
function strings(bytes) {
  return pos => {
    const end = bytes.indexOf(0, pos);
    assert(end >= pos, 'Incomplete archive directory');
    return bytes.toString('utf8', pos, end);
  };
}
function indexVpk(path, add) {
  const header = readPart(path, 28);
  assert.equal(header.readUInt32LE(), 0x55aa1234);
  const version = header.readUInt32LE(4);
  assert([1, 2].includes(version));
  const data = readPart(path, header.readUInt32LE(8), version === 2 ? 28 : 12);
  const at = strings(data);
  let p = 0;
  const next = () => { const value = at(p); p += Buffer.byteLength(value) + 1; return value; };
  for (let ext; (ext = next()); ) {
    for (let dir; (dir = next()); ) {
      for (let file; (file = next()); ) {
        if (/^(mdl|mp3|wav)$/i.test(ext)) add(dir + '/' + file + '.' + ext, basename(path));
        assert.equal(data.readUInt16LE(p + 16), 0xffff);
        p += 18 + data.readUInt16LE(p + 4);
      }
    }
  }
  assert.equal(p, data.length);
}
function indexGma(path, add) {
  const data = readPart(path, 2 ** 20); // current cache has small GMAD v3 directory tables
  assert.equal(data.toString('ascii', 0, 4), 'GMAD');
  assert.equal(data[4], 3);
  let p = 21;
  const at = strings(data);
  const next = () => { const value = at(p); p += Buffer.byteLength(value) + 1; return value; };
  while (next()) { /* required content */ }
  next(); next(); next(); // title, description, author
  p += 4;
  const id = basename(path, '.gma').match(/^\d+$/)?.[0] ?? basename(dirname(path));
  let offset = 0;
  let map;
  while (data.readUInt32LE(p)) {
    p += 4;
    const file = next().toLowerCase();
    const size = Number(data.readBigUInt64LE(p));
    if (/\.(mdl|wav|mp3)$/.test(file)) add(file, 'GMA ' + id);
    if (file === 'maps/gm_water.bsp') map = { id, offset };
    offset += size;
    p += 12;
  }
  if (!map) return;
  const start = p + 4 + map.offset;
  const header = readPart(path, 24, start);
  assert.equal(header.toString('ascii', 0, 4), 'VBSP');
  const entities = readPart(path, header.readUInt32LE(12), start + header.readUInt32LE(8)).toString();
  const points = entities.split('}').filter(s => /"classname"\s+"info_player_start"/.test(s));
  return { id, version: header.readUInt32LE(4), starts: points.length,
    uniqueOrigins: new Set(points.map(s => s.match(/"origin"\s+"([^"]+)"/)?.[1])).size,
    xdefmEntities: (entities.match(/"classname"\s+"(?:sent_)?xdefm_/g) ?? []).length };
}
export function indexServer(root) {
  const sources = new Map();
  const summary = { vpk: 0, gma: 0, map: [] };
  const add = (file, source) => {
    const key = file.toLowerCase();
    if (!sources.has(key)) sources.set(key, new Set());
    sources.get(key).add(source);
  };
  for (const dir of [root, join(root, '..', 'sourceengine')]) {
    if (!existsSync(dir)) continue;
    for (const name of readdirSync(dir).filter(s => s.endsWith('_dir.vpk'))) {
      indexVpk(join(dir, name), add);
      summary.vpk++;
    }
  }
  for (const dir of [join(root, 'cache', 'srcds'), join(root, '..', 'steam_cache', 'content', '4000')]) {
    if (!existsSync(dir)) continue;
    for (const path of readdirSync(dir, { recursive: true }).filter(s => s.endsWith('.gma')).sort()) {
      const map = indexGma(join(dir, path), add);
      if (map) summary.map.push(map);
      summary.gma++;
    }
  }
  return { sources, summary };
}
