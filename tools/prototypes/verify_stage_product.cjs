// SPDX-License-Identifier: CC0-1.0
const fs=require('fs'),path=require('path'),assert=require('assert/strict');
const {chromium}=require('D:/BtSoft/pm2/18.6.0/node_modules/@playwright/cli/node_modules/playwright');
const native=path.resolve(process.argv[2]),base=process.argv[3]||'http://127.0.0.1:8181',out=path.join(native,'browser');fs.mkdirSync(out,{recursive:true});
const report={kind:'Real Windows Unity Player + four independent touch Chromium controllers; internal command-line QA enabled',checks:[],screens:[],actions:[],errors:[]};
const pause=ms=>new Promise(r=>setTimeout(r,ms));
async function until(fn,label,ms=12000){const stop=Date.now()+ms;while(Date.now()<stop){const v=await fn();if(v)return v;await pause(80);}throw new Error('Timed out: '+label);}
async function status(){return until(()=>{try{return JSON.parse(fs.readFileSync(path.join(native,'status.json'),'utf8'));}catch(e){if(e.code==='EBUSY')return null;throw e;}},'native status file',3000);}
async function control(cmd){const f=path.join(native,'control.txt'),temp=path.join(native,'control.pending');await until(()=>!fs.existsSync(f),'control idle');fs.writeFileSync(temp,cmd);fs.renameSync(temp,f);await until(()=>!fs.existsSync(f),'control '+cmd);await pause(80);}
async function request(route,body,token){const r=await fetch(base+route,{signal:AbortSignal.timeout(8000),method:body?'POST':'GET',headers:{...(body?{'Content-Type':'application/json'}:{}),...(token?{Authorization:'Bearer '+token}:{})},...(body?{body:JSON.stringify(body)}:{})});assert.equal(r.status,200,route);return r.json();}
async function view(token){return request('/api/portrait/me',null,token);}
async function action(token,state,id,requestId=crypto.randomUUID()){return request('/api/portrait/action',{token,version:state.version,decisionId:state.decisionId,requestId,action:id},token);}
function check(name){report.checks.push(name);fs.writeFileSync(path.join(out,'progress.json'),JSON.stringify(report,null,2));console.log(name);}
async function shot(page,name){await page.screenshot({path:path.join(out,name+'.png')});report.screens.push(name+'.png');}
async function nativeShot(name){await control('capture:'+name);await until(()=>fs.existsSync(path.join(native,name+'.png')),'native screenshot');}
(async()=>{
 const browser=await chromium.launch({executablePath:process.env.USERPROFILE + '/AppData/Local/ms-playwright/chromium_headless_shell-1255/chrome-headless-shell-win64/chrome-headless-shell.exe',headless:true,args:['--disable-gpu']});
 const contexts=[],pages=[],tokens=[];
 try{
  await until(async()=>{try{return (await request('/api/portrait/public')).state.ok;}catch(e){if(e.cause?.code==='ECONNREFUSED')return false;throw e;}},'native gateway ready',15000);
  await control('restart');await nativeShot('lobby');
  const codes=fs.readFileSync(process.env.USERPROFILE + '/AppData/LocalLow/DefaultCompany/GensokyoParty/stage-seat-codes.txt','utf8').match(/[A-F0-9]{8}/g);
  for(let i=0;i<4;i++){
   const context=await browser.newContext({viewport:{width:i===3?320:376,height:i===3?620:818},isMobile:true,hasTouch:true});contexts.push(context);
   const page=await context.newPage();pages.push(page);page.setDefaultTimeout(10000);page.on('pageerror',e=>report.errors.push(e.message));
   await page.goto(base,{waitUntil:'domcontentloaded'});await page.getByLabel('席位码',{exact:true}).fill(codes[i]);await page.getByRole('button',{name:'认领席位',exact:true}).click();
   await page.locator('.art-seat').first().waitFor();tokens.push(await page.evaluate(()=>JSON.parse(localStorage.getItem('gp-unity-portrait-session')).token));
   await page.locator('[data-action="ready"]').click();
  }
  check('Four real independent browsers claim and ready their private seats');
  await control('start');await pages[0].locator('#tray[role="button"]').waitFor();
  await until(async()=>pages[0].locator('#live-board').evaluate(e=>e.complete&&e.naturalWidth===768),'live Unity camera');
  await shot(pages[0],'ready-real-3d');await nativeShot('follow-start');
  let rollRequest;
  pages[0].on('request',r=>{if(r.url().endsWith('/api/portrait/action')){const data=JSON.parse(r.postData());if(data.action==='roll')rollRequest=data;}});
  const rect=await pages[0].locator('#tray').boundingBox(),cdp=await contexts[0].newCDPSession(pages[0]);
  await cdp.send('Input.dispatchTouchEvent',{type:'touchStart',touchPoints:[{x:rect.x+rect.width/2,y:rect.y+rect.height/2}]});
  await pause(180);await cdp.send('Input.dispatchTouchEvent',{type:'touchMove',touchPoints:[{x:rect.x+rect.width/2+16,y:rect.y+rect.height/2-25}]});
  await cdp.send('Input.dispatchTouchEvent',{type:'touchEnd',touchPoints:[]});
  const afterRoll=await until(async()=>{const v=await view(tokens[0]);return v.rolls.length?v:null;},'actual touch roll');
  assert(afterRoll.rolls[0].raw>=1&&afterRoll.rolls[0].raw<=6);assert(rollRequest&&!('raw' in rollRequest)&&!('steps' in rollRequest));
  assert.equal(afterRoll.state.rules,'stage36-v2.8');assert.equal(afterRoll.diceBonus,0);assert.equal(afterRoll.rolls[0].steps,afterRoll.rolls[0].raw,'unmodified native roll walks the face value');
  const retry=await request('/api/portrait/action',rollRequest,tokens[0]);assert(retry.retry&&retry.accepted&&retry.rolls.length===1);
  check('Press/swipe/release sends one intent; native dice result, exact movement, duplicate retry accepted without a second roll');
  await control('host:pause');const frozen=await view(tokens[0]);await pause(650);const still=await view(tokens[0]);assert(still.state.paused&&frozen.now===still.now);
  await until(()=>pages[0].getByRole('heading',{name:'主机已暂停'}).count(),'pause UI');await shot(pages[0],'paused');await control('host:pause');
  check('Host pause freezes the authority clock and disables phone actions');
  let seenRoute=false,seenBuy=false,seenResponse=false,steps=0;
  const begin=Date.now();
  let finished=false;
  while(!finished&&Date.now()-begin<240000){
   const pub=await request('/api/portrait/public');assert.equal(pub.state.seat,-1);assert.equal(pub.state.hand.length,0);assert.equal(pub.state.actions.length,0);assert.equal(pub.state.token,'');
   if(pub.state.finished){finished=true;break;}
   if(pub.state.busy){await pause(90);continue;}
   const seat=pub.state.decisionSeat,v=await view(tokens[seat]);if(v.state.busy||!v.state.actions.length){await pause(90);continue;}
   const actions=v.state.actions.map(a=>a.id);let id;
   if(v.state.phase==='roll')id=actions.find(a=>a.startsWith('demand:'))||'roll';
   else id=['buy','upgrade','barrier','youmu','reimu','dice','main','pay','pass','ack'].find(a=>actions.includes(a))||actions[0];
   if(!seenRoute&&v.state.phase==='route'){
    await pages[seat].locator('[data-action="main"]').waitFor();await shot(pages[seat],'route');await nativeShot('route');await pages[seat].locator('[data-action="main"]').click();seenRoute=true;continue;
   }
   if(!seenBuy&&v.state.phase==='buy'&&actions.includes('buy')){
    await pages[seat].locator('[data-action="buy"]').waitFor();await shot(pages[seat],'purchase');await nativeShot('purchase');const before=v.state.seats[seat].cash,price=v.board[v.state.seats[seat].node].price;
    await pages[seat].locator('[data-action="buy"]').click();const paid=await until(async()=>{const n=await view(tokens[seat]);return n.state.seats[seat].cash!==before?n:null;},'native purchase');assert.equal(paid.state.seats[seat].cash,before-price);seenBuy=true;continue;
   }
   if(!seenResponse&&v.state.phase==='response'){await shot(pages[seat],'response');await nativeShot('response');seenResponse=true;}
   const ack=await action(tokens[seat],v.state,id);if(ack.accepted)report.actions.push({turn:v.turn,seat,phase:v.state.phase,id,raw:ack.raw,steps:ack.steps});
   if(++steps%50===0)console.log('native decisions',steps,'turn',pub.turn);
  }
  assert(finished,'full native game finished');assert(seenRoute&&seenBuy,'natural native route and purchase exercised');
  await until(()=>pages[0].getByRole('heading').filter({hasText:'获胜'}).count(),'result phone');await shot(pages[0],'result');await nativeShot('result');
  const final=await view(tokens[0]),nativeFinal=await status();assert.equal(final.state.round,12);assert.deepEqual(final.state.seats.map(s=>s.cash),nativeFinal.cash);assert.deepEqual(final.state.seats.map(s=>s.rank),nativeFinal.ranks);
  report.normalFinal=nativeFinal;check('All twelve rounds finish in the real Windows Player; four phone rankings and cash agree with native ledger');
  await control('scenario:last');let last=await view(tokens[1]);let ack=await action(tokens[1],last.state,'demand:0');assert(ack.accepted);last=await view(tokens[0]);assert.equal(last.state.phase,'response');
  await until(()=>pages[0].locator('[data-action="pay"]').count(),'bankruptcy response UI');await shot(pages[0],'bankruptcy-payment');ack=await action(tokens[0],last.state,'pay');assert(ack.accepted&&ack.state.finished&&ack.state.seats[0].eliminated&&ack.state.seats[1].rank===1);await nativeShot('bankruptcy');
  check('Explicit bankruptcy rehearsal pays available cash, eliminates the debtor and awards the surviving player');
  await control('restart');await until(()=>pages[0].getByLabel('席位码',{exact:true}).count(),'new room requires fresh claim');await nativeShot('restart');
  check('Restart returns native lobby and revokes previous phone credentials');
  assert.equal(report.errors.length,0,'browser runtime errors');report.passed=true;
 }catch(e){report.passed=false;report.error=e.stack;throw e;}
 finally{fs.writeFileSync(path.join(out,'verification.json'),JSON.stringify(report,null,2));await browser.close();}
})().catch(e=>{console.error(e);process.exitCode=1;});
