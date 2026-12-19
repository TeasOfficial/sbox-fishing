// Read only files needed for the supplied fishing definitions. No external mounts at runtime.
import {openSync,closeSync,readSync,existsSync,readdirSync} from 'node:fs';
import {join,dirname,basename} from 'node:path';
import {crc32} from 'node:zlib';
import assert from 'node:assert/strict';
export const normalize=s=>s.replaceAll('\\','/').replace(/\/+/g,'/').replace(/^\/+/, '').toLowerCase();
function part(file,pos,len){
  assert(Number.isSafeInteger(pos)&&pos>=0&&len>=0&&len<=128*1024*1024);
  const fd=openSync(file,'r');
  try {
    const b=Buffer.alloc(len);
    return b.subarray(0,readSync(fd,b,0,len,pos));
  } finally {closeSync(fd);}
}
function cursor(buf,n=0){
  return {p:n,str(){const k=buf.indexOf(0,this.p);assert(k>=0,'unexpected archive end');const s=buf.toString('utf8',this.p,k);this.p=k+1;return s;}};
}
export function archives(root){
  const files=new Map();
  function add(path,pack,load){
    const key=normalize(path);
    if(!/^(models|materials)\/.+\.(mdl|vvd|vtx|vmt|vtf)$/.test(key)||files.has(key))return;
    files.set(key,{pack,load});
  }
  function vpk(file){
    const h=part(file,0,28);assert.equal(h.readUInt32LE(),0x55aa1234);
    const start=h.readUInt32LE(4)===2?28:12;
    const b=part(file,start,h.readUInt32LE(8)),c=cursor(b);
    for(let ext;(ext=c.str());)for(let dir;(dir=c.str());)for(let name;(name=c.str());){
      const p=c.p,crc=b.readUInt32LE(p),extra=b.readUInt16LE(p+4),idx=b.readUInt16LE(p+6),offset=b.readUInt32LE(p+8),length=b.readUInt32LE(p+12);
      assert.equal(b.readUInt16LE(p+16),65535);
      c.p+=18+extra;
      const data=idx===32767?file:file.replace(/dir\.vpk$/,String(idx).padStart(3,'0')+'.vpk');
      const key=dir+'/'+name+'.'+ext;
      add(key,basename(file),()=>{
        const chunk=length?part(data,idx===32767?start+b.length+offset:offset,length):Buffer.alloc(0);
        const bytes=extra?Buffer.concat([b.subarray(p+18,p+18+extra),chunk]):chunk;
        assert.equal(bytes.length,length+extra,key);
        assert.equal(crc32(bytes),crc,'VPK CRC '+key);return bytes;
      });
    }
    assert.equal(c.p,b.length);
  }
  function gma(file){
    const b=part(file,0,2**20);assert.equal(b.toString('ascii',0,4),'GMAD');
    const c=cursor(b,21);while(c.str()){}
    c.str();c.str();c.str();c.p+=4;
    const label='GMA '+(basename(file,'.gma').match(/^\d+$/)?.[0]??basename(dirname(file)));
    let pos=0;
    while(b.readUInt32LE(c.p)){
      c.p+=4;const name=c.str(),len=Number(b.readBigUInt64LE(c.p)),at=pos,crc=b.readUInt32LE(c.p+8);
      c.p+=12;pos+=len;
      add(name,label,()=>{
        const bytes=part(file,c.p+4+at,len);assert.equal(bytes.length,len);
        if(crc)assert.equal(crc32(bytes),crc,'GMA CRC '+name);
        return bytes;
      });
    }
  }
  for(const dir of [root,join(root,'..','sourceengine')]){
    if(!existsSync(dir))continue;
    for(const f of readdirSync(dir).filter(x=>x.endsWith('_dir.vpk')&&!x.startsWith('hl2_sound')).sort((a,b)=>Number(a.startsWith('fallbacks'))-Number(b.startsWith('fallbacks'))))vpk(join(dir,f));
  }
  for(const dir of [join(root,'cache','srcds'),join(root,'..','steam_cache','content','4000')]){
    if(!existsSync(dir))continue;
    for(const f of readdirSync(dir,{recursive:true}).filter(x=>x.endsWith('.gma')).sort())gma(join(dir,f));
  }
  return files;
}
