'use strict';
// LiveKiller release commands: node scripts/release.cjs <command>. Nothing is uploaded or submitted without its explicit flag.
const fs=require('node:fs'),path=require('node:path'),cp=require('node:child_process'),crypto=require('node:crypto'),net=require('node:net');
const ios=require('./ios.cjs');
const root=path.resolve(__dirname,'..'),rel=path.join(root,'release/ios'),out=path.join(root,'builds/appstore');
const win=process.platform==='win32',langs=['en-US','ru'];
const json=p=>JSON.parse(fs.readFileSync(p,'utf8'));
const exists=fs.existsSync;
class Stop extends Error{}
const stop=(ok,message)=>{if(!ok)throw new Stop(message);};
const found=(name,args=['--version'])=>cp.spawnSync(name,args,{stdio:'ignore'}).status===0;

// ---- Readiness: every item must be real before Apple sees the app ----
const sizes=['2868x1320','2796x1290','2736x1260','2778x1284','2688x1242'];
function pngSize(file){const b=fs.readFileSync(file);return b.toString('hex',0,4)==='89504e47'?b.readUInt32BE(16)+'x'+b.readUInt32BE(20):'not PNG';}
function blockers(base=rel){
  const no=[],need=(ok,text)=>{if(!ok)no.push(text);};
  const c=json(path.join(base,'config.json')),a=json(path.join(base,'approvals.json'));
  need(c.environment==='production'&&!c.diagnostics,'config.json: production without diagnostics');
  need(!c.lan,'config.json: lan is only for checks in one Wi-Fi');
  need((c.duel||c.hunt)&&/^https:/.test(c.endpoint||''),'config.json: the duel and its HTTPS server are required in the first release');
  for(const l of langs){
    const m=json(path.join(base,'metadata',l,'app.json')),q=json(path.join(base,'compliance',l+'.json'));
    for(const k of ['supportURL','privacyPolicyURL'])need(/^https:\/\/[^/]+\.[a-z]{2,}(\/|$)/i.test(m[k]||''),l+': '+k);
    need(m.supportContact,l+': supportContact');need(m.copyright,l+': copyright');
    need(!q.draft&&q.ageRating.finalRating,l+': age rating answers approved');
    need(typeof q.usesNonExemptEncryption==='boolean',l+': export compliance answer');
    const dir=path.join(base,'screenshots',l),shots=exists(dir)?fs.readdirSync(dir).filter(f=>f.endsWith('.png')):[];
    need(shots.length>=3&&shots.length<=10,l+': 3-10 iPhone screenshots');
    for(const s of shots)need(sizes.includes(pngSize(path.join(dir,s))),l+': screenshot size '+s);
  }
  need(a.deviceTest&&a.deviceTest.passed===true&&a.deviceTest.model&&a.deviceTest.build,'approvals.json: deviceTest on a real iPhone');
  for(const k of ['rightsConfirmed','appStoreRecordCreated','agreementsActive'])need(a[k]===true,'approvals.json: '+k);
  return no;
}
// TestFlight comes before the check on an iPhone and before the store page, so it needs only what cannot be changed later.
function testflightBlockers(base=rel){
  const no=[],need=(ok,text)=>{if(!ok)no.push(text);};
  const c=json(path.join(base,'config.json')),a=json(path.join(base,'approvals.json'));
  need(c.environment==='production'&&!c.diagnostics,'config.json: production without diagnostics');
  need(a.nameApproved&&a.nameApproved===c.title,'approvals.json: nameApproved must be the title approved by the owner');
  for(const k of ['appStoreRecordCreated','agreementsActive'])need(a[k]===true,'approvals.json: '+k);
  return no;
}
function gate(){const no=blockers();stop(!no.length,'Release is blocked:\n - '+no.join('\n - '));}

