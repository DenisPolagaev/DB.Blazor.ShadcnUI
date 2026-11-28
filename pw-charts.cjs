const { chromium } = require('playwright');

(async () => {
  const browser = await chromium.launch({ channel: 'msedge', headless: true });
  const page = await browser.newPage({ viewport: { width: 1440, height: 1100 } });
  await page.goto('http://127.0.0.1:5273/charts', { waitUntil: 'domcontentloaded' });
  await page.waitForTimeout(2200);
  console.log('title', await page.locator('.charts-title').textContent());
  console.log('cards', await page.locator('.chart-card').count());
  console.log('nav', await page.locator('.charts-nav-link').allTextContents());
  await page.screenshot({ path: 'shots/charts.png' });
  await browser.close();
})();
