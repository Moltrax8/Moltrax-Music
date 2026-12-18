// Build the Windows multi-size icon from the original vector.
import { readFile, writeFile } from 'node:fs/promises';
import sharp from 'sharp';
const svg=await readFile(new URL('../assets/music.svg',import.meta.url));
const sizes=[16,20,24,32,40,48,64,96,128,256];
const images=await Promise.all(sizes.map(n=>sharp(svg,{density:256}).resize(n,n).png().toBuffer()));
const dir=Buffer.alloc(6+images.length*16);
dir.writeUInt16LE(1,2);
dir.writeUInt16LE(images.length,4);
let cursor=dir.length;
images.forEach((image,i)=>{
  const at=6+i*16;
  dir[at]=dir[at+1]=sizes[i]%256;
  dir.writeUInt16LE(1,at+4);
  dir.writeUInt16LE(32,at+6);
  dir.writeUInt32LE(image.length,at+8);
  dir.writeUInt32LE(cursor,at+12);
  cursor+=image.length;
});
await writeFile(new URL('../assets/music.ico',import.meta.url),Buffer.concat([dir,...images]));
