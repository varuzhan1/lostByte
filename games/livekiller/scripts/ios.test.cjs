'use strict';
const {test}=require('node:test');
const assert=require('node:assert/strict');
const {next,validate,main}=require('./ios.cjs');
const sample={title:'Test',company:'Example',minimumIOS:'17.0',bundleId:'org.example.testapp',
  environment:'test',version:'0.1.0',build:1,duel:false,diagnostics:false,endpoint:''};

test('offline release has no dependency on a server',()=>{
  assert.equal(validate(sample),sample);
});
test('valid release endpoint must be HTTPS',()=>{
  const online={...sample,duel:true};
  for(const endpoint of ['', 'http://api.example.org','https://api.example.org/path','https://127.0.0.1','https://localhost',
    'https://example.local','https://user@api.example.org','https://api.example.org/?secret=1']){
    assert.throws(()=>validate({...online,endpoint}));
  }
  assert.ok(validate({...online,endpoint:'https://api.example.org'}));
});
test('the hunt needs a server: HTTPS or a declared check in one Wi-Fi',()=>{
  assert.throws(()=>validate({...sample,hunt:true}));
  assert.throws(()=>validate({...sample,lan:true}),/lan/);
  assert.throws(()=>validate({...sample,hunt:'yes'}));
  assert.ok(validate({...sample,hunt:true,lan:true}));
  assert.ok(validate({...sample,hunt:true,endpoint:'https://api.example.org'}));
});
test('reject unsafe release properties and path traversal',()=>{
  for(const bad of [{environment:'local'},{bundleId:'a/b/c'},{minimumIOS:'14.0'},{version:'../builds'},
    {build:0},{build:1.2},{build:1e9},{duel:'true'},{diagnostics:1}]){
    assert.throws(()=>validate({...sample,...bad}));
  }
});
test('increasing local build numbers including reservations and CI override',()=>{
  assert.equal(next(sample,0),1);
  assert.equal(next(sample,42),43);
  assert.equal(next({...sample,build:48},42),48);
  assert.equal(next(sample,42,'101'),101);
  for(const n of ['0','01','1','42','abc','1.5','-8','1000000000'])assert.throws(()=>next(sample,42,n));
});
test('deny delivery without explicit confirmation and reject unknown arguments',()=>{
  assert.throws(()=>main(['upload-testflight']),/approval/);
  assert.throws(()=>main(['prepare-testflight','--confirm-upload']),/options/);
  assert.throws(()=>main(['validate-ipa','--confirm-upload']),/options/);
  assert.throws(()=>main(['validate-ipa','--apple','--confirm-upload']),/options/);
});
test('platform guard reports missing macOS on non-Mac hosts',{skip:process.platform==='darwin'},()=>{
  assert.throws(()=>main(['check-ios-environment']),/macOS/);
});
for(const lang of ['en-US','ru']){
  test('metadata field limits and localized documents '+lang,()=>{
    const fs=require('node:fs');
    const path=require('node:path');
    const base=path.resolve(__dirname,'../release/ios');
    const data=require(path.join(base,'metadata',lang,'app.json'));
    assert.equal(data.name,require(path.join(base,'approvals.json')).storeNameApproved);
    for(const [field,limit] of Object.entries({name:30,subtitle:30,promotionalText:170,description:4000,whatsNew:4000,reviewNotes:4000})){
      assert.ok(data[field].length>0&&data[field].length<=limit,field);
    }
    assert.ok(Buffer.byteLength(data.keywords)<=100);
    assert.ok(data.keywords.split(',').every(word=>word.trim().length>2));
    const beta=require(path.join(base,'testflight',lang+'.json'));
    assert.ok(beta.whatToTest.length<=4000&&beta.betaDescription.length<=4000);
    assert.ok(require(path.join(base,'compliance',lang+'.json')).draft);
    for(const page of ['privacy','support','terms']){
      const text=fs.readFileSync(path.join(base,'privacy',lang,page+'.html'),'utf8');
      assert.ok(text.includes('lang="'+lang+'"'));
    }
  });
}
