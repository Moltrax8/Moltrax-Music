import test from 'node:test';
import assert from 'node:assert/strict';
import { settings, receiverUrl, safeEnvironment } from '../setup/launch.mjs';
import { handle, website } from '../receiver/api.mjs';
import { randomBytes } from 'node:crypto';

const name='moltrax-music-123456abcdef';
const hash=randomBytes(32).toString('hex');
const cfg={name,main:'worker.mjs',workers_dev:true,vars:{SITE_ORIGIN:'https://site.example',MUSIC_KEY_SHA256:hash}};
test('configuration is limited to one exact HTTPS website and a generated Worker',()=>{
  assert.deepEqual(settings(cfg),{name,site:'https://site.example'});
  for(const bad of ['*','https://*.example','http://example.org','https://example.org/path','https://a@site.example','https://site.example?u=test','https://example.org:8000']){
    assert.equal(website(bad),null);
    assert.throws(()=>settings({...cfg,vars:{...cfg.vars,SITE_ORIGIN:bad}}));
  }
  for(const item of [{routes:['*']},{name:'existing'},{account_id:'x'},{build:{}}])
    assert.throws(()=>settings({...cfg,...item}));
  assert.equal(receiverUrl('See https://foo.bar.workers.dev\n https://'+name+'.sample.workers.dev',name),'https://'+name+'.sample.workers.dev');
  assert.equal(receiverUrl('https://unrelated.sample.workers.dev',name),undefined);
});
test('setup keeps ordinary paths, never inherits cloud credentials or custom auth URLs',()=>{
  const env=safeEnvironment({Path:'A',APPDATA:'B',USERPROFILE:'C',CLOUDFLARE_API_TOKEN:'unused',WRANGLER_AUTH_DOMAIN:'invalid',NODE_OPTIONS:'ignored'},'music-test');
  assert.equal(env.Path,'A');assert.equal(env.APPDATA,'B');assert.equal(env.USERPROFILE,'C');
  assert.equal(env.CLOUDFLARE_AUTH_PROFILE,'music-test');
  assert.equal(env.BROWSER,'none');
  assert.ok(!env.CLOUDFLARE_API_TOKEN&&!env.WRANGLER_AUTH_DOMAIN&&!env.NODE_OPTIONS);
});
test('CORS, CSS and script are scoped to the website and fail closed without setup',async()=>{
  const call=(file,site)=>handle(new Request('https://receiver.example/'+file),hash,{read:()=>({recent:[]})},site,
    {javascript:'sample',stylesheet:'style'});
  for(const file of ['music','embed.js','moltrax-music.css?v=1']){
    const r=await call(file,'https://site.example');
    assert.equal(r.status,200);
    assert.equal(r.headers.get('Access-Control-Allow-Origin'),'https://site.example');
    assert.equal(r.headers.get('X-Content-Type-Options'),'nosniff');
    assert.ok(!(await r.text()).includes(hash));
    assert.equal((await call(file,undefined)).status,503);
    assert.equal((await call(file,'*')).status,503);
  }
  assert.equal((await call('embed.js?other=1','https://site.example')).status,400);
  assert.equal((await call('unknown','https://site.example')).status,404);
});
