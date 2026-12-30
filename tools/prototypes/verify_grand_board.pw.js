// SPDX-License-Identifier: CC0-1.0
// Invoked by playwright-cli run-code --filename. Only exercises visible UI and reads the evidence probe.
async (page) => {
  const checks = [], errors = [], external = [];
  const check = (name, ok, detail = null) => {
    if (!ok) throw new Error(name + ': ' + JSON.stringify(detail));
    checks.push({name, result: 'PASS', detail});
  };
  const state = () => page.evaluate(() => window.__boardPreview());
  const ready = () => page.waitForFunction(() => window.__boardPreview && document.getElementById('load-screen').classList.contains('hide') && Number(getComputedStyle(document.getElementById('load-screen')).opacity)<.001);
  page.on('pageerror', e => errors.push(e.message));
  page.on('request', r => {if (/^https?:/.test(r.url())) external.push(r.url());});
  await page.setViewportSize({width:1600, height:1000});
  await page.reload();
  await ready();
  check('file URL loads standalone', page.url().startsWith('file:///'));
  let s = await state();
  check('starts in overview', s.overview && !s.follow, s);
  check('all embedded images loaded', await page.evaluate(() => [...document.images].every(i => i.complete && i.naturalWidth > 0)));
  check('embedded font ready', await page.evaluate(() => document.fonts.check('14px GPBoard')));
  await page.screenshot({path:'output/playwright/P-UI-01/desktop-overview.png'});

  const seats = [], targets = [];
  for (let i=0;i<4;i++) {
    await page.getByRole('button', {name:'切换下一位旅伴 →', exact:true}).click();
    await page.waitForFunction(() => {const s=window.__boardPreview();return s.follow && Math.hypot(s.target[0]-s.desired[0],s.target[2]-s.desired[2])<1;});
    s = await state();seats.push(s.active);targets.push(s.target);
  }
  check('four turn changes focus all four characters', JSON.stringify(seats)===JSON.stringify(['marisa','cirno','sanae','reimu']), {seats,targets});
  check('turn camera changes world position', Math.hypot(targets[0][0]-targets[1][0],targets[0][2]-targets[1][2])>20, targets);
  await page.screenshot({path:'output/playwright/P-UI-01/desktop-follow.png'});

  await page.mouse.move(700,500);
  await page.mouse.down();
  await page.mouse.move(880,555,{steps:10});
  await page.mouse.up();
  s=await state();
  check('drag suspends automatic follow', !s.follow&&!s.overview, s);
  const before=s.view;
  await page.mouse.wheel(0,250);
  await page.waitForFunction(v=>window.__boardPreview().view>v+3,before);
  s=await state();check('wheel zoom remains under manual control',!s.follow&&s.view>before+3,s);
  await page.getByRole('button',{name:'跟随灵梦',exact:true}).click();
  await page.waitForFunction(()=>window.__boardPreview().follow);
  check('Follow restores camera ownership',(await state()).follow);
  await page.keyboard.press('m');
  await page.waitForFunction(()=>window.__boardPreview().overview);
  check('M enters overview',(await state()).overview);
  await page.locator('#minimap').click({position:{x:65,y:55}});
  s=await state();check('minimap navigation pans freely',!s.follow&&!s.overview,s);
  await page.keyboard.press('f');
  await page.waitForFunction(()=>window.__boardPreview().follow);

  await page.getByRole('button',{name:'掷骰出发',exact:true}).click();
  await page.waitForFunction(()=>window.__boardPreview().phase==='route',null,{timeout:20000});
  s=await state();check('dice movement reaches a route choice',s.node===3&&s.phase==='route',s);
  await page.keyboard.press('Escape');
  check('Escape cannot hide a required route choice',await page.getByRole('button',{name:/沿主路前进/}).isVisible());
  await page.screenshot({path:'output/playwright/P-UI-01/desktop-route.png'});
  await page.getByRole('button',{name:/沿主路前进/}).click();
  await page.waitForFunction(()=>window.__boardPreview().phase==='arrived');
  s=await state();check('route completes at fixture node 04',s.node===4&&s.cash===1200,s);
  await page.getByRole('button',{name:'经营这里 · 180 币',exact:true}).click();
  s=await state();check('purchase updates visible cash and ownership',s.cash===1020&&s.owners['4']===0&&s.phase==='done',s);
  await page.screenshot({path:'output/playwright/P-UI-01/desktop-purchase.png'});
  await page.getByRole('button',{name:'下一位旅伴',exact:true}).click();
  s=await state();check('next turn after a purchase follows Marisa',s.active==='marisa'&&s.follow,s);

  await page.getByRole('button',{name:'操作说明',exact:true}).filter({visible:true}).click();
  await page.getByRole('checkbox',{name:/减弱动态/}).check();
  check('reduced motion enabled',(await state()).reduced);
  await page.getByRole('button',{name:'回到巡游',exact:true}).click();
  await page.getByRole('button',{name:'重置演示',exact:true}).click();
  s=await state();check('reset restores funds and removes ownership',s.active==='reimu'&&s.cash===1200&&Object.keys(s.owners).length===0&&s.turn===1,s);

  await page.setViewportSize({width:390,height:844});
  await page.getByRole('button',{name:'操作说明',exact:true}).filter({visible:true}).click();
  check('mobile help is reachable',await page.getByRole('heading',{name:'把棋盘交给镜头'}).isVisible());
  await page.getByRole('button',{name:'回到巡游',exact:true}).click();
  const bounds=await page.evaluate(()=>({scrollWidth:document.documentElement.scrollWidth,clientWidth:document.documentElement.clientWidth,main:document.getElementById('main-action').getBoundingClientRect().toJSON(),mini:document.getElementById('minimap').getBoundingClientRect().toJSON()}));
  check('390px viewport has no horizontal overflow',bounds.scrollWidth===bounds.clientWidth,bounds);
  check('mobile primary button stays inside viewport',bounds.main.left>=0&&bounds.main.right<=390&&bounds.main.height>=43,bounds.main);
  await page.screenshot({path:'output/playwright/P-UI-01/mobile-follow.png'});
  await page.getByRole('button',{name:'掷骰出发',exact:true}).click();
  await page.waitForFunction(()=>window.__boardPreview().phase==='route');
  check('manual reduced motion disables dialog transitions', await page.evaluate(()=>parseFloat(getComputedStyle(document.getElementById('detail')).animationDuration)<.001));
  await page.screenshot({path:'output/playwright/P-UI-01/mobile-route.png'});
  await page.getByRole('button',{name:/抄一条近路/}).click();
  await page.waitForFunction(()=>window.__boardPreview().phase==='arrived');
  check('shortcut takes node 03 to node 06',(await state()).node===6,await state());
  await page.setViewportSize({width:1600,height:1000});
  await page.getByRole('button',{name:'自动巡游',exact:true}).click();
  check('automatic tour toggles on',(await state()).auto);
  await page.getByRole('button',{name:'暂停巡游',exact:true}).click();
  check('automatic tour toggles off',!(await state()).auto);
  await page.context().setOffline(true);
  await page.reload();
  await ready();
  check('file reload works with network offline',(await state()).overview);
  check('no external HTTP requests',external.length===0,external);
  check('no JavaScript page errors',errors.length===0,errors);
  await page.screenshot({path:'output/playwright/P-UI-01/desktop-offline.png'});
  await page.context().setOffline(false);
  return {task:'P-UI-01',url:page.url(),checks,errors,externalRequests:external,final:await state(),note:'Chromium desktop + 390x844 viewport simulation, not a phone acceptance or Unity performance result.'};
}
