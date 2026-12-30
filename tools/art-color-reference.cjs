// SPDX-License-Identifier: CC0-1.0
const fs = require('fs');
const path = require('path');
const { chromium } = require('D:/BtSoft/pm2/18.6.0/node_modules/@playwright/cli/node_modules/playwright');
const config = JSON.parse(fs.readFileSync('E:/CodexData/browser-runtime/playwright.config.json', 'utf8'));
const output = path.resolve('docs/art-color-pass-01/evidence/references');
process.env.PW_TEST_SCREENSHOT_NO_FONTS_READY = '1';
const references = [
  ['narai', 'https://www.naraijuku.com/'],
  ['inari', 'https://inari.jp/'],
  ['island', 'https://play.nintendo.com/news-tips/tips-tricks/animal-crossing-new-horizons-discover-tips/']
];
async function main() {
  fs.mkdirSync(output, { recursive: true });
  const browser = await chromium.launch({ ...config.browser.launchOptions });
  const page = await browser.newPage({ viewport: { width: 1440, height: 1000 } });
  const result = [];
  try {
    for (const [name, url] of references.filter(item => !process.argv[2] || item[0] === process.argv[2])) {
      try {
        await page.goto(url, { waitUntil: 'commit', timeout: 45000 });
        await page.waitForTimeout(7000);
        await page.screenshot({ path: path.join(output, name + '.png'), fullPage: false });
        result.push({ name, url, title: await page.title(), accessed: new Date().toISOString() });
      } catch (error) { result.push({ name, url, error: error.message }); }
    }
    const manifest = path.join(output, 'sources.json');
    const previous = fs.existsSync(manifest) ? JSON.parse(fs.readFileSync(manifest, 'utf8')) : [];
    fs.writeFileSync(manifest, JSON.stringify([...previous.filter(item => !result.some(next => next.name === item.name)), ...result], null, 2));
  } finally { await browser.close(); }
}
main().catch(error => { console.error(error); process.exitCode = 1; });
