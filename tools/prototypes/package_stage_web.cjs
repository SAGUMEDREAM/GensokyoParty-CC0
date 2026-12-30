// SPDX-License-Identifier: CC0-1.0
const fs=require('fs'),path=require('path'),assert=require('assert/strict'),crypto=require('crypto');
const {execFileSync}=require('child_process');
const root=path.resolve(__dirname,'../..'),build=path.resolve(root,process.argv[2]||fs.readFileSync(path.join(root,'output/stage-web-v1/build-root.txt'),'utf8').trim());
const output=path.join(root,'planning/evidence/W01-W02/package-verification.json');
assert.equal(path.dirname(build),path.join(root,'Builds'));
for(const name of ['Windows/GensokyoParty.exe','Windows/UnityPlayer.dll','Windows/StageGateway/StageGateway.exe','Windows/StageGateway/coreclr.dll','Windows/StageGateway/web/index.html','Web/Build/Web.wasm.gz'])assert(fs.existsSync(path.join(build,name)),name);
const webVersion=JSON.parse(fs.readFileSync(path.join(build,'Web/version.json'),'utf8'));assert.equal(webVersion.resources,'stage-web-20261208.3');
const expectedGateway=fs.readFileSync(path.join(root,'output/stage-gateway/StageGateway.dll'));
assert(expectedGateway.equals(fs.readFileSync(path.join(build,'Windows/StageGateway/StageGateway.dll'))));
function walk(dir){return fs.readdirSync(dir,{withFileTypes:true}).flatMap(entry=>entry.isDirectory()?walk(path.join(dir,entry.name)):[path.join(dir,entry.name)]);}
for(const source of walk(path.join(build,'Web'))){const relative=path.relative(path.join(build,'Web'),source);assert(fs.readFileSync(source).equals(fs.readFileSync(path.join(build,'Windows/StageGateway/web',relative))),relative);}
const archive=build+'-Windows-Web-internal-v2.zip';assert(!fs.existsSync(archive),'Existing archive preserved');
const sevenZip='E:/UnityEditor/6000.3.29f1/Editor/Data/Tools/7z.exe';assert(fs.existsSync(sevenZip));
execFileSync(sevenZip,['a','-tzip','-mx=5','-mcu=on',archive,path.basename(build),'-xr!*DoNotShip*','-xr!*DontShip*'],{cwd:path.dirname(build),stdio:'pipe'});
const test=execFileSync(sevenZip,['t',archive],{encoding:'utf8'});assert(test.includes('Everything is Ok'));
const files=walk(build).filter(file=>!file.split(path.sep).some(part=>/do?notship|dontship/i.test(part)));
const entries=files.map(file=>({path:path.relative(build,file).split(path.sep).join('/'),bytes:fs.statSync(file).size,sha256:crypto.createHash('sha256').update(fs.readFileSync(file)).digest('hex')}));
const archiveSha=crypto.createHash('sha256').update(fs.readFileSync(archive)).digest('hex');
const report={result:'VERIFYING',build,archive,bytes:fs.statSync(archive).size,sha256:archiveSha,resources:webVersion.resources,files:entries.length,entries,webTreeMatchesHostedCopy:true,gatewayMatchesPublishedSource:true,archiveCrcTest:'Everything is Ok',physicalPhones:'NOT RUN'};
fs.writeFileSync(output,JSON.stringify(report,null,2));
const pwsh=process.env.USERPROFILE + '/.cache/codex-runtimes/codex-primary-runtime/dependencies/native/powershell/pwsh.exe';
report.archiveEntries=JSON.parse(execFileSync(pwsh,['-NoProfile','-File',path.join(__dirname,'verify_stage_web_archive.ps1'),'-Archive',archive,'-Manifest',output],{encoding:'utf8'}));
assert.equal(report.archiveEntries.verifiedFiles,entries.length);report.result='PASS';
fs.writeFileSync(output,JSON.stringify(report,null,2));fs.writeFileSync(archive+'.sha256',archiveSha+'  '+path.basename(archive)+'\n');
console.log(JSON.stringify({...report,entries:undefined},null,2));
