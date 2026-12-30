'use strict';
// Source checks also run on Windows. Distribution stages require a provisioned Mac.
const fs = require('node:fs');
const path = require('node:path');
const cp = require('node:child_process');
const root = path.resolve(__dirname,'..');
const release = path.join(root,'release/ios');
const xcode = path.join(root,'builds/ios');
const output = path.join(root,'builds/testflight');
const project = path.join(xcode,'Unity-iPhone.xcodeproj');
const configPath = path.join(release,'config.json');
const read = p => fs.readFileSync(p,'utf8');
const load = p => JSON.parse(read(p));
const exists = fs.existsSync;
const mkdir = p => fs.mkdirSync(p,{recursive:true,mode:0o700});
function save(p,o) {
  const tmp=p+'.'+process.pid+'.tmp';
  fs.writeFileSync(tmp,JSON.stringify(o,null,2)+'\n',{mode:0o600});
  fs.renameSync(tmp,p);
}
function check(ok,message){ if(!ok) throw new Error(message); }
function binary(name,args,capture=false,opts={}){
  const run=cp.spawnSync(name,args,{cwd:root,encoding:'utf8',stdio:capture?'pipe':'inherit',
    timeout:45*60*1000,maxBuffer:16*1024*1024,...opts});
  check(run.status===0,name+' failed. Check the installed tool, access and build logs.');
  return capture?run.stdout.trim():'';
}
function number(n){
  check(/^[1-9][0-9]{0,8}$/.test(String(n)),'Invalid build number');
  return Number(n);
}
function validate(c){
  check(/^\d+\.\d+\.\d+$/.test(c.version),'Invalid marketing version');
  number(c.build);
  check(c.title&&c.company&&c.minimumIOS==='17.0','Check title, company and deployment target');
  check(/^[a-zA-Z0-9-]+(\.[a-zA-Z0-9-]+){2,}$/.test(c.bundleId),'Invalid bundle ID');
  check(['test','production'].includes(c.environment),'Release must use test or production');
  check(typeof c.duel==='boolean'&&typeof c.diagnostics==='boolean','Invalid feature flags');
  for(const k of ['hunt','lan'])check(c[k]===undefined||typeof c[k]==='boolean','Invalid feature flags');
  check(!c.lan||c.hunt,'lan is only for the hunt');
  if(c.duel||c.hunt&&!c.lan||c.endpoint){
    const u=new URL(c.endpoint);
    check(u.protocol==='https:'&&u.pathname==='/'&&!u.username&&!u.password&&!u.search&&!u.hash&&
      /^[a-z0-9.-]+\.[a-z]{2,}$/i.test(u.hostname)&&!/\.(localhost|local|invalid|example|test)$/i.test(u.hostname),
      'Use an approved public HTTPS endpoint');
  }
  return c;
}
function source(){
  const c=validate(load(configPath));
  const png=fs.readFileSync(path.join(release,'app-icon/AppIcon.png'));
  check(png.toString('hex',0,8)==='89504e470d0a1a0a'&&png.readUInt32BE(16)===1024&&
    png.readUInt32BE(20)===1024&&png[25]===2&&!png.includes(Buffer.from('tRNS')),'Expected opaque 1024x1024 RGB PNG');
  check(read(path.join(release,'PrivacyInfo.xcprivacy')).includes('NSPrivacyTracking'),'Missing privacy declaration');
  for(const [language,policy] of [['en','EN'],['ru','RU']]){
    check(read(path.join(release,language+'.lproj/InfoPlist.strings')).includes('NSCameraUsageDescription'),'Missing camera prompt');
    check(read(path.join(root,'client/Assets/Resources/Policy'+policy+'.txt')).length>400,'Missing in-app policy');
  }
  check(read(path.join(release,'OrbitLaunch.storyboard')).includes('OrbitMark.png'),'Missing launch screen');
  const options=read(path.join(release,'signing/ExportOptions.plist'));
  check(options.includes('app-store-connect')&&options.includes('<string>export</string>')&&
    !options.includes('testFlightInternalTestingOnly'),'Unsafe distribution options');
  for(const p of ['client/Assets/Editor/BuildArena.cs','client/Assets/Editor/PlayCheck.cs','scripts/unity.sh']){
    check(exists(path.join(root,p)),'Missing '+p);
  }
  console.log('Source inputs OK. No Apple account or binary verified.');
  return c;
}
function platform(){
  check(process.platform==='darwin','macOS with Xcode 26+ and iOS 26+ SDK required');
}
function environment(){
  platform();
  const editor=process.env.UNITY_EDITOR;
  check(editor&&exists(editor),'Set UNITY_EDITOR to the Unity executable');
  check(exists(path.resolve(path.dirname(editor),'../PlaybackEngines/iOSSupport')),'Install Unity iOS Build Support');
  const version=binary('xcodebuild',['-version'],true);
  const sdk=binary('xcrun',['--sdk','iphoneos','--show-sdk-version'],true);
  check(Number((version.match(/Xcode (\d+)/)||[])[1])>=26&&parseInt(sdk,10)>=26,'Xcode and iOS SDK 26+ required');
  for(const file of ['PrivacyInfo.xcprivacy','signing/ExportOptions.plist'])
    binary('plutil',['-lint',path.join(release,file)]);
  console.log(version.split('\n')[0], 'iOS SDK',sdk,process.arch);
}
function team(){
  const id=process.env.LK_TEAM_ID;
  check(/^[A-Z0-9]{10}$/.test(id||''),'Set LK_TEAM_ID for the correct Apple team');
  return id;
}
function tests(){
  binary('sh',['scripts/unity.sh','Smoke']);
}
function plist(p){
  return JSON.parse(binary('plutil',['-convert','json','-o','-',p],true));
}
function info(p,c,n){
  const item=plist(p);
  check(item.CFBundleIdentifier===c.bundleId&&item.CFBundleShortVersionString===c.version&&
    String(item.CFBundleVersion)===String(n),'Unexpected build identity');
  check(item.NSCameraUsageDescription&&!item.NSMicrophoneUsageDescription&&
    !item.NSAppTransportSecurity?.NSAllowsArbitraryLoads,'Unexpected permissions or ATS');
  check(Number(item.MinimumOSVersion)===Number(c.minimumIOS)&&item.UIDeviceFamily?.length===1&&
    item.UIDeviceFamily[0]===1,'Unexpected minimum iOS or non-iPhone target');
}
function next(c,previous,override){
  const n=number(override===undefined?Math.max(number(c.build),previous+1):override);
  check(n>=number(c.build)&&n>previous,'Build already reserved. Use a larger LK_BUILD_NUMBER.');
  return n;
}
function reserve(c){
  mkdir(output);
  const state=path.join(output,'counter.json');
  const n=next(c,exists(state)?number(load(state).last):0,process.env.LK_BUILD_NUMBER);
  save(state,{last:n});
  return n;
}
function paths(c,n){
  const dir=path.join(output,c.version+'-'+number(n));
  return {dir,archive:path.join(dir,'LiveKiller.xcarchive'),exportDir:path.join(dir,'export'),
    symbols:path.join(dir,'dSYMs.zip'),report:path.join(dir,'report.json')};
}
function ipa(b){
  const files=fs.readdirSync(b.exportDir).filter(x=>x.endsWith('.ipa'));
  check(files.length===1,'Expected exactly one IPA');
  return path.join(b.exportDir,files[0]);
}
function unity(c,n,b){
  if(exists(xcode)){
    const previous=path.join(xcode,'.lk-export.json');
    check(exists(previous),'Move existing builds/ios aside before exporting');
    const old=load(previous);
    const prior=paths(validate(old.config),old.build);
    check(exists(prior.dir),'Missing previous export directory');
    fs.renameSync(xcode,path.join(prior.dir,'xcode'));
  }
  binary('sh',['scripts/unity.sh','IOS'],false,{env:{...process.env,LK_BUILD_NUMBER:String(n)}});
  const pbx=read(path.join(project,'project.pbxproj'));
  check(pbx.includes('UnityFramework')&&pbx.includes('PrivacyInfo.xcprivacy'),'Verify framework and privacy resources');
  binary('plutil',['-lint',path.join(xcode,'Info.plist')]);
  binary('xcodebuild',['-project',project,'-list'],true);
  save(path.join(xcode,'.lk-export.json'),{config:c,build:n});
}
function archive(c,n,b){
  check(!exists(b.archive),'Archive exists. Reserve another build.');
  const receipt=load(path.join(xcode,'.lk-export.json'));
  check(receipt.build===n&&JSON.stringify(receipt.config)===JSON.stringify(c),'Stale Unity export');
  binary('xcodebuild',['-project',project,'-scheme','Unity-iPhone','-configuration','Release',
    '-destination','generic/platform=iOS','-archivePath',b.archive,'-derivedDataPath',path.join(b.dir,'DerivedData'),
    '-quiet','DEVELOPMENT_TEAM='+team(),'CODE_SIGN_STYLE=Automatic','ARCHS=arm64','ONLY_ACTIVE_ARCH=NO',
    'TARGETED_DEVICE_FAMILY=1','IPHONEOS_DEPLOYMENT_TARGET='+c.minimumIOS,'DEBUG_INFORMATION_FORMAT=dwarf-with-dsym','archive']);
  const apps=path.join(b.archive,'Products/Applications');
  const app=fs.readdirSync(apps).find(s=>s.endsWith('.app'));
  check(app,'Missing archive product');
  info(path.join(apps,app,'Info.plist'),c,n);
  const symbols=path.join(b.archive,'dSYMs');
  check(fs.readdirSync(symbols).some(s=>s.endsWith('.app.dSYM')),'No app symbols in archive');
  binary('ditto',['-c','-k','--keepParent',symbols,b.symbols]);
}
function exportIpa(c,n,b){
  check(exists(b.symbols)&&!exists(b.exportDir),'Missing symbols or export already exists');
  const file=path.join(b.dir,'ExportOptions.plist');
  fs.writeFileSync(file,read(path.join(release,'signing/ExportOptions.plist')).replace('LK_TEAM_PLACEHOLDER',team()),{mode:0o600});
  binary('xcodebuild',['-exportArchive','-archivePath',b.archive,'-exportOptionsPlist',file,'-exportPath',b.exportDir,'-quiet']);
  ipa(b);
}
function verify(c,n,b){
  const file=ipa(b);
  const temp=fs.mkdtempSync(path.join(b.dir,'verify-'));
  try {
    binary('ditto',['-x','-k',file,temp]);
    const payload=path.join(temp,'Payload');
    const apps=fs.readdirSync(payload).filter(p=>p.endsWith('.app'));
    check(apps.length===1,'Expected a single main app');
    const app=path.join(payload,apps[0]);
    const p=path.join(app,'Info.plist');
    info(p,c,n);
    const meta=plist(p);
    check(meta.DTPlatformName==='iphoneos'&&parseFloat(meta.DTPlatformVersion)>=26,'Device SDK mismatch');
    binary('plutil',['-lint',path.join(app,'PrivacyInfo.xcprivacy')]);
    check(exists(path.join(app,'OrbitLaunch.storyboardc'))&&exists(path.join(app,'Assets.car')),'Missing launch screen or icon catalog');
    for(const lang of ['en','ru'])binary('plutil',['-lint',path.join(app,lang+'.lproj','InfoPlist.strings')]);
    binary('codesign',['--verify','--deep','--strict',app]);
    const rights=binary('codesign',['-d','--entitlements',':-',app],true);
    const entitlements=JSON.parse(binary('plutil',['-convert','json','-o','-','-'],true,{input:rights}));
    check(entitlements['com.apple.developer.team-identifier']===team()&&!entitlements['get-task-allow']&&
      entitlements['application-identifier']?.endsWith('.'+c.bundleId)&&entitlements['beta-reports-active']===true,
      'Expected non-debug App Store distribution entitlements');
    binary('xcrun',['lipo',path.join(app,meta.CFBundleExecutable),'-verify_arch','arm64']);
    check(exists(b.symbols),'Missing dSYM archive');
    return binary('shasum',['-a','256',file],true).split(/\s+/)[0];
  } finally {fs.rmSync(temp,{recursive:true,force:true});}
}
function apple(file,upload){
  const {ASC_KEY_ID:key,ASC_ISSUER_ID:issuer}=process.env;
  check(/^[A-Z0-9]{10}$/.test(key||'')&&/^[a-f0-9-]{36}$/i.test(issuer||''),'Configure altool API key metadata outside Git');
  binary('xcrun',['altool',upload?'--upload-app':'--validate-app','-f',file,'-t','ios','--apiKey',key,'--apiIssuer',issuer]);
}
const actions=['check-ios-environment','validate-ios-project','run-ios-tests','export-unity-ios','archive-ios',
  'export-ipa','validate-ipa','prepare-testflight','upload-testflight','generate-release-report'];
