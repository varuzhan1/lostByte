'use strict';
const {test}=require('node:test'),assert=require('node:assert/strict'),{main}=require('./net.cjs');
test('nothing remote and no upload without an explicit approval',async()=>{
  delete process.env.ARENA_SSH;
  for(const a of [['deploy-test'],['deploy-test','--approved'],['rollback-test','--approved'],['upload-testflight'],['nonsense'],['start-local','0.0.0.0'],['run-load-tests','x']])await assert.rejects(main(a));
  process.env.ARENA_SSH='stommarket24';await assert.rejects(main(['deploy-test','--approved']),/Stommarket/);
  process.env.ARENA_SSH='a; rm -rf /';await assert.rejects(main(['deploy-test','--approved']),/approved/);
});
