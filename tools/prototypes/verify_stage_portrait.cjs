// SPDX-License-Identifier: CC0-1.0
const fs=require('fs'),path=require('path'),assert=require('assert/strict');
const {chromium}=require('D:/BtSoft/pm2/18.6.0/node_modules/@playwright/cli/node_modules/playwright');
const base='http://127.0.0.1:18741',out=path.resolve(process.argv[2]||'output/playwright/stage-v25');fs.mkdirSync(out,{recursive:true});
const results={kind:'Local C# authority + real headless Chromium, emulated touch; not Unity/WebGL or real-phone acceptance',checks:[],layouts:[],errors:[]};
async function json(url,body,token){const res=await fetch(base+url,{signal:AbortSignal.timeout(8000),method:body?'POST':'GET',headers:{...(body?{'Content-Type':'application/json'}:{}),...(token?{Authorization:'Bearer '+token}:{})},...(body?{body:JSON.stringify(body)}:{})});assert.equal(res.status,200,url);return res.json();}
async function close(context){console.log('Closing completed browser context');let timeout;try{await Promise.race([context.close(),new Promise((_,reject)=>{timeout=setTimeout(()=>reject(new Error('Browser context close exceeded 10 seconds')),10000);})]);}finally{clearTimeout(timeout);}}
function checkpoint(message){results.checks.push(message);fs.writeFileSync(path.join(out,'progress.json'),JSON.stringify({checks:results.checks,layouts:results.layouts.length},null,2));console.log(message);}
async function create(options={}){const config={seat:0,seed:7,bots:false,scenario:'normal',...options};const c=await json('/api/preview',config);c.options=config;return c;}
async function view(c){return json('/api/preview/'+c.id,null,c.token);}
async function act(c,state,action,requestId=crypto.randomUUID()){return json('/api/preview/'+c.id+'/action',{version:state.version,decisionId:state.decisionId,action,requestId},c.token);}
const pause=ms=>new Promise(r=>setTimeout(r,ms));
async function layout(page,name,width,height){
    const check=await page.evaluate(()=>{
        const phone=document.querySelector('.phone').getBoundingClientRect(),world=document.querySelector('.world').getBoundingClientRect(),panel=document.querySelector('.decision').getBoundingClientRect();
        const controls=[...document.querySelectorAll('button,select')].filter(e=>e.getClientRects().length).map(e=>{const r=e.getBoundingClientRect();return {text:e.textContent.trim().slice(0,50),height:r.height,width:r.width,left:r.left,right:r.right,top:r.top,bottom:r.bottom};});
        const content=document.querySelector('#content').getBoundingClientRect();const actions=[...document.querySelectorAll('#content [data-action]')].map(e=>{const r=e.getBoundingClientRect();return {action:e.dataset.action,top:r.top,bottom:r.bottom};});
        return {width:phone.width,height:phone.height,pageHeight:document.documentElement.scrollHeight,pageWidth:document.documentElement.scrollWidth,worldHeight:world.height,panelTop:panel.top,worldBottom:world.bottom,contentTop:content.top,contentBottom:content.bottom,actions,controls};
    });
    assert(check.height<=height&&check.pageHeight<=height&&check.pageWidth<=width,name+' fits viewport');assert(check.worldHeight>=125,name+' board visible');assert(check.panelTop>=check.worldBottom-1);
    for(const c of check.controls){assert(c.height>=48,name+' touch height '+c.text);assert(c.left>=-1&&c.right<=width+1,name+' control horizontal bounds '+c.text);assert(c.top>=-1&&c.bottom<=height+1,name+' control vertical bounds '+c.text);}
    for(const action of check.actions)assert(action.top>=check.contentTop-1&&action.bottom<=check.contentBottom+1,name+' action is not clipped by its decision container: '+action.action);
    results.layouts.push({name,viewport:{width,height},...check});
}
async function attach(browser,c,width=376,height=818,reduced=false){
    const context=await browser.newContext({viewport:{width,height},isMobile:true,hasTouch:true,reducedMotion:reduced?'reduce':'no-preference'});
    await context.addInitScript(({id,token})=>{if(!localStorage.getItem('gp-portrait-session')){localStorage.setItem('gp-portrait-session',JSON.stringify({id,token}));localStorage.removeItem('gp-portrait-pending');}},c);
    const page=await context.newPage();page.setDefaultTimeout(9000);page.on('pageerror',e=>results.errors.push(e.message));
    await page.goto(base,{waitUntil:'domcontentloaded'});await page.locator('.art-seat').first().waitFor();
    // Start the timed fixture after the browser's cold launch, then use the normal refresh path.
    const cdp=await context.newCDPSession(page);
    const fresh=await create(c.options);Object.assign(c,fresh);
    await page.evaluate(({id,token})=>{localStorage.setItem('gp-portrait-session',JSON.stringify({id,token}));localStorage.removeItem('gp-portrait-pending');},c);
    await page.reload({waitUntil:'domcontentloaded'});await page.locator('.art-seat').first().waitFor();
    return {context,page,cdp};
}
async function waitFree(page,action){await page.locator(`[data-action="${action}"]`).waitFor();}
async function shot(page,name){await page.screenshot({path:path.join(out,name+'.png')});}
(async()=>{
 const browser=await chromium.launch({executablePath:process.env.USERPROFILE + '/AppData/Local/ms-playwright/chromium_headless_shell-1255/chrome-headless-shell-win64/chrome-headless-shell.exe',headless:true,args:['--disable-gpu']});
 try{
    const timeout=await create(),race=await create();
    const raceCommand={version:race.snapshot.state.version,decisionId:race.snapshot.state.decisionId,action:'roll',requestId:'deadline-race'};
    const raceResult=(async()=>{await pause(Math.max(0,21960-race.snapshot.now));return json('/api/preview/'+race.id+'/action',raceCommand,race.token);})();
    for(const [width,height] of [[376,818],[360,740],[320,720],[320,620]]){
        const c=await create(),{context,page,cdp}=await attach(browser,c,width,height);
        await page.getByRole('button',{name:'点按掷骰',exact:true}).waitFor();
        const readyTime=await view(c);assert(readyTime.deadline-readyTime.now>15000,'fixture remains fresh after browser/CDP setup');
        await page.evaluate(()=>window.testTray=document.querySelector('#tray'));await pause(450);
        assert(await page.evaluate(()=>window.testTray===document.querySelector('#tray')),'unchanged polling preserves the operable dice tray and its focus');
        await layout(page,'ready',width,height);
        if(width===376){
            await shot(page,'ready');
            // The marker visualizes the emulated finger. It exists only in this verification recording.
            await page.evaluate(()=>{const marker=document.createElement('i');marker.id='test-finger';Object.assign(marker.style,{position:'fixed',width:'26px',height:'26px',border:'2px solid #f1c56f',background:'#f1c56f66',borderRadius:'50%',pointerEvents:'none',zIndex:9999,display:'none'});document.body.append(marker);for(const event of ['pointerdown','pointermove','pointerup','pointercancel'])document.addEventListener(event,e=>{marker.style.left=(e.clientX-13)+'px';marker.style.top=(e.clientY-13)+'px';marker.style.display=event==='pointerup'||event==='pointercancel'?'none':'block';});});
        }
        const box=await page.locator('#tray').boundingBox();assert(box,'ready tray: '+JSON.stringify((await view(c)).state));const x=box.x+box.width/2,y=box.y+box.height/2;
        await cdp.send('Input.dispatchTouchEvent',{type:'touchStart',touchPoints:[{x,y}]});
        assert.equal((await view(c)).rolls.length,0,'press does not roll');
        if(width===376){await pause(150);await shot(page,'held');}
        await cdp.send('Input.dispatchTouchEvent',{type:'touchMove',touchPoints:[{x:x+10,y:y-30}]});
        await cdp.send('Input.dispatchTouchEvent',{type:'touchEnd',touchPoints:[]});
        await cdp.send('Input.dispatchTouchEvent',{type:'touchStart',touchPoints:[{x,y}]});await cdp.send('Input.dispatchTouchEvent',{type:'touchEnd',touchPoints:[]});
        await waitFree(page,'main');await layout(page,'route',width,height);
        const rolled=await view(c);assert.equal(rolled.rolls.length,1,'rapid repeat submits one roll');assert.equal(rolled.rolls[0].raw,6);assert.equal(rolled.rolls[0].steps,6);assert.equal(rolled.diceBonus,0);assert.deepEqual(rolled.motion.path,[1,2,3,4,5]);
        assert.equal(await page.locator('.route-main').count(),1);assert.equal(await page.locator('.route-short').count(),1);
        if(width===376){await shot(page,'route');
            const publicPage=await context.newPage();await publicPage.goto(base+'/?public=1&room='+c.id,{waitUntil:'domcontentloaded'});await publicPage.getByText('公共画面',{exact:true}).waitFor();
            const pub=await json('/api/preview/'+c.id+'/public');assert.deepEqual(pub.state.hand,[]);assert.deepEqual(pub.state.actions,[]);assert.equal(pub.state.seat,-1);assert(!('seed' in pub));assert.equal(pub.rolls[0].raw,rolled.rolls[0].raw);assert.equal(await publicPage.locator('#hand').isDisabled(),true);await shot(publicPage,'public-route');await publicPage.close();
        }
        await page.locator('[data-action="main"]').click();await waitFree(page,'buy');await layout(page,'buy',width,height);
        if(width===376)await shot(page,'buy');
        await page.locator('[data-action="buy"]').click();await page.getByRole('heading',{name:'B席行动 · 请稍候'}).waitFor();
        const bought=await view(c);assert.equal(bought.statistics.purchases,1);assert.equal(bought.state.seats[0].cash,460);assert.equal(bought.board.find(n=>n.id==='04').owner,0);
        const illegal=await act(c,bought.state,'roll','off-turn');assert.equal(illegal.accepted,false);assert.equal(illegal.rolls.length,1);assert.equal(await page.getByRole('button',{name:'点按掷骰',exact:true}).count(),0);
        await layout(page,'waiting',width,height);
        await page.getByRole('button',{name:'手牌 ·',exact:false}).click();await layout(page,'hand-drawer',width,height);await page.getByRole('button',{name:'收起',exact:true}).click();
        await page.locator('#skill').click();await layout(page,'skill-drawer',width,height);await page.getByRole('button',{name:'收起',exact:true}).click();
        await page.locator('#shops').click();await layout(page,'shops-drawer',width,height);await page.getByRole('button',{name:'收起',exact:true}).click();
        if(width===376)await shot(page,'waiting');
        await close(context);checkpoint(width+'x'+height+' gesture -> one D6 -> movement -> route -> buy -> wait; off-turn rejected');
    }
    // OS cancellation returns to ready without sending a command.
    {
        const c=await create(),{context,page,cdp}=await attach(browser,c,320,620,true);await page.getByRole('button',{name:'点按掷骰',exact:true}).waitFor();
        const box=await page.locator('#tray').boundingBox(),point={x:box.x+80,y:box.y+40};
        await cdp.send('Input.dispatchTouchEvent',{type:'touchStart',touchPoints:[point]});await cdp.send('Input.dispatchTouchEvent',{type:'touchCancel',touchPoints:[]});assert.equal((await view(c)).rolls.length,0);assert.equal(await page.locator('.holding').count(),0);
        await page.getByRole('button',{name:'点按掷骰',exact:true}).click();await waitFree(page,'main');assert.equal((await view(c)).rolls.length,1);await shot(page,'reduced-route');await close(context);checkpoint('touch cancel, accessible tap and reduced motion');
    }
    // Drop only the acknowledgement in the client. The host keeps the original request and result.
    for(const refresh of [false,true]){
        const c=await create(),{context,page}=await attach(browser,c);await page.getByRole('button',{name:'打开试玩设置'}).click();await page.locator('#drop').check();await page.getByRole('button',{name:'收起',exact:true}).click();
        await page.getByRole('button',{name:'点按掷骰',exact:true}).click();await pause(500);assert.equal((await view(c)).rolls.length,1);assert.equal(await page.locator('.die').getAttribute('data-value'),'');
        const before=(await view(c)).deadline;await shot(page,refresh?'lost-before-refresh':'lost-ack');
        if(refresh)await page.reload({waitUntil:'domcontentloaded'});else await page.getByRole('button',{name:'重取本次结果',exact:true}).click();
        await waitFree(page,'main');const after=await view(c);assert.equal(after.rolls.length,1);assert.equal(after.deadline,before);await close(context);checkpoint(refresh?'refresh resumes accepted request without reroll or deadline extension':'retry returns same accepted request without reroll');
    }
    {
        const c=await create(),{context,page}=await attach(browser,c);await page.getByRole('button',{name:'打开试玩设置'}).click();await page.locator('#late').check();await page.getByRole('button',{name:'收起',exact:true}).click();await page.getByRole('button',{name:'点按掷骰',exact:true}).click();await pause(1000);assert.equal(await page.locator('.die').getAttribute('data-value'),'');assert.equal(await page.locator('.pawn[data-pawn="0"]').getAttribute('transform'),'translate(176.5,31)');await waitFree(page,'main');await close(context);checkpoint('late acknowledgement reveals no speculative dice face or movement');
    }
    // Real six-second response windows, with UI outcomes following the same shared money rules.
    for(const defense of ['barrier','pay']){
        const c=await create({scenario:'economy',bots:true}),{context,page}=await attach(browser,c);await waitFree(page,'upgrade');await page.locator('[data-action="upgrade"]').click();await waitFree(page,defense);await layout(page,'response-'+defense,376,818);await shot(page,'response-'+defense);await page.locator('[data-action="'+defense+'"]').click();
        await pause(100);const v=await view(c);assert.equal(v.state.seats[0].cash,defense==='barrier'?10:50);assert.equal(v.board.find(n=>n.id==='13').owner,defense==='barrier'?0:-1);await close(context);checkpoint('expansion then '+defense+' exact cash, ownership and liquidation');
    }
    {
        const c=await create({scenario:'last',bots:true}),{context,page}=await attach(browser,c);await waitFree(page,'pay');assert.equal(await page.locator('[data-action="barrier"]').count(),0);await page.locator('[data-action="pay"]').click();await page.getByRole('heading',{name:'咲夜获胜',exact:true}).waitFor();await shot(page,'bankruptcy-result');const v=await view(c);assert(v.state.seats[0].eliminated&&v.state.finished);assert.deepEqual(v.state.hand,[]);await close(context);checkpoint('no barrier option when unheld; bankruptcy -> last survivor result');
    }
    const timed=await view(timeout);assert(timed.turn>=1&&timed.rolls.filter(r=>r.turn===0).length===1&&timed.rolls[0].automatic,'natural 22s decision deadline defaults exactly once per turn');
    const raceAck=await raceResult;await pause(300);const raced=await view(race);assert.equal(raced.rolls.filter(r=>r.turn===0).length,1,'deadline vs manual roll draws only once for this decision');const repeat=await json('/api/preview/'+race.id+'/action',raceCommand,race.token);assert.equal(repeat.rolls.length,raced.rolls.length);assert.equal(repeat.retry,true);results.checks.push('natural timeout and near-deadline request/retry settle one D6');results.timeout={timedOutRoll:timed.rolls[0],manualRaceAccepted:raceAck.accepted,raceRoll:raced.rolls[0]};
    const recording=path.resolve('planning/evidence/StageV24/dice-route-buy.mp4');results.recording=fs.existsSync(recording)?recording:null;
    assert.deepEqual(results.errors,[]);results.status='PASS';console.log(JSON.stringify({status:results.status,checks:results.checks,layouts:results.layouts.length,recording:results.recording}));
 }finally{fs.writeFileSync(path.join(out,'verification.json'),JSON.stringify(results,null,2));await browser.close();}
})().catch(e=>{fs.writeFileSync(path.join(out,'failure.txt'),String(e.stack));console.error(e);process.exitCode=1;});