function doctor(){
  const rows=[['macOS',process.platform==='darwin'],['Xcode',found('xcodebuild',['-version'])],
    ['Unity (UNITY_EDITOR)',!!process.env.UNITY_EDITOR&&exists(process.env.UNITY_EDITOR)],['Apple team (LK_TEAM_ID)',!!process.env.LK_TEAM_ID],
    ['App Store Connect key (ASC_KEY_ID, ASC_ISSUER_ID, ASC_KEY_PATH)',!!(process.env.ASC_KEY_ID&&process.env.ASC_ISSUER_ID&&process.env.ASC_KEY_PATH)],
    ['Java',found(java('java'),['-version'])],['Node.js',true]];
  for(const [n,ok] of rows)console.log((ok?'ok       ':'missing  ')+n);
  const no=blockers();const beta=testflightBlockers();console.log(beta.length?'TestFlight blockers:\n - '+beta.join('\n - '):'No TestFlight blockers');
  console.log(no.length?'Release blockers:\n - '+no.join('\n - '):'No release blockers');
  stop(rows.every(r=>r[1])&&!no.length,'Not ready for the App Store');
}
function java(tool){
  // The local JDK 22 comes first: JAVA_HOME may point to an older Java.
  const jdk=path.join(require('node:os').homedir(),'.jdks/openjdk-22'),home=exists(jdk)?jdk:process.env.JAVA_HOME||'',p=path.join(home,'bin',tool+(win?'.exe':''));
  return exists(p)?p:tool;
}
// bash in a full path avoids the WSL launcher in System32.
const bash=()=>win?['C:/Program Files/Git/bin/bash.exe'].find(exists)||'bash':'bash';
function run(name,file,args,opts={}){
  return new Promise(done=>{
    const p=cp.spawn(file,args,{cwd:root,...opts});let text='';
    const timer=setTimeout(()=>p.kill(),opts.limit||240000);
    p.stdout.on('data',d=>text+=d);p.stderr.on('data',d=>text+=d);
    p.on('error',e=>{clearTimeout(timer);done({name,ok:false,text:e.message});});
    p.on('close',code=>{clearTimeout(timer);done({name,ok:code===(opts.code||0),text:text.trim()});});
  });
}
function backend(){
  const home=path.dirname(path.dirname(java('java')));
  return run('backend',bash(),['-c','sh ./mvnw -q package'],{cwd:path.join(root,'backend'),env:{...process.env,...(home.length>2?{JAVA_HOME:home}:{})}});
}
async function link(){
  const dotnet=win?'C:/Program Files/dotnet/dotnet.exe':'dotnet',dir=path.join(root,'builds/harness');
  const port=await new Promise(r=>{const s=net.createServer().listen(0,'127.0.0.1',()=>{const p=s.address().port;s.close(()=>r(p));});});
  fs.writeFileSync(path.join(dir,'Link.cs'),fs.readFileSync(path.join(root,'client/Assets/Net/Link.cs'),'utf8').replace(':8787',':'+port));
  const built=await run('link',dotnet,['builds/tools/roslyn/tasks/netcore/bincore/csc.dll','-nologo','-langversion:9','-nowarn:0649,0169,0414,1701,1702','-t:exe',
    '-out:builds/harness/LinkTest.dll','@builds/harness/refs.rsp','builds/harness/Link.cs','client/Assets/Net/Cloud.cs',...fs.readdirSync(path.join(root,'client/Assets/Core')).filter(f=>f.endsWith('.cs')).map(f=>'client/Assets/Core/'+f),'tests/NetHarness.cs','tests/harness/LinkMain.cs']);
  if(!built.ok)return built;
  fs.copyFileSync(path.join(dir,'Harness.runtimeconfig.json'),path.join(dir,'LinkTest.runtimeconfig.json'));
  const server=cp.spawn(java('java'),['-jar','backend/target/arena-0.1.0.jar','--server.address=127.0.0.1','--server.port='+port],{cwd:root,stdio:'ignore'});
  try{
    let up=false;
    for(let i=0;i<180&&!up;i++){      // a busy computer starts Java slowly
      if(server.exitCode!==null)return {name:'link',ok:false,text:'Server stopped'};
      try{up=(await (await fetch('http://127.0.0.1:'+port+'/health')).json()).status==='up';}catch{}
      await new Promise(r=>setTimeout(r,500));
    }
    if(!up)return {name:'link',ok:false,text:'The server has not started in 90 s'};
    return await run('link',dotnet,['builds/harness/LinkTest.dll',String(port)],{limit:150000});
  }finally{server.kill();}
}
async function runTests(){
  const roslyn=exists(path.join(root,'builds/tools/roslyn/tasks/netcore/bincore/csc.dll')),results=[],skipped=[];
  const csc=path.join(process.env.WINDIR||'C:/Windows','Microsoft.NET/Framework64/v4.0.30319/csc.exe');
  const legacy=async(name,exe,files,code)=>{
    const c=await run(name,csc,['/nologo','/out:'+path.join('builds',exe),...files.map(f=>path.normalize(f))]);
    return c.ok?run(name,path.join(root,'builds',exe),[],{code}):c;
  };
  // The twelve infected creatures: compiled once, its parts run side by side.
  const beasts=async()=>{
    const c=await run('beasts',csc,['/nologo','/main:BeastTest','/r:System.Web.Extensions.dll','/out:'+path.join('builds','beast.exe'),...fs.readdirSync(path.join(root,'client/Assets/Core')).filter(f=>f.endsWith('.cs')).map(f=>path.normalize('client/Assets/Core/'+f)),path.normalize('tests/BeastTest.cs')]);
    if(!c.ok)return c;
    const parts=await Promise.all(['data','live','hits','world','whole'].map(p=>run('beasts',path.join(root,'builds','beast.exe'),[p])));return parts.find(r=>!r.ok)||parts[0];
  };
  // The infection of a room: its rules one by one, then whole games of that mode with the same players as below.
  const infection=async()=>{
    const core=fs.readdirSync(path.join(root,'client/Assets/Core')).filter(f=>f.endsWith('.cs')).map(f=>path.normalize('client/Assets/Core/'+f));
    const c=await run('infection',csc,['/nologo','/o+','/main:InfectionTest','/r:System.Web.Extensions.dll','/out:'+path.join('builds','infection.exe'),...core,path.normalize('tests/InfectionTest.cs')]);
    if(!c.ok)return c;
    const parts=await Promise.all([['numbers','events','talk','help'],['idle'],['drawing','stories'],['twists','broken']].map(a=>run('infection',path.join(root,'builds','infection.exe'),a)));return parts.find(r=>!r.ok)||parts[0];
  };
  // A thousand games in five rooms: what the player sees and what the phone knows are kept apart. Compiled once, eight parts side by side.
  const space=async()=>{
    const c=await run('living',csc,['/nologo','/main:RoomTest','/r:System.Web.Extensions.dll','/out:'+path.join('builds','roomtest.exe'),...fs.readdirSync(path.join(root,'client/Assets/Core')).filter(f=>f.endsWith('.cs')).map(f=>path.normalize('client/Assets/Core/'+f)),path.normalize('tests/RoomTest.cs')]);
    if(!c.ok)return c;
    const parts=await Promise.all([['rule'],['0','60','infection'],['60','120','infection'],...Array.from({length:8},(_,i)=>[String(i*125),String(i*125+125)])].map(a=>run('living',path.join(root,'builds','roomtest.exe'),a)));return parts.find(r=>!r.ok)||parts[1];
  };
  fs.mkdirSync(path.join(root,'builds'),{recursive:true});
  const first=[run('pipeline',process.execPath,['--test','scripts/ios.test.cjs','scripts/release.test.cjs','scripts/net.test.cjs']),backend()];
  if(win&&exists(csc))first.push(legacy('core','core.exe',['client/Assets/Core/Balance.cs','client/Assets/Core/Match.cs','client/Assets/Core/Sense.cs','client/Assets/Core/Fair.cs','client/Assets/Core/Hand.cs','client/Assets/Core/Mission.cs','client/Assets/Core/Infection.cs','client/Assets/Core/Outbreak.cs','client/Assets/Core/Zones.cs','client/Assets/Core/Body.cs','client/Assets/Core/Economy.cs','client/Assets/Core/Wallet.cs','client/Assets/Core/Shop.cs','client/Assets/Core/Progress.cs','client/Assets/Core/Life.cs','client/Assets/Core/Deals.cs','client/Assets/Core/Journal.cs','client/Assets/Core/Beasts.cs','client/Assets/Core/Kick.cs','tests/CoreTest.cs','tests/StoryTest.cs','tests/SurvivalTest.cs','tests/LifeTest.cs','tests/PolishTest.cs','tests/SenseTest.cs','tests/EconomyTest.cs','tests/KickTest.cs']),beasts(),infection(),space(),legacy('layouts','touch.exe',['client/Assets/TouchLayout.cs','tests/TouchChecks.cs'],1080));
  else skipped.push('core, layouts: Windows csc');
  // The first part compiles the client, the others use the same file side by side.
  if(roslyn)first.push(run('rig',bash(),['scripts/harness.sh','rigs']));else skipped.push('client, sound, duel, link: Roslyn package, see scripts/harness.sh');
  results.push(...await Promise.all(first));
  if(roslyn)results.push(...await Promise.all([...Object.entries({client:'play',rules:'rules',story:'missions',campaign:'levels',space:'space',arsenal:'arms',camera:'gate',rooms:'rooms',workshop:'shop',days:'days',screens:'hud',user:'user',sound:'audio',duel:'duel',hunt:'hunt',foot:'foot'}).map(([name,part])=>run(name,bash(),['scripts/harness.sh',part])),link()]));
  skipped.push('Unity player and iPhone: only on a Mac and a device');
  for(const r of results)console.log((r.ok?'PASS ':'FAIL ')+r.name+(r.ok?'':'\n'+r.text.slice(-1500)));
  for(const s of skipped)console.log('SKIP '+s);
  fs.mkdirSync(out,{recursive:true});
  fs.writeFileSync(path.join(out,'tests.json'),JSON.stringify({utc:new Date().toISOString(),results:results.map(({name,ok})=>({name,ok})),skipped},null,2)+'\n');
  stop(results.every(r=>r.ok),'Tests failed');
}
function prepareMetadata(){
  const c=json(path.join(rel,'config.json'));
  for(const l of langs){
    const m=json(path.join(rel,'metadata',l,'app.json')),dir=path.join(out,'metadata',l);fs.mkdirSync(dir,{recursive:true});
    for(const [k,v] of Object.entries(m))if(typeof v==='string'&&k!=='copyrightDraft')fs.writeFileSync(path.join(dir,k+'.txt'),v+'\n');
    for(const p of ['privacy','support','terms']){
      const page=fs.readFileSync(path.join(rel,'privacy',l,p+'.html'),'utf8'),target=path.join(dir,p+'.html');
      if(page.includes('{{SUPPORT_CONTACT}}')&&!m.supportContact){fs.rmSync(target,{force:true});console.log(l+': '+p+'.html is not ready, supportContact is empty');continue;}
      fs.writeFileSync(target,page.replace('{{SUPPORT_CONTACT}}',String(m.supportContact).replace(/[&<>]/g,x=>({'&':'&amp;','<':'&lt;','>':'&gt;'})[x])));
    }
  }
  console.log('Metadata '+c.version+' prepared in builds/appstore/metadata');
  const no=blockers();if(no.length)console.log('Still missing:\n - '+no.join('\n - '));
}

