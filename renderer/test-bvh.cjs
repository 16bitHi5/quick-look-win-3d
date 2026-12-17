const http = require('http');
const fs = require('fs');
const { chromium } = require('playwright');

const bvh = `HIERARCHY
ROOT Hips
{
 OFFSET 0 0 0
 CHANNELS 6 Xposition Yposition Zposition Zrotation Xrotation Yrotation
 JOINT Chest
 {
  OFFSET 0 10 0
  CHANNELS 3 Zrotation Xrotation Yrotation
  End Site
  {
   OFFSET 0 10 0
  }
 }
}
MOTION
Frames: 3
Frame Time: 0.5
0 0 0 0 0 0 0 0 0
0 0 0 0 0 0 70 0 0
0 0 0 0 0 0 0 0 0
`;

(async () => {
  const html = fs.readFileSync('dist/index.html');
  const server = http.createServer((req, res) => {
    res.setHeader('Access-Control-Allow-Origin', '*');
    if (req.url.startsWith('/test.bvh')) res.end(bvh);
    else { res.setHeader('Content-Type', 'text/html'); res.end(html); }
  });
  await new Promise(resolve => server.listen(0, '127.0.0.1', resolve));
  const base = `http://127.0.0.1:${server.address().port}`;
  const browser = await chromium.launch({ executablePath: 'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe', headless: true, args: ['--enable-webgl', '--use-gl=angle', '--use-angle=swiftshader'] });
  try {
    const page = await browser.newPage({ viewport: { width: 800, height: 600 } });
    page.on('pageerror', error => console.error(error));
    await page.goto(`${base}/?url=${encodeURIComponent(base + '/test.bvh')}`);
    await page.waitForSelector('#info-panel:not(.hidden)', { timeout: 15000 });
    const info = await page.locator('#info-panel').innerText();
    if (!info.includes('BVH')) throw Error('BVH info missing');
    const first = await page.locator('canvas').first().screenshot();
    await page.waitForTimeout(350);
    const second = await page.locator('canvas').first().screenshot();
    if (first.equals(second)) throw Error('Animation did not visibly change');
    console.log('BVH loaded and animation changed the rendered frame.');
  } finally { await browser.close(); server.close(); }
})().catch(error => { console.error(error); process.exitCode = 1; });
