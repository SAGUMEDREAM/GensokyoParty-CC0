// SPDX-License-Identifier: CC0-1.0
// Native browser screencast, using the real touch events and renderer timestamps.
const fs=require('fs'),path=require('path'),assert=require('assert/strict');
const {chromium}=require('D:/BtSoft/pm2/18.6.0/node_modules/@playwright/cli/node_modules/playwright');
const root=path.resolve('output/playwright/stage-v24/screencast');fs.mkdirSync(root,{recursive:true});
const base='http://127.0.0.1:18741',pause=ms=>new Promise(r=>setTimeout(r,ms));
async function create(scenario='normal'){return (await fetch(base+'/api/preview',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({seed:2,seat:0,scenario,bots:scenario!=='normal'})})).json();}
(async()=>{
 const browser=await chromium.launch({executablePath:process.env.USERPROFILE + '/AppData/Local/ms-playwright/chromium_headless_shell-1255/chrome-headless-shell-win64/chrome-headless-shell.exe',headless:true,args:['--disable-gpu','--renderer-process-limit=1']});
 try{
  const context=await browser.newContext({viewport:{width:376,height:818},hasTouch:true,isMobile:true});const page=await context.newPage();page.setDefaultTimeout(10000);
  await page.goto(base,{waitUntil:'domcontentloaded'});await page.locator('.art-seat').first().waitFor();const cdp=await context.newCDPSession(page);
  const c=await create();await page.evaluate(({id,token})=>localStorage.setItem('gp-portrait-session',JSON.stringify({id,token})),c);await page.reload({waitUntil:'domcontentloaded'});await page.getByRole('button',{name:'点按掷骰',exact:true}).waitFor();
  await page.evaluate(()=>{const finger=document.createElement('i');Object.assign(finger.style,{position:'fixed',width:'28px',height:'28px',border:'2px solid #f2c66f',background:'#f2c66f55',borderRadius:'50%',pointerEvents:'none',zIndex:'9999',display:'none'});document.body.append(finger);for(const type of ['pointerdown','pointermove','pointerup','pointercancel'])document.addEventListener(type,e=>{finger.style.display=type==='pointerup'||type==='pointercancel'?'none':'block';finger.style.left=(e.clientX-14)+'px';finger.style.top=(e.clientY-14)+'px';});const tag=document.createElement('span');tag.textContent='自动触控实录 · 本地预览';Object.assign(tag.style,{position:'fixed',top:'35px',left:'90px',padding:'2px 5px',fontSize:'10px',background:'#153c35',color:'#ffe9b0',pointerEvents:'none',zIndex:'9999'});document.body.append(tag);});
  const frames=[];
  cdp.on('Page.screencastFrame',event=>{const file='frame-'+String(frames.length).padStart(5,'0')+'.jpg';fs.writeFileSync(path.join(root,file),Buffer.from(event.data,'base64'));frames.push({file,timestamp:event.metadata.timestamp});cdp.send('Page.screencastFrameAck',{sessionId:event.sessionId}).catch(()=>{});});
  await cdp.send('Page.startScreencast',{format:'jpeg',quality:88,maxWidth:376,maxHeight:818,everyNthFrame:1});await pause(600);
  await page.locator('#tray').waitFor({state:'visible'});
  const box=await page.locator('#tray').evaluate(e=>{const r=e.getBoundingClientRect();return {x:r.x,y:r.y,width:r.width,height:r.height};});assert(box.width>0&&box.height>0,'live tray has rendered area');const x=box.x+box.width/2,y=box.y+box.height/2;
  await cdp.send('Input.dispatchTouchEvent',{type:'touchStart',touchPoints:[{x,y}]});await pause(450);
  for(let i=1;i<=5;i++){await cdp.send('Input.dispatchTouchEvent',{type:'touchMove',touchPoints:[{x:x+i,y:y-i*6}]});await pause(45);}
  await cdp.send('Input.dispatchTouchEvent',{type:'touchEnd',touchPoints:[]});
  await page.locator('[data-action="main"]').waitFor();await pause(600);await page.screenshot({path:'planning/evidence/StageV24/route.png'});
  await page.locator('[data-action="main"]').click();await page.locator('[data-action="buy"]').waitFor();await pause(600);await page.screenshot({path:'planning/evidence/StageV24/buy.png'});
  await cdp.send('Page.stopScreencast');assert(frames.length>12,'native screencast produced actual frames');
  frames.sort((a,b)=>a.timestamp-b.timestamp);
  let concat='ffconcat version 1.0\n';for(let i=0;i<frames.length;i++){concat+="file '"+frames[i].file+"'\n";if(i+1<frames.length)concat+='duration '+Math.max(.001,frames[i+1].timestamp-frames[i].timestamp).toFixed(6)+'\n';}concat+='duration 0.6\n'+"file '"+frames.at(-1).file+"'\n";
  fs.writeFileSync(path.join(root,'frames.ffconcat'),concat);fs.writeFileSync(path.join(root,'frames.json'),JSON.stringify({kind:'real Chromium CDP screencast; emulated touch indicator, not human/physical phone',frames},null,2));
  await page.setViewportSize({width:320,height:620});await page.screenshot({path:'planning/evidence/StageV24/short-buy-final.png'});
  const last=await create('last');await page.evaluate(({id,token})=>localStorage.setItem('gp-portrait-session',JSON.stringify({id,token})),last);await page.reload({waitUntil:'domcontentloaded'});await page.locator('[data-action="pay"]').click();await page.getByRole('heading',{name:'咲夜获胜',exact:true}).waitFor();
  const restart=page.getByRole('button',{name:'再来一局',exact:true}),details=page.getByRole('button',{name:'排名与结算分项',exact:true});assert(await restart.isVisible()&&await details.isVisible());for(const b of [restart,details]){const r=await b.boundingBox();assert(r.y+r.height<=620&&r.height>=48);}
  await page.screenshot({path:'planning/evidence/StageV24/bankruptcy-result.png'});await details.click();await page.getByRole('heading',{name:'结算分项',exact:true}).waitFor();await page.getByRole('button',{name:'收起',exact:true}).click();await restart.click();await page.locator('#choose-scenario').selectOption('normal');await page.getByRole('button',{name:'开新局',exact:true}).click();await page.getByRole('button',{name:'点按掷骰',exact:true}).waitFor();
  console.log(JSON.stringify({status:'PASS',nativeFrames:frames.length,seconds:frames.at(-1).timestamp-frames[0].timestamp,finalVisuals:'320x620 badge, buy, result actions, score drawer and restart checked'}));
 }finally{await browser.close();}
})().catch(e=>{console.error(e);process.exitCode=1});
