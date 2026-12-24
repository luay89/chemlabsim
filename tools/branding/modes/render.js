// Renders the SVGs of this folder to the 256 px PNGs that the app loads (needs Playwright).
// Usage: node render.js        writes Assets/_ProjectV3/Resources/Modes/<mode>.png
const fs = require('fs'), path = require('path');
const { chromium } = require('playwright');

(async () => {
  const out = path.join(__dirname, '../../../Assets/_ProjectV3/Resources/Modes');
  fs.mkdirSync(out, { recursive: true });
  const browser = await chromium.launch();
  const page = await browser.newPage({ viewport: { width: 256, height: 256 } });
  for (const file of fs.readdirSync(__dirname).filter(f => f.endsWith('.svg'))) {
    await page.setContent(`<body style="margin:0">${fs.readFileSync(path.join(__dirname, file), 'utf8')}</body>`);
    await page.screenshot({ path: path.join(out, file.replace('.svg', '.png')), omitBackground: true });
  }
  await browser.close();
})();
