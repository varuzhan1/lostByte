'use strict';
// The network duel: node scripts/net.cjs <command>. Nothing here creates a server, spends money or sends a build by itself.
const fs=require('node:fs'),path=require('node:path'),cp=require('node:child_process'),os=require('node:os'),http=require('node:http');
const root=path.resolve(__dirname,'..'),dir=path.join(root,'builds/server'),jar=path.join(root,'backend/target/arena-0.1.0.jar');
const state=path.join(dir,'local.json'),log=path.join(dir,'local.log'),win=process.platform==='win32',port=Number(process.env.ARENA_PORT||8787);
const fail=m=>{throw new Error(m);};
const jdk=path.join(os.homedir(),'.jdks/openjdk-22'),home=fs.existsSync(jdk)?jdk:process.env.JAVA_HOME||'';
const java=home?path.join(home,'bin',win?'java.exe':'java'):'java',bash=win?'C:/Program Files/Git/bin/bash.exe':'bash';
const runs=(f,a)=>cp.spawnSync(f,a,{stdio:'ignore'}).status===0;
function run(f,a,o={}){const r=cp.spawnSync(f,a,{cwd:root,stdio:'inherit',...o});if(r.status!==0)fail(path.basename(f)+' '+(a[0]||'')+' failed');}
const home4=()=>Object.entries(os.networkInterfaces()).flatMap(([n,l])=>l.filter(i=>i.family==='IPv4'&&!i.internal&&/^(10\.|192\.168\.|172\.(1[6-9]|2\d|3[01])\.)/.test(i.address)).map(i=>({n,ip:i.address})))
  .sort((a,b)=>/vEthernet|WSL|Virtual|Docker|VPN/i.test(a.n)-/vEthernet|WSL|Virtual|Docker|VPN/i.test(b.n));
