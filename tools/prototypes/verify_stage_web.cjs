// SPDX-License-Identifier: CC0-1.0
const fs=require('fs'),path=require('path'),assert=require('assert/strict'),crypto=require('crypto'),zlib=require('zlib');
const runtime='E:/CodexData/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules';
const browserTemp='E:/CodexData/browser-runtime/tmp';fs.mkdirSync(browserTemp,{recursive:true});process.env.TEMP=process.env.TMP=browserTemp;
process.env.PLAYWRIGHT_BROWSERS_PATH='E:/CodexData/browser-runtime/browsers';
const {chromium}=require('D:/BtSoft/pm2/18.6.0/node_modules/@playwright/cli/node_modules/playwright');
const {PNG}=require(path.join(runtime,'pngjs'));
const config=JSON.parse(fs.readFileSync('E:/CodexData/browser-runtime/playwright.config.json','utf8'));
assert.equal(config.browser.browserName,'chromium');assert.equal(config.browser.launchOptions.chromiumSandbox,true);
assert(config.browser.launchOptions.executablePath.startsWith('E:/'));assert(!JSON.stringify(config).toLowerCase().includes('msedge'));
const native=path.resolve(process.argv[2]||'planning/evidence/W01-W02/native');
const out=path.resolve(process.argv[3]||'planning/evidence/W01-W02/browser');fs.mkdirSync(out,{recursive:true});
const report={kind:'Actual Unity WASM canvas + isolated Windows Player; Chromium touch emulation, not physical phones',checks:[],screens:[],actions:[],errors:[],expectedNetworkErrors:[],warnings:[],resources:[],videos:[],imageStreamRequests:[]};
report.scope=process.env.GP_WEB_MATRIX_ONLY==='1'?'Closed loop, UI matrix, controls and recovery supplement; full twelve-round evidence is in browser-r3 and browser-r3-final':'Full match and selected additional checks';
const offlineContexts=new WeakSet();
const resourceReads=[];
const capturedCommands=[];
const sleep=ms=>new Promise(r=>setTimeout(r,ms));
async function until(fn,label,ms=20000){const stop=Date.now()+ms;while(Date.now()<stop){const v=await fn();if(v)return v;await sleep(100);}throw new Error('Timed out: '+label);}
async function status(){return until(()=>{try{return JSON.parse(fs.readFileSync(path.join(native,'status.json'),'utf8'));}catch(e){if(['EBUSY','EACCES','ENOENT'].includes(e.code)||e instanceof SyntaxError)return null;throw e;}},'native status');}
async function control(command){const file=path.join(native,'control.txt');await until(()=>!fs.existsSync(file),'native control idle');const temp=path.join(native,'control.pending');fs.writeFileSync(temp,command);fs.renameSync(temp,file);await until(()=>!fs.existsSync(file),'native control '+command);await sleep(120);}
let base;
async function request(route,body,token){const res=await fetch(base+route,{signal:AbortSignal.timeout(8000),method:body?'POST':'GET',headers:{...(body?{'Content-Type':'application/json'}:{}),...(token?{Authorization:'Bearer '+token}:{})},...(body?{body:JSON.stringify(body)}:{})});assert.equal(res.status,200,route);return res.json();}
const view=token=>request(token?'/api/web/me':'/api/web/public',null,token);
const command=(v,token,action)=>({token,action,version:v.state.version,decisionId:v.state.decisionId,sessionId:v.state.sessionId,protocol:v.protocol,resources:v.resources,rules:v.state.rules,requestId:crypto.randomUUID()});
async function apiAction(token,action){const v=await view(token);const cmd=command(v,token,action);const result=await request('/api/web/action',cmd,token);assert(result.accepted,result.error);return result;}
async function proof(page){return page.evaluate(()=>window.gpStageProof||null);}
async function press(page,id,ms=12000){
 const b=await until(async()=>{const p=await proof(page);return p?.buttons.find(b=>b.name==='Action:'+id&&b.enabled);},'enabled canvas button '+id,ms);
 const p=await proof(page),viewport=page.viewportSize();
 assert(b.visible!==false,'button visible through Canvas clip: '+id);
 await sleep(350);await page.touchscreen.tap((b.x+b.w/2)*viewport.width/p.width,(b.y+b.h/2)*viewport.height/p.height);await sleep(180);
}
async function screenshot(page,name,required=[]){
 const p=await proof(page),viewport=page.viewportSize();
 for(const id of required){const b=p.buttons.find(b=>b.name==='Action:'+id);assert(b,id+' present');assert(b.x>=-1&&b.y>=-1&&b.x+b.w<=p.width+1&&b.y+b.h<=p.height+1,id+' fits');assert(b.h*viewport.height/p.height>=47,id+' touch height');}
 const file=path.join(out,name+'.png');await page.screenshot({path:file});
 const png=PNG.sync.read(fs.readFileSync(file)),colors=new Set();let opaque=0;
 for(let y=Math.floor(png.height*.3);y<Math.floor(png.height*.65);y+=5)for(let x=6;x<png.width-6;x+=5){const i=(y*png.width+x)*4;colors.add(png.data[i]+','+png.data[i+1]+','+png.data[i+2]);if(png.data[i+3]>200)opaque++;}
 assert(colors.size>60&&opaque>300,'nonblank rendered scene '+name);
 if(process.env.GP_WEB_LAYOUT_SKIP!=='1')assert.deepEqual(p.overflow||[],[],'Canvas text overflow: '+name);
 report.screens.push({name,viewport,frame:p.frame,seat:p.seat,phase:p.phase,colors:colors.size,frameP50Ms:p.frameP50Ms,frameP95Ms:p.frameP95Ms,required});
 fs.writeFileSync(path.join(out,name+'-ui.json'),JSON.stringify(p,null,2));
}
async function nativeShot(name){await control('capture:'+name);await until(()=>fs.existsSync(path.join(native,name+'.png')),'native screenshot '+name);}
async function lotShot(name,level){
 await control('lot:N01');await sleep(850);await nativeShot(name);
 await control('board:'+name);
 const board=await until(()=>{try{return JSON.parse(fs.readFileSync(path.join(native,name+'-board.json')));}catch{return null;}},name);
 assert.equal(board.levels[2],level);
 assert.equal(board.estates.length,board.owners.filter(o=>o>=0).length);
 for(const [i,id] of board.ids.entries()){
  const found=board.estates.filter(s=>s.startsWith(`Property estate ${id} `));
  assert.equal(found.length,board.owners[i]<0?0:1);
  if(found.length)assert(found[0].endsWith('level '+board.levels[i]));
 }
 report.checks.push({check:name,level,estates:board.estates});
 await control('follow');
}
async function settled(page,phase){let stable=0;return until(async()=>{const current=await view(),p=await proof(page);if(p?.version>=current.state.version&&p.phase===phase&&current.state.phase===phase&&!current.state.busy&&!p.busy&&!p.animating){if(!stable)stable=Date.now();if(Date.now()-stable>=200)return p;}else stable=0;return null;},'settled Canvas and authority '+phase);}
async function matrix(pages,tokens){
 const sizes=[{width:376,height:818},{width:360,height:740},{width:320,height:720},{width:320,height:620}];
 if(process.env.GP_ART_REVIEW)sizes.unshift({width:818,height:376},{width:844,height:390},{width:740,height:360});
 for(const viewport of sizes){
  for(const page of pages)await page.setViewportSize(viewport);
  const prefix=viewport.width+'x'+viewport.height;
  await control('scenario:heat');await settled(pages[0],'roll');
  await screenshot(pages[0],prefix+'-rehearsal-roll',['intent:roll','private']);await screenshot(pages[1],prefix+'-rehearsal-waiting',['private']);
  await control('scenario:route');await settled(pages[0],'route');
  await press(pages[0],'preview:short');await screenshot(pages[0],prefix+'-rehearsal-route',['preview:main','preview:short','intent:route-confirm']);
  await press(pages[0],'intent:route-confirm');await settled(pages[0],'buy');
  const buy=await until(async()=>{const v=await view(tokens[0]);return !v.state.busy&&v.decisions.some(q=>q.action==='license')?v:null;},'actual actionable license quote'),license=buy.decisions.find(q=>q.action==='license');
  await screenshot(pages[0],prefix+'-rehearsal-buy',['intent:buy','intent:license','intent:pass']);
  await press(pages[0],'intent:license');await until(async()=>{const v=await view(tokens[0]);return v.state.phase!=='buy';},'license accepted');
  const bought=await view(tokens[0]);assert.equal(bought.board[license.node].owner,0);assert.equal(bought.state.seats[0].power,buy.state.seats[0].power-license.power);
  await control('scenario:economy');await settled(pages[0],'upgrade');await press(pages[0],'intent:upgrade');
  const upgraded=await until(async()=>{const v=await view();return v.state.phase==='roll'&&!v.state.busy&&v.state.active===1?v:null;},'expansion then B');
  const upgradedProperty=upgraded.board.find(n=>n.id==='13');assert.equal(upgradedProperty.owner,0);assert.equal(upgradedProperty.level,2);
  await settled(pages[0],'roll');await screenshot(pages[0],prefix+'-upgraded-estate');
  const attack=await apiAction(tokens[1],'demand:0'),deadline=attack.deadline;await settled(pages[0],'response');
  const bill=(await view(tokens[0])).decisions.find(q=>q.action==='barrier');assert(bill);
  await screenshot(pages[0],prefix+'-rehearsal-response',['intent:barrier','intent:pay']);
  const p=await proof(pages[0]);assert(p.seconds<=6&&p.seconds>0);await press(pages[0],'intent:barrier');
  const response=await until(async()=>{const v=await view(tokens[0]);return v.state.phase!=='response'?v:null;},'barrier response');
  assert.equal(response.state.seats[0].cash,bill.bill.after);assert.equal(response.board.find(n=>n.id==='13').owner,0);
  report.checks.push({check:'Actual property upgrade reaches authoritative Lv.2, upgraded estate rendered; route/license/expansion/barrier rehearsal',viewport,deadline,cash:response.state.seats[0].cash,upgradedNode:upgradedProperty.id,owner:upgradedProperty.owner,level:upgradedProperty.level});
 }
 await control('scenario:economy');await settled(pages[0],'upgrade');await press(pages[0],'intent:upgrade');
 await until(async()=>{const v=await view();return v.state.phase==='roll'&&!v.state.busy&&v.state.active===1;},'recovery fixture ready');
 offlineContexts.add(pages[0].context());await pages[0].context().setOffline(true);await sleep(800);await apiAction(tokens[1],'demand:0');await sleep(1300);await pages[0].context().setOffline(false);
 const recovered=await settled(pages[0],'response');assert(recovered.seconds<4.8&&recovered.seconds>0,'authority response deadline continues through disconnect');
 await screenshot(pages[0],'reconnect-urgent-response',['intent:barrier','intent:pay']);await press(pages[0],'intent:barrier');
 await until(async()=>{const v=await view();return v.state.phase!=='response';},'recovered response accepted');
 offlineContexts.delete(pages[0].context());assert(report.expectedNetworkErrors.length>0,'fault injection actually interrupted browser requests');
 report.checks.push({check:'Short disconnect recovers latest urgent state without resetting six-second deadline',secondsRemaining:recovered.seconds,expectedNetworkErrors:report.expectedNetworkErrors.length});
 await control('scenario:economy');await settled(pages[0],'upgrade');await press(pages[0],'intent:upgrade');
 await until(async()=>{const v=await view();return v.state.phase==='roll'&&v.state.active===1&&!v.state.busy;},'forced sale fixture');
 await apiAction(tokens[1],'demand:0');await settled(pages[0],'response');
 const sale=(await view(tokens[0])).decisions.find(q=>q.action==='pay');assert(sale.bill.sales.length>0&&!sale.bill.shortfall);
 await screenshot(pages[0],'rehearsal-forced-sale-warning',['intent:barrier','intent:pay']);await press(pages[0],'intent:pay');
 const sold=await until(async()=>{const v=await view(tokens[0]);return v.state.phase!=='response'?v:null;},'forced sale paid');
 assert.equal(sold.state.seats[0].cash,sale.bill.after);for(const node of sale.bill.sales)assert.equal(sold.board[node].owner,-1);
 report.checks.push({check:'Actual forced sale preview and authoritative payment match, owned shop removed',soldNodes:sale.bill.sales,remainingCash:sale.bill.after});
 await control('scenario:last');await until(async()=>{const v=await view();return v.state.phase==='roll'&&v.state.active===1;},'bankruptcy fixture');
 await apiAction(tokens[1],'demand:0');await settled(pages[0],'response');await screenshot(pages[0],'rehearsal-bankruptcy-warning',['intent:pay']);await press(pages[0],'intent:pay');
 const final=await until(async()=>{const v=await view();return v.state.finished?v:null;},'actual forced bankruptcy');assert(final.state.seats[0].eliminated&&final.state.seats[1].rank===1);
 await screenshot(pages[0],'rehearsal-bankruptcy-final');report.checks.push({check:'Actual bankruptcy rehearsal pays available cash, eliminates debtor and ranks sole survivor'});
}
async function extras(page,tokens){
 await page.setViewportSize({width:376,height:818});await control('scenario:heat');await settled(page,'roll');
 await press(page,'private');await press(page,'tab:skills');await screenshot(page,'rehearsal-yukari-skill',['intent:gap:1']);
 const before=await view(tokens[0]);await press(page,'intent:gap:1');
 const after=await until(async()=>{const v=await view(tokens[0]);return v.state.version>before.state.version&&!v.state.busy?v:null;},'Yukari real intent');
 const event=after.events.find(e=>e.action==='gap:1');assert(event&&event.raw===0&&event.steps===1&&event.path.length===1);
 assert.equal(after.state.seats[0].power,before.state.seats[0].power-3);
 report.checks.push({check:'Yukari skill submitted through actual private Unity panel, three power spent and authoritative one-node path',path:event.path});
 await control('scenario:heat');await settled(page,'roll');await press(page,'map');await sleep(700);await screenshot(page,'map-overview');
 await press(page,'follow');await sleep(700);await screenshot(page,'map-follow');
 assert(!fs.readFileSync(path.join(out,'map-overview.png')).equals(fs.readFileSync(path.join(out,'map-follow.png'))),'map command changes actual rendering');
 await page.mouse.move(130,340);await page.mouse.down();await page.mouse.move(210,390,{steps:12});await page.mouse.up();await sleep(500);await screenshot(page,'map-drag');await press(page,'follow');
 report.checks.push({check:'Actual Unity map overview, drag and return to action captured'});
 await press(page,'private');await press(page,'tab:settings');await screenshot(page,'settings-before');
 const p=await proof(page),button=p.buttons.find(b=>b.name==='Action:tab:settings'),vp=page.viewportSize();
 await page.touchscreen.tap(28*vp.width/p.width,(button.y+79)*vp.height/p.height);await sleep(250);await screenshot(page,'settings-reduced-motion');
 assert(!fs.readFileSync(path.join(out,'settings-before.png')).equals(fs.readFileSync(path.join(out,'settings-reduced-motion.png'))),'reduced motion toggle visibly changes');
 await page.touchscreen.tap(28*vp.width/p.width,(button.y+141)*vp.height/p.height);await press(page,'close');await settled(page,'roll');
 const frame=(await proof(page)).frame;await press(page,'intent:roll');await until(async()=>{const v=await view();return v.state.phase!=='roll'&&!v.state.busy;},'reduced motion roll');
 await until(async()=>{const p=await proof(page);return p.frame>frame&&!p.animating&&!p.busy;},'reduced motion current landing');await screenshot(page,'reduced-motion-landing');
 report.checks.push({check:'Actual reduced-motion and sound toggles, roll reaches current authority landing with reduced animation'});
 await control('scenario:heat');await settled(page,'roll');
 const background=await page.context().newPage();await background.goto('about:blank');await background.bringToFront();await sleep(250);
 const hidden=await page.evaluate(()=>document.hidden);
 if(hidden){
  await control('scenario:route');await background.close();await page.bringToFront();await settled(page,'route');
  await screenshot(page,'background-restored-route',['preview:main','preview:short']);
  report.checks.push({check:'Real browser tab visibility change restores latest authority route without old animation',hiddenObserved:true});
 }else{await background.close();report.checks.push({check:'Real browser tab background visibility',result:'NOT RUN',reason:'Chromium headless kept the Canvas document visible'});}
}
async function loadPage(browser,viewport,token){
 const context=await browser.newContext({viewport,isMobile:true,hasTouch:true,recordVideo:process.env.GP_R4_STILLS?undefined:{dir:path.join(out,'video'),size:viewport}});
 if(token)await context.addInitScript(value=>sessionStorage.setItem('gp-stage-web-seat',value),token);
 const page=await context.newPage();page.setDefaultTimeout(15000);const started=Date.now();
 if(page.video())report.videos.push({path:path.relative(out,await page.video().path()),viewport,authenticatedRestore:!!token});
 page.on('request',request=>{if(request.url().includes('/board.jpg'))report.imageStreamRequests.push(request.url());});
 const cdp=await context.newCDPSession(page),requests=new Map();
 await cdp.send('Network.enable',{maxTotalBufferSize:268435456,maxResourceBufferSize:134217728});
 cdp.on('Network.requestWillBeSent',event=>{if(event.request.url.endsWith('/api/web/action')&&event.request.method==='POST'){
  resourceReads.push(cdp.send('Network.getRequestPostData',{requestId:event.requestId}).then(result=>{capturedCommands.push(JSON.parse(result.postData));}).catch(()=>{}));
 }});
 cdp.on('Network.responseReceived',event=>{const res=event.response;if(/\.(wasm|data|framework\.js)\.gz/.test(res.url)){
  const header=name=>Object.entries(res.headers).find(([key])=>key.toLowerCase()===name)?.[1];
  const entry={url:res.url,status:res.status,encoding:header('content-encoding'),type:header('content-type')};report.resources.push(entry);requests.set(event.requestId,entry);
 }});
 cdp.on('Network.loadingFinished',event=>{const entry=requests.get(event.requestId);if(!entry)return;
  resourceReads.push(cdp.send('Network.getResponseBody',{requestId:event.requestId}).then(result=>{const body=Buffer.from(result.body,result.base64Encoded?'base64':'utf8');entry.bytes=body.length;entry.sha256=crypto.createHash('sha256').update(body).digest('hex');}).catch(e=>{entry.error=e.message;}));
 });
 page.on('pageerror',e=>report.errors.push(e.message));page.on('console',m=>{if(m.type()==='error'){
  const text=m.text();if(offlineContexts.has(context)&&text.includes('net::ERR_INTERNET_DISCONNECTED'))report.expectedNetworkErrors.push({text,time:new Date().toISOString(),reason:'explicit context.setOffline fault injection'});else report.errors.push(text);
 }else if(m.type()==='warning')report.warnings.push(m.text());});
 await page.goto(base+'/web/',{waitUntil:'domcontentloaded',timeout:90000});
 await page.getByRole('button',{name:'进入巡游',exact:true}).click({timeout:60000});
 try{await until(async()=>{const fatal=report.errors.find(e=>/Insecure connection not allowed|RuntimeError|Aborted\(|out of memory|NullReferenceException/.test(e));if(fatal)throw Error(fatal);const p=await proof(page);return p&&p.frame>5;},'Unity WASM first rendered frames',180000);}
 catch(error){await page.screenshot({path:path.join(out,'load-failure-'+viewport.width+'x'+viewport.height+'.png')});await context.close();throw error;}
 report.checks.push({check:'Real WASM initialized',viewport,milliseconds:Date.now()-started});return {context,page};
}
(async()=>{
 const nativeInitial=await status();base=new URL(nativeInitial.url).origin;
 const webVersion=await fetch(base+'/web/version.json').then(r=>r.json());assert.equal(webVersion.resources,process.env.GP_WEB_RESOURCES||'stage-web-20261208.3');
 if(process.env.GP_R4_LOOPBACK==='1'){
  const local=new URL(base);local.hostname='127.0.0.1';base=local.origin;
  assert.deepEqual(await fetch(base+'/web/version.json').then(r=>r.json()),webVersion);
 }
 const browser=await chromium.launch({...config.browser.launchOptions,downloadsPath:'E:/CodexData/browser-runtime/downloads'});const contexts=[],pages=[],tokens=[];let rollBody,buyBody,sampling=false,sampleMotion=null;
 try {
  const codes=fs.readFileSync(process.env.USERPROFILE + '/AppData/LocalLow/DefaultCompany/GensokyoParty/stage-seat-codes.txt','utf8').match(/[A-F0-9]{8}/g);
  const seatPages=process.env.GP_WEB_SINGLE_SEAT==='1'?1:2;
  for(let i=0;i<seatPages;i++){
   const item=await loadPage(browser,{width:376,height:818});contexts.push(item.context);pages.push(item.page);
   item.page.on('request',req=>{if(req.url().endsWith('/api/web/action')){const raw=req.postData(),body=raw?JSON.parse(raw):null;report.actions.push({inputRequest:true,method:req.method(),bytes:raw?.length||0,action:body?.action});if(body?.action==='roll'&&i===0&&!rollBody)rollBody=body;if(body?.action==='buy'&&i===0&&!buyBody)buyBody=body;}});
   const p=await proof(item.page),b=p.buttons.find(b=>b.name==='Action:claim');assert(b);
   await sleep(600);await item.page.touchscreen.tap((b.x/2)*376/p.width,(b.y+b.h/2)*818/p.height);
   await sleep(450);await item.page.keyboard.type(codes[i],{delay:85});await sleep(250);await press(item.page,'claim');
   await until(async()=>{const p=await proof(item.page);return p?.seat===i;},'actual canvas seat claim '+i);
   tokens[i]=await item.page.evaluate(()=>sessionStorage.getItem('gp-stage-web-seat'));assert(tokens[i]);
   await press(item.page,'intent:ready');await until(async()=>{const v=await view(tokens[i]);return v.state.seats[i].ready;},'seat ready '+i);
   if(process.env.GP_WEB_LAYOUT_SKIP!=='1')await screenshot(item.page,'seat-'+i+'-lobby');
  }
  for(let i=seatPages;i<(seatPages===1?1:4);i++){const v=await view();const c=command(v,'','');c.code=codes[i];const ack=await request('/api/web/claim',c);assert(ack.state.ok);tokens[i]=ack.state.token;}
  report.checks.push({check:seatPages===1?'Real Unity Web Canvas seat claimed and readied through actual touch input':'Two independent real Unity Web canvases claimed and readied through actual touch input'});
  await control('start');await settled(pages[0],'roll');
  const motionSamples=[];sampling=true;sampleMotion=(async()=>{while(sampling){const p=await proof(pages[0]);motionSamples.push({frame:p.frame,animating:p.animating,pawns:p.pawnWorld});await sleep(70);}})();sampleMotion.catch(()=>{});
  await press(pages[0],'intent:roll');
  const rolled=await until(async()=>{const v=await view(tokens[0]);return v.rolls.length?v:null;},'authority dice');
  rollBody=await until(()=>rollBody||capturedCommands.find(c=>c.action==='roll'),'actual Web roll request captured',5000);
  assert.equal(rolled.raw,2);assert.equal(rolled.steps,2);assert.equal(rolled.motion.path.length,2);assert(rollBody&&!('raw'in rollBody)&&!('cash'in rollBody));
  await until(async()=>{const p=await proof(pages[0]);return p?.phase==='buy'&&!p.busy&&!p.animating;},'actual Web movement and purchase');
  sampling=false;await sampleMotion;
  assert(motionSamples.some(s=>s.animating),'actual animation advanced');
  const positions=motionSamples.map(s=>s.pawns?.[0]).filter(Boolean);assert(positions.some(p=>Math.hypot(p.x-positions[0].x,p.z-positions[0].z)>1),'actual rendered pawn moved through world space');
  fs.writeFileSync(path.join(out,'normal-2-to-2-render-motion.json'),JSON.stringify({sequence:rolled.events.at(-1).sequence,path:rolled.motion.path,samples:motionSamples},null,2));
  await screenshot(pages[0],'normal-2-to-2-buy',['intent:buy','intent:pass']);await nativeShot('normal-2-to-2-buy');
  const before=await view(tokens[0]),quote=before.decisions.find(q=>q.action==='buy');assert(quote);
  if(process.env.GP_R4)await lotShot('mill-0',0);
  await press(pages[0],'intent:buy');await until(async()=>{const v=await view(tokens[0]);return v.state.seats[0].cash===quote.bill.after;},'actual canvas purchase');
  if(process.env.GP_R4){
   await pages[0].setViewportSize({width:818,height:376});
   await until(async()=>{const p=await proof(pages[0]);return p?.receiptInHeader&&!p.receiptVisible?p:null;},'landscape receipt outside camera');
   const p=await proof(pages[0]);
   assert(p.height-p.camera.y-p.camera.height>=100,'camera begins below fixed header');
   await screenshot(pages[0],'818x376-receipt-clear');
   report.checks.push({check:'Landscape purchase receipt stays in header and is absent from the 3D camera viewport',camera:p.camera,receiptInHeader:p.receiptInHeader,receiptVisible:p.receiptVisible});
   await pages[0].setViewportSize({width:376,height:818});
  }
  buyBody=await until(()=>buyBody||capturedCommands.find(c=>c.action==='buy'),'actual Web buy request captured',5000);
  const retry=await request('/api/web/action',buyBody,tokens[0]);assert(retry.accepted&&retry.retry);assert.equal(retry.state.seats[0].cash,quote.bill.after);
  report.checks.push({check:'Ordinary 2-to-2 exact path, actual purchase, duplicate does not pay twice',raw:rolled.raw,path:rolled.motion.path,paid:quote.bill.paid,after:quote.bill.after});
  await until(async()=>{const p=await proof(pages[0]);return p?.phase!=='buy'&&!p.busy;},'purchased property plaque rendered');
  await sleep(1000);await screenshot(pages[0],'normal-2-to-2-owned-property');
  if(process.env.GP_R4){
   await lotShot('mill-1',1);
   await pages[1].setViewportSize({width:818,height:376});await sleep(700);
   await screenshot(pages[1],'seat-b-mill',['intent:roll']);
   await pages[1].setViewportSize({width:376,height:818});
  }
  await pages[0].setViewportSize({width:320,height:620});await sleep(500);
  await screenshot(pages[0],'normal-2-to-2-owned-property-320x620');
  await pages[0].setViewportSize({width:376,height:818});await sleep(300);
  const owned=await view(tokens[0]),property=owned.board.find(n=>n.name==='水车小铺');assert.equal(property?.owner,0);
  report.checks.push({check:'Post-purchase owner plaque captured in the actual Unity WebGL portrait Canvas',owner:property.owner,level:property.level});
  for(let i=0;i<seatPages;i++){const privateView=await view(tokens[i]);assert.equal(privateView.state.seat,i);assert(privateView.state.hand.length>0);}
  const pub=await view();assert.equal(pub.state.hand.length,0);assert.equal(pub.state.actions.length,0);assert.equal(pub.state.token,'');assert.deepEqual(pub.decisions,[]);
  const privacyToken=tokens[seatPages===1?0:1],wrong=command(await view(privacyToken),privacyToken,'roll');wrong.resources='old-client';const refused=await request('/api/web/action',wrong,privacyToken);assert(!refused.state.ok&&!refused.accepted);
  report.checks.push({check:'Private seats isolated; public contains no hands/actions/token/quotes; stale resource command refused'});
  if(process.env.GP_WEB_SMOKE==='1'){report.result='SMOKE PASS';console.log(JSON.stringify({result:report.result,checks:report.checks,errors:report.errors},null,2));return;}
  if(process.env.GP_WEB_MATRIX_ONLY!=='1'){
  // The rest of the match uses actual Canvas actions for A/B and authenticated intents for C/D.
  let seenRoute=false,seenResponse=false,count=0,millLevel=1;
  const limit=Date.now()+540000;
  while(Date.now()<limit){
   const state=await view();if(state.state.finished)break;if(state.state.busy){await sleep(100);continue;}
   const who=state.state.decisionSeat,v=await view(tokens[who]),actions=v.state.actions.map(a=>a.id);if(!actions.length){await sleep(100);continue;}
   const id=process.env.GP_R4&&who===0&&actions.includes('invest:2')?'invest:2':v.state.phase==='roll'?'roll':['buy','upgrade','barrier','youmu','reimu','plus','dice','main','pay','pass','ack'].find(a=>actions.includes(a))||actions[0];
   if(who<2){
    await settled(pages[who],v.state.phase);
    if(v.state.phase==='route'){
     if(!seenRoute){await settled(pages[who],'route');await screenshot(pages[who],'normal-route',['preview:main','preview:short']);seenRoute=true;}
     await press(pages[who],'preview:'+id);await press(pages[who],'intent:route-confirm');
    }else if(v.state.phase==='roll'&&id!=='roll'){
     await press(pages[who],'private');await press(pages[who],'tab:shops');await press(pages[who],'intent:'+id);
    }else {
     if(v.state.phase==='response'&&!seenResponse){await settled(pages[who],'response');await screenshot(pages[who],'normal-response',actions.map(a=>'intent:'+a));seenResponse=true;}
     await press(pages[who],'intent:'+id);
    }
   }else await apiAction(tokens[who],id);
   await until(async()=>{const next=await view();return next.state.version>v.state.version;},'actual intent changes authority '+who+' '+id);
   if(id==='invest:2'){
    await settled(pages[0],'roll');await settled(pages[1],'roll');
    assert.equal((await view()).board[2].level,++millLevel);
    await lotShot('mill-'+millLevel,millLevel);
    if(millLevel===3){
     for(const [id,name] of [['04','shop-04'],['07','house-07']]){
      await control('lot:'+id);await sleep(850);await nativeShot(name);
     }
     await control('follow');
    }
    await press(pages[0],'private');await press(pages[0],'tab:shops');await press(pages[0],'inspect:N01');await press(pages[0],'close');
    await sleep(500);await screenshot(pages[0],'mill-'+millLevel);await press(pages[0],'follow');
   }
   report.actions.push({who,phase:v.state.phase,id,version:v.state.version});count++;await sleep(140);
  }
  const final=await view();assert(final.state.finished,'twelve-round match completed');assert(count>40);
  if(process.env.GP_R4)assert.equal(millLevel,3);
  const nativeFinal=await until(async()=>{const s=await status();return s.finished?s:null;},'Windows final ledger');assert.deepEqual(nativeFinal.cash,final.state.seats.map(s=>s.cash));assert.deepEqual(nativeFinal.ranks,final.state.seats.map(s=>s.rank));
  await until(async()=>{const p=await proof(pages[0]);return p?.phase==='result';},'Web final settlement');
  await screenshot(pages[0],'twelve-round-final');await nativeShot('twelve-round-final');
  report.checks.push({check:'Twelve rounds, Web Canvas A/B inputs and C/D HTTP inputs, Windows ledger-matched cash and rank',actions:count,cash:nativeFinal.cash,ranks:nativeFinal.ranks});
  }else report.checks.push({check:'Twelve-round match in this supplemental invocation',result:'NOT RUN',evidence:'browser-r3-final/verification.json: independently completed 96 intents, native cash and ranks matched before the later matrix race'});
  if(process.env.GP_WEB_EXTRAS==='1')await extras(pages[0],tokens);
  if(process.env.GP_WEB_MATRIX==='1')await matrix(pages,tokens);
  for(const c of contexts)await c.close();contexts.length=0;
  // Authenticated restore at each proposed CSS viewport; these are desktop touch emulations.
  for(const viewport of [{width:376,height:818},{width:360,height:740},{width:320,height:720},{width:320,height:620}]){
   const item=await loadPage(browser,viewport,tokens[0]);contexts.push(item.context);
   await until(async()=>{const p=await proof(item.page);return p?.seat===0&&p.phase==='result';},'restored identity and final authority state');
   await screenshot(item.page,viewport.width+'x'+viewport.height+'-restored-final');await item.context.close();contexts.pop();
  }
  assert(report.resources.some(r=>r.url.endsWith('.wasm.gz')&&r.encoding==='gzip'&&r.type.startsWith('application/wasm')),'actual browser receives gzip Wasm with correct MIME');
  const root=process.env.GP_WEB_BUILD_ROOT||fs.readFileSync('output/stage-web-v1/build-root.txt','utf8').trim(),build=path.join(root,'Web','Build');
  await Promise.all(resourceReads);
  for(const r of report.resources){assert.equal(r.status,200);assert.equal(r.encoding,'gzip');assert(!r.error,r.error);const bytes=zlib.gunzipSync(fs.readFileSync(path.join(build,path.basename(new URL(r.url).pathname))));assert.equal(r.sha256,crypto.createHash('sha256').update(bytes).digest('hex'),'actual browser received current '+path.basename(r.url));}
  const wasm=fs.readdirSync(build).find(n=>n.endsWith('.wasm.gz'));const received=Buffer.from(await fetch(base+'/web/Build/'+wasm).then(r=>r.arrayBuffer()));
  assert.deepEqual(crypto.createHash('sha256').update(received).digest('hex'),crypto.createHash('sha256').update(zlib.gunzipSync(fs.readFileSync(path.join(build,wasm)))).digest('hex'));
  report.checks.push({check:'Actual browser Wasm/data/framework responses match this build byte for byte after gzip decoding',resources:webVersion.resources,wasmBytes:received.length,responses:report.resources.length});
  assert.deepEqual(report.imageStreamRequests,[],'Unity client never requests host JPEG stream');
  assert.equal(report.errors.length,0,JSON.stringify(report.errors));report.result='PASS';
 }catch(e){report.result='FAIL';report.failure=e.stack;for(let i=0;i<pages.length;i++)if(!pages[i].isClosed()){fs.writeFileSync(path.join(out,'failure-seat-'+i+'-ui.json'),JSON.stringify(await proof(pages[i]),null,2));await pages[i].screenshot({path:path.join(out,'failure-seat-'+i+'.png')});}throw e;}
 finally {sampling=false;if(sampleMotion)await sampleMotion.catch(()=>{});await Promise.all(resourceReads);fs.writeFileSync(path.join(out,'verification.json'),JSON.stringify(report,null,2));for(const c of contexts)await c.close();await browser.close();}
 console.log(JSON.stringify({result:report.result,checks:report.checks,screens:report.screens.length,errors:report.errors},null,2));
})().catch(e=>{console.error(e.stack);process.exitCode=1;});
