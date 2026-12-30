// SPDX-License-Identifier: CC0-1.0
const fs=require('fs'),path=require('path'),assert=require('assert/strict');
const {chromium}=require('D:/BtSoft/pm2/18.6.0/node_modules/@playwright/cli/node_modules/playwright');
const ipc=path.resolve(process.argv[2]),out=path.resolve(process.argv[3]),baseline=process.argv.includes('--baseline'),base='http://127.0.0.1:8181';
fs.mkdirSync(out,{recursive:true});
const report={passed:false,baseline,kind:'Real Unity Windows authority + touch Chromium viewport emulation; not physical phones',layouts:[],results:[],errors:[]};
const sleep=ms=>new Promise(r=>setTimeout(r,ms));
async function until(fn,label,ms=15000){const stop=Date.now()+ms;while(Date.now()<stop){const value=await fn();if(value)return value;await sleep(60);}throw new Error('Timed out: '+label);}
async function control(command){const file=path.join(ipc,'control.txt'),temp=path.join(ipc,'control.pending');await until(()=>!fs.existsSync(file),'idle');fs.writeFileSync(temp,command);fs.renameSync(temp,file);await until(()=>!fs.existsSync(file),command);await sleep(70);}
async function view(token){const response=await fetch(base+'/api/portrait/'+(token?'me':'public'),{headers:token?{Authorization:'Bearer '+token}:{},signal:AbortSignal.timeout(8000)});assert.equal(response.status,200);return response.json();}
async function capture(page,name,actions,width,height){
 await page.locator('[data-action="'+actions[0]+'"]').waitFor();
 const layout=await page.evaluate(()=>{
  const rect=e=>{const r=e.getBoundingClientRect();return {x:r.x,y:r.y,width:r.width,height:r.height,bottom:r.bottom,right:r.right};};
  const content=document.querySelector('#content'),bounds=content.getBoundingClientRect();
  return {width:innerWidth,height:innerHeight,pageWidth:document.documentElement.scrollWidth,pageHeight:document.documentElement.scrollHeight,world:rect(document.querySelector('.world')),content:rect(content),
   identity:document.querySelector('#identity').textContent,seats:document.querySelectorAll('.art-seat').length,text:content.innerText,
   actions:[...content.querySelectorAll('[data-action]')].map(e=>({id:e.dataset.action,text:e.innerText,...rect(e),visible:e.getBoundingClientRect().top>=bounds.top-1&&e.getBoundingClientRect().bottom<=bounds.bottom+1}))};
 });
 assert.equal(layout.seats,4);assert(layout.identity.includes('我')&&layout.identity.includes('A'));
 assert(layout.pageWidth<=width&&layout.pageHeight<=height&&layout.world.height>=125,name+' viewport/map');
 if(!baseline)for(const id of actions){const action=layout.actions.find(a=>a.id===id);assert(action&&action.visible&&action.height>=48&&action.x>=0&&action.right<=width,name+' main/secondary action simultaneously visible: '+id);}
 await page.screenshot({path:path.join(out,name+'.png')});report.layouts.push({name,viewport:{width,height},...layout});
}
(async()=>{
 const browser=await chromium.launch({executablePath:process.env.USERPROFILE + '/AppData/Local/ms-playwright/chromium_headless_shell-1255/chrome-headless-shell-win64/chrome-headless-shell.exe',headless:true,args:['--disable-gpu']});
 try{
  for(const [width,height] of [[376,818],[360,740],[320,720],[320,620]]){
   await control('restart');
   const context=await browser.newContext({viewport:{width,height},isMobile:true,hasTouch:true}),page=await context.newPage();page.setDefaultTimeout(12000);page.on('pageerror',e=>report.errors.push(e.message));
   const codes=fs.readFileSync(process.env.USERPROFILE + '/AppData/LocalLow/DefaultCompany/GensokyoParty/stage-seat-codes.txt','utf8').match(/[A-F0-9]{8}/g);
   await page.goto(base,{waitUntil:'domcontentloaded'});await page.getByLabel('席位码',{exact:true}).fill(codes[0]);await page.getByRole('button',{name:'认领席位',exact:true}).click();await page.locator('[data-action="ready"]').click();
   const token=await page.evaluate(()=>JSON.parse(localStorage.getItem('gp-unity-portrait-session')).token);
   const claimed=await fetch(base+'/api/portrait/claim',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({code:codes[1]})}).then(r=>r.json());assert(claimed.state.ok);const opponentToken=claimed.state.token;
   await control('start');await page.getByRole('button',{name:'点按掷骰',exact:true}).click();
   await capture(page,width+'x'+height+'-buy',['buy','pass'],width,height);
   let before=await view(token),price=before.board[before.state.seats[0].node].price,cash=before.state.seats[0].cash;
   const purchaseQuote=before.decisions?.find(q=>q.action==='buy');if(!baseline){assert(purchaseQuote);assert.equal(purchaseQuote.bill.paid,price);assert.equal(purchaseQuote.bill.after,cash-price);assert(await page.locator('#content').getByText('余额 '+(cash-price)+'币',{exact:false}).count());assert.equal(before.raw,2);assert.equal(before.steps,2);assert((await page.locator('#public-die').textContent()).includes('骰面 2 → 2步'),'shipped phone formula matches authority');}
   await page.locator('[data-action="buy"]').click();
   let after=await until(async()=>{const v=await view(token);return v.state.seats[0].cash!==cash?v:null;},'paid purchase');assert.equal(after.state.seats[0].cash,cash-price);report.results.push({width,height,kind:'normal purchase',before:cash,price,after:after.state.seats[0].cash,quote:purchaseQuote});
   await control('scenario:route');await capture(page,width+'x'+height+'-route',['main','short'],width,height);
   before=await view(token);const routeQuote=before.decisions?.find(q=>q.action==='short');if(!baseline){assert(routeQuote);assert.equal(routeQuote.bill.due,0);assert.equal(routeQuote.bill.after,before.state.seats[0].cash);}
   await page.locator('[data-action="short"]').click();after=await until(async()=>{const v=await view(token);return !v.state.busy&&v.state.phase==='buy'?v:null;},'chosen route');
   if(!baseline)assert.equal(after.state.seats[0].node,routeQuote.node);report.results.push({width,height,kind:'explicit route rehearsal',node:after.state.seats[0].node,quote:routeQuote});
   await control('scenario:economy');await page.locator('[data-action="upgrade"]').waitFor();await page.locator('[data-action="upgrade"]').click();await until(async()=>{const v=await view();return !v.state.busy&&v.state.phase==='roll'&&v.state.active===1;},'upgrade accepted and next player');
   const attacker=await view(opponentToken),attack=await fetch(base+'/api/portrait/action',{method:'POST',headers:{'Content-Type':'application/json',Authorization:'Bearer '+opponentToken},body:JSON.stringify({token:opponentToken,version:attacker.state.version,decisionId:attacker.state.decisionId,requestId:crypto.randomUUID(),action:'demand:0'})}).then(r=>r.json());assert(attack.accepted,'explicit opponent demand');
   await capture(page,width+'x'+height+'-response',['barrier','pay'],width,height);before=await view(token);const bill=before.bills.find(q=>q.action==='barrier').quote;
   if(!baseline){assert(before.decisions.some(q=>q.action==='barrier'&&q.bill.after===bill.after));assert(before.decisions.some(q=>q.action==='pay'&&q.bill.sales.length===1));}
   await page.locator('[data-action="barrier"]').click();after=await until(async()=>{const v=await view(token);return v.state.phase!=='response'?v:null;},'barrier paid');assert.equal(after.state.seats[0].cash,bill.after);report.results.push({width,height,kind:'explicit response rehearsal',paid:bill.paid,after:bill.after});
   const pub=await view();assert.equal(pub.state.hand.length,0);assert.equal(pub.state.actions.length,0);assert.equal(pub.state.token,'');if(!baseline)assert.deepEqual(pub.decisions,[]);
   for(const name of ['hand','skill','shops']){await page.locator('#'+name).click();await page.locator('#close').click();}assert.equal((await view(token)).state.seat,0);
   await context.close();console.log(width+'x'+height+' purchase/route/response, actual money, fixed identity and private drawers PASS');
  }
  assert.deepEqual(report.errors,[]);report.passed=true;
 }catch(e){report.error=e.stack;throw e;}
 finally{fs.writeFileSync(path.join(out,'verification.json'),JSON.stringify(report,null,2));await browser.close();}
})().catch(e=>{console.error(e);process.exitCode=1;});
