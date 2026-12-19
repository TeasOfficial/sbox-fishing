// Keep the official sbox-cli project session alive until a stop file is created.
import {spawn} from 'node:child_process';
import {existsSync} from 'node:fs';
import {fileURLToPath} from 'node:url';
import {createInterface} from 'node:readline';
const cwd=fileURLToPath(new URL('../',import.meta.url));
const cli=spawn(process.env.FACEPUNCH_ENGINE+'/bin/managed/sbox-cli.exe',['--project','fishing.sbproj','--idle-timeout','3600'],{cwd,stdio:['pipe','pipe','inherit']});
const send=(method,params={},id)=>cli.stdin.write(JSON.stringify({jsonrpc:'2.0',id,method,params})+'\n');
cli.on('exit',code=>process.exit(code??1));
createInterface({input:cli.stdout}).on('line',line=>{
  if(line.includes('"id":1')) { send('notifications/initialized');send('tools/list',{},2); }
  console.log(line.slice(0,220));
});
send('initialize',{protocolVersion:'2025-06-18',capabilities:{},clientInfo:{name:'fishing-tests',version:'1.0'}},1);
const stop=new URL('../../.sbox/fishing-dev/stop-'+process.pid,import.meta.url);
console.log("Stop file: "+fileURLToPath(stop));
const timer=setInterval(()=>{if(existsSync(stop)){clearInterval(timer);cli.stdin.end();}},1000);
