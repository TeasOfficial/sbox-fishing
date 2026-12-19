// Split the imported rod without changing UVs or the source asset. Run from fishing/.
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
const dir='Assets/models/tackle', rod='Assets/models/fishing/rod_4b4677';
const model=readFileSync(rod+'.vmdl','utf8');
const verts={v:[null],vt:[null],vn:[null]}, triangles=[];
for(const line of readFileSync(rod+'.obj','utf8').split(/\r?\n/)){
    const [tag,...args]=line.trim().split(/\s+/);
    if(verts[tag])verts[tag].push(args.map(Number));
    if(tag==='f'){
        if(args.length!==3)throw Error('Expected triangulated input');
        triangles.push(args.map(s=>{
            const [v,t,n]=s.split('/');
            return [...verts.v[v],...verts.vt[t],...verts.vn[n]];
        }));
    }
}
// The crank and its grip are the two disconnected islands on the outside of the reel.
const islands=new Map();
const key=v=>v.slice(0,3).join(',');
for(const tri of triangles){
    const points=tri.map(key);
    const group=new Set(points);
    for(const p of points)for(const q of islands.get(p)??[])group.add(q);
    for(const p of group)islands.set(p,group);
}
const lever=new Set([...new Set(islands.values())].filter(group=>[...group].every(k=>+k.split(',')[2]>1.5)));
if(lever.size!==2)throw Error('Unexpected reel layout');
function cut(poly,y,above){
    const next=[];
    for(let i=0;i<poly.length;i++){
        const a=poly[i], b=poly[(i+1)%poly.length];
        if(above?a[1]>=y:a[1]<=y)next.push(a);
        if((a[1]-y)*(b[1]-y)<0){
            const t=(y-a[1])/(b[1]-a[1]);
            const q=a.map((value,j)=>value+t*(b[j]-value));
            const magnitude=Math.hypot(...q.slice(5));
            for(let j=5;j<=7;j++)q[j]/=magnitude;
            next.push(q);
        }
    }
    return next;
}
mkdirSync(dir,{recursive:true});
const planes=[-48,-26,-15,-4,7,18,29,40,48];
for(let k=0;k<planes.length;k++){
    const crank=k===planes.length-1;
    const name=crank?'crank':'pole'+k;
    const indices=new Map(), data=['mtllib tackle.mtl','o '+name], faces=['usemtl part0'];
    function vertex(v){
        const a=v.map(x=>Number(x.toFixed(6)));
        if(!indices.has(a.join())){
            indices.set(a.join(),indices.size+1);
            data.push('v '+a.slice(0,3).join(' '),'vt '+a.slice(3,5).join(' '),'vn '+a.slice(5).join(' '));
        }
        const n=indices.get(a.join());
        return [n,n,n].join('/');
    }
    for(const tri of triangles){
        if(crank!==lever.has(islands.get(key(tri[0]))))continue;
        const poly=crank?tri:cut(cut(tri,planes[k],true),planes[k+1],false);
        for(let j=2;j<poly.length;j++)faces.push('f '+[poly[0],poly[j-1],poly[j]].map(vertex).join(' '));
    }
    if(faces.length<2)throw Error(name);
    writeFileSync(dir+'/'+name+'.obj',[...data,...faces,''].join('\n'));
    writeFileSync(dir+'/'+name+'.vmdl',model.replace('models/fishing/rod_4b4677.obj','models/tackle/'+name+'.obj').replaceAll('rod_4b4677',name));
    console.log(name,indices.size,faces.length-1);
}
writeFileSync(dir+'/tackle.mtl',readFileSync(rod+'.mtl'));
