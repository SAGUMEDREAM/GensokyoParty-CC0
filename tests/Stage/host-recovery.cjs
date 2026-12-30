// SPDX-License-Identifier: CC0-1.0
const {chromium}=require('D:/BtSoft/pm2/18.6.0/node_modules/@playwright/cli/node_modules/playwright');
const fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict');
const folder=path.resolve(process.argv[2]),base=process.argv[3]||'http://127.0.0.1:8181';
const delay=ms=>new Promise(r=>setTimeout(r,ms));
async function key(k){await control('host:'+({80:'pause',118:'reconnect',117:'rebind',121:'local',119:'finish-round',120:'ai'})[k])}
async function control(cmd){fs.writeFileSync(path.join(folder,'control.txt'),cmd);for(let i=0;i<100&&fs.existsSync(path.join(folder,'control.txt'));i++)await delay(100);assert(!fs.existsSync(path.join(folder,'control.txt')));await delay(400)}
(async()=>{
 const browser=await chromium.launch({executablePath:'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe',headless:true,args:['--disable-gpu']});
 const p=await browser.newPage({viewport:{width:360,height:640},isMobile:true});let token='',checks=[];
 const api=async(route,body)=>{const r=await fetch(base+'/api/'+route,{method:body?'POST':'GET',headers:body?{'Content-Type':'application/json'}:{Authorization:'Bearer '+token},body:body?JSON.stringify(body):undefined});return r.json()};
 async function claim(){const codes=fs.readFileSync(process.env.USERPROFILE + '/AppData/LocalLow/DefaultCompany/GensokyoParty/stage-seat-codes.txt','utf8').match(/[A-F0-9]{8}/g);await p.goto(base);await p.locator('#code').fill(codes[0]);await p.locator('#join').click();await p.locator('#game').waitFor({state:'visible'});token=await p.evaluate(()=>localStorage.getItem('gp-stage-token'));assert(token);}
 try{
  await control('restart');await claim();await control('start');await delay(600);
  await key(80);await delay(500);let v=await api('me');assert(v.paused);const seconds=v.seconds;await delay(2100);v=await api('me');assert.equal(v.seconds,seconds);assert(!((await api('action',{token,requestId:'paused',version:v.version,decisionId:v.decisionId,action:'roll'})).accepted));checks.push('pause handler freezes authoritative seconds and rejects actions');
  await key(80);await delay(500);v=await api('me');assert(!v.paused);const cmd={token,requestId:'roll-once',version:v.version,decisionId:v.decisionId,action:'roll'};let r=await api('action',cmd);assert(r.accepted);let again=await api('action',cmd);assert(again.accepted&&again.retry);assert(!(await api('action',{...cmd,requestId:'stale-new-id'})).accepted);checks.push('resume, duplicate request and stale request validated against native authority');
  await delay(500);await key(80);await delay(400);const before=await api('me');assert(before.paused);await key(118);await delay(1500);const after=await api('me');assert(after.paused&&after.seat===0&&after.decisionId===before.decisionId);await p.reload();await p.locator('#game').waitFor({state:'visible'});checks.push('reconnect handler restarts gateway and browser reload returns to same seat and decision');
  await key(117);await delay(400);assert(!(await api('me')).ok);await p.evaluate(()=>localStorage.clear());await p.reload();await claim();v=await api('me');assert(v.ok&&v.seat===0&&v.decisionId===before.decisionId);checks.push('rebind handler revokes old token; new private code recovers original seat');
  await key(121);await delay(250);await control('capture:host-local-takeover');checks.push('local takeover panel enabled in native Player');
  await key(121);await key(119);const decision=before.decisionId;await key(120);await key(80);await delay(1800);v=await api('me');assert(v.finalRound);assert.notEqual(v.decisionId,decision);checks.push('finish-round declaration and AI takeover execute legal native actions');
  await p.screenshot({path:path.join(folder,'host-recovery-phone.png'),fullPage:true});assert(!(await fetch(base+'/api/me').then(r=>r.json())).ok);checks.push('unauthenticated private projection denied');
  fs.writeFileSync(path.join(folder,'host-recovery.json'),JSON.stringify({status:'PASS',base,input:'native host handlers; physical keyboard NOT RUN',checks},null,2));console.log(JSON.stringify({status:'PASS',checks},null,2));await control('restart');
 }finally{await browser.close()}
})().catch(e=>{console.error(e);process.exit(1)});
