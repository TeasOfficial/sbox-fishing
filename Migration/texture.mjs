import {crc32,deflateSync} from 'node:zlib';
import assert from 'node:assert/strict';
export function png(w,h,rows){
  const header=Buffer.alloc(13);
  header.writeUInt32BE(w);header.writeUInt32BE(h,4);header[8]=8;header[9]=6;
  function chunk(type,data){
    const part=Buffer.concat([Buffer.alloc(4),Buffer.from(type),data,Buffer.alloc(4)]);
    part.writeUInt32BE(data.length);part.writeUInt32BE(crc32(part.subarray(4,-4)),part.length-4);return part;
  }
  return Buffer.concat([Buffer.from('89504e470d0a1a0a','hex'),chunk('IHDR',header),chunk('IDAT',deflateSync(rows,{level:4})),chunk('IEND',Buffer.alloc(0))]);
}
const rgb=c=>[((c>>11)&31)*255/31,((c>>5)&63)*255/63,(c&31)*255/31];
const bytes=(fmt,w,h)=>[13,14,15,20].includes(fmt)?Math.ceil(w/4)*Math.ceil(h/4)*([13,20].includes(fmt)?8:16):w*h*(fmt===5?1:fmt===6?2:[2,3].includes(fmt)?3:4);
export function vtf(b){
  const u=i=>b.readUInt16LE(i),int=i=>b.readUInt32LE(i);
  assert(b.toString('ascii',0,3)==='VTF'&&int(4)===7);
  let w=u(16),h=u(18),fmt=int(52),pos=int(12);
  assert(w>0&&h>0&&w*h<=16777216);
  if(b[61]*b[62])pos+=bytes(int(57),b[61],b[62]);
  if(int(8)>=3)for(let n=0;n<int(68);n++){
    const offset=80+n*8;
    if((int(offset)&0xffffff)===48)pos=int(offset+4);
  }
  const frames=u(24);
  for(let n=b[56]-1;n>=1;n--)pos+=bytes(fmt,Math.max(1,w>>n),Math.max(1,h>>n))*frames;
  assert(pos+bytes(fmt,w,h)<=b.length,'VTF mip size');
  const rows=Buffer.alloc((w*4+1)*h);
  function put(x,y,r,g,blue,a=255){
    if(x>=w||y>=h)return;
    const i=y*(w*4+1)+1+x*4;
    rows[i]=Math.round(r);rows[i+1]=Math.round(g);rows[i+2]=Math.round(blue);rows[i+3]=a;
  }
  if([13,14,15,20].includes(fmt)){
    const alpha=[14,15].includes(fmt);
    for(let y=0;y<h;y+=4)for(let x=0;x<w;x+=4){
      const j=pos+(alpha?8:0),c0=u(j),c1=u(j+2),a=rgb(c0),c=rgb(c1);
      const colors=[a,c,a.map((v,i)=>c0>c1||alpha?(2*v+c[i])/3:(v+c[i])/2),a.map((v,i)=>c0>c1||alpha?(v+2*c[i])/3:0)];
      const A=[b[pos],b[pos+1]];
      const top=A[0]>A[1]?7:5;
      for(let i=1;i<top;i++)A.push(Math.round(((top-i)*A[0]+i*A[1])/top));
      if(top===5)A.push(0,255);
      let bits=fmt===15?b.readUIntLE(pos+2,6):0;
      for(let i=0;i<16;i++){
        const idx=(int(j+4)>>>2*i)&3;
        const opacity=fmt===15?A[bits%8]:fmt===14?((b[pos+(i>>1)]>>((i&1)*4))&15)*17:idx===3&&c0<=c1?0:255;
        put(x+i%4,y+(i>>2),...colors[idx],opacity);
        bits=Math.floor(bits/8);
      }
      pos=j+8;
    }
  } else {
    const order={0:'0123',1:'3210',2:'012',3:'210',5:'000',6:'0001',11:'1230',12:'2103',16:'210'}[fmt];
    if(!order)throw Error('VTF format '+fmt);
    for(let y=0;y<h;y++)for(let x=0;x<w;x++){
      put(x,y,...Array.from(order,k=>b[pos+Number(k)]));
      pos+=bytes(fmt,1,1);
    }
  }
  return png(w,h,rows);
}