const get=(host,p,at=port)=>new Promise(r=>http.get({host,port:at,path:p,timeout:2000},s=>{let t='';s.on('data',d=>t+=d);s.on('end',()=>{try{r({code:s.statusCode,...JSON.parse(t)});}catch{r({code:s.statusCode});}});}).on('error',()=>r(null)).on('timeout',function(){this.destroy();}));
const saved=()=>{try{return JSON.parse(fs.readFileSync(state,'utf8'));}catch{return null;}};
const ours=s=>{       // the number of a finished program may belong to another one by now
  if(!s)return false;
  const t=win?cp.spawnSync('powershell',['-NoProfile','-Command',`(Get-CimInstance Win32_Process -Filter "ProcessId=${Number(s.pid)}").CommandLine`],{encoding:'utf8'}).stdout:cp.spawnSync('ps',['-o','command=','-p',String(Number(s.pid))],{encoding:'utf8'}).stdout;
  return (t||'').includes(path.basename(s.jar));
};
const commands={
  doctor(){
    const c=JSON.parse(fs.readFileSync(path.join(root,'release/ios/config.json'),'utf8'));
    for(const [n,ok] of [['Java',runs(java,['-version'])],['the server is built',fs.existsSync(jar)],['Docker is running (only for a remote server)',runs('docker',['info'])],['Wi-Fi address '+(home4()[0]?.ip||''),!!home4()[0]]])console.log((ok?'ok       ':'missing  ')+n);
    console.log('iPhone build: hunt '+!!c.hunt+', '+(c.hunt?c.lan?'a test server in the same Wi-Fi':c.endpoint:'hidden'));require('./ios.cjs');
  },
  'build-backend'(){run(bash,['-c','sh ./mvnw -q '+(process.env.CI?'':'-o ')+'package'],{cwd:path.join(root,'backend'),env:{...process.env,...(home?{JAVA_HOME:home}:{})}});console.log('Built '+path.relative(root,jar));},
  async 'start-local'(flag){
    if(flag&&flag!=='--wifi')fail('Only --wifi: phones of this Wi-Fi may connect');
    const ip=flag?home4()[0]?.ip||fail('No Wi-Fi address found'):'127.0.0.1',s=saved();
    if(ours(s)&&await get(s.ip,'/health')){console.log('Already works: '+s.ip+':'+port);return;}
    if(await get(ip,'/health'))fail('Port '+port+' is taken by another program');
    if(!fs.existsSync(jar))commands['build-backend']();
    fs.mkdirSync(dir,{recursive:true});const copy=path.join(dir,'arena-local.jar');fs.copyFileSync(jar,copy);      // a running copy does not hinder the next build
    const p=cp.spawn(java,['-Xmx256m','-XX:+UseSerialGC','-jar',copy,'--server.address='+ip,'--server.port='+port,'--logging.file.name='+log,'--logging.threshold.console=OFF',
      '--logging.logback.rollingpolicy.max-file-size=5MB','--logging.logback.rollingpolicy.max-history=3','--logging.logback.rollingpolicy.total-size-cap=20MB'],{detached:true,stdio:'ignore',windowsHide:true});p.unref();
    fs.writeFileSync(state,JSON.stringify({pid:p.pid,jar:copy,ip}));
    for(let i=0;i<120;i++){if((await get(ip,'/health'))?.status==='up'){console.log('Works: '+ip+':'+port+(flag?'\nType this address in the game: '+ip+'\nWindows may ask to allow Java in private networks.':''));return;}await new Promise(r=>setTimeout(r,500));}
    commands['stop-local']();fail('The server has not started, see '+log);
  },
  'stop-local'(){const s=saved();if(ours(s)){process.kill(s.pid);console.log('Stopped');}else console.log('Not running');fs.rmSync(state,{force:true});},
  async 'check-health'(){const s=saved(),h=await get(s?.ip||'127.0.0.1','/health');console.log(h?JSON.stringify(h):'No answer');if(h?.status!=='up')process.exitCode=1;},
  async 'check-usage'(){
    const s=saved(),m=await get(s?.ip||'127.0.0.1','/metrics');console.log(m?.code===200?m:m?'The numbers are shown only on 127.0.0.1 or with a key':'No local server');
    const size=fs.existsSync(dir)?fs.readdirSync(dir).filter(f=>f.startsWith('local.log')).reduce((n,f)=>n+fs.statSync(path.join(dir,f)).size,0):0;console.log('Logs: '+Math.round(size/1024)+' KB. Cloud: no servers of this game, nothing is paid.');
  },
  'run-network-tests'(){commands['build-backend']();run(bash,['scripts/harness.sh','hunt']);return require('./release.cjs').link().then(r=>{console.log((r.ok?'PASS ':'FAIL ')+r.text.split('\n').slice(-3).join('\n'));if(!r.ok)process.exitCode=1;});},
  async 'run-load-tests'(sizes='2,10,20,50'){
    if(!/^\d{1,3}(,\d{1,3})*$/.test(sizes))fail('Players: 2,10,20');
    const at=port+5,p=cp.spawn(java,['-Xmx256m','-XX:+UseSerialGC','-jar',jar,'--server.address=127.0.0.1','--server.port='+at,'--arena.limits.address=2000','--arena.limits.requests=5000'],{stdio:'ignore'});
    try{for(let i=0;i<120&&!await get('127.0.0.1','/health',at);i++)await new Promise(r=>setTimeout(r,500));
      run(java,['-cp',['backend/target/test-classes','backend/target/classes'].join(path.delimiter),'arena.Load','127.0.0.1:'+at,sizes,'1.15','0',String(p.pid)]);
    }finally{p.kill();}
  },
  // A remote server is used only when the owner has approved and prepared it: its ssh name comes from outside, a new one is never made here.
  'deploy-test'(flag){
    const h=remote(flag);const v=new Date().toISOString().replace(/\D/g,'').slice(0,14);
    run('docker',['build','-t','arena:'+v,'backend']);
    run(bash,['-c',`docker save arena:${v} | gzip | ssh "${h}" 'gunzip | docker load' && scp backend/compose.yaml backend/Caddyfile "${h}:arena/" && ssh "${h}" 'cd arena && if [ -f current ]; then cp current previous; fi; echo ${v} > current && ARENA_VERSION=${v} ARENA_PROFILE=test docker compose --profile web up -d --no-build'`]);
  },
  'rollback-test'(flag){const h=remote(flag);run('ssh',[h,'cd arena && test -f previous && cp previous current && ARENA_VERSION=$(cat current) ARENA_PROFILE=test docker compose --profile web up -d --no-build']);},
  'build-ios'(){run(bash,['scripts/unity.sh','IOS']);},
  'upload-testflight'(flag){if(flag!=='--confirm-upload')fail('Explicit approval required: --confirm-upload');require('./ios.cjs').main(['upload-testflight','--confirm-upload']);}
};
function remote(flag){
  const h=process.env.ARENA_SSH||'';
  if(flag!=='--approved'||!/^[\w.-]+(@[\w.-]+)?$/.test(h))fail('No server has been approved. The owner sets ARENA_SSH and adds --approved. Nothing is created here.');
  if(/stommarket/i.test(h))fail('Not on the server of Stommarket24');
  return h;
}
async function main([name,flag,...rest]){if(!Object.hasOwn(commands,name||'')||rest.length)fail('Commands: '+Object.keys(commands).join(', '));return commands[name](flag);}
module.exports={main,commands};
if(require.main===module)main(process.argv.slice(2)).catch(e=>{console.error(e.message);process.exitCode=1;});
