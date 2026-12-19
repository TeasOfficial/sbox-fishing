// Original short mono foley for sounds referenced from outside the supplied addon.
import {writeFileSync} from 'node:fs';
const rate=44100,tau=Math.PI*2;
let seed=71834;
const noise=()=>((seed=(Math.imul(1664525,seed)+1013904223)>>>0)/2147483648)-1;
function noiseBand(lo,hi){
  let a=0,b=0;
  return ()=>{const n=noise();a+=lo*(n-a);b+=hi*(n-b);return b-a;};
}
function save(name,duration,sample){
  const frames=Math.round(rate*duration),wav=Buffer.alloc(44+2*frames);
  wav.write('RIFF');wav.writeUInt32LE(wav.length-8,4);wav.write('WAVEfmt ',8);
  wav.writeUInt32LE(16,16);wav.writeUInt16LE(1,20);wav.writeUInt16LE(1,22);
  wav.writeUInt32LE(rate,24);wav.writeUInt32LE(rate*2,28);
  wav.writeUInt16LE(2,32);wav.writeUInt16LE(16,34);wav.write('data',36);wav.writeUInt32LE(frames*2,40);
  for(let i=0;i<frames;i++){
    const edge=Math.min(1,i/48,(frames-1-i)/380);
    wav.writeInt16LE(Math.round(Math.tanh(sample(i/rate))*edge*26700),44+2*i);
  }
  writeFileSync(new URL('../Assets/sounds/fishing/'+name+'.wav',import.meta.url),wav);
}
const air=noiseBand(.012,.21),high=noiseBand(.12,.55),water=noiseBand(.036,.42);
save('cast_air',.37,t=>1.5*air()*Math.exp(-125*(t-.15)**2)+.42*high()*Math.exp(-490*(t-.115)**2));
save('drag_stop',.15,t=>{
  const click=u=>u<0?0:Math.exp(-80*u)*(noise()*.9+.52*Math.sin(tau*923*u)+.3*Math.sin(tau*2210*u));
  return .7*click(t)+click(t-.033);
});
const drops=Array.from({length:24},(_,i)=>[i*.012+noise()*.005,520+noise()*340]);
save('bob_water',.49,t=>{
  let value=.8*Math.sin(tau*t*(182-450*t))*Math.exp(-29*t);
  value+=water()*Math.min(1,t*28)*Math.exp(-9*t)*2.5;
  for(const [delay,hz] of drops){
    const u=t-delay;
    if(u>0)value+=.24*Math.exp(-u*68-delay*6)*Math.sin(tau*u*hz*(1+4*u));
  }
  return value;
});
