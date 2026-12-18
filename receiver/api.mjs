import { parseSong, jpeg } from './state.mjs';

const headers = { 'cache-control':'no-store','x-content-type-options':'nosniff','referrer-policy':'no-referrer' };
function result(status) { return new Response(null,{status,headers}); }
export async function authorized(header, hash) {
  if (typeof hash !== 'string' || !/^[0-9a-f]{64}$/i.test(hash) ||
      typeof header !== 'string' || !/^Bearer [0-9a-f]{64}$/i.test(header)) return false;
  const digest = await crypto.subtle.digest('SHA-256',new TextEncoder().encode(header.slice(7)));
  const expected = Uint8Array.from(hash.match(/../g),b=>Number.parseInt(b,16));
  return crypto.subtle.timingSafeEqual(digest,expected);
}

async function readSmallObject(request) {
  if (request.headers.get('content-type')?.split(';')[0].trim() !== 'application/json') return null;
  if (Number(request.headers.get('content-length'))>65536) return null;
  const reader = request.body?.getReader();
  if (!reader) return null;
  const data = new Uint8Array(65536);
  let length = 0;
  try {
    for (;;) {
      const {done,value} = await reader.read();
      if (done) break;
      if (length + value.length > data.length) { await reader.cancel(); return null; }
      data.set(value,length);
      length+=value.length;
    }
    return JSON.parse(new TextDecoder('utf-8',{fatal:true}).decode(data.subarray(0,length)));
  } catch { return null; }
}

export function website(value) {
  try {
    const u=new URL(value);
    if(u.protocol==='https:' && !u.port && u.origin===value && !u.hostname.includes('*'))return value;
  } catch { /* Missing or invalid deployment settings. */ }
  return null;
}

function asset(body,type,origin) {
  return new Response(body,{headers:{
    ...headers,'access-control-allow-origin':origin,
    'cache-control':'public, max-age=300, must-revalidate',
    'content-type':type+'; charset=utf-8',
  }});
}

export async function handle(request, hash, room, origin, assets={}) {
  const url = new URL(request.url);
  const method = request.method;
  if (!website(origin) || !/^[0-9a-f]{64}$/i.test(hash||'')) return result(503);
  if (method==='GET' && (!url.search || url.search==='?v=1')) {
    if (url.pathname==='/embed.js' && assets.javascript) return asset(assets.javascript,'text/javascript',origin);
    if (url.pathname==='/moltrax-music.css' && assets.stylesheet) return asset(assets.stylesheet,'text/css',origin);
  }
  if (url.search) return result(400);
  if (url.pathname === '/music' && method === 'GET') {
    return Response.json(await room.read(), {headers:{
      ...headers, 'access-control-allow-origin':origin,
    }});
  }
  const artwork=/^\/art\/([0-9a-f]{64})\.jpg$/.exec(url.pathname);
  if (artwork && method==='GET') {
    const bytes=await room.art(artwork[1]);
    if(!bytes)return result(404);
    return new Response(bytes,{headers:{...headers,'content-type':'image/jpeg',
      'access-control-allow-origin':origin,'content-security-policy':"default-src 'none'" }});
  }
  if (!(url.pathname === '/pair' && method === 'POST' ||
        url.pathname === '/playback' && (method === 'PUT' || method === 'DELETE'))) return result(404);
  if (!(await authorized(request.headers.get('authorization'),hash))) return result(401);
  if (url.pathname === '/pair') return result(204);
  const input = await readSmallObject(request);
  if(!input || typeof input!=='object' || Array.isArray(input) || Object.keys(input).some(key=>key!=='song'&&key!=='sentAt'))return result(400);
  const sentAt = input.sentAt;
  const clear = method === 'DELETE';
  if (clear && input.song!=null) return result(400);
  const song = clear ? null : parseSong(input.song);
  if (song === undefined || !Number.isSafeInteger(sentAt)) return result(400);
  if (Math.abs(Date.now()-sentAt)>300_000) return result(409);
  if(song && input.song.artwork!=null){
    const bytes=jpeg(input.song.artwork);
    if(!bytes)return result(400);
    const digest=await crypto.subtle.digest('SHA-256',bytes);
    song.cover=Array.from(new Uint8Array(digest),b=>b.toString(16).padStart(2,'0')).join('');
    song.artwork=bytes;
  }
  return result(await room.write({song,sentAt,clear}) ? 204 : 409);
}
