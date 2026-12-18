import test from 'node:test';
import assert from 'node:assert/strict';
import { createHash, timingSafeEqual, randomBytes } from 'node:crypto';
import { empty, update, project, parseSong, getArtwork, jpeg } from '../receiver/state.mjs';
import { handle } from '../receiver/api.mjs';

crypto.subtle.timingSafeEqual ??= timingSafeEqual; // The Workers runtime supplies this method.
const song = id => ({title:'Track '+id,artist:'Artist '+id});
const send = (state, id, at, clear=false) => update(state,{song:id===null ? null : song(id), sentAt:at, clear},at);
test('current song and five distinct predecessors, even after duplicate heartbeats', () => {
  let state = empty();
  for(let i=1;i<=12;i++) state=send(state,i,1000*i);
  state=send(state,12,30_000);
  assert.deepEqual(project(state,31_000),{current:song(12),recent:[11,10,9,8,7].map(song),ttl:89});
  state=send(state,9,32_000);
  assert.deepEqual(state.recent,[12,11,10,8,7].map(song));
});
test('explicit pause and app loss remove current, resume avoids duplicates',()=>{
  let s=send(empty(),1,100);
  assert.deepEqual(project(s,90_100),{current:null,recent:[song(1)],ttl:0});
  s=send(s,null,120);
  assert.deepEqual(project(s,130),{current:null,recent:[song(1)],ttl:0});
  assert.deepEqual(send(s,1,160).recent,[]);
});
test('stale updates do not revive playback after a clear',()=>{
  let s=send(send(empty(),1,4000),2,4500);
  s=send(s,null,4600,true);
  assert.deepEqual(send(s,2,4550),s);
  const backdated = send(send(empty(), 4, 4800),null,4700,true);
  assert.deepEqual(backdated,{...empty(),sentAt:4800});
  assert.deepEqual(project(s,5000),{current:null,recent:[],ttl:0});
  assert.throws(()=>update(s,{sentAt:5000,song:song(1)},999999),RangeError);
});
test('public projection and unicode normalization',()=>{
  assert.deepEqual(parseSong({title:' dé\u0301mo \n live ',artist:' هنرمند ',other:'irrelevant'}),
     {title:'dé\u0301mo live',artist:'هنرمند'});
  assert.equal(parseSong({title:' ',artist:'whatever'}),undefined);
  assert.equal(parseSong({title:'x'.repeat(201),artist:'test'}),undefined);
  assert.deepEqual(Object.keys(project(send(empty(),1,55),60)),['current','recent','ttl']);
});
test('only the feed can be read by a browser, device auth is separate',async()=>{
  const key=randomBytes(32).toString('hex');
  const digest=createHash('sha256').update(key).digest('hex');
  let state=empty();
  const room={
    read:()=>project(state,Date.now()),
    write:async msg=>{state=update(state,msg,Date.now());return true;}
  };
  const request=(path,method,body,secret=key,hash=digest)=>handle(new Request('https://music.invalid/'+path,{
    method,headers:{'content-type':'application/json','authorization':'Bearer '+secret},body:body&&JSON.stringify(body)
  }),hash,room,'https://example.org');
  const msg={sentAt:Date.now(),song:song(5)};
  assert.equal((await request('pair','POST')).status,204);
  assert.equal((await request('pair','POST',null,digest)).status,401);
  assert.equal((await request('playback','PUT',msg,'')).status,401);
  assert.equal((await request('playback','PUT',msg,key,'')).status,503);
  assert.equal((await request('playback?key=no','PUT',msg)).status,400);
  assert.equal((await request('playback','PUT',{...msg,sentAt:1})).status,409);
  assert.equal((await request('playback','PUT',{...msg,song:{title:'bad'}})).status,400);
  assert.equal((await request('playback','PUT',{...msg,extra:'x'.repeat(5000)})).status,400);
  assert.equal((await request('playback','PUT',msg)).status,204);
  assert.equal((await request('playback','DELETE',msg,'bad')).status,401);
  const response=await request('music','GET',null,'');
  assert.equal(response.headers.get('access-control-allow-origin'),'https://example.org');
  assert.equal(response.headers.get('cache-control'),'no-store');
  assert.deepEqual((await response.json()).current,msg.song);
  assert.equal((await request('playback','DELETE',{sentAt:msg.sentAt+1})).status,204);
  assert.equal((await request('music','POST')).status,404);
  assert.deepEqual(await (await request('music','GET')).json(),{current:null,recent:[],ttl:0});
});

test('progress advances, clamps, and never leaks into history',()=>{
  const live={...song(1),durationMs:240000,positionMs:235000};
  const state=update(empty(),{sentAt:500,song:live},500);
  assert.equal(project(state,4500).current.positionMs,239000);
  assert.equal(project(state,7500).current.positionMs,240000);
  assert.equal(project(state,100).current.positionMs,235000);
  assert.deepEqual(project(state,90500).recent,[song(1)]);
  assert.deepEqual(project(send(state,2,10000),10500).recent,[song(1)]);
  for(const delta of [{positionMs:-1},{positionMs:1.2},{positionMs:240001},{durationMs:86400001},{durationMs:null}])
    assert.equal(parseSong({...live,...delta}),undefined);
  assert.deepEqual(parseSong({...live,cover:'https://invalid',input:'private'}),live);
});
test('artwork has no arbitrary fetch targets or files and clears with its song',async()=>{
  for(const invalid of ['https://invalid','////',null,{},btoa('<svg>'+('x'.repeat(400))+'</svg>'),'x'.repeat(50000)])
    assert.equal(jpeg(invalid),undefined);
  const picture=Buffer.from('ffd8ffe000043132ffc0000b080040004001011100ffda0008010100003f00faffd9','hex');
  const artwork=picture.toString('base64');
  assert.deepEqual(Buffer.from(jpeg(artwork)),picture);
  const large=Buffer.from(picture);large[13]=1;
  assert.equal(jpeg(large.toString('base64')),undefined);
  let state=empty();
  const key=randomBytes(32).toString('hex');
  const room={read:()=>project(state,Date.now()),art:id=>getArtwork(state,id,Date.now()),
    write:msg=>{state=update(state,msg,Date.now());return true;}};
  const at=Date.now();
  const call=(path,method='GET',body)=>handle(new Request('https://fixture.invalid/'+path,{
    method,headers:{'content-type':'application/json','authorization':'Bearer '+key},body:body&&JSON.stringify(body)
  }),createHash('sha256').update(key).digest('hex'),room,'https://example.org');
  assert.equal((await call('playback','PUT',{sentAt:at,song:{...song(1),artwork:'no'}})).status,400);
  assert.equal((await call('playback','PUT',{sentAt:at,song:{...song(1),artwork}})).status,204);
  const {current}=await (await call('music')).json();
  assert.deepEqual(Object.keys(current).sort(),['artist','cover','title']);
  const path='art/'+current.cover+'.jpg';
  const image=await call(path);
  assert.equal(image.headers.get('content-type'),'image/jpeg');
  assert.deepEqual(Buffer.from(await image.arrayBuffer()),picture);
  state=send(state,2,at+100);
  assert.equal((await call(path)).status,200);
  const beforeClear=state;
  await call('playback','DELETE',{sentAt:at+110});
  assert.equal((await call(path)).status,404);
  state=beforeClear;
  for(let i=3;i<=7;i++)state=send(state,i,at+i*100);
  assert.equal((await call(path)).status,404);
  assert.equal((await call('playback','PUT',{sentAt:at,song:{...song(1),artwork:'x'.repeat(65536)}})).status,400);
});
