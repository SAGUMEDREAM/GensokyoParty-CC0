// SPDX-License-Identifier: CC0-1.0
const fs=require('fs'),path=require('path'),assert=require('assert/strict');
const root=path.resolve(__dirname,'../..'),evidence=path.join(root,'planning/evidence/W01-W02');
const read=name=>JSON.parse(fs.readFileSync(path.join(evidence,name),'utf8'));
const complete=read('browser-r3-final/verification.json'),supplement=read('browser-r3-supplement/verification.json');
const match=complete.checks.find(c=>c.check.startsWith('Twelve rounds,'));
assert(match&&match.actions===96);assert.deepEqual(match.cash,[618,1635,1037,900]);assert.deepEqual(match.ranks,[1,3,2,4]);
assert.equal(supplement.result,'PASS');assert.deepEqual(supplement.errors,[]);assert.deepEqual(supplement.imageStreamRequests,[]);
const matrix=supplement.checks.filter(c=>c.check.startsWith('Five actual Unity states'));
assert.equal(matrix.length,4);assert.equal(supplement.screens.length,38);assert.equal(supplement.resources.length,18);
const offline=supplement.checks.find(c=>c.check.startsWith('Short disconnect'));
assert(offline.secondsRemaining>0&&offline.secondsRemaining<5);
const native=read('native-visible-comparison.json'),packageReport=read('package-verification.json'),transport=read('native-r3-supplement-transport.json'),protectedFiles=read('protected-files-verification.json');
for(const item of [native,packageReport,transport,protectedFiles])assert.equal(item.result,'PASS');
assert.equal(packageReport.archiveEntries.verifiedFiles,567);
const images=['native-compare-visible-r2','native-compare-visible-r3'].map(folder=>({folder,...read(folder+'/image-validity.json')}));
for(const item of images){assert.equal(item.result,'PASS');assert.equal(item.images.length,2);}
const core=fs.readFileSync(path.join(evidence,'core-r3-run.txt'),'utf8');
for(const expected of ['Stage D6 all six faces','Stage Web versions','Stage random 22-card deck','Stage 128 complete seeded matches PASS'])assert(core.includes(expected),expected);
const buildReports=['windows','web'].map(platform=>{
 const text=fs.readFileSync(path.join(evidence,'build-'+platform+'.txt'),'utf8');assert(text.includes('result=Succeeded'));assert(text.includes('errors=0'));
 return {platform,result:'PASS',report:'build-'+platform+'.txt',warnings:Number(text.match(/warnings=(\d+)/)[1])};
});
const backgroundAttempts=['browser-background-r3/verification.json','browser-background-window-r3/verification.json'].map(file=>{const r=read(file);return {file,result:r.result,failure:r.failure,checks:r.checks};});
const startup=supplement.checks.filter(c=>c.check==='Real WASM initialized').map(c=>c.milliseconds);
const stableScreens=supplement.screens.filter(s=>!s.name.endsWith('restored-final'));
const report={
 date:'2026-12-08',kind:'Evidence index for an internal playable delivery; separate verification levels, not whole-project or physical-device acceptance',
 result:'INTERNAL_PLAYABLE_VERIFIED_DEVICE_ACCEPTANCE_PENDING',resources:'stage-web-20261208.3',rules:'stage36-v2.5',
 authorization:'Producer explicitly resumed implementation in this conversation on 2026-12-08',
 levels:{
  sharedCore:{result:'PASS',evidence:'core-r3-run.txt'},builds:buildReports,
  nativeTransport:{result:'PASS',evidence:'native-r3-supplement-transport.json'},
  fullMatch:{result:'PASS',scope:'Two actual Unity Canvas clients A/B; authenticated HTTP inputs C/D; one Windows authority',...match,evidence:'browser-r3-final/verification.json',enclosingRunResult:complete.result,enclosingRunFailure:complete.failure,interpretation:'The full-match subcheck completed before a later UI quote timing assertion failed. The original FAIL report remains unchanged.'},
  desktopTouchSupplement:{result:'PASS',evidence:'browser-r3-supplement/verification.json',screens:supplement.screens.length,actualResourceResponses:supplement.resources.length,unexpectedErrors:0,expectedFaultInjectionErrors:supplement.expectedNetworkErrors.length,viewports:matrix.map(c=>c.viewport),shortDisconnectSecondsRemaining:offline.secondsRemaining,fullTwelveRoundsInThisInvocation:'NOT RUN'},
  nativeVisualComparison:{result:'PASS',evidence:'native-visible-comparison.json',imageChecks:images.map(v=>({folder:v.folder,result:v.result,images:v.images})),scope:'Actual rendered R2/R3 Windows images, same authority and camera at 1280x720 and 1920x1080; mobile R2/R3 camera was changed and is not an exact-camera comparison'},
  actualBrowserBackground:{result:'NOT RUN',reason:'Neither tab activation nor OS minimization produced document.hidden in this dedicated Chromium environment. Minimized native window was observed. Removing recording or the default background-throttling flags did not resolve the visibility limitation.',diagnostics:['browser-visibility-diagnostic.json','browser-visibility-defaultargs-diagnostic.json'],attempts:backgroundAttempts},
  androidChrome:{result:'NOT RUN'},iphoneSafari:{result:'NOT RUN'},fourPhysicalPhonesAndPublicScreen:{result:'NOT RUN'},firstTimePlayers:{result:'NOT RUN'},deviceHeatAndEndurance:{result:'NOT RUN'},
  package:{result:'PASS',archive:packageReport.archive,bytes:packageReport.bytes,files:packageReport.files,sha256:packageReport.sha256,decompressedEntries:packageReport.archiveEntries.verifiedFiles,evidence:'package-verification.json'},
  protectedFiles:{result:'PASS',evidence:'protected-files-verification.json'}
 },
 performanceObservation:{scope:'Desktop touch emulation with concurrent Unity clients and recording. Snapshot samples are not phone cold/hot or sustained performance acceptance.',initializationMs:startup,steadySnapshotP50MsRange:[Math.min(...stableScreens.map(s=>s.frameP50Ms)),Math.max(...stableScreens.map(s=>s.frameP50Ms))],steadySnapshotP95MsRange:[Math.min(...stableScreens.map(s=>s.frameP95Ms)),Math.max(...stableScreens.map(s=>s.frameP95Ms))],startupSnapshotP95MsMax:Math.max(...supplement.screens.map(s=>s.frameP95Ms))},
 warningCategories:[...new Set(supplement.warnings)],
 preservedFailures:[{evidence:'browser-r3/verification.json',reason:'A later final assertion incorrectly classified explicitly injected offline errors as unexpected; the twelve-round subcheck had already completed.'},{evidence:'browser-r3-final/verification.json',reason:'A later license quote was sampled during transient authority busy state; supplement waits for native state and Canvas to settle.'},{evidence:'native-comparison.json',reason:'State/camera/layout passed but hidden-window screenshots were black. Use native-visible-comparison.json plus image-validity reports for visual evidence.'},{evidence:'package-first-failure.json',reason:'First ZIP used legacy Chinese filename encoding; v2 uses explicit UTF-8 and verifies all decompressed entries.'}]
};
fs.writeFileSync(path.join(evidence,'DELIVERY_VERIFICATION.json'),JSON.stringify(report,null,2));
console.log(JSON.stringify({result:report.result,fullMatch:report.levels.fullMatch.result,supplement:report.levels.desktopTouchSupplement.result,nativeVisuals:report.levels.nativeVisualComparison.result,package:report.levels.package.result,background:report.levels.actualBrowserBackground.result,physicalPhones:'NOT RUN'},null,2));
