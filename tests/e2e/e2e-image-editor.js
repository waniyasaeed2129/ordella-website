// End-to-end test for the image editor (crop / adjust before upload) and the per-section font colours.
// Usage: node e2e-image-editor.js <baseUrl> <outDir> [photo.jpg|png|webp]
// Run it against a fresh test database (it registers a seller), e.g. after e2e-d4.js.
const { chromium } = require('playwright');
const fs = require('fs'); const path = require('path');
const B = process.argv[2], OUT = process.argv[3], PHOTO = process.argv[4];
const results = [];
const check = (name, ok, detail = '') => { results.push(ok); console.log(`${ok ? 'PASS' : 'FAIL'}  ${name}${detail ? '  — ' + detail : ''}`); };
const shot = (page, name, opts = {}) => page.screenshot({ path: path.join(OUT, name), ...opts });

(async () => {
  fs.mkdirSync(OUT, { recursive: true });
  const browser = await chromium.launch();
  const errors = [];
  const ctx = await browser.newContext({ viewport: { width: 1360, height: 900 } });
  const page = await ctx.newPage();
  page.on('dialog', d => d.accept());
  page.on('pageerror', e => errors.push(e.message));
  page.on('console', m => { if (m.type() === 'error' && !/fonts\.|Failed to load resource/.test(m.text())) errors.push(m.text()); });

  // A 1500×1000 test photo (or the photo passed on the command line).
  const photo = PHOTO
    ? { name: path.basename(PHOTO), mimeType: PHOTO.endsWith('.png') ? 'image/png' : PHOTO.endsWith('.webp') ? 'image/webp' : 'image/jpeg', buffer: fs.readFileSync(PHOTO) }
    : await (async () => {
        await page.goto(B + '/');
        const url = await page.evaluate(() => {
          const c = document.createElement('canvas'); c.width = 1500; c.height = 1000; const g = c.getContext('2d');
          const grd = g.createLinearGradient(0, 0, 1500, 1000); grd.addColorStop(0, '#e8b4a0'); grd.addColorStop(1, '#fff');
          g.fillStyle = grd; g.fillRect(0, 0, 1500, 1000); g.fillStyle = '#6b4a2e'; g.beginPath(); g.arc(750, 500, 260, 0, 7); g.fill();
          return c.toDataURL('image/jpeg', 0.9);
        });
        return { name: 'photo.jpg', mimeType: 'image/jpeg', buffer: Buffer.from(url.split(',')[1], 'base64') };
      })();

  // ---------- Homepage: How it works ----------
  await page.goto(B + '/');
  const how = page.locator('#how');
  await how.scrollIntoViewIfNeeded();
  await page.waitForTimeout(700);
  check('How it works shows three step cards', await how.locator('.how-card').count() === 3);
  check('Step cards have device mock-ups', await how.locator('.mock-laptop').count() === 2 && await how.locator('.mock-phone').count() === 1);
  const imgsOk = await how.evaluate(el => [...el.querySelectorAll('img')].every(i => i.complete && i.naturalWidth > 0));
  check('Mock-up product photos load', imgsOk);
  await shot(page, 'how-it-works.png', { clip: await how.boundingBox() });

  // ---------- Seller with a banner edited before upload ----------
  const email = `editor${Date.now()}@test.test`;
  await page.goto(B + '/Account/Register');
  await page.fill('#FullName', 'Editor Test'); await page.fill('#Email', email);
  await page.fill('#Password', 'Passw0rdA'); await page.fill('#ConfirmPassword', 'Passw0rdA');
  await page.click('button[type=submit]'); await page.waitForLoadState();
  await page.click('.niche-option:has-text("Cooking")');
  await page.fill('#Name', 'Crop Bakery ' + Date.now().toString().slice(-5)); await page.fill('#Tagline', 'Fresh every morning');

  await page.setInputFiles('#BannerFile', photo);
  const dlg = page.locator('dialog.img-editor[open]');
  await dlg.waitFor({ state: 'visible', timeout: 5000 });
  check('Editor opens after choosing a banner', true);
  check('Banner defaults to the 8:3 crop', await dlg.locator('[data-aspect=banner].active').count() === 1);
  await dlg.locator('[data-ie=zoom]').fill('1.4');
  const stage = await dlg.locator('[data-ie=stage]').boundingBox();
  await page.mouse.move(stage.x + stage.width / 2, stage.y + stage.height / 2);
  await page.mouse.down(); await page.mouse.move(stage.x + stage.width / 2 + 60, stage.y + stage.height / 2 + 20, { steps: 5 }); await page.mouse.up();
  await dlg.locator('[data-tab=filters]').click();
  await dlg.locator('[data-filter=warm]').click();
  await shot(page, 'editor-banner.png');
  await dlg.locator('[data-tab=adjust]').click();
  await dlg.locator('[data-adj=b]').fill('110');
  await shot(page, 'editor-adjust.png');
  await dlg.locator('[data-ie=apply]').click();
  await dlg.waitFor({ state: 'hidden' });
  const fileInfo = await page.evaluate(() => { const f = document.getElementById('BannerFile').files[0]; return { name: f.name, type: f.type, size: f.size }; });
  check('Edited image replaces the chosen file', /-edited\.(jpg|webp|png)$/.test(fileInfo.name), JSON.stringify(fileInfo));
  check('Edit button appears after editing', await page.locator('#BannerFile').locator('xpath=ancestor::div[contains(@class,"mb-3")]').locator('[data-edit-image]').isVisible());

  // Logo: rotate and flip, then square crop
  await page.setInputFiles('#LogoFile', photo);
  await dlg.waitFor({ state: 'visible' });
  check('Logo defaults to a square crop', await dlg.locator('[data-aspect=square].active').count() === 1);
  await dlg.locator('[data-ie=rotR]').click(); await dlg.locator('[data-ie=flipH]').click();
  await dlg.locator('[data-ie=apply]').click(); await dlg.waitFor({ state: 'hidden' });

  // "Edit image" reopens with the earlier settings kept
  await page.locator('#BannerFile').locator('xpath=ancestor::div[contains(@class,"mb-3")]').locator('[data-edit-image]').click();
  await dlg.waitFor({ state: 'visible' });
  check('Re-editing keeps the earlier zoom', Math.abs(parseFloat(await dlg.locator('[data-ie=zoom]').inputValue()) - 1.4) < 0.01);
  await dlg.locator('[data-ie=apply]').click(); await dlg.waitFor({ state: 'hidden' });

  await page.click('button:has-text("Create my shop")'); await page.waitForLoadState();
  check('Shop created with edited images', page.url().includes('/Dashboard'), page.url());

  // Check the stored files: banner is 8:3, logo is square
  await page.goto(B + '/Dashboard/Settings');
  const dims = await page.evaluate(async () => {
    const urls = [...document.querySelectorAll('.upload input[type=file]')].map(i => i.dataset.currentUrl);
    return Promise.all(urls.map(u => new Promise(r => { const im = new Image(); im.onload = () => r({ u, w: im.naturalWidth, h: im.naturalHeight }); im.onerror = () => r({ u }); im.src = u; })));
  });
  const logo = dims[0], banner = dims[1];
  check('Saved banner has the 8:3 shape', banner.w && Math.abs(banner.w / banner.h - 8 / 3) < 0.02, `${banner.w}×${banner.h}`);
  check('Saved logo is square', logo.w && Math.abs(logo.w / logo.h - 1) < 0.02, `${logo.w}×${logo.h}`);

  // Editing the image that is already saved (no new file chosen)
  await page.locator('#BannerFile').locator('xpath=ancestor::div[contains(@class,"mb-3")]').locator('[data-edit-image]').click();
  await dlg.waitFor({ state: 'visible' });
  check('Saved banner can be reopened in the editor', true);
  await dlg.locator('[data-ie=cancel]').click(); await dlg.waitFor({ state: 'hidden' });

  // ---------- Section font colours ----------
  const rows = page.locator('[data-section-color]');
  check('Settings lists the shop sections for font colours', await rows.count() > 0, `${await rows.count()} sections`);
  const first = rows.first();
  const sectionName = (await first.locator('.scp-title').textContent()).trim();
  await first.locator('[data-color-field=title] [data-color-text]').fill('#b03a5b');
  await first.locator('[data-color-field=text] [data-color-text]').fill('#2f5d50');
  check('Preview follows the chosen heading colour', await first.locator('.scp-title').evaluate(e => getComputedStyle(e).color) === 'rgb(176, 58, 91)');
  await first.scrollIntoViewIfNeeded();
  await shot(page, 'settings-section-colours.png', { clip: await page.locator('#section-colours').boundingBox() });

  // invalid colour is rejected by the server
  await rows.nth(Math.min(1, await rows.count() - 1)).locator('[data-color-field=text] [data-color-text]').evaluate(e => { e.removeAttribute('pattern'); e.value = 'red'; });
  await page.click('button:has-text("Save settings")'); await page.waitForLoadState();
  check('Invalid colour is refused', (await page.content()).includes('Use a colour like'));
  await page.locator('[data-section-color]').nth(Math.min(1, await rows.count() - 1)).locator('[data-color-field=text] [data-color-reset]').click();
  await page.click('button:has-text("Save settings")'); await page.waitForLoadState();
  check('Settings saved with section colours', (await page.content()).includes('Shop settings saved'));
  check('Colours kept after saving', await page.locator('[data-section-color]').first().locator('[data-color-field=title] [data-color-text]').inputValue() === '#b03a5b');

  // Add a product in that section, publish, then look at the storefront
  await page.goto(B + '/Dashboard/AddProduct');
  await page.fill('#Name', 'Rose cupcake'); await page.fill('#Price', '450');
  await page.selectOption('#SectionId', { label: sectionName });
  await page.click('main button[type=submit]'); await page.waitForLoadState();
  await page.goto(B + '/Dashboard/AddProduct');
  await page.fill('#Name', 'Plain loaf'); await page.fill('#Price', '300');
  await page.click('main button[type=submit]'); await page.waitForLoadState();
  await page.goto(B + '/Dashboard/MyShop'); await page.click('button:has-text("Publish shop")'); await page.waitForLoadState();
  const slug = await page.evaluate(() => (document.body.innerHTML.match(/\/shop\/([a-z0-9-]+)/) || [])[1]);
  await page.goto(B + '/shop/' + slug);
  const sec = page.locator(`section.section-anchor[aria-label="${sectionName}"]`);
  check('Section heading uses the chosen colour', await sec.locator('h2').evaluate(e => getComputedStyle(e).color) === 'rgb(176, 58, 91)');
  check('Product text in the section uses the chosen colour', await sec.locator('.product-tile h3 a').first().evaluate(e => getComputedStyle(e).color) === 'rgb(47, 93, 80)');
  const other = page.locator('section.section-anchor').filter({ hasNot: page.locator(`[aria-label="${sectionName}"]`) }).last();
  check('Other sections keep the template colours', await other.locator('h2').evaluate(e => getComputedStyle(e).color) !== 'rgb(176, 58, 91)');
  await sec.scrollIntoViewIfNeeded();
  await shot(page, 'storefront-section-colours.png', { fullPage: false });

  // Mobile view of the editor and homepage
  const m = await browser.newContext({ viewport: { width: 390, height: 844 }, deviceScaleFactor: 1 });
  const mp = await m.newPage();
  await mp.goto(B + '/#how'); await mp.waitForTimeout(800);
  await mp.locator('#how').screenshot({ path: path.join(OUT, 'how-it-works-mobile.png') });

  check('No browser errors', errors.length === 0, errors.join(' | '));
  console.log(`\n${results.filter(Boolean).length}/${results.length} checks passed`);
  await browser.close();
  process.exit(results.every(Boolean) ? 0 : 1);
})().catch(e => { console.error(e); process.exit(1); });
