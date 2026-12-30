// SPDX-License-Identifier: CC0-1.0
const fs = require('node:fs');
const path = require('node:path');
const assert = require('node:assert/strict');

async function run() {
  const [bootstrapFile, evidence, executablePath, playwrightModule] = process.argv.slice(2);
  const bootstrap = JSON.parse(fs.readFileSync(bootstrapFile, 'utf8'));
  const url = new URL(bootstrap.url);
  assert.equal(url.hostname, '127.0.0.1');
  const { chromium } = require(playwrightModule);
  const browser = await chromium.launch({ executablePath, headless: true });
  try {
    const a = await browser.newPage({ viewport: { width: 740, height: 720 } });
    const spectator = await browser.newPage({ viewport: { width: 740, height: 720 } });
    const samePageErrors = [];
    for (const page of [a, spectator]) page.on('pageerror', () => samePageErrors.push(true));

    async function connect(page, role, label) {
      await page.goto(url.href, { timeout: 8_000 });
      await page.getByLabel('Session credential').fill(bootstrap.credentials[role]);
      await page.getByRole('button', { name: 'Connect', exact: true }).click();
      await page.getByRole('status').getByText(label, { exact: true }).waitFor({ timeout: 5_000 });
      assert.equal(await page.getByLabel('Session credential').inputValue(), '');
    }

    await Promise.all([connect(a, 'a', 'Seat a'), connect(spectator, 'spectator', 'Spectating')]);
    const roll = a.getByRole('button', { name: 'Roll dice' });
    assert.equal(await spectator.getByRole('button', { name: 'Roll dice' }).count(), 0);
    await roll.click({ timeout: 5_000 });
    await spectator.getByText(/Seat a rolled \d/).waitFor({ timeout: 5_000 });
    await a.getByText(/Seat a rolled \d/).waitFor({ timeout: 5_000 });
    assert.equal(samePageErrors.length, 0);
    await a.screenshot({ path: path.join(evidence, 'browser-seat-after-roll.png') });
    await spectator.screenshot({ path: path.join(evidence, 'browser-spectator-after-roll.png') });
    console.log(`PASS Chromium ${browser.version()} real controller and spectator; authorized Roll delivered.`);
  } finally {
    await browser.close();
  }
}

run().catch(error => {
  // Playwright errors can include input arguments. Keep credentials out of evidence.
  console.error(`Browser controller smoke failed (${error.name}).`);
  process.exitCode = 1;
});
