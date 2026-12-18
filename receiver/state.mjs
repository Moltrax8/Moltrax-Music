const lease = 90_000;
const distinct = (a,b) => a.title !== b.title || a.artist !== b.artist;
const historical = ({title,artist,artwork,cover}) => ({
  title,artist,...(cover && artwork ? {cover,artwork} : {}),
});
const remember = ({current,recent}) => current
  ? [historical(current),...recent.filter(item => distinct(item,current))].slice(0,5)
  : recent;
const visible = ({title,artist,cover}) => ({title,artist,...(cover ? {cover} : {})});

export const empty = () => ({current:null,recent:[],until:0,sentAt:0});

export function parseSong(song) {
  if (song === null) return null;
  const clean = value => typeof value === 'string'
    ? value.normalize('NFC').replace(/[\u0000-\u001F\u007F-\u009F\u202A-\u202E\u2066-\u2069]/gu,' ').replace(/\s+/gu,' ').trim()
    : '';
  const title = clean(song?.title);
  const artist = clean(song?.artist);
  if (!title || !artist || title.length>200 || artist.length>200) return undefined;
  const {positionMs,durationMs} = song;
  if (positionMs==null && durationMs==null) return {title,artist};
  if (!Number.isSafeInteger(durationMs) || durationMs<1000 || durationMs>86_400_000 ||
      !Number.isSafeInteger(positionMs) || positionMs<0 || positionMs>durationMs) return undefined;
  return {title,artist,positionMs,durationMs};
}

// Only a bounded JPEG from the helper is accepted. No remote image URLs or active content.
export function jpeg(data) {
  if(typeof data!=='string'||data.length<40||data.length>43692||data.length%4||
    !/^\/9j\/[A-Za-z0-9+/]*={0,2}$/.test(data))return;
  let raw;
  try {raw=atob(data);} catch {return;}
  if(raw.length>32768 || !raw.endsWith('\xff\xd9'))return;
  const word=i=>raw.charCodeAt(i)*256+raw.charCodeAt(i+1);
  let frame=false;
  for(let i=2; i<raw.length-4;){
    if(raw.charCodeAt(i)!==255)return;
    const marker=raw.charCodeAt(i+1), size=word(i+2);
    if(size<2||size+i+2>raw.length-2)return;
    if(marker===0xda)return frame ? Uint8Array.from(raw,c=>c.charCodeAt(0)) : undefined;
    if([0xc0,0xc1,0xc2].includes(marker)){
      if(frame||size<11 || word(i+5)<1 || word(i+5)>192 || word(i+7)<1 || word(i+7)>192)return;
      frame=true;
    }
    i+=2+size;
  }
}

export function expire(state,now) {
  if (!state.current || state.until > now) return state;
  return {...state,recent:remember(state),current:null,until:0};
}
export function update(previous, message, now) {
  const {sentAt,song,clear} = message;
  if (!Number.isSafeInteger(sentAt) || Math.abs(sentAt-now)>300_000) throw new RangeError('clock');
  if (clear) return {...empty(),sentAt:Math.max(sentAt,previous.sentAt)};
  if (sentAt <= previous.sentAt && previous.sentAt <= now+300_000) return previous;
  const state = expire(previous,now);
  if (!song) return {current:null,recent:remember(state),until:0,sentAt};
  const recent = state.recent.filter(item=>distinct(item,song));
  if (state.current && distinct(state.current,song)) recent.unshift(historical(state.current));
  const previousVersion=[state.current,...state.recent].find(r=>r&&!distinct(r,song)&&r.artwork);
  const current=!song.cover && previousVersion ?
    {...song,cover:previousVersion.cover,artwork:previousVersion.artwork} : song;
  return {current,recent:recent.slice(0,5),until:now+lease,sentAt};
}
export function project(state,now) {
  const {current,recent,until}=expire(state,now);
  const live=current ? visible(current) : null;
  if(live && current.durationMs!=null){
    live.durationMs=current.durationMs;
    live.positionMs=Math.min(current.durationMs,current.positionMs+Math.max(0,now-(until-lease)));
  }
  return {current:live,recent:recent.map(visible),ttl:current?Math.max(0,Math.ceil((until-now)/1000)):0};
}
export function getArtwork(state,id,now) {
  const {current,recent}=expire(state,now);
  return [current,...recent].find(r=>r?.cover===id)?.artwork ?? null;
}
