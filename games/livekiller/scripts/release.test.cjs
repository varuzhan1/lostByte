'use strict';
const {test}=require('node:test'),assert=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path');
const {blockers,testflightBlockers,submit,main,commands}=require('./release.cjs');
const c={bundleId:'org.example.app',version:'1.0.0'};
// A small stand-in for App Store Connect. It records every change.
function apple(over={}){
  const s={state:'PREPARE_FOR_SUBMISSION',release:'AFTER_APPROVAL',build:{attributes:{version:'7',processingState:'VALID'}},reviews:[],items:[],app:true,changes:[],...over};
  s.api=async(method,url)=>{
    if(method!=='GET')s.changes.push(method+' '+url.split('/')[0]);
    if(url.startsWith('apps?'))return s.app?[{id:'1',attributes:{bundleId:c.bundleId}}]:[];
    if(url.includes('/appStoreVersions'))return [{id:'2',attributes:{appVersionState:s.state,releaseType:s.release}}];
    if(url.endsWith('/build'))return s.build;
    if(url.endsWith('/items'))return s.items;
    if(method==='POST'&&url==='reviewSubmissions'){const r={id:'3',attributes:{state:'READY_FOR_REVIEW'}};s.reviews.push(r);return r;}
    if(method==='POST'){s.items.push({});return {};}
    if(method==='PATCH'){s.reviews[0].attributes.state='WAITING_FOR_REVIEW';return s.reviews[0];}
    return s.reviews;
  };
  return s;
}
test('thirteen release commands exist',()=>assert.equal(Object.keys(commands).length,13));
test('a second submission changes nothing',async()=>{
  const s=apple();
  assert.equal(await submit(s.api,c,7),'WAITING_FOR_REVIEW');assert.equal(s.changes.length,3);
  assert.equal(await submit(s.api,c,7),'WAITING_FOR_REVIEW');assert.equal(s.changes.length,3);
});
test('an interrupted submission is continued',async()=>{
  const s=apple({reviews:[{id:'3',attributes:{state:'READY_FOR_REVIEW'}}]});
  await submit(s.api,c,7);assert.deepEqual(s.changes,['POST reviewSubmissionItems','PATCH reviewSubmissions']);
});
test('refuses without a record, a processed build, automatic release or a suitable state',async()=>{
  for(const bad of [{app:false},{build:null},{build:{attributes:{version:'6',processingState:'VALID'}}},{build:{attributes:{version:'7',processingState:'PROCESSING'}}},{release:'MANUAL'},{state:'READY_FOR_DISTRIBUTION'}]){
    const s=apple(bad);await assert.rejects(submit(s.api,c,7));assert.equal(s.changes.length,0);
  }
});
test('upload and submission need explicit flags',async()=>{
  await assert.rejects(main(['upload-appstore']),/approval/);await assert.rejects(main(['submit-for-review']),/approval/);
  await assert.rejects(main(['doctor','--confirm-upload']),/options/);await assert.rejects(main(['toString']),/Commands/);
});
test('upload is blocked while mandatory data is missing',{skip:!blockers().length},async()=>{
  await assert.rejects(main(['upload-appstore','--confirm-upload']),/blocked/);
});
test('TestFlight needs an approved name and a record, not the device check',()=>{
  const dir=fs.mkdtempSync(path.join(require('node:os').tmpdir(),'lk-')),put=(n,o)=>fs.writeFileSync(path.join(dir,n),JSON.stringify(o));
  try{
    put('config.json',{title:'New',environment:'production',diagnostics:false});
    put('approvals.json',{nameApproved:'Old',appStoreRecordCreated:true,agreementsActive:true});assert.equal(testflightBlockers(dir).length,1);
    put('approvals.json',{nameApproved:'New',appStoreRecordCreated:true,agreementsActive:true,deviceTest:null});assert.deepEqual(testflightBlockers(dir),[]);
    put('approvals.json',{});assert.equal(testflightBlockers(dir).length,3);
  }finally{fs.rmSync(dir,{recursive:true});}
});
test('public texts match the product',()=>{
  const base=path.resolve(__dirname,'..'),balance=fs.readFileSync(path.join(base,'client/Assets/Resources/Balance.json'),'utf8');
  assert.equal(JSON.parse(balance).levels.length,10);
  for(const [l,k,word] of [['en-US','EN','ten levels'],['ru','RU','десять уровней']]){
    const m=JSON.parse(fs.readFileSync(path.join(base,'release/ios/metadata',l,'app.json'),'utf8'));
    assert.ok(m.promotionalText.includes(word));
    const policy=fs.readFileSync(path.join(base,'client/Assets/Resources/Policy'+k+'.txt'),'utf8'),html=fs.readFileSync(path.join(base,'release/ios/privacy',l,'privacy.html'),'utf8');
    for(const line of policy.split(/\n+/))assert.ok(html.includes(line),line);
    for(const text of [JSON.stringify(m),policy,html])assert.doesNotMatch(text,/TestFlight|beta|бета|тестов|0\.1\.0/i);
  }
});
test('a wrong Apple secret is named and never printed',()=>{
  const {keyProblems}=require('./release.cjs'),crypto=require('node:crypto');
  const p8=crypto.generateKeyPairSync('ec',{namedCurve:'P-256'}).privateKey.export({type:'pkcs8',format:'pem'});
  const good={ASC_KEY_ID:'ABCDE12345',APPLE_TEAM_ID:'ABCDE12345',ASC_ISSUER_ID:'00000000-aaaa-bbbb-cccc-000000000000'};
  assert.deepEqual(keyProblems(good,p8),[]);
  const bad=keyProblems({...good,ASC_ISSUER_ID:'pasted by mistake'},'broken');
  assert.equal(bad.length,2);assert.match(bad[0],/^ASC_ISSUER_ID/);assert.match(bad[1],/^ASC_KEY_P8/);
  assert.ok(!bad.join().includes('pasted'));
});
