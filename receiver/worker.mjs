import { DurableObject } from 'cloudflare:workers';
import { handle } from './api.mjs';
import { javascript, stylesheet } from './widget.generated.mjs';
import { empty, expire, update, project, getArtwork } from './state.mjs';

// One owner, one ordered stream. A synchronous storage operation keeps writes atomic.
export class ListeningRoom extends DurableObject {
  read() {
    const store = this.ctx.storage.kv;
    const now = Date.now();
    const saved = store.get('latest') ?? empty();
    const next = expire(saved,now);
    if (saved !== next) store.put('latest',next);
    return project(next,now);
  }
  art(id) {
    return getArtwork(this.ctx.storage.kv.get('latest') ?? empty(),id,Date.now());
  }
  write(message) {
    const store = this.ctx.storage.kv;
    const saved = store.get('latest') ?? empty();
    try {
      const next = update(saved,message,Date.now());
      if (next === saved) return false;
      store.put('latest',next);
      return true;
    } catch (err) {
      if (err instanceof RangeError) return false;
      throw err;
    }
  }
}
export default {
  async fetch(request,env) {
    if (new URL(request.url).protocol !== 'https:' && !['127.0.0.1','localhost'].includes(new URL(request.url).hostname))
      return new Response(null,{status:400});
    const room = env.MUSIC.getByName('listening');
    return handle(request,env.MUSIC_KEY_SHA256,room,env.SITE_ORIGIN,{javascript,stylesheet});
  }
};