// ---- App Store Connect API ----
function token(){
  const {ASC_KEY_ID:kid,ASC_ISSUER_ID:iss,ASC_KEY_PATH:file}=process.env;
  stop(kid&&iss&&file&&exists(file),'App Store Connect access is not configured: ASC_KEY_ID, ASC_ISSUER_ID, ASC_KEY_PATH (a .p8 file outside Git)');
  const now=Math.floor(Date.now()/1000),b=o=>Buffer.from(JSON.stringify(o)).toString('base64url');
  const text=b({alg:'ES256',kid,typ:'JWT'})+'.'+b({iss,iat:now,exp:now+600,aud:'appstoreconnect-v1'});
  return text+'.'+crypto.sign('sha256',Buffer.from(text),{key:fs.readFileSync(file),dsaEncoding:'ieee-p1363'}).toString('base64url');
}
function client(jwt=token(),send=fetch){
  return async(method,url,data)=>{
    const r=await send('https://api.appstoreconnect.apple.com/v1/'+url,{method,headers:{Authorization:'Bearer '+jwt,'Content-Type':'application/json'},body:data&&JSON.stringify({data})});
    const body=r.status===204?{}:await r.json();
    stop(r.ok,'Apple '+r.status+': '+(body.errors||[]).map(e=>e.title+' '+(e.detail||'')).join('; '));
    return body.data;
  };
}
// Says which secret is wrong without printing any of them.
function keyProblems({ASC_KEY_ID:kid='',ASC_ISSUER_ID:iss='',APPLE_TEAM_ID:team=''},p8=''){
  const no=[],need=(ok,text)=>{if(!ok)no.push(text);};
  need(/^[A-Z0-9]{10}$/.test(kid),'ASC_KEY_ID: expected 10 letters and digits, got '+kid.length+' characters');
  need(/^[A-Z0-9]{10}$/.test(team),'APPLE_TEAM_ID: expected 10 letters and digits, got '+team.length+' characters');
  need(/^[0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12}$/i.test(iss),'ASC_ISSUER_ID: expected 36 characters like xxxxxxxx-xxxx-xxxx-xxxx-xxxxxxxxxxxx, got '+iss.length);
  try{need(crypto.createPrivateKey(p8).asymmetricKeyType==='ec','ASC_KEY_P8: not an App Store Connect key');}catch{no.push('ASC_KEY_P8: the text of the .p8 file is damaged or incomplete');}
  return no;
}
async function checkKey(c){
  const file=process.env.ASC_KEY_PATH,no=keyProblems(process.env,file&&exists(file)?fs.readFileSync(file,'utf8'):'');
  stop(!no.length,'Wrong secrets:\n - '+no.join('\n - '));
  const s=await status(client(),c);
  stop(s.app,'The key works, but there is no app record for '+c.bundleId);
  console.log('Apple accepts the key, the app record is found: '+s.app.attributes.name);
}
async function status(api,c){
  const app=(await api('GET','apps?filter[bundleId]='+encodeURIComponent(c.bundleId))).find(a=>a.attributes.bundleId===c.bundleId);
  if(!app)return {app:null};
  const version=(await api('GET','apps/'+app.id+'/appStoreVersions?filter[platform]=IOS&filter[versionString]='+c.version))[0]||null;
  const reviews=await api('GET','reviewSubmissions?filter[app]='+app.id+'&filter[platform]=IOS');
  return {app,version,reviews,state:version&&(version.attributes.appVersionState||version.attributes.appStoreState)};
}
async function submit(api,c,buildNumber){
  const s=await status(api,c);
  stop(s.app,'No App Store Connect record for '+c.bundleId+'. The owner creates it once; this script never does.');
  stop(s.version,'Version '+c.version+' is missing in App Store Connect');
  const active=s.reviews.filter(r=>['WAITING_FOR_REVIEW','IN_REVIEW','UNRESOLVED_ISSUES','COMPLETING','CANCELING'].includes(r.attributes.state));
  if(active.length){console.log('Already in review: '+active[0].attributes.state);return active[0].attributes.state;}
  stop(['PREPARE_FOR_SUBMISSION','DEVELOPER_REJECTED','REJECTED','METADATA_REJECTED'].includes(s.state),'Version state does not allow submission: '+s.state);
  stop(s.version.attributes.releaseType==='AFTER_APPROVAL','Set automatic release after approval in App Store Connect');
  const build=await api('GET','appStoreVersions/'+s.version.id+'/build');
  stop(build&&build.attributes.version===String(buildNumber)&&build.attributes.processingState==='VALID','Processed build '+buildNumber+' is not attached to the version');
  const link=(type,id)=>({data:{type,id}});
  // A draft left by an interrupted run is continued, not duplicated.
  const draft=s.reviews.find(r=>r.attributes.state==='READY_FOR_REVIEW')||
    await api('POST','reviewSubmissions',{type:'reviewSubmissions',attributes:{platform:'IOS'},relationships:{app:link('apps',s.app.id)}});
  const items=await api('GET','reviewSubmissions/'+draft.id+'/items');
  if(!items.length)await api('POST','reviewSubmissionItems',{type:'reviewSubmissionItems',relationships:{reviewSubmission:link('reviewSubmissions',draft.id),appStoreVersion:link('appStoreVersions',s.version.id)}});
  const sent=await api('PATCH','reviewSubmissions/'+draft.id,{type:'reviewSubmissions',id:draft.id,attributes:{submitted:true}});
  console.log('Apple state: '+sent.attributes.state);
  return sent.attributes.state;
}
function current(c){
  const p=path.join(root,'builds/testflight/current.json');
  stop(exists(p),'No iOS build has been made on this computer');
  const n=json(p),report=json(path.join(root,'builds/testflight',c.version+'-'+n.build,'report.json'));
  stop(n.version===c.version,'The last build has another version: '+n.version);
  return {build:n.build,report};
}
async function locked(fn){
  fs.mkdirSync(out,{recursive:true});const lock=path.join(out,'lock');
  try{fs.mkdirSync(lock);}catch{throw new Stop('Another release command is running (builds/appstore/lock)');}
  try{return await fn();}finally{fs.rmdirSync(lock);}
}
const commands={
  doctor,
  'build-client'(){
    stop(process.env.UNITY_EDITOR&&exists(process.env.UNITY_EDITOR),'Unity is not installed: set UNITY_EDITOR. The code itself is checked by run-tests.');
    stop(cp.spawnSync(bash(),['scripts/unity.sh','Smoke'],{cwd:root,stdio:'inherit'}).status===0,'Unity build failed');
  },
  async 'build-backend'(){const r=await backend();stop(r.ok,r.text);console.log('backend/target/arena-0.1.0.jar');},
  'run-tests':runTests,
  'check-key':()=>checkKey(json(path.join(rel,'config.json'))),
  'export-ios':()=>ios.main(['export-unity-ios']),
  'archive-ios':()=>ios.main(['archive-ios']),
  'export-ipa':()=>ios.main(['export-ipa']),
  'validate-app':()=>ios.main(process.env.ASC_KEY_ID?['validate-ipa','--apple']:['validate-ipa']),
  'prepare-metadata':prepareMetadata,
  'upload-appstore':flag=>{
    stop(flag==='--confirm-upload','Explicit approval required: --confirm-upload');gate();
    return locked(()=>{
      const {build,report}=current(json(path.join(rel,'config.json')));
      if(report.delivered){console.log('Build '+build+' was already uploaded');return;}
      ios.main(['upload-testflight','--confirm-upload']);
    });
  },
  'submit-for-review':flag=>{
    stop(flag==='--confirm-submit','Explicit approval required: --confirm-submit');gate();
    return locked(()=>{
      const c=json(path.join(rel,'config.json')),{build,report}=current(c);
      stop(report.delivered,'Upload the build first');
      return submit(client(),c,build);
    });
  },
  async 'check-release-status'(){
    const c=json(path.join(rel,'config.json')),s=await status(client(),c);
    console.log(!s.app?'No App Store Connect record for '+c.bundleId:c.version+': '+(s.state||'version not created')+
      s.reviews.map(r=>'\nreview '+r.attributes.state).join(''));
  }
};
async function main([name,flag,...rest]){
  stop(Object.hasOwn(commands,name||''),'Commands: '+Object.keys(commands).join(', '));
  stop(!rest.length&&(!flag||['upload-appstore','submit-for-review'].includes(name)),'Unsupported options');
  return commands[name](flag);
}
module.exports={link,keyProblems,blockers,testflightBlockers,client,status,submit,main,commands};
if(require.main===module)main(process.argv.slice(2)).catch(e=>{console.error(e instanceof Stop?e.message:e.message||e);process.exitCode=1;});
