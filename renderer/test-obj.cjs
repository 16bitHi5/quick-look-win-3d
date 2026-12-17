const http = require('http');
const fs = require('fs');
const path = require('path');
const { chromium } = require('playwright');

const directory = process.argv[2];
const basename = process.argv[3];
if (!directory || !basename) throw Error('Usage: node test-obj.cjs <directory> <basename>');
const names = [`${basename}.obj`, `${basename}.mtl`, `${basename}.png`];
const files = new Map(names.map(name => [name, fs.readFileSync(path.join(directory, name))]));
const html = fs.readFileSync('dist/index.html');
const seen = [];
const server = http.createServer((req, res) => {
  const name = decodeURIComponent(req.url.split('?')[0].slice(1));
  seen.push(name);
  res.setHeader('Access-Control-Allow-Origin', '*');
  if (files.has(name)) {
    if (name.endsWith('.png')) res.setHeader('Content-Type', 'image/png');
    res.end(files.get(name));
  } else { res.setHeader('Content-Type', 'text/html'); res.end(html); }
});

(async () => {
  await new Promise(resolve => server.listen(0, '127.0.0.1', resolve));
  const base = `http://127.0.0.1:${server.address().port}`;
  const browser = await chromium.launch({ executablePath: 'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe', headless: true, args: ['--enable-webgl', '--use-gl=angle', '--use-angle=swiftshader'] });
  try {
    const page = await browser.newPage({ viewport: { width: 900, height: 700 } });
    page.on('pageerror', error => console.error(error));
    await page.goto(`${base}/?url=${encodeURIComponent(base + '/' + names[0])}`);
    await page.waitForSelector('#info-panel:not(.hidden)', { timeout: 15000 });
    const info = await page.locator('#info-panel').innerText();
    if (!info.includes('OBJ') || !seen.includes(names[1]) || !seen.includes(names[2])) throw Error(`OBJ material or texture was not loaded. Requests: ${seen}`);
    console.log(`OBJ loaded with MTL and texture.\n${info}`);
  } finally { await browser.close(); server.close(); }
})().catch(error => { console.error(error); process.exitCode = 1; });
