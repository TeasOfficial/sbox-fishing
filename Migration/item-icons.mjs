// Orthographic item thumbnails from the converted meshes. Pre-render once, no live 3D panels per slot.
import {readFileSync as read,writeFileSync as write,mkdirSync} from 'node:fs';
import {inflateSync} from 'node:zlib';
import {png} from './texture.mjs';
import assert from 'node:assert/strict';
const root=new URL('../Assets/',import.meta.url);
const load=key=>read(new URL(key,root),'utf8');
const items=Object.values(JSON.parse(load('../Code/CatalogData.cs').split('"""')[1]).Items);
const out=new URL('ui/fishing/',root);mkdirSync(out,{recursive:true});
const width=160,N=width*2;
function material(path){
  if(!path?.startsWith('models/'))return null;
  const b=read(new URL(path.replace(/vmat$/,'png'),root));
  const w=b.readUInt32BE(16),h=b.readUInt32BE(20);
  // All our textures use unfiltered 8-bit RGBA with one IDAT chunk (texture.mjs).
  const pixels=inflateSync(b.subarray(41,41+b.readUInt32BE(33)));
  assert.equal(pixels.length,(w*4+1)*h);
  return {w,h,pixels};
}
function render(path){
  const kv=load(path),obj=load(path.replace(/vmdl$/,'obj')).split('\n');
  const mats={};
  for(const [,name,target] of kv.matchAll(/from = "(part\d+)\.vmat"\s+to = "([^"]+)"/g))mats[name]=material(target);
  const v=[],uv=[],normals=[];
  let xMax=0,zMax=0;
  for(const l of obj){
    if(l[0]!=='v')continue;
    const [t,...f]=l.split(' '),vec=f.map(Number);
    if(t==='v'){v.push(vec);xMax=Math.max(xMax,Math.abs(vec[0]));zMax=Math.max(zMax,Math.abs(vec[2]));}
    else if(t==='vt')uv.push(vec);else normals.push(vec);
  }
  const a=zMax>xMax?-.99:.59,ca=Math.cos(a),sa=Math.sin(a);
  function turn([x,y,z]){
    const depth=x*sa+z*ca;
    return [x*ca-z*sa,depth*.408-y*.913,depth*.913+y*.408];
  }
  let minX=Infinity,minY=Infinity,maxX=-Infinity,maxY=-Infinity;
  const points=v.map(p=>{const q=turn(p);minX=Math.min(q[0],minX);maxX=Math.max(q[0],maxX);
    minY=Math.min(q[1],minY);maxY=Math.max(q[1],maxY);return q;});
  const scale=N*.89/Math.max(maxX-minX,maxY-minY);
  const verts=points.map(([x,y,z],i)=>{
    const [nx,ny,nz]=turn(normals[i]);
    const light=.73+.56*Math.max(0,-.48*nx-.69*ny+.54*nz)+.13*Math.abs(nz);
    return [(x-(minX+maxX)/2)*scale+N/2,(y-(minY+maxY)/2)*scale+N/2,z,uv[i][0],1-uv[i][1],light];
  });
  const color=Buffer.alloc(4*N*N),depth=new Float32Array(N*N).fill(-Infinity);
  let mat;
  for(const l of obj){
    if(l.startsWith('usemtl '))mat=mats[l.slice(7)];
    if(!l.startsWith('f '))continue;
    const [A,B,C]=l.split(' ').slice(1).map(s=>verts[parseInt(s)-1]);
    const dx=B[0]-A[0],dy=B[1]-A[1],ex=C[0]-A[0],ey=C[1]-A[1],area=dx*ey-ex*dy;
    if(Math.abs(area)<.0001)continue;
    const left=Math.floor(Math.min(A[0],B[0],C[0])),right=Math.ceil(Math.max(A[0],B[0],C[0]));
    const top=Math.floor(Math.min(A[1],B[1],C[1])),bottom=Math.ceil(Math.max(A[1],B[1],C[1]));
    for(let y=top;y<=bottom;y++)for(let x=left;x<=right;x++){
      const r=(x-A[0]+.5),s=(y-A[1]+.5);
      const b=(r*ey-ex*s)/area,c=(dx*s-r*dy)/area,a=1-b-c;
      if(a<0||b<0||c<0)continue;
      const idx=y*N+x,z=a*A[2]+b*B[2]+c*C[2];
      if(z<depth[idx])continue;
      const light=a*A[5]+b*B[5]+c*C[5];
      let j=0;
      if(mat){
        const u=a*A[3]+b*B[3]+c*C[3],t=a*A[4]+b*B[4]+c*C[4];
        j=(4*mat.w+1)*Math.floor((t-Math.floor(t))*mat.h)+1+4*Math.floor((u-Math.floor(u))*mat.w);
      }
      for(let k=0;k<3;k++)color[idx*4+k]=Math.min(255,14+(mat?mat.pixels[j+k]:182)*light);
      color[idx*4+3]=255;depth[idx]=z;
    }
  }
  const out=Buffer.alloc((4*width+1)*width);
  let coverage=0;
  for(let y=0;y<width;y++)for(let x=0;x<width;x++){
    const j=(4*width+1)*y+1+x*4,i=(y*N+x)*8;
    const sum=k=>color[i+k]+color[i+4+k]+color[i+4*N+k]+color[i+4*N+4+k];
    const n=sum(3)/255;if(!n)continue;coverage++;
    for(let k=0;k<3;k++)out[j+k]=sum(k)/n;
    out[j+3]=255*n/4;
  }
  assert(coverage>20,path);return png(width,width,out);
}
const rendered=new Map();
for(const def of items){
  const key=def.Sources[0];assert(key,def.Id);
  if(!rendered.has(key))rendered.set(key,render(key));
  write(new URL(def.Id+'.png',out),rendered.get(key));
}
console.log('PASS',items.length,'icons from',rendered.size,'distinct meshes');
