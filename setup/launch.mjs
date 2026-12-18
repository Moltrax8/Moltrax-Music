import { readFile, access } from 'node:fs/promises';
import { spawnSync } from 'node:child_process';
import { randomBytes } from 'node:crypto';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';
import * as readline from 'node:readline/promises';

const root=dirname(fileURLToPath(import.meta.url));
const runner=join(root,'node_modules','wrangler','bin','wrangler.js');
const config='receiver/wrangler.local.json';
export function settings(data) {
  // All names and addresses come from the installed app's export.
  if (!/^moltrax-music-[0-9a-f]{12}$/.test(data?.name) || data?.main!=='worker.mjs' ||
      !/^[a-f0-9]{64}$/i.test(data?.vars?.MUSIC_KEY_SHA256) ||
      data.workers_dev!==true || data.routes || data.route || data.build || data.account_id)
    throw Error('Export a fresh receiver folder in the Windows app.');
  const site=new URL(data.vars.SITE_ORIGIN);
  if (site.protocol!=='https:' || site.port || site.origin!==data.vars.SITE_ORIGIN || site.hostname.includes('*'))
    throw Error('Use an HTTPS website address without a path.');
  return { name:data.name, site:site.origin };
}

export function safeEnvironment(env,profile) {
  const allow=/^(PATH|PATHEXT|SYSTEMROOT|SYSTEMDRIVE|COMSPEC|TEMP|TMP|WINDIR|APPDATA|LOCALAPPDATA|PROGRAMDATA|PROGRAMFILES|PROGRAMFILES\(X86\)|HOME|USERPROFILE|HOMEDRIVE|HOMEPATH|USER|USERNAME|LANG|LC_ALL|TERM|PROCESSOR_ARCHITECTURE|NUMBER_OF_PROCESSORS|XDG_CONFIG_HOME|XDG_RUNTIME_DIR|DBUS_SESSION_BUS_ADDRESS)$/i;
  return {
    ...Object.fromEntries(Object.entries(env).filter(([key])=>allow.test(key))),
    CLOUDFLARE_AUTH_PROFILE:profile, WRANGLER_SEND_METRICS:'false',
    WRANGLER_LOAD_DEV_VARS_FROM_DOT_ENV:'false',NO_COLOR:'1', BROWSER:'none'
  };
}

export function receiverUrl(output,name){
  const candidates=output.match(/https:\/\/[A-Za-z0-9-]+\.[A-Za-z0-9-]+\.workers\.dev\b/g)||[];
  return candidates.find(value=>new URL(value).hostname.split('.')[0]===name);
}

async function run(){
  const [major,minor]=process.versions.node.split('.').map(Number);
  if (major<22 || major===22 && minor<12)throw Error('Install Node.js 24 LTS from https://nodejs.org/ first.');
  const {name,site}=settings(JSON.parse(await readFile(join(root,config),'utf8')));
  console.log('\nMoltrax Music\n');
  console.log('Website       '+site);
  console.log('Cloudflare    '+name+'  (Worker and one Durable Object)');
  console.log('\nSetup downloads the pinned Wrangler tools and deploys to your Cloudflare account.');
  console.log('Use your own account. Review the requested permissions before approving.');
  console.log('The feed will be public. Music sharing starts only when you confirm in the Windows app.');
  const prompt=readline.createInterface({input:process.stdin,output:process.stdout});
  let reply='';
  try{reply=await prompt.question('\nInstall or update this receiver? [y/N] ');}
  finally{prompt.close();}
  if(!/^y(es)?$/i.test(reply.trim()))return;
  const profile='music-'+randomBytes(10).toString('hex');
  const env=safeEnvironment(process.env,profile);
  const node=(file,args,capture=false)=>{
    const res=spawnSync(process.execPath,[file,...args],{cwd:root,env,encoding:'utf8',
      stdio:capture?['ignore','pipe','pipe']:'inherit',shell:false,windowsHide:false});
    if(res.error)throw res.error;
    return res;
  };
  const npm=join(dirname(process.execPath),'node_modules','npm','bin','npm-cli.js');
  try {await access(npm);}catch{throw Error('Install Node.js 24 LTS for Windows with npm included, then retry.');}
  console.log('Installing the receiver tools…');
  if(node(npm,['ci','--ignore-scripts','--include=optional','--no-audit','--no-fund']).status!==0)
    throw Error('Tool download failed. Check your connection and retry.');
  const cli=(...args)=>node(runner,args);
  if(cli('deploy','--dry-run','--config',config).status!==0)throw Error('The local Worker build did not pass.');
  console.log('\nUse the Cloudflare verification address and temporary code shown next. Setup will not launch a browser.');
  let deployed;
  let signedIn=false;
  try {
    const auth=cli('login','--device','--browser=false','--use-keyring',
      '--scopes','account:read','user:read','workers_scripts:write');
    if(auth.status!==0)throw Error('Sign-in failed or expired. Run Setup.cmd again when ready.');
    signedIn=true;
    console.log('Publishing to your Cloudflare account…');
    deployed=node(runner,['deploy','--config',config,'--keep-vars'],true);
    if(deployed.status!==0){
      console.error((deployed.stderr||'').replace(/[0-9a-f]{64}/ig,'[fingerprint]').slice(-1600));
      throw Error('Check Workers & Pages in Cloudflare. Set up a workers.dev subdomain if needed, then retry.');
    }
  } finally {
    if(signedIn && cli('logout').status!==0)
      console.warn('Review the application authorization in Cloudflare. The temporary Wrangler profile could not sign out.');
  }
  const url=receiverUrl(deployed.stdout,name);
  console.log('\nReceiver deployed. Paste the following address into Moltrax Music and choose Connect and share.\n');
  if(url)console.log('  '+url+'\n');
  else console.log('  Copy the workers.dev address of '+name+' in Cloudflare > Workers & Pages.\n');
}

if (process.argv[1] && pathToFileURL(resolve(process.argv[1])).href===import.meta.url)
  run().catch(error=>{console.error('\n'+error.message);process.exitCode=1;});
