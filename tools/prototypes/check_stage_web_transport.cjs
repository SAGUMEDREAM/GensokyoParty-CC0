// SPDX-License-Identifier: CC0-1.0
const fs=require('fs'),path=require('path'),assert=require('assert/strict'),crypto=require('crypto');
const native=path.resolve(process.argv[2]),output=path.resolve(process.argv[3]);
const report={kind:'Actual isolated Windows authority HTTP contract',checks:[]};
const sleep=ms=>new Promise(r=>setTimeout(r,ms));
async function until(fn,label){for(let i=0;i<150;i++){const v=await fn();if(v)return v;await sleep(100);}throw Error(label);}
async function control(value){const target=path.join(native,'control.txt');await until(()=>!fs.existsSync(target),'pending native command');fs.writeFileSync(target+'.pending',value);fs.renameSync(target+'.pending',target);await until(()=>!fs.existsSync(target),'native command '+value);await sleep(150);}
const status=JSON.parse(fs.readFileSync(path.join(native,'status.json'),'utf8')),base=new URL(status.url).origin;
async function request(route,body,token){const r=await fetch(base+'/api/web/'+route,{method:body?'POST':'GET',headers:{...(body?{'Content-Type':'application/json'}:{}),...(token?{Authorization:'Bearer '+token}:{})},body:body?JSON.stringify(body):undefined,signal:AbortSignal.timeout(8000)});assert.equal(r.status,200);return r.json();}
const view=token=>request(token?'me':'public',null,token);
const command=(v,token,action)=>({protocol:v.protocol,resources:v.resources,rules:v.state.rules,sessionId:v.state.sessionId,version:v.state.version,decisionId:v.state.decisionId,requestId:crypto.randomUUID(),token,action});
async function action(token,id){const v=await view(token),c=command(v,token,id);return {command:c,reply:await request('action',c,token)};}
(async()=>{try{
 await control('restart');const initial=await view();assert.equal(initial.resources,process.env.GP_WEB_RESOURCES||'stage-web-20261208.3');
 const codes=fs.readFileSync(process.env.USERPROFILE + '/AppData/LocalLow/DefaultCompany/GensokyoParty/stage-seat-codes.txt','utf8').match(/[A-F0-9]{8}/g),tokens=[];
 const bad={...command(initial,'',''),code:codes[0],protocol:'old'};assert(!(await request('claim',bad)).state.ok);
 for(let i=0;i<4;i++){const c={...command(await view(),'',''),code:codes[i]},v=await request('claim',c);assert.equal(v.state.seat,i);tokens.push(v.state.token);assert((await action(tokens[i],'ready')).reply.accepted);}
 assert(!(await request('me')).state.ok);report.checks.push('Four one-use authenticated seats, independent protocol validation, unauthorized me refused');
 await control('start');const rolled=await action(tokens[0],'roll');assert(rolled.reply.accepted);assert.equal(rolled.reply.raw,2);assert.equal(rolled.reply.steps,2);assert.equal(rolled.reply.motion.path.length,2);
 assert.equal(rolled.reply.events.at(-1).beforePhase,'roll');assert.equal(rolled.reply.events.at(-1).decisionSeat,0);
 await until(async()=>!(await view()).state.busy,'native movement');const before=await view(tokens[0]),quote=before.decisions.find(q=>q.action==='buy');assert(quote);
 for(const field of ['protocol','resources','rules','sessionId']){const c=command(before,tokens[0],'buy');c[field]='incompatible';assert(!(await request('action',c,tokens[0])).accepted);assert.equal((await view()).state.version,before.state.version);}
 const bought=await action(tokens[0],'buy');assert(bought.reply.accepted);assert.equal(bought.reply.state.seats[0].cash,quote.bill.after);
 const duplicate=await request('action',bought.command,tokens[0]);assert(duplicate.accepted&&duplicate.retry);assert.equal(duplicate.state.seats[0].cash,quote.bill.after);
 report.checks.push('Actual ordinary 2-to-2 path, pre-action association, all version boundaries, authoritative quote and duplicate payment');
 const publicView=await view();assert.equal(publicView.state.hand.length,0);assert.equal(publicView.state.actions.length,0);assert.equal(publicView.state.token,'');assert.equal(publicView.decisions.length,0);
 for(const token of tokens)assert(!JSON.stringify(publicView).includes(token));
 const oldStream=publicView.streamId,session=publicView.state.sessionId;await control('scenario:route');const next=await view();assert.equal(next.state.sessionId,session);assert.notEqual(next.streamId,oldStream);assert.equal(next.scenario,'rehearsal');assert.equal(next.state.phase,'route');
 const stale={...bought.command,requestId:crypto.randomUUID()};assert(!(await request('action',stale,tokens[0])).accepted);
 report.checks.push('Public privacy, explicitly labelled same-room rehearsal stream replacement and stale intent rejection');
 await control('restart');const fresh=await view();assert.notEqual(fresh.state.sessionId,session);assert(!(await view(tokens[0])).state.ok);assert.equal(fresh.state.started,false);
 report.checks.push('Restart creates fresh room, revokes credentials and leaves lobby ready for real Canvas QA');report.result='PASS';
 }catch(error){report.result='FAIL';report.failure=error.stack;throw error;}
 finally{fs.mkdirSync(path.dirname(output),{recursive:true});fs.writeFileSync(output,JSON.stringify(report,null,2));}
 console.log(JSON.stringify(report,null,2));
})().catch(error=>{console.error(error.stack);process.exitCode=1;});
