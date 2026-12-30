// SPDX-License-Identifier: CC0-1.0
const fs=require('fs'),path=require('path'),assert=require('assert/strict');
const before=path.resolve(process.argv[2]),after=path.resolve(process.argv[3]),out=path.resolve(process.argv[4]);
const read=file=>JSON.parse(fs.readFileSync(file,'utf8'));
const report={result:'PASS',kind:'Actual Windows r2/r3 exact authoritative state and camera comparison',before,after,checks:[]};
const a=read(path.join(before,'capture-result.json')),b=read(path.join(after,'capture-result.json'));
for(const key of ['phase','nodes','cash','raw','steps','path'])assert.deepEqual(a[key],b[key],key);
function near(a,b,label){if(typeof a==='number'){assert(Math.abs(a-b)<.02,label+': '+a+' / '+b);return;}if(a&&typeof a==='object'){for(const key of Object.keys(a))near(a[key],b[key],label+'.'+key);}else assert.equal(a,b,label);}
for(const size of ['1280x720','1920x1080']){
 const name='same-state-'+size,old=read(path.join(before,name+'-board.json')),now=read(path.join(after,name+'-board.json'));
 for(const key of ['phase','ids','owners','levels','nodes'])assert.deepEqual(old[key],now[key],key);
 for(const key of ['camera','ortho','position','rotation'])near(old[key],now[key],key);
 const layout=read(path.join(after,name+'-layout.json'));assert.deepEqual(layout.overflow,[],'native text overflow');
 assert.equal(layout.camera.y,0,'map reaches bottom');assert(!layout.regions.some(r=>r.name==='StageEvent'),'no full-width bottom result bar');
 report.checks.push({size,sameAuthority:true,sameCameraWithinWorldUnits:.02,noTextOverflow:true,mapReachesBottom:true,camera:now.camera,position:now.position,rotation:now.rotation,ortho:now.ortho});
}
fs.writeFileSync(out,JSON.stringify(report,null,2));console.log(JSON.stringify(report,null,2));
