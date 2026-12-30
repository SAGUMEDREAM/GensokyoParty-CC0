// SPDX-License-Identifier: CC0-1.0
const {chromium}=require('D:/BtSoft/pm2/18.6.0/node_modules/@playwright/cli/node_modules/playwright');
const fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict'),{execFileSync}=require('node:child_process');
const folder=path.resolve(process.argv[2]||'planning/evidence/StageV21/native-first');
const delay=ms=>new Promise(r=>setTimeout(r,ms));
const state=()=>{try{return JSON.parse(fs.readFileSync(path.join(folder,'status.json'),'utf8'))}catch{return null}};
async function control(cmd){const file=path.join(folder,'control.txt');while(fs.existsSync(file))await delay(100);fs.writeFileSync(file,cmd);for(let i=0;i<100&&fs.existsSync(file);i++)await delay(100);assert(!fs.existsSync(file),'native control consumed');await delay(300)}
(async()=>{
 const browser=await chromium.launch({executablePath:'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe',headless:true,args:['--disable-gpu']});
 const android=process.argv.includes('--android')?await chromium.connectOverCDP('http://127.0.0.1:9222'):null;
 const base=android?'http://10.180.174.10:8181/':'http://127.0.0.1:8181/';
 const devicePage=android?android.contexts().flatMap(c=>c.pages()).find(p=>p.url().startsWith(base)):null;
 if(android)assert(devicePage,'user-opened stage page on real Android');
 const touch=devicePage?await devicePage.context().newCDPSession(devicePage):null;
 async function click(p,button){if(p!==devicePage)return button.click({timeout:2000});await button.scrollIntoViewIfNeeded();const b=await button.boundingBox();assert(b,'visible Android touch target');await touch.send('Input.dispatchTouchEvent',{type:'touchStart',touchPoints:[{x:b.x+b.width/2,y:b.y+b.height/2}]});await delay(80);await touch.send('Input.dispatchTouchEvent',{type:'touchEnd',touchPoints:[]});}
 const pages=[],errors=[],logs=[];let lastRequest=null;
 for(let i=0;i<4;i++){let p;if(i===0&&devicePage)p=devicePage;else{const ctx=await browser.newContext({viewport:{width:360,height:640},isMobile:true,hasTouch:true});p=await ctx.newPage()}p.on('pageerror',e=>errors.push(e.message));p.on('dialog',d=>d.accept());p.on('request',r=>{if(r.url().endsWith('/api/action'))lastRequest={page:p,body:JSON.parse(r.postData())}});pages.push(p)}
 if(devicePage)fs.writeFileSync(path.join(folder,'android-device.json'),JSON.stringify(await devicePage.evaluate(()=>({userAgent:navigator.userAgent,url:location.href,screen:{width:screen.width,height:screen.height,dpr:devicePixelRatio},touchPoints:navigator.maxTouchPoints})),null,2));
 async function claim(){const codes=fs.readFileSync(process.env.USERPROFILE + '/AppData/LocalLow/DefaultCompany/GensokyoParty/stage-seat-codes.txt','utf8').match(/[A-F0-9]{8}/g);assert.equal(codes.length,4);for(let i=0;i<4;i++){await pages[i].goto(base);await pages[i].evaluate(()=>{localStorage.removeItem('gp-stage-token')});await pages[i].reload();await pages[i].locator('#code').fill(codes[i]);await click(pages[i],pages[i].locator('#join'));await pages[i].locator('#game').waitFor({state:'visible'});await click(pages[i],pages[i].getByRole('button',{name:'准备',exact:true}))}await delay(650)}
 async function snap(name,p=0){await pages[p].screenshot({path:path.join(folder,name+'-phone.png'),fullPage:true});if(p===0&&devicePage){const out=fs.openSync(path.join(folder,name+'-android-screen.png'),'w');try{execFileSync('E:/UnityEditor/6000.3.29f1/Editor/Data/PlaybackEngines/AndroidPlayer/SDK/platform-tools/adb.exe',['-s','d905871b','exec-out','screencap','-p'],{stdio:['ignore',out,'pipe']})}finally{fs.closeSync(out)}}await control('capture:'+name)}
 async function play(mode,stopDelivery=false){const seen=new Set();let last='',count=0,start=Date.now();while(Date.now()-start<240000){let s=state();if(s?.finished)break;if(stopDelivery&&s?.deliveries>0)break;let found=false;for(let i=0;i<4;i++){
  const v=await pages[i].evaluate(()=>pending?null:view);if(!v||!v.started||v.busy||!v.actions.length||v.finished)continue;
  assert(v.seats.every(p=>!('hand' in p)),'other hands absent');let choice;
  if(mode==='normal'){choice=v.actions.find(a=>a.id==='barrier')||v.actions.find(a=>a.id.startsWith('demand:'))||v.actions.find(a=>a.id==='job:1')||v.actions.find(a=>a.id==='license')||v.actions.find(a=>a.id.startsWith('invest:'))||v.actions.find(a=>a.id==='short')||v.actions.find(a=>a.id==='buy')||v.actions.find(a=>a.id==='upgrade')||v.actions.find(a=>a.id==='youmu')||v.actions.find(a=>a.id==='reimu')||v.actions.find(a=>a.id==='roll')||v.actions.find(a=>a.id==='dice')||v.actions[0];}
  else {choice=v.actions.find(a=>a.id==='upgrade'&&v.seat===0)||(v.seat===1?v.actions.find(a=>a.id==='demand:0'):null)||v.actions.find(a=>a.id===(mode==='barrier'?'barrier':'pay'))||v.actions.find(a=>a.id==='roll')||v.actions.find(a=>a.id==='dice')||v.actions.find(a=>a.id==='main')||v.actions.find(a=>a.id==='pass')||v.actions[0];}
  const key=v.decisionId+'|'+choice.id;last=key;
  if(!seen.has(v.phase)){seen.add(v.phase);await snap(mode+'-'+v.phase,i)}
  logs.push({mode,seat:i,round:v.round,phase:v.phase,action:choice.id,cash:v.seats.map(p=>p.cash),message:v.message});
  const button=pages[i].getByRole('button',{name:choice.label,exact:true});if(await button.count()&&await button.isEnabled()){try{await click(pages[i],button)}catch(e){if(e.name==='TimeoutError')continue;throw e}}else continue;
  count++;found=true;await delay(80);break;
 }if(!found)await delay(120)}
 const result=state();assert(stopDelivery?result.deliveries>0:result.finished,'native completes '+mode);await delay(700);await snap(mode+'-result');return{...result,inputs:count,elapsedMs:Date.now()-start};}
 try{
 if(process.argv.includes('--deliveries-only')){
  const summaries={};
  for(const kind of ['heat','flower']){await control('restart');await claim();await control('scenario:'+kind);summaries[kind]=await play(kind,true);}
  assert.equal(errors.length,0,'browser console');fs.writeFileSync(path.join(folder,'delivery-summary.json'),JSON.stringify(summaries,null,2));console.log('Both native commission deliveries PASS');await control('restart');return;
 }
 await claim();await snap('01-lobby');await control('start');const normal=await play('normal');
 assert(normal.tolls>0&&normal.purchases>0&&normal.attacks>0&&normal.defenses>0,'integrated economy and attack');
 await pages[0].reload();await pages[0].locator('#game').waitFor({state:'visible'});assert.match(await pages[0].locator('#identity').textContent(),/A 席/);
 if(lastRequest){const r=await lastRequest.page.evaluate(async cmd=>{const res=await fetch('/api/action',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(cmd)});return res.json()},lastRequest.body);assert(r.retry,'request retry cached');}
 const summaries={normal};fs.writeFileSync(path.join(folder,'browser-summary.json'),JSON.stringify(summaries,null,2));
 for(const mode of ['barrier','pay']){await control('restart');await claim();await control('scenario:economy');summaries[mode]=await play(mode);assert.equal(summaries[mode].ranks[mode==='barrier'?0:1],1);fs.writeFileSync(path.join(folder,'browser-summary.json'),JSON.stringify(summaries,null,2));}
 await control('restart');await claim();await control('scenario:last');summaries.last=await play('last');assert.equal(summaries.last.ranks[1],1);assert.equal(summaries.last.cash[1],40);assert.match(summaries.last.message,/最后存活者获胜/);
 await control('restart');await claim();await control('scenario:route');await delay(700);await snap('route-compare');let v=await pages[0].evaluate(()=>view);await click(pages[0],pages[0].getByRole('button',{name:v.actions.find(a=>a.id==='short').label,exact:true}));await delay(1000);v=await pages[0].evaluate(()=>view);await click(pages[0],pages[0].getByRole('button',{name:v.actions.find(a=>a.id==='license').label,exact:true}));await delay(1000);assert.equal(state().cash[0],118);await snap('route-buy-contribution');
 for(const kind of ['heat','flower']){await control('restart');await claim();await control('scenario:'+kind);summaries[kind]=await play(kind,true);}
 assert.equal(errors.length,0,'browser console');fs.writeFileSync(path.join(folder,'browser-actions.json'),JSON.stringify(logs,null,2));fs.writeFileSync(path.join(folder,'browser-summary.json'),JSON.stringify(summaries,null,2));console.log(JSON.stringify(summaries,null,2));await control('restart');await snap('ready-for-producer');
 }finally{fs.writeFileSync(path.join(folder,'browser-actions.json'),JSON.stringify(logs,null,2));fs.writeFileSync(path.join(folder,'browser-errors.json'),JSON.stringify(errors,null,2));await browser.close();if(android)await android.close()}
})().catch(e=>{console.error(e);process.exit(1)});
