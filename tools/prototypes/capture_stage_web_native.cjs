// SPDX-License-Identifier: CC0-1.0
const fs=require('fs'),path=require('path'),assert=require('assert/strict'),crypto=require('crypto');
const folder=path.resolve(process.argv[2]),sleep=ms=>new Promise(r=>setTimeout(r,ms));
async function until(fn,label){const end=Date.now()+20000;while(Date.now()<end){const value=await fn();if(value)return value;await sleep(100);}throw Error(label);}
async function control(value){const file=path.join(folder,'control.txt');await until(()=>!fs.existsSync(file),'control idle');fs.writeFileSync(file+'.pending',value);fs.renameSync(file+'.pending',file);await until(()=>!fs.existsSync(file),'control '+value);await sleep(150);}
async function status(){return until(()=>{try{return JSON.parse(fs.readFileSync(path.join(folder,'status.json'),'utf8'));}catch(error){if(['EBUSY','EACCES','ENOENT'].includes(error.code)||error instanceof SyntaxError)return null;throw error;}},'native status');}
(async()=>{
 const base=new URL((await status()).url).origin;
 async function request(route,body,token){const response=await fetch(base+'/api/web/'+route,{method:body?'POST':'GET',headers:{...(body?{'Content-Type':'application/json'}:{}),...(token?{Authorization:'Bearer '+token}:{})},body:body?JSON.stringify(body):undefined});assert.equal(response.status,200);return response.json();}
 const view=token=>request(token?'me':'public',null,token);
 const command=(v,token,action)=>({protocol:v.protocol,resources:v.resources,rules:v.state.rules,version:v.state.version,decisionId:v.state.decisionId,sessionId:v.state.sessionId,requestId:crypto.randomUUID(),token,action});
 await control('restart');const codes=fs.readFileSync(process.env.USERPROFILE + '/AppData/LocalLow/DefaultCompany/GensokyoParty/stage-seat-codes.txt','utf8').match(/[A-F0-9]{8}/g),tokens=[];
 for(const code of codes){const c=command(await view(),'','');c.code=code;tokens.push((await request('claim',c)).state.token);}
 await control('start');assert((await request('action',command(await view(tokens[0]),tokens[0],'roll'),tokens[0])).accepted);
 await until(async()=>{const v=await view(tokens[0]);return v.state.phase==='buy'&&!v.state.busy;},'ordinary native landing');await sleep(2500);
 for(const size of ['1280x720','1920x1080']){
  await control('size:'+size);await sleep(900);const name='same-state-'+size;
  await control('board:'+name);await control('layout:'+name);await control('capture:'+name);
  await until(()=>fs.existsSync(path.join(folder,name+'.png')),'native screenshot '+size);
 }
 const v=await view(tokens[0]);fs.writeFileSync(path.join(folder,'capture-result.json'),JSON.stringify({result:'PASS',resources:v.resources,phase:v.state.phase,nodes:v.state.seats.map(s=>s.node),cash:v.state.seats.map(s=>s.cash),raw:v.raw,steps:v.steps,path:v.motion.path},null,2));
 console.log(JSON.stringify({result:'PASS',folder,resources:v.resources}));
 await control('quit');
})().catch(error=>{console.error(error.stack);process.exitCode=1;});
