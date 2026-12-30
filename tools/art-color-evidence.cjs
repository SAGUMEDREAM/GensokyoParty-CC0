// SPDX-License-Identifier: CC0-1.0
const fs = require('fs');
const path = require('path');
const crypto = require('crypto');
const { PNG } = require('E:/CodexData/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules/pngjs');
const root = path.resolve('docs/art-color-pass-01');
const views = ['board', 'shrine', 'village', 'mill-close', 'mill-context', 'environment',
  'estate-level-1', 'estate-level-2', 'estate-level-3', 'estate-context', 'estate-shrine'];
function sha(file) { return crypto.createHash('sha256').update(fs.readFileSync(file)).digest('hex'); }
const pairs = views.map(view => {
  const beforeFile = path.join(root, 'evidence', view + '-before.png');
  const afterFile = path.join(root, 'evidence', view + '-after.png');
  const before = PNG.sync.read(fs.readFileSync(beforeFile));
  const after = PNG.sync.read(fs.readFileSync(afterFile));
  if (before.width !== after.width || before.height !== after.height) throw new Error('Size mismatch ' + view);
  let changed = 0, sum = 0, whiteBefore = 0, whiteAfter = 0;
  for (let i = 0; i < before.data.length; i += 4) {
    let delta = 0;
    for (let c = 0; c < 3; c++) delta += Math.abs(before.data[i + c] - after.data[i + c]);
    if (delta) changed++;
    sum += delta;
    if ([0, 1, 2].every(c => before.data[i + c] >= 250)) whiteBefore++;
    if ([0, 1, 2].every(c => after.data[i + c] >= 250)) whiteAfter++;
  }
  const pixels = before.width * before.height;
  return { view, width: before.width, height: before.height, changedPixels: changed,
    changedPercent: +(changed / pixels * 100).toFixed(3), meanAbsoluteRgbDelta: +(sum / pixels / 3).toFixed(4),
    nearWhiteBefore: whiteBefore, nearWhiteAfter: whiteAfter, beforeSha256: sha(beforeFile), afterSha256: sha(afterFile) };
});
const source = 'Shared/com.gensokyo.gamecore/Runtime/Play01/QuickWorld.cs';
const report = { created: new Date().toISOString(), note: 'Pixel differences measure scope, not aesthetic quality. Near-white count is not an HDR exposure measurement.',
  originalSourceSha256: sha(path.join(root, 'backup/QuickWorld.cs.original')), currentSourceSha256: sha(source), pairs };
fs.writeFileSync(path.join(root, 'evidence/comparison-metrics.json'), JSON.stringify(report, null, 2));
console.log(JSON.stringify(pairs.map(({ view, changedPercent, meanAbsoluteRgbDelta }) => ({ view, changedPercent, meanAbsoluteRgbDelta })), null, 2));