function main([action,option,...unused]){
  check(actions.includes(action),'Available commands: '+actions.join(', '));
  check(!unused.length&&(!option||action==='validate-ipa'&&option==='--apple'||
    action==='upload-testflight'&&option==='--confirm-upload'),'Unsupported options');
  check(action!=='upload-testflight'||option==='--confirm-upload','Explicit upload approval required');
  if(action==='check-ios-environment')return environment();
  const c=source();
  if(action==='validate-ios-project')return;
  if(action==='generate-release-report'&&!exists(path.join(output,'current.json'))){
    mkdir(output);
    save(path.join(output,'source-report.json'),{version:c.version,requested:c.build,status:'SOURCE INPUTS CHECKED',platform:process.platform});
    return;
  }
  if(action==='run-ios-tests'){environment();return tests();}
  if(action!=='generate-release-report')platform();
  mkdir(output);
  const lock=path.join(output,'lock');
  fs.mkdirSync(lock);
  let record,b;
  try{
    const current=path.join(output,'current.json');
    const prepare=action==='prepare-testflight';
    const fresh=prepare||action==='export-unity-ios';
    if(fresh){
      environment();
      if(prepare){team();tests();}
      const n=reserve(c);
      b=paths(c,n);
      fs.mkdirSync(b.dir);
      record={config:c,build:n,completed:[]};
      save(current,{version:c.version,build:n});
    }else{
      const active=load(current);
      check(active.version===c.version,'Release version changed');
      b=paths(c,active.build);
      const prior=load(b.report);
      check(JSON.stringify(prior.config)===JSON.stringify(c),'Release settings changed');
      record=prior;
    }
    const n=record.build;
    const step=(name,fn)=>{
      fn(c,n,b);
      record.completed.push({name,utc:new Date().toISOString()});
      delete record.failed;
      save(b.report,record);
    };
    if(fresh)step('Unity iOS export',unity);
    if(prepare||action==='archive-ios')step('Archive and dSYM',archive);
    if(prepare||action==='export-ipa')step('IPA export',exportIpa);
    if(prepare||action==='validate-ipa'||action==='upload-testflight'){
      step('Local IPA validation',()=>{record.sha256=verify(c,n,b);});
      if(option==='--apple')step('Apple validation',()=>{
        apple(ipa(b),false);
        record.appleValidated=record.sha256;
      });
      if(action==='upload-testflight'){
        check(record.appleValidated===record.sha256&&!record.delivered,'Apple validation of this IPA required or already delivered');
        step('Apple upload request accepted',()=>{apple(ipa(b),true);record.delivered=true;});
      }
    }
    console.log(b.report,record.completed.map(x=>x.name));
  }catch(e){
    if(record){record.failed=action;save(b.report,record);}
    throw e;
  }finally{fs.rmdirSync(lock);}
}
module.exports={validate,next,number,main};
if(require.main===module){
  try{main(process.argv.slice(2));}catch(e){console.error(e.message);process.exitCode=1;}
}
