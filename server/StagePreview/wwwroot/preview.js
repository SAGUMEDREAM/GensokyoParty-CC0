// SPDX-License-Identifier: CC0-1.0
'use strict';
const $=s=>document.querySelector(s),content=$('#content'),drawer=$('#drawer');
const heroes={reimu:['博丽灵梦','灵梦','梦想封印',2,'自己的负面随机事件前，可取消本次损失。'],sakuya:['十六夜咲夜','咲夜','时间停止',2,'掷骰后可将骰点加一或减一，按调整后的点数走格。占用本回合主动机会。'],youmu:['魂魄妖梦','妖梦','二刀流',2,'落点付租前，减免租金的40%，向下取整。与通行护符择一。'],yukari:['八云紫','八云紫','隙间',3,'替代掷骰，沿主环前方1–4格选择落点。占用主动机会。']};
const cardIds={'疾风符':'wind','商业许可':'license','通行护符':'charm','极限火花':'spark:','追讨符':'demand:','折半结界':'barrier'};
const seatName=i=>String.fromCharCode(65+i)+'席';
const query=new URLSearchParams(location.search),isPublic=query.get('public')==='1';
const live=!!document.querySelector('meta[name="gp-authority"]'),storage=live?'gp-unity-portrait':'gp-portrait';
let credentials=isPublic?{id:live?'unity':query.get('room'),token:''}:JSON.parse(localStorage.getItem(storage+'-session')||'null');
let pending=isPublic?null:JSON.parse(localStorage.getItem(storage+'-pending')||'null');
let snapshot=null,processing=false,rolling=false,shownRoll=0,shownMotion=0,panelKey='',boardKey='',held=null,displayNodes={},camera='all';
let reduced=matchMedia('(prefers-reduced-motion: reduce)').matches,dropNext=false,lateNext=false,lastResponse='';
let uiRoll=null,receivedAt=performance.now(),polling=false,sending=false,throwLift=0,pan=null,panOffset={x:0,y:0};
const sleep=ms=>new Promise(resolve=>setTimeout(resolve,ms));
function el(tag,text,cls){const n=document.createElement(tag);if(text!==undefined)n.textContent=text;if(cls)n.className=cls;return n;}
function button(text,fn,cls='',note=''){const b=el('button',text,cls);b.type='button';if(note)b.append(el('small',note));b.onclick=fn;return b;}
function save(){localStorage.setItem(storage+'-session',JSON.stringify(credentials));if(pending)localStorage.setItem(storage+'-pending',JSON.stringify(pending));else localStorage.removeItem(storage+'-pending');}
function statePath(){return live?'/api/portrait/'+(isPublic?'public':'me'):'/api/preview/'+credentials.id+(isPublic?'/public':'');}
function showJoin(){
    snapshot=null;credentials=null;pending=null;save();content.replaceChildren(el('h2','进入舞台'),el('p','输入主持私下提供的席位码；同一席可刷新恢复。'));
    const form=el('form'),code=el('input');code.placeholder='席位码';code.autocomplete='off';code.maxLength=8;code.setAttribute('aria-label','席位码');
    const enter=el('button','认领席位','primary');enter.type='submit';form.append(code,enter);content.append(form);
    form.onsubmit=async e=>{e.preventDefault();enter.disabled=true;try{const next=await request('/api/portrait/claim',{code:code.value.trim()});if(!next.state.ok)throw new Error(next.state.error);credentials={id:'unity',token:next.state.token};save();await apply(next,false);}catch(error){failure(error);}finally{enter.disabled=false;}};
}
async function request(path,body){const res=await fetch(path,{method:body?'POST':'GET',headers:{...(body?{'Content-Type':'application/json'}:{}),...(credentials?.token?{Authorization:'Bearer '+credentials.token}:{})},...(body?{body:JSON.stringify(body)}:{})});if(!res.ok)throw new Error('主机暂不可用（'+res.status+'）');return res.json();}
async function newGame(options={seat:0,scenario:'normal',bots:true}){
    closeDrawer();processing=true;rolling=false;held=null;pending=null;shownRoll=shownMotion=0;uiRoll=null;displayNodes={};panelKey='';
    const response=await request('/api/preview',options);credentials={id:response.id,token:response.token};save();
    snapshot=null;boardKey='';processing=false;await apply(response.snapshot,false);
}
function mine(){return snapshot?.state.seats[snapshot.state.seat];}
function myDecision(){const s=snapshot?.state;return s&&s.seat>=0&&s.seat===s.decisionSeat&&!mine().eliminated&&!s.finished;}
function canThrow(){return myDecision()&&snapshot.state.phase==='roll'&&!snapshot.state.busy&&!pending&&!processing;}
function closeDrawer(){if(drawer.open)drawer.close();}
function showDrawer(title,build){$('#drawer-title').textContent=title;$('#drawer-body').replaceChildren();build($('#drawer-body'));if(!drawer.open)drawer.showModal();}
function commandButton(text,id,cls='',note=''){const b=button(text,()=>submit(id),cls,note);b.dataset.action=id;return b;}
function optionButton(option,primary=false){return commandButton(option.label.replace(/P\b/g,'灵力'),option.id,primary?'primary':'');}
function currentOptions(){return snapshot?.state.actions||[];}
function showSettings(){
    if(live){showDrawer('舞台与操作',body=>{
        body.append(el('p','本页与Windows大屏使用同一局。按住骰子，松手投掷；落点后选路、买店或处理通行费。'),el('p','刷新会恢复当前席位；主机新开房间后需重新认席。','small'));
        body.append(button('重新认领席位',()=>{closeDrawer();showJoin();}));
        const link=el('a','查看公共战况 ↗');link.href='/?public=1';link.target='_blank';link.rel='noopener';body.append(link);
    });return;}
    showDrawer('试玩设置',body=>{
        body.append(el('p','这是本地预览主机，调用现有C#舞台规则。棋盘为交互示意；尚未接入Unity画面、WebGL或真实舞台联机。','small'));
        if(!isPublic){
            const grid=el('div',undefined,'settings-grid');
            const seat=el('select');seat.id='choose-seat';seat.setAttribute('aria-label','选择本人席位');Object.entries(heroes).forEach(([id,h],i)=>{const o=el('option',seatName(i)+' · '+h[0]);o.value=i;seat.append(o);});seat.value=String(snapshot?.state.seat??0);
            const scenario=el('select');scenario.id='choose-scenario';scenario.setAttribute('aria-label','选择对局或演练');
            for(const [id,name] of [['normal','正常随机对局 · 四人十二轮'],['economy','定向演练 · 扩建与追讨'],['route','定向演练 · 红雾选路与购店'],['last','定向演练 · 变卖、破产与幸存'],['heat','定向演练 · 热源快递'],['flower','定向演练 · 白玉楼花信']]){const o=el('option',name);o.value=id;scenario.append(o);}
            const auto=el('input');auto.type='checkbox';auto.id='bots';auto.checked=true;const autoLabel=el('label');autoLabel.append(auto,document.createTextNode('其余席自动行动'));
            grid.append(seat,scenario,autoLabel,button('开新局',()=>newGame({seat:Number(seat.value),scenario:scenario.value,bots:auto.checked}).catch(failure),'primary'));
            body.append(grid);
        }
        const grid=el('div',undefined,'settings-grid');
        function check(id,text,value,change){const input=el('input');input.type='checkbox';input.id=id;input.checked=value;input.onchange=()=>change(input.checked);const label=el('label');label.append(input,document.createTextNode(text));grid.append(label);}
        check('reduced','减弱动态',reduced,v=>{reduced=v;document.body.classList.toggle('no-motion',v);});
        if(!isPublic){check('drop','模拟下一次回执丢失',dropNext,v=>dropNext=v);check('late','模拟下一次回执晚到',lateNext,v=>lateNext=v);}
        const link=el('a','打开同局公共画面 ↗');link.href='/?public=1&room='+credentials.id;link.target='_blank';link.rel='noopener';grid.append(link);
        body.append(grid,el('p','手势只影响演出，不发送点数。多个决定共用本席时限，动画、重试与刷新均不延长。定向演练使用预设局面和手牌，普通局整副洗牌随机发牌。','small'));
    });
}
function showHand(){
    if(isPublic)return;
    showDrawer('我的手牌 · '+snapshot.state.hand.length+'/3',body=>{
        if(!snapshot.state.hand.length)body.append(el('p','当前没有符卡，等待卡台、事件或规则补牌。'));
        snapshot.state.hand.forEach((card,i)=>body.append(button(card,()=>showCard(card,i),'',snapshot.state.cardHelp[i].replace(/P\b/g,'灵力')+' · 使用消耗1张')));
        body.append(el('p','仅显示本席实际持有的牌。读牌和返回不消耗主动机会。','small'));
    });
}
function showCard(card,index){
    showDrawer(card,body=>{
        body.append(el('p',snapshot.state.cardHelp[index].replace(/P\b/g,'灵力')+' · 使用消耗1张'));
        const prefix=cardIds[card],options=currentOptions().filter(o=>o.id===prefix||prefix.endsWith(':')&&o.id.startsWith(prefix));
        if(!options.length)body.append(el('p','当前未到使用时机、灵力不足或本回合机会已用。请等主机开放对应动作。','account'));
        for(const o of options)body.append(button('确认使用 · '+o.label.replace(/P\b/g,'灵力'),()=>submit(o.id),'primary'));
        body.append(button('返回手牌',showHand));
    });
}
function showSkill(){
    if(isPublic)return;
    const hero=heroes[mine().character];
    showDrawer(hero[2]+' · '+hero[3]+'灵力',body=>{
        body.append(el('p',hero[4]),el('p','当前灵力 '+mine().power+'/5；成功使用后，下个本人回合冷却，再下一回合恢复。','account'));
        const options=currentOptions().filter(o=>['plus','minus','reimu','youmu'].includes(o.id)||o.id.startsWith('gap:'));
        if(options.length)options.forEach(o=>body.append(optionButton(o,true)));
        else {const reason=mine().power<hero[3]?'还差 '+(hero[3]-mine().power)+' 点灵力':snapshot.state.round<snapshot.skillReadyRound?'冷却中 · 第'+snapshot.skillReadyRound+'轮本人回合恢复':'当前未到技能窗口，或主动机会已用';const b=button(reason,()=>{});b.disabled=true;body.append(b);}
    });
}
function showShops(){
    if(isPublic)return;
    showDrawer('我的经营与资产',body=>{
        const shops=snapshot.board.filter(n=>n.owner===snapshot.state.seat),score=snapshot.scores[snapshot.state.seat];
        body.append(el('p','现金 '+score.cash+' + 地产/升级折算 '+score.assets+' + 名望 '+score.fame+' = '+score.score+'分','account'));
        if(!shops.length)body.append(el('p','尚未持有商铺。停在无主店时可购买。'));
        shops.forEach(n=>{const item=el('div',undefined,'info-card');item.append(el('b',n.name+' · Lv.'+n.level),el('p','落点租金 '+n.rent+' · 过店费 '+n.fee));const invest=currentOptions().find(o=>o.id==='invest:'+n.index);if(invest)item.append(optionButton(invest,true));body.append(item);});
        currentOptions().filter(o=>o.id.startsWith('job:')).forEach(o=>body.append(optionButton(o)));
        body.append(el('p',mine().commission,'small'));
    });
}
function publicSeat(i){const seat=snapshot.state.seats[i];showDrawer(seatName(i)+' · '+heroes[seat.character][0],body=>body.append(el('p','现金 '+seat.cash+'币 · 灵力 '+seat.power+'/5 · 名望 '+seat.fame),el('p','当前地点：'+seat.place),el('p',seat.eliminated?'已经破产，正在观战。':'仍在场。对手手牌保持私有。','small')));}
function renderSeats(){
    const row=$('.seats');if(!row.children.length){for(let i=0;i<4;i++){const b=button('',()=>publicSeat(i),'art-seat');b.dataset.seat=i;const img=el('img');img.width=136;img.height=204;b.append(img,el('span','', 'badge'),el('span','', 'name'),el('span','', 'cash'));row.append(b);}}
    snapshot.state.seats.forEach((s,i)=>{const b=row.children[i],hero=heroes[s.character];const src='assets/'+s.character+'-portrait.webp';if(b.querySelector('img').getAttribute('src')!==src)b.querySelector('img').src=src;b.querySelector('img').alt=hero[0]+'立绘';b.querySelector('.badge').textContent=seatName(i)+(i===snapshot.state.seat?' · 我':'')+(i===snapshot.state.active?' · 行动':'');b.querySelector('.name').textContent=hero[1];b.querySelector('.cash').textContent=s.eliminated?'破产':s.cash+'币';b.classList.toggle('current',i===snapshot.state.active);b.classList.toggle('out',s.eliminated);b.setAttribute('aria-label','查看'+seatName(i)+hero[0]+'的公开资料');});
}
function xy(n){return {x:184+(n.x-n.z)*2.25,y:31+(n.x+n.z)*1.45};}
function routeNodes(short){let node=snapshot.state.seats[snapshot.state.active].node;const path=[node];for(let i=0;i<snapshot.remaining;i++){node=i===0&&short?snapshot.board[node].shortcut:snapshot.board[node].next;path.push(node);}return path;}
function points(path){return path.map(i=>{const p=xy(snapshot.board[i]);return p.x+','+p.y;}).join(' ');}
function drawBoard(){
    if(live)return;
    const board=$('#board'),nodes=snapshot.board;
    const roads=nodes.map(n=>{const a=xy(n),b=xy(nodes[n.next]);return `<path d="M${a.x} ${a.y}L${b.x} ${b.y}" stroke="#fdf0cf" stroke-width="9"/><path d="M${a.x} ${a.y}L${b.x} ${b.y}" stroke="#bda878" stroke-width=".6"/>`;}).join('');
    const shortcuts=nodes.filter(n=>n.shortcut>=0).map(n=>`<polyline points="${points([n.index,n.shortcut])}" fill="none" stroke="#50958c" stroke-width="4" stroke-dasharray="4 2"/>`).join('');
    const marks=nodes.map(n=>{const p=xy(n);return `<g><ellipse cx="${p.x}" cy="${p.y}" rx="5" ry="3.4" fill="${n.owner<0?'#ffefc6':['#a9544c','#5b7f99','#52775a','#8b698b'][n.owner]}" stroke="#9f8d60" stroke-width=".8"/><text x="${p.x}" y="${p.y+11}" class="node-label">${n.id}</text></g>`;}).join('');
    let paths='';if(snapshot.state.phase==='route')paths=`<polyline points="${points(routeNodes(false))}" class="route-main" fill="none" stroke-width="4"/><polyline points="${points(routeNodes(true))}" class="route-short" fill="none" stroke-width="3"/>`;
    board.innerHTML=`<defs><g id="tree"><path d="M0 5V-13" stroke="#816b49" stroke-width="2"/><path d="M-8 -3L0 -22L8 -3Z" fill="#557e65"/><path d="M-6 -12L0 -25L6 -12Z" fill="#719377"/></g><g id="house"><path d="M-12 0L0 6L12 0V-13L0 -19L-12 -13Z" fill="#e5d9bd"/><path d="M-16 -15L0 -24L16 -15L0 -7Z" fill="#826551"/><path d="M0 -7V6" stroke="#b69e7a"/></g><g id="torii"><path d="M-13 2V-20M13 2V-20M-20 -21Q0 -17 20 -21M-18 -12H18" fill="none" stroke="#ad594b" stroke-width="4"/></g></defs><path d="M35 104L209 8L372 112L229 283L38 215Z" fill="#719377" opacity=".25" transform="translate(0 7)"/><path d="M35 104L209 8L372 112L229 283L38 215Z" fill="#d7dcb5" stroke="#92a47e"/><path d="M260 39Q237 75 268 104T264 187" fill="none" stroke="#9cc9ca" stroke-width="21"/><path d="M80 150L121 112L153 168Z" fill="#a0b094"/><path d="M110 140L121 112L138 145Z" fill="#d8ddc7"/>${roads}${shortcuts}${paths}${marks}<g opacity=".9"><use href="#torii" x="177" y="19"/><use href="#house" x="220" y="38"/><use href="#house" x="242" y="49"/><use href="#house" x="306" y="101"/><use href="#house" x="322" y="111"/><use href="#tree" x="93" y="113"/><use href="#tree" x="70" y="133"/><use href="#tree" x="97" y="158"/><use href="#tree" x="169" y="207"/><use href="#tree" x="184" y="228"/><use href="#tree" x="235" y="215"/><use href="#tree" x="245" y="238"/></g><g id="pawns"></g>`;
    for(const s of snapshot.state.seats){if(s.eliminated)continue;const at=displayNodes[s.seat]??s.node,p=xy(nodes[at]),g=document.createElementNS('http://www.w3.org/2000/svg','g');g.setAttribute('class','pawn');g.dataset.pawn=s.seat;g.setAttribute('transform',`translate(${p.x+(s.seat-1.5)*5},${p.y})`);g.innerHTML=`<ellipse cx="0" cy="1" rx="9" ry="3.5" fill="#183c3b44"/><image href="assets/${s.character}-chibi.png" x="-17" y="-38" width="34" height="43"/><circle cy="5" r="5.5" fill="${['#a9544c','#5b7f99','#52775a','#8b698b'][s.seat]}"/><text y="8">${String.fromCharCode(65+s.seat)}</text>`;board.querySelector('#pawns').append(g);}
    setCamera();
}
function setCamera(){if(live){$('#live-board').style.objectFit=camera==='all'?'contain':'cover';return;}if(!snapshot)return;const p=xy(snapshot.board[snapshot.state.seats[snapshot.state.active].node]);$('#board').setAttribute('viewBox',camera==='all'?`${panOffset.x} ${panOffset.y} 400 300`:`${p.x-120} ${p.y-100} 240 180`);}
function paintFace(value){const die=$('.die');if(!die)return;die.classList.toggle('veiled',!value);die.dataset.value=value||'';const faces=[[4],[0,8],[0,4,8],[0,2,6,8],[0,2,4,6,8],[0,2,3,5,6,8]];die.replaceChildren(...Array.from({length:9},(_,i)=>el('i',undefined,'pip'+(!value||!faces[value-1].includes(i)?' blank':''))));}
function dicePanel(reading,canRoll,face=null){
    const heading=el('div',undefined,'heading');heading.append(el('h2',canRoll?'轮到你掷骰':pending?'正在确认投掷':rolling?'骰子翻滚中':'掷骰结果'),el('span',snapshot.diceBonus?'D6 + '+snapshot.diceBonus:'D6 · 骰几点走几步'));
    const tray=el('div',undefined,'tray');tray.id='tray';tray.tabIndex=canRoll?0:-1;tray.setAttribute('role',canRoll?'button':'img');tray.setAttribute('aria-label',canRoll?'按住骰子，松手投掷；也可轻点':'公共骰面');tray.setAttribute('aria-disabled',String(!canRoll));
    const scene=el('div',undefined,'die-scene');scene.append(el('i',undefined,'shadow'),el('div',undefined,'die'));tray.append(scene);
    content.append(heading,tray,el('p',reading,'roll-reading'));
    if(canRoll)content.append(commandButton('点按掷骰','roll','primary roll-button'));
    else if(pending)content.append(button('重取本次结果',recover,'roll-button'));
    paintFace(face);
    if(canRoll){trayEvents(tray);}
}
function trayEvents(tray){
    tray.onpointerdown=e=>{if(!canThrow()||held||e.button!==0)return;e.preventDefault();held={id:e.pointerId,x:e.clientX,y:e.clientY,dx:0,dy:0};tray.setPointerCapture(e.pointerId);tray.classList.add('holding');};
    tray.onpointermove=e=>{if(!held||held.id!==e.pointerId)return;held.dx=Math.max(-28,Math.min(28,e.clientX-held.x));held.dy=Math.max(-35,Math.min(12,e.clientY-held.y));tray.style.setProperty('--dx',held.dx+'px');tray.style.setProperty('--dy',held.dy+'px');};
    tray.onpointerup=e=>{if(!held||held.id!==e.pointerId)return;const lift=-held.dy;resetHold();submit('roll',lift);};
    tray.onpointercancel=resetHold;tray.onlostpointercapture=resetHold;
    tray.onkeydown=e=>{if((e.key===' '||e.key==='Enter')&&!e.repeat&&canThrow()){e.preventDefault();held={keyboard:true};tray.classList.add('holding');}};
    tray.onkeyup=e=>{if((e.key===' '||e.key==='Enter')&&held?.keyboard){e.preventDefault();resetHold();submit('roll');}};
    tray.onblur=resetHold;
}
function resetHold(){held=null;const tray=$('#tray');if(tray){tray.classList.remove('holding');tray.style.removeProperty('--dx');tray.style.removeProperty('--dy');}}
function billText(action){const q=snapshot.bills?.find(b=>b.action===action)?.quote;if(!q)return '';const sales=q.sales.map(i=>snapshot.board[i].name).join('、');return (sales?'将变卖 '+sales+'；':'')+'实付 '+q.paid+' · 余 '+q.after+(q.shortfall?' · 缺口'+q.shortfall+'，破产':'');}
function decisionQuote(action){return snapshot.decisions.find(q=>q.action===action);}
function balanceSummary(quote){
    const row=el('div',undefined,'quote-summary');
    for(const [title,value] of [['当前现金',quote.before],['本次支付',quote.bill.paid],['付款后余额',quote.bill.after]]){const item=el('div');item.append(el('span',title),el('b',value+'币'));row.append(item);}return row;
}
function quotedButton(title,id,primary=false){
    const quote=decisionQuote(id),bill=quote.bill,b=commandButton(title,id,primary?'primary':'');
    b.append(el('strong',(quote.power?quote.power+'灵力 · ':'')+(bill.due?bill.due+'币':'不花费'),'quote-cost'),el('small','余额 '+bill.after+'币'));
    if(bill.sales.length)b.append(el('small','变卖 '+bill.sales.map(i=>snapshot.board[i].name).join('、'),'sale-note'));
    if(bill.shortfall)b.append(el('small','缺口'+bill.shortfall+'币 · 破产','sale-note'));
    return b;
}
function renderPanel(force=false){
    const s=snapshot.state,key=[s.decisionId,s.busy,s.paused,s.started,s.seat,pending?.requestId,processing,rolling,uiRoll?.sequence,uiRoll?.confirmed].join('|');
    if(!force&&key===panelKey)return;if(held&&canThrow())return;resetHold();panelKey=key;content.replaceChildren();content.classList.toggle('result-content',s.finished);
    content.closest('.decision').classList.toggle('many-options',myDecision()&&!pending&&!processing&&!rolling&&s.phase!=='roll'&&(['route','dice','response'].includes(s.phase)||s.actions.length>2));
    content.closest('.decision').classList.toggle('trade',myDecision()&&!s.busy&&!pending&&!processing&&!rolling&&['buy','upgrade'].includes(s.phase));
    if(live&&!s.started){content.append(el('h2','席位已入场'),el('p','选择角色，准备后由主机开场。'));
        const choices=el('div',undefined,'choices');for(const o of s.actions)choices.append(commandButton(o.id.startsWith('hero:')?Object.values(heroes)[Number(o.id.slice(5))][1]:o.label,o.id,o.id==='ready'?'primary':''));content.append(choices);return;}
    if(s.paused){content.append(el('h2','主机已暂停'),el('p','等候主持继续，当前决定和时限已保留。'));return;}
    if(pending?.action==='roll'||rolling||processing&&uiRoll){dicePanel(pending?'主机未确认，只等待本次结果':rolling?'指尖已松开，等待骰子落定':rollText(uiRoll),false,rolling||pending?null:uiRoll.raw);return;}
    if(pending){content.append(el('h2','正在确认'),el('p','正在等待本次决定的结果。'),button('重取本次结果',recover));return;}
    if(s.finished){
        const winners=s.seats.filter(p=>p.rank===1);content.append(el('h2',winners.map(p=>heroes[p.character][1]).join('、')+'获胜'),el('p',s.message));
        const ranks=el('div',undefined,'result-ranks');s.seats.slice().sort((a,b)=>a.rank-b.rank).forEach(p=>{const line=el('div',undefined,'rank');line.append(el('b',p.rank+' · '+heroes[p.character][1]),el('span',p.eliminated?'第'+(Math.floor(p.eliminatedTurn/4)+1)+'轮破产':p.score+'分'));ranks.append(line);});content.append(ranks);
        if(!isPublic){const choices=el('div',undefined,'choices');choices.append(button('排名与结算分项',showResults),button(live?'房间与连接':'再来一局',showSettings,'primary'));content.append(choices);}return;
    }
    if(canThrow()){dicePanel('按住抬起，松手掷出；轻点也有效。',true);return;}
    if(!myDecision()||s.busy){
        content.append(el('h2',mine()?.eliminated?'已破产 · 继续观战':s.phase==='response'?'等待'+seatName(s.decisionSeat)+'应答':seatName(s.active)+'行动 · 请稍候'));
        const last=snapshot.rolls.at(-1);if(last){dicePanel(rollText(last)+(last.automatic?' · 托管掷骰':''),false,last.raw);content.querySelector('.heading')?.remove();}
        else content.append(el('p',s.message,'waiting'));
        if(!isPublic)content.append(el('p','等待时仍可查看自己的手牌、技能和商铺。','small'));return;
    }
    if(s.phase==='dice'){
        const last=snapshot.rolls.at(-1);content.append(el('h2','原骰 '+snapshot.raw+' · 是否改点？'),el('p','保持原样免费。时停消耗2灵力，并占用主动机会。'));
        const choices=el('div',undefined,'choices stack');for(const o of s.actions){const steps=snapshot.raw+(o.id==='plus'?1:o.id==='minus'?-1:0)+snapshot.diceBonus;choices.append(commandButton((o.id==='dice'?'保持原样':o.id==='plus'?'时停 +1':'时停 −1')+' → '+steps+'步',o.id,o.id==='dice'?'primary':'',o.label.replace(/P\b/g,'灵力')));}content.append(choices);if(last)$('#public-die').textContent=rollText(last);return;
    }
    if(s.phase==='route'){
        content.append(el('h2','余 '+snapshot.remaining+' 步，走哪条路？'));
        const choices=el('div',undefined,'choices decision-actions');for(const o of s.actions){const quote=decisionQuote(o.id),node=snapshot.board[quote.node],b=quotedButton((o.id==='short'?'捷径':'主路')+' · '+quote.place,o.id,o.id==='short');b.querySelector('small').textContent='扣费后余额 '+quote.bill.after+'币';b.append(el('small',node.owner<0&&node.price?'落点可购 '+node.price+'币':node.owner>=0&&node.owner!==s.seat?'落点租金 '+node.rent+'币':'落点 '+node.name));const reward=o.label.split('；').slice(2).join('；').replace('（后续岔路按主路预估）','');if(reward)b.append(el('small',reward));choices.append(b);}content.append(choices,el('p','余额仅计途中费用；落点另结算。后续岔路按主路预估。','quote-footnote'));return;
    }
    const node=snapshot.board[mine().node];
    if(s.phase==='buy'||s.phase==='upgrade'){
        const purchase=s.phase==='buy',primary=s.actions.find(o=>o.id===(purchase?'buy':'upgrade'))||s.actions.find(o=>o.id==='license'),stay=decisionQuote('pass');
        content.append(el('h2',(purchase?'买下':'扩建')+node.name+'？'));
        if(primary){const quote=decisionQuote(primary.id);content.append(balanceSummary(quote),el('p',purchase?'基础租金 '+quote.baseRent+'币 · 一级过店费 '+quote.nextFee+'币':'Lv.'+quote.level+'→'+quote.nextLevel+' · 租 '+quote.rent+'→'+quote.nextRent+' · 过店 '+quote.fee+'→'+quote.nextFee,'quote-footnote'));}
        else content.append(el('p','当前现金不足，保留现金继续巡游。','account'));
        const choices=el('div',undefined,'choices decision-actions');choices.append(commandButton(purchase?'保留现金':'暂不扩建','pass','', '余额 '+stay.bill.after+'币'));
        if(primary)choices.append(commandButton((purchase?'购入 ':'扩建 ')+decisionQuote(primary.id).bill.paid+'币',primary.id,'primary','余额 '+decisionQuote(primary.id).bill.after+'币'));
        content.append(choices);
        const license=s.actions.find(o=>o.id==='license'&&o.id!==primary?.id);if(license){const quote=decisionQuote(license.id);content.append(commandButton('许可购入 '+quote.bill.paid+'币 · '+quote.power+'灵力',license.id,'license-choice','余额 '+quote.bill.after+'币'));}return;
    }
    if(s.phase==='response'){
        content.append(el('h2',seatName(s.active)+' · '+heroes[s.seats[s.active].character][1]+'追讨60币'),el('p','你的现金 '+mine().cash+'币 · '+(s.actions.some(o=>o.id==='barrier')?'持有折半结界':'没有可用结界'),'account'));
        const choices=el('div',undefined,'choices decision-actions');choices.append(quotedButton('直接支付','pay'));if(s.actions.some(o=>o.id==='barrier'))choices.append(quotedButton('使用结界','barrier',true));content.append(choices);return;
    }
    const titles={buy:'要买下'+node.name+'吗？',upgrade:'扩建'+node.name+'？',rent:'支付'+node.name+'租金',response:heroes[s.seats[s.active].character][1]+'向你追讨60币',event:'随机事件',draw:'手牌已满 · 保留哪一张？'};
    content.append(el('h2',titles[s.phase]||'当前决定'));
    if(s.phase==='buy')content.append(el('p','当前现金 '+mine().cash+'币 · 标价 '+node.price+'币','account'));
    else if(s.phase==='upgrade')content.append(el('p','Lv.'+node.level+' → Lv.'+(node.level+1)+' · 当前租 '+node.rent+' / 过店费 '+node.fee,'account'));
    else if(s.phase==='response')content.append(el('p',s.actions.some(o=>o.id==='barrier')?'持有折半结界，可将应付60减为30。':'手中没有可用的折半结界，需依法支付。','account'));
    else content.append(el('p',s.message));
    const choices=el('div',undefined,'choices'+(s.actions.length>2?' stack':''));
    for(const o of s.actions)choices.append(commandButton(o.label.replace(/P\b/g,'灵力'),o.id,['buy','license','upgrade','barrier'].includes(o.id)?'primary':'',billText(o.id)));
    content.append(choices);
}
function showResults(){showDrawer('结算分项',body=>{snapshot.scores.forEach(p=>{const card=el('div',undefined,'info-card');card.append(el('b',seatName(p.seat)+' · '+p.score+'分'),el('p','现金 '+p.cash+' + 地产/升级 '+p.assets+' + 名望 '+p.fame));body.append(card);});});}
function rollText(r){if(!r)return '';if(!r.confirmed)return seatName(r.seat)+' · 原骰 '+r.raw+'，等待改点选择';const modifier=r.steps-r.raw-snapshot.diceBonus;return seatName(r.seat)+' · 骰面 '+r.raw+(modifier?' · 改点'+(modifier>0?'+':'')+modifier:'')+(snapshot.diceBonus?' + '+snapshot.diceBonus:'')+' → '+r.steps+'步';}
function render(){
    if(!snapshot)return;const s=snapshot.state;renderSeats();
    $('#round').textContent='第'+s.round+'/'+s.roundLimit+'轮 · '+seatName(s.active)+'行动'+(snapshot.scenario==='normal'?'':' · 演练');
    $('#identity').textContent=isPublic?'公共画面':seatName(s.seat)+' · 我是'+heroes[mine().character][1];
    $('#resources').textContent=isPublic?'私牌不公开':mine().cash+'币 · 灵力'+mine().power+'/5 · 名望'+mine().fame;
    $('#place').textContent=s.seats[s.active].place+(snapshot.mist?' · 红雾':'' );
    $('#hand').textContent=isPublic?'公共战况':'手牌 · '+s.hand.length;$('#skill').textContent=isPublic?'公共骰面':heroes[mine().character][2]+' · '+heroes[mine().character][3]+'灵力';
    for(const id of ['hand','skill','shops'])$('#'+id).disabled=isPublic||(s.phase==='response'&&myDecision());
    renderPanel();const nextBoardKey=s.version+'|'+JSON.stringify(displayNodes);if(nextBoardKey!==boardKey){boardKey=nextBoardKey;drawBoard();}renderTime();
    const r=snapshot.rolls.at(-1);$('#public-die').hidden=!r;$('#public-die').textContent=r?rollText(r)+(r.automatic?' · 托管':''):'';
}
function renderTime(){if(!snapshot)return;const ms=snapshot.deadline-snapshot.now-(performance.now()-receivedAt);$('#timer').textContent=snapshot.state.paused?'已暂停':!snapshot.state.started?'准备中':snapshot.state.finished?'已结算':Math.max(0,Math.ceil(ms/1000))+'秒'+(snapshot.state.phase==='response'?'应答':'');}
async function apply(next,animate=true){
    if(!next.state.ok)throw new Error(next.state.error);
    if(snapshot&&next.state.version<snapshot.state.version)return;
    const previousResponse=lastResponse;snapshot=next;receivedAt=performance.now();lastResponse=next.state.phase==='response'?next.state.decisionId:'';
    if(lastResponse&&lastResponse!==previousResponse&&myDecision())closeDrawer();
    const r=next.rolls.at(-1),m=next.motion,newRoll=r&&r.sequence>shownRoll,newMotion=m&&m.sequence>shownMotion;
    if(newMotion&&animate)displayNodes[m.seat]=m.from;
    if(newRoll&&animate){
        processing=true;rolling=true;uiRoll=r;render();
        const die=$('.die');if(!reduced&&die)die.animate([{transform:'translateY(0) rotate(-8deg)'},{transform:`translate(18px,${-14-throwLift*.45}px) rotate(190deg)`,offset:.35},{transform:'translate(-10px,-5px) rotate(420deg)',offset:.72},{transform:'translateY(0) rotate(720deg)'}],{duration:640,easing:'ease-out'});
        await sleep(reduced?90:650);rolling=false;panelKey='';renderPanel(true);paintFace(r.raw);await sleep(reduced?70:250);
    }
    if(newRoll)shownRoll=r.sequence;
    if(newMotion&&animate){processing=true;for(const node of m.path){displayNodes[m.seat]=node;const p=xy(next.board[node]),pawn=$(`[data-pawn="${m.seat}"]`);if(pawn)pawn.setAttribute('transform',`translate(${p.x+(m.seat-1.5)*5},${p.y})`);await sleep(reduced?25:150);}}
    if(newMotion)shownMotion=m.sequence;
    displayNodes={};processing=false;rolling=false;uiRoll=null;render();
}
async function submit(action,lift=0){
    if(pending||processing||!currentOptions().some(o=>o.id===action))return;
    closeDrawer();throwLift=Math.max(0,Math.min(35,lift));pending={token:credentials.token,requestId:crypto.randomUUID(),decisionId:snapshot.state.decisionId,version:snapshot.state.version,action};
    save();panelKey='';renderPanel(true);
    await sendPending(lift);
}
async function sendPending(lift=0){
    if(!pending||processing||sending)return;
    sending=true;
    const command=pending,session=credentials.id,drop=dropNext,late=lateNext;dropNext=lateNext=false;
    try{
        const result=await request(live?'/api/portrait/action':'/api/preview/'+session+'/action',command);
        if(late)await sleep(1700);
        if(drop){content.querySelector('.roll-reading')?.replaceChildren(document.createTextNode('模拟回执丢失，主机可能已接受；请重取本次结果。'));return;}
        if(session!==credentials.id)return;
        pending=null;save();
        await apply(result);
        if(!result.accepted&&result.error){content.prepend(el('p',result.error,'logline'));}
    }catch(e){failure(e);}finally{sending=false;}
}
async function recover(){await sendPending();}
function failure(e){let note=content.querySelector('.connection-note');if(!note){note=el('p','','logline connection-note');content.prepend(note);}note.textContent=e.message+'；已保留本次请求，可重取结果。';if(!content.querySelector('button'))content.append(button('重取本次结果',pending?recover:sync));}
async function sync(){if(!credentials?.id||pending||processing||polling)return;polling=true;const session=credentials.id;try{const next=await request(statePath());if(live&&!next.state.ok){showJoin();return;}if(!pending&&!processing&&session===credentials?.id){content.querySelector('.connection-note')?.remove();await apply(next);}}catch(e){failure(e);}finally{polling=false;}}
$('#close').onclick=closeDrawer;$('#settings').onclick=showSettings;$('#hand').onclick=showHand;$('#skill').onclick=showSkill;$('#shops').onclick=showShops;
$('#map').onclick=()=>{camera='all';panOffset={x:0,y:0};setCamera();};$('#follow').onclick=()=>{camera='follow';setCamera();};
$('#board').onpointerdown=e=>{if(camera!=='all')return;pan={id:e.pointerId,x:e.clientX,y:e.clientY,from:{...panOffset}};e.currentTarget.setPointerCapture(e.pointerId);};
$('#board').onpointermove=e=>{if(!pan||pan.id!==e.pointerId)return;panOffset={x:pan.from.x-(e.clientX-pan.x),y:pan.from.y-(e.clientY-pan.y)};setCamera();};
$('#board').onpointerup=()=>pan=null;$('#board').onpointercancel=()=>pan=null;
window.addEventListener('blur',resetHold);document.addEventListener('visibilitychange',()=>{resetHold();if(!document.hidden){if(pending)recover();else sync();}});
document.body.classList.toggle('no-motion',reduced);
async function start(){
    try{
        if(isPublic){await sync();return;}
        if(credentials?.id){await apply(await request(statePath()),false);if(pending)await recover();}
        else if(live)showJoin();else await newGame();
    }catch(e){if(live){showJoin();return;}credentials=null;content.replaceChildren(el('h2','连接本地预览'),el('p','旧预览会话不可用，可开始新局。'),button('开始新的随机对局',()=>newGame().catch(failure),'primary'));}
}
if(live){const image=$('#live-board');image.hidden=false;let frameTimer;
    const nextFrame=()=>{clearTimeout(frameTimer);if(!document.hidden)image.src='/api/board.jpg?t='+Date.now();else frameTimer=setTimeout(nextFrame,1000);};
    image.onload=image.onerror=()=>frameTimer=setTimeout(nextFrame,500);nextFrame();
    $('#map').textContent='适应';$('#follow').textContent='填满';
}
setInterval(sync,350);setInterval(renderTime,100);start();
