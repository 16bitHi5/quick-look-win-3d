const http = require('http');
const fs = require('fs');
const { chromium } = require('playwright');
// A two-voxel MagicaVoxel fixture with a custom palette; no external assets.
function chunk(name, data, children = Buffer.alloc(0)) {
  const header = Buffer.alloc(12); header.write(name, 0, 'ascii');
  header.writeUInt32LE(data.length, 4); header.writeUInt32LE(children.length, 8);
  return Buffer.concat([header, data, children]);
}
const size = Buffer.alloc(12); size.writeUInt32LE(2, 0); size.writeUInt32LE(1, 4); size.writeUInt32LE(1, 8);
const voxels = Buffer.from([2,0,0,0, 0,0,0,1, 1,0,0,2]);
const palette = Buffer.alloc(1024); palette.set([255,0,0,255, 0,255,0,255]);
const children = Buffer.concat([chunk('SIZE', size), chunk('XYZI', voxels), chunk('RGBA', palette)]);
const version = Buffer.alloc(4); version.writeUInt32LE(150);
const bytes = Buffer.concat([Buffer.from('VOX '), version, chunk('MAIN', Buffer.alloc(0), children)]);
const html = fs.readFileSync('dist/index.html');
const server = http.createServer((req, res) => {
  res.setHeader('Access-Control-Allow-Origin', '*');
  if (req.url.startsWith('/sample.vox')) res.end(bytes);
  else { res.setHeader('Content-Type', 'text/html'); res.end(html); }
});
(async () => {
  await new Promise(resolve => server.listen(0, '127.0.0.1', resolve));
  const base = `http://127.0.0.1:${server.address().port}`;
  const browser = await chromium.launch({ executablePath: 'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe', headless: true, args: ['--enable-webgl', '--use-gl=angle', '--use-angle=swiftshader'] });
  try {
    const page = await browser.newPage({ viewport: { width: 900, height: 700 } });
    page.on('pageerror', e => console.error(e));
    await page.goto(`${base}/?url=${encodeURIComponent(base + '/sample.vox')}`);
    await page.waitForSelector('#info-panel:not(.hidden)', { timeout: 30000 });
    const info = await page.locator('#info-panel').innerText();
    if (!info.includes('VOX') || !info.includes('Triangles')) throw Error(`VOX geometry missing: ${info}`);
    console.log(`VOX loaded successfully.\n${info}`);
  } finally { await browser.close(); server.close(); }
})().catch(error => { console.error(error); process.exitCode = 1; });
