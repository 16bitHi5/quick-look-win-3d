const http = require('http');
const fs = require('fs');
const { chromium } = require('../../renderer/node_modules/playwright');
const fields = ['x','y','z','f_dc_0','f_dc_1','f_dc_2','opacity','scale_0','scale_1','scale_2','rot_0','rot_1','rot_2','rot_3'];
const count = 125;
const header = Buffer.from(`ply\nformat binary_little_endian 1.0\nelement vertex ${count}\n${fields.map(n => `property float ${n}\n`).join('')}end_header\n`);
const body = Buffer.alloc(count * fields.length * 4);
for (let i = 0; i < count; i++) {
  const values = [(i % 5) / 2, (Math.floor(i / 5) % 5) / 2, Math.floor(i / 25) / 2, 0.5, 0, 0, 3, -2, -2, -2, 1, 0, 0, 0];
  values.forEach((value, j) => body.writeFloatLE(value, (i * fields.length + j) * 4));
}
const splat = Buffer.concat([header, body]);
const html = fs.readFileSync('dist/index.html');
const server = http.createServer((req, res) => {
  res.setHeader('Access-Control-Allow-Origin', '*');
  if (req.url.startsWith('/scene.ply')) res.end(splat);
  else { res.setHeader('Content-Type', 'text/html'); res.end(html); }
});
(async () => {
  await new Promise(resolve => server.listen(0, '127.0.0.1', resolve));
  const base = `http://127.0.0.1:${server.address().port}`;
  const browser = await chromium.launch({ executablePath: 'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe', headless: true, args: ['--enable-webgl', '--use-gl=angle', '--use-angle=swiftshader'] });
  try {
    const page = await browser.newPage({ viewport: { width: 900, height: 700 } });
    page.on('pageerror', e => console.error('PAGE ERROR', e));
    await page.goto(`${base}/?test=1&url=${encodeURIComponent(base + '/scene.ply')}`);
    await page.waitForFunction(() => document.querySelector('#notice').style.display === 'none' || document.querySelector('#notice').textContent.startsWith('Could not'), { timeout: 30000 });
    const status = await page.locator('#notice').innerText();
    if (status.startsWith('Could not')) throw Error(status);
    const initial = await page.evaluate(() => ({ position: window.__splatViewerTest.camera.position.toArray(), up: window.__splatViewerTest.camera.up.toArray() }));
    for (let i = 0; i < 4; i++) {
      await page.mouse.move(450, 350); await page.mouse.down();
      await page.mouse.move(450, 50, { steps: 12 }); await page.mouse.up();
    }
    const up = await page.evaluate(() => window.__splatViewerTest.camera.up.y);
    if (up > -0.1) throw Error(`Camera failed to tumble past the pole: ${up}`);
    await page.locator('#reset').click();
    await page.waitForTimeout(200);
    const reset = await page.evaluate(() => ({ position: window.__splatViewerTest.camera.position.toArray(), up: window.__splatViewerTest.camera.up.toArray() }));
    const distance = (a, b) => Math.hypot(...a.map((x, i) => x - b[i]));
    if (distance(reset.up, initial.up) > 0.02 || distance(reset.position, initial.position) > 0.02) throw Error('Reset did not restore the initial view');
    console.log('Splat loaded, tumbled past the pole, and reset successfully.');
  } finally { await browser.close(); server.close(); }
})().catch(error => { console.error(error); process.exitCode = 1; });
