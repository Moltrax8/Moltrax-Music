import { readFile, writeFile, mkdir } from 'node:fs/promises';
import { fileURLToPath } from 'node:url';
import { resolve } from 'node:path';

const root=fileURLToPath(new URL('../',import.meta.url));
async function read(name) {
  return (await readFile(resolve(root,name),'utf8')).replace(/\r\n/g,'\n');
}
async function generate(name,content) {
  if(await read(name).catch(()=>null)!==content)await writeFile(resolve(root,name),content);
}
const javascript=await read('widget/moltrax-music.js')+'\n'+await read('widget/auto.js');
const stylesheet=await read('widget/moltrax-music.css');
await generate('receiver/widget.generated.mjs',
  'export const javascript='+JSON.stringify(javascript)+';\nexport const stylesheet='+JSON.stringify(stylesheet)+';\n');
// A fixed list prevents editor state, credentials or local overrides entering the executable.
const names=[
  'package.json','package-lock.json','setup/Setup.cmd','setup/launch.mjs',
  'receiver/api.mjs','receiver/state.mjs','receiver/worker.mjs','receiver/widget.generated.mjs',
  'receiver/wrangler.jsonc','LICENSE'
];
const files={};
for(const name of names){
  const output=name.replace(/^setup\//,'');
  const content=await read(name);
  files[output]=name.endsWith('.cmd')?content.replace(/\n/g,'\r\n'):content;
}
files['.gitignore']='*\n';
await mkdir(resolve(root,'setup'),{recursive:true});
await generate('setup/kit.generated.json',JSON.stringify(files)+'\n');
