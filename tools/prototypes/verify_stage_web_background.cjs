// SPDX-License-Identifier: CC0-1.0
const fs=require('fs'),path=require('path'),assert=require('assert/strict'),crypto=require('crypto');
const {execFileSync}=require('child_process');
process.env.TEMP=process.env.TMP='E:/CodexData/browser-runtime/tmp';process.env.PLAYWRIGHT_BROWSERS_PATH='E:/CodexData/browser-runtime/browsers';
const {chromium}=require('D:/BtSoft/pm2/18.6.0/node_modules/@playwright/cli/node_modules/playwright');
const config=JSON.parse(fs.readFileSync('E:/CodexData/browser-runtime/playwright.config.json','utf8'));
assert(config.browser.launchOptions.chromiumSandbox&&!config.browser.launchOptions.executablePath.toLowerCase().includes('msedge'));
const native=path.resolve(process.argv[2]),out=path.resolve(process.argv[3]);fs.mkdirSync(out,{recursive:true});
const windowBackground=process.env.GP_BACKGROUND_WINDOW==='1';
const report={kind:windowBackground?'Actual minimized dedicated Chromium window and Unity WASM resume; not physical phone OS background':'Actual headed dedicated Chromium tab background and Unity WASM resume; not physical phone OS background',checks:[],errors:[]};
const sleep=ms=>new Promise(r=>setTimeout(r,ms));
async function until(fn,label,ms=20000){const end=Date.now()+ms;while(Date.now()<end){const v=await fn();if(v)return v;await sleep(100);}throw Error(label);}
async function control(value){const file=path.join(native,'control.txt');await until(()=>!fs.existsSync(file),'idle control');fs.writeFileSync(file+'.pending',value);fs.renameSync(file+'.pending',file);await until(()=>!fs.existsSync(file),'control '+value);await sleep(150);}
(async()=>{
 const status=JSON.parse(fs.readFileSync(path.join(native,'status.json'),'utf8')),base=new URL(status.url).origin;
 async function request(route,body,token){const r=await fetch(base+'/api/web/'+route,{method:body?'POST':'GET',headers:{...(body?{'Content-Type':'application/json'}:{}),...(token?{Authorization:'Bearer '+token}:{})},body:body?JSON.stringify(body):undefined});assert.equal(r.status,200);return r.json();}
 const view=token=>request(token?'me':'public',null,token),command=(v,token,action)=>({protocol:v.protocol,resources:v.resources,rules:v.state.rules,version:v.state.version,decisionId:v.state.decisionId,sessionId:v.state.sessionId,requestId:crypto.randomUUID(),token,action});
 async function action(token,id){const result=await request('action',command(await view(token),token,id),token);assert(result.accepted,result.error);return result;}
 await control('restart');const codes=fs.readFileSync(process.env.USERPROFILE + '/AppData/LocalLow/DefaultCompany/GensokyoParty/stage-seat-codes.txt','utf8').match(/[A-F0-9]{8}/g),tokens=[];
 for(const code of codes.slice(0,2)){const c=command(await view(),'','');c.code=code;tokens.push((await request('claim',c)).state.token);}
 await control('scenario:economy');await action(tokens[0],'upgrade');await until(async()=>{const v=await view();return v.state.phase==='roll'&&v.state.active===1&&!v.state.busy;},'B attack available');
 const launchOptions={...config.browser.launchOptions,headless:false,downloadsPath:'E:/CodexData/browser-runtime/downloads'};
 const server=windowBackground?await chromium.launchServer(launchOptions):null;
 const browser=server?await chromium.connect(server.wsEndpoint()):await chromium.launch(launchOptions);
 function setWindow(action){
  const runtime=process.env.USERPROFILE + '/.cache/codex-runtimes/codex-primary-runtime/dependencies/native/powershell/pwsh.exe';
  const state=JSON.parse(execFileSync(runtime,['-NoProfile','-File',path.join(__dirname,'set_stage_test_window.ps1'),'-TargetProcessId',String(server.process().pid),'-Action',action],{encoding:'utf8'}));
  report.checks.push({check:'Dedicated browser OS window '+action,...state});
 }
 const context=await browser.newContext({viewport:{width:376,height:818},isMobile:true,hasTouch:true,recordVideo:{dir:path.join(out,'video'),size:{width:376,height:818}}});
 await context.addInitScript(token=>sessionStorage.setItem('gp-stage-web-seat',token),tokens[0]);
 const page=await context.newPage();let posted=0;
 page.on('pageerror',e=>report.errors.push(e.message));page.on('request',r=>{if(r.method()==='POST'&&r.url().endsWith('/api/web/action'))posted++;});
 try{
  await page.goto(base+'/web/');await page.getByRole('button',{name:'进入巡游',exact:true}).click();
  await until(()=>page.evaluate(()=>window.gpStageProof?.seat===0),'actual Canvas identity',180000);
  // Loading may outlast the rehearsal budget; recreate it with the same authenticated seats.
  await control('scenario:economy');await action(tokens[0],'upgrade');
  await until(async()=>{const v=await view(),p=await page.evaluate(()=>window.gpStageProof);return v.state.phase==='roll'&&v.state.active===1&&!v.state.busy&&p?.version>=v.state.version&&!p.animating;},'fresh B attack phase');
  let other=null;
  if(windowBackground){setWindow('Restore');await until(()=>page.evaluate(()=>!document.hidden),'initial visible document');setWindow('Minimize');}
  else{other=await context.newPage();await other.goto('about:blank');await other.bringToFront();}
  await until(()=>page.evaluate(()=>document.hidden),'actual hidden document');
  report.checks.push({check:'Observed document visibility',value:await page.evaluate(()=>({hidden:document.hidden,visibility:document.visibilityState}))});
  const attack=await action(tokens[1],'demand:0');await sleep(1600);
  const hiddenFrame=await page.evaluate(()=>window.gpStageProof.frame);
  if(windowBackground)setWindow('Restore');else await page.bringToFront();
  const resumed=await until(async()=>{const p=await page.evaluate(()=>window.gpStageProof);return p?.phase==='response'&&p.frame>hiddenFrame&&p.version>=attack.state.version&&!p.animating?p:null;},'visible urgent state',4000);
  assert(resumed.seconds>0&&resumed.seconds<4.8,'six-second authority deadline was not reset');assert.equal(posted,0,'no stale action reposted on restore');
  await page.screenshot({path:path.join(out,'background-urgent-response.png')});fs.writeFileSync(path.join(out,'background-urgent-response-ui.json'),JSON.stringify(resumed,null,2));
  const b=resumed.buttons.find(b=>b.name==='Action:intent:barrier'&&b.enabled);assert(b);
  await page.touchscreen.tap((b.x+b.w/2)*376/resumed.width,(b.y+b.h/2)*818/resumed.height);
  const paid=await until(async()=>{const v=await view(tokens[0]);return v.state.phase!=='response'?v:null;},'response accepted');assert.equal(paid.state.seats[0].cash,10);assert.equal(posted,1);
  report.checks.push({check:'Actual hidden tab observed, current urgent state restored, no stale POST, barrier paid 30',secondsRemaining:resumed.seconds,actualPosts:posted});
  assert.deepEqual(report.errors,[]);report.result='PASS';if(other)await other.close();
 }catch(error){report.result='FAIL';report.failure=error.stack;await page.screenshot({path:path.join(out,'failure.png')});throw error;}
 finally{fs.writeFileSync(path.join(out,'verification.json'),JSON.stringify(report,null,2));await context.close();await browser.close();if(server)await server.close();}
 console.log(JSON.stringify(report,null,2));
})().catch(error=>{console.error(error.stack);process.exitCode=1;});
