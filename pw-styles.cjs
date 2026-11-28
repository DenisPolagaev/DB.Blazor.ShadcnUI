const { chromium } = require('playwright');

(async () => {
  const browser = await chromium.launch({ channel: 'msedge', headless: true });
  const page = await browser.newPage({ viewport: { width: 1280, height: 900 } });
  await page.goto('http://127.0.0.1:5273/docs/components/slider', { waitUntil: 'domcontentloaded' });
  await page.waitForTimeout(1500);
  const read = () => page.evaluate(() => {
    const thumb = document.querySelector('.docs-preview [data-slot="slider-thumb"]');
    const cs = getComputedStyle(thumb);
    return { w: cs.width, h: cs.height, radius: cs.borderRadius, bg: cs.backgroundColor, root: document.documentElement.className };
  });
  console.log('nova', await read());
  await page.evaluate(() => {
    const root = document.documentElement;
    for (const n of ['nova','luma','lyra','maia','mira','rhea','sera','vega']) root.classList.remove('style-' + n);
    root.classList.add('style-luma');
  });
  console.log('luma', await read());
  await page.evaluate(() => {
    const root = document.documentElement;
    for (const n of ['nova','luma']) root.classList.remove('style-' + n);
    root.classList.add('style-vega');
  });
  console.log('vega', await read());
  await browser.close();
})();
