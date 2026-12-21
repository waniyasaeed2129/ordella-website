// End-to-end test for Ordella D4 refinement. Usage: node e2e.js <baseUrl> <outDir> <uploadsDir>
const { chromium } = require('playwright');
const fs = require('fs'); const path = require('path');
const B = process.argv[2], OUT = process.argv[3], UPLOADS = process.argv[4];
const results = [];
const check = (name, ok, detail = '') => { results.push({ name, ok: !!ok, detail }); console.log(`${ok ? 'PASS' : 'FAIL'}  ${name}${detail ? '  — ' + detail : ''}`); };
const PW = 'Passw0rdA';

(async () => {
  const browser = await chromium.launch();
  const consoleErrors = [];
  const newPage = async (ctxOpts = {}) => {
    const ctx = await browser.newContext({ viewport: { width: 1360, height: 900 }, ...ctxOpts });
    const page = await ctx.newPage();
    page.on('dialog', d => d.accept());
    page.on('console', m => { if (m.type() === 'error' && !/fonts\.(googleapis|gstatic)/.test(m.text()) && !/Failed to load resource/.test(m.text())) consoleErrors.push(m.text()); });
    page.on('response', res => { if (res.status() >= 400 && res.request().resourceType() !== 'document' && res.request().resourceType() !== 'fetch') consoleErrors.push(`asset ${res.status()}: ${res.url()}`); });
    page.on('pageerror', e => consoleErrors.push('pageerror: ' + e.message));
    return { ctx, page };
  };

  // ---------- test images generated in a real browser ----------
  const { page: gen } = await newPage();
  const img = async (type, w, h, color) => {
    const dataUrl = await gen.evaluate(([type, w, h, color]) => {
      const c = document.createElement('canvas'); c.width = w; c.height = h; const g = c.getContext('2d');
      const grd = g.createLinearGradient(0, 0, w, h); grd.addColorStop(0, color); grd.addColorStop(1, '#ffffff');
      g.fillStyle = grd; g.fillRect(0, 0, w, h); g.fillStyle = 'rgba(0,0,0,.15)'; g.beginPath(); g.arc(w / 2, h / 2, Math.min(w, h) / 3, 0, 7); g.fill();
      return c.toDataURL(type, 0.9);
    }, [type, w, h, color]);
    return Buffer.from(dataUrl.split(',')[1], 'base64');
  };
  const files = {
    bannerJpg: { name: 'banner.jpg', mimeType: 'image/jpeg', buffer: await img('image/jpeg', 1600, 600, '#e8b4a0') },
    banner2Jpg: { name: 'banner2.jpg', mimeType: 'image/jpeg', buffer: await img('image/jpeg', 1600, 600, '#9fb39a') },
    logoPng: { name: 'logo.png', mimeType: 'image/png', buffer: await img('image/png', 300, 300, '#c08a5d') },
    cakeWebp: { name: 'cake.webp', mimeType: 'image/webp', buffer: await img('image/webp', 800, 800, '#f2c9c2') },
    cookieJpg: { name: 'cookie.jpeg', mimeType: 'image/jpeg', buffer: await img('image/jpeg', 800, 800, '#d2a671') },
    brownPng: { name: 'brownie.png', mimeType: 'image/png', buffer: await img('image/png', 800, 800, '#6b4a2e') },
    art1: { name: 'art.jpg', mimeType: 'image/jpeg', buffer: await img('image/jpeg', 800, 1000, '#7d9172') },
    art2: { name: 'art2.png', mimeType: 'image/png', buffer: await img('image/png', 900, 900, '#b07258') },
    coat: { name: 'coat.jpg', mimeType: 'image/jpeg', buffer: await img('image/jpeg', 900, 1200, '#333333') },
    shoe: { name: 'shoe.webp', mimeType: 'image/webp', buffer: await img('image/webp', 900, 1200, '#c2a878') },
    tee: { name: 'tee.png', mimeType: 'image/png', buffer: await img('image/png', 900, 1200, '#777777') },
    fakeJpg: { name: 'notreally.jpg', mimeType: 'image/jpeg', buffer: Buffer.from('this is plain text, not an image') },
    gif: { name: 'anim.gif', mimeType: 'image/gif', buffer: Buffer.from('GIF89a....') },
  };
  files.traversal = { name: '../../../evil.jpg', mimeType: 'image/jpeg', buffer: files.cookieJpg.buffer };
  files.mismatch = { name: 'liar.png', mimeType: 'image/png', buffer: files.cookieJpg.buffer };
  const uploadsBefore = () => ['shops', 'products'].flatMap(f => fs.existsSync(path.join(UPLOADS, f)) ? fs.readdirSync(path.join(UPLOADS, f)).map(n => f + '/' + n) : []);

  // ---------- sellers ----------
  // Choosing a photo opens the crop/edit dialog; "Use as is" keeps the original file so the upload checks stay the same.
  async function upload(page, selector, file) {
    await page.setInputFiles(selector, file);
    const dlg = page.locator('dialog.img-editor[open]');
    try { await dlg.waitFor({ state: 'visible', timeout: 3000 }); } catch { return; }
    await dlg.locator('[data-ie=original]').click();
    await dlg.waitFor({ state: 'hidden' });
  }
  async function register(page, name, email) {
    await page.goto(B + '/Account/Register');
    await page.fill('#FullName', name); await page.fill('#Email', email);
    await page.fill('#Password', PW); await page.fill('#ConfirmPassword', PW);
    await page.click('button[type=submit]'); await page.waitForLoadState();
  }
  async function onboard(page, categoryTitle, shopName, tagline, withImages) {
    await page.click(`.niche-option:has-text("${categoryTitle}")`);
    await page.fill('#Name', shopName); await page.fill('#Tagline', tagline);
    await page.fill('#Description', `${shopName} — made by hand in small batches.`);
    if (withImages) { await upload(page, '#LogoFile', files.logoPng); await upload(page, '#BannerFile', files.bannerJpg); }
    await page.click('button:has-text("Create my shop")'); await page.waitForLoadState();
  }
  async function addProduct(page, name, price, section, file) {
    await page.goto(B + '/Dashboard/AddProduct');
    await page.fill('#Name', name); await page.fill('#Description', `Lovely ${name.toLowerCase()}.`); await page.fill('#Price', String(price));
    if (section) await page.selectOption('#SectionId', { label: section });
    if (file) await upload(page, '#ImageFile', file);
    await page.click('main button[type=submit]'); await page.waitForLoadState();
  }
  async function publish(page) { await page.goto(B + '/Dashboard/MyShop'); await page.click('button:has-text("Publish shop")'); await page.waitForLoadState(); }

  const A = await newPage(), Bs = await newPage(), C = await newPage(), D = await newPage();
  await register(A.page, 'Sara Khan', 'sara@bakes.test');
  check('Seller A registers and is sent to onboarding', A.page.url().endsWith('/Dashboard/Onboarding'), A.page.url());
  check('Onboarding asks "What type of business are you creating?"', (await A.page.textContent('h1')).includes('What type of business are you creating?'));
  check('Onboarding offers the 4 categories with images', await A.page.locator('.niche-option img').count() === 4);
  await onboard(A.page, 'Cooking & Baking', 'Sara Bakes', 'Small-batch cakes, baked to order', true);
  check('Seller A shop created → dashboard', A.page.url().endsWith('/Dashboard'), A.page.url());
  await register(Bs.page, 'Bilal Ahmed', 'bilal@crafts.test'); await onboard(Bs.page, 'Crafts & Painting', 'Clay & Canvas', 'Paintings and crochet', true);
  await register(C.page, 'Chen Li', 'chen@fashion.test'); await onboard(C.page, 'Clothing & Shoes', 'Northline Studio', 'Everyday essentials', true);
  await register(D.page, 'Dana Noor', 'dana@other.test'); await onboard(D.page, 'Other', 'Sara Bakes', 'Same name, different seller', false);
  check('Sellers B, C, D registered and onboarded', [Bs, C, D].every(x => x.page.url().endsWith('/Dashboard')));

  // duplicate email
  const dup = await newPage(); await register(dup.page, 'Copy Cat', 'SARA@bakes.test');
  check('Duplicate email (case-insensitive) is rejected', (await dup.page.content()).includes('An account with this email already exists'));

  // unique slug for same shop name
  await D.page.goto(B + '/Dashboard/MyShop');
  check('Same shop name gets a unique slug (sara-bakes-2)', (await D.page.textContent('#store-url')).trim().endsWith('/shop/sara-bakes-2'));

  // ---------- sections (seller A) ----------
  await A.page.goto(B + '/Dashboard/Sections');
  const secNames = async () => A.page.$$eval('.section-row input[name=Name]', els => els.map(e => e.value));
  check('Suggested bakery sections auto-created', JSON.stringify(await secNames()) === JSON.stringify(['Cakes', 'Cupcakes', 'Cookies', 'Brownies', 'Desserts', 'Custom Orders']), JSON.stringify(await secNames()));
  await A.page.fill('#new-section', 'Seasonal'); await A.page.click('form:has(#new-section) button'); await A.page.waitForLoadState();
  let row = A.page.locator('.section-row', { has: A.page.locator('input[value="Brownies"]') });
  await row.locator('input[name=Name]').fill('Fudge Brownies'); await row.locator('button:has-text("Rename")').click(); await A.page.waitForLoadState();
  row = A.page.locator('.section-row', { has: A.page.locator('input[value="Seasonal"]') });
  await row.locator('button[aria-label="Move Seasonal up"]').click(); await A.page.waitForLoadState();
  row = A.page.locator('.section-row', { has: A.page.locator('input[value="Custom Orders"]') });
  await row.locator('button:has-text("Visible")').click(); await A.page.waitForLoadState();
  row = A.page.locator('.section-row', { has: A.page.locator('input[value="Desserts"]') });
  await row.locator('button:has-text("Delete")').click(); await A.page.waitForLoadState();
  const after = await secNames();
  check('Sections: add, rename, reorder, delete', JSON.stringify(after) === JSON.stringify(['Cakes', 'Cupcakes', 'Cookies', 'Fudge Brownies', 'Seasonal', 'Custom Orders']), JSON.stringify(after));
  check('Section hidden (Custom Orders)', await A.page.locator('.section-row.is-hidden input[value="Custom Orders"]').count() === 1);
  await A.page.fill('#new-section', 'cakes'); await A.page.click('form:has(#new-section) button'); await A.page.waitForLoadState();
  check('Duplicate section name rejected', (await A.page.content()).includes('already have a section'));

  // ---------- products + uploads (seller A) ----------
  await addProduct(A.page, 'Red Velvet Cake', 2400, 'Cakes', files.cakeWebp);
  await addProduct(A.page, 'Choc Chip Cookies', 650, 'Cookies', files.cookieJpg);
  await addProduct(A.page, 'Fudge Brownie Box', 900, 'Fudge Brownies', files.brownPng);
  await addProduct(A.page, 'Wedding Cake Consult', 5000, 'Custom Orders (hidden)', null);
  await addProduct(A.page, 'Gift Card', 1000, null, null);
  check('Products added with WebP, JPEG and PNG uploads', (await A.page.locator('table.table-clean tbody tr').count()) === 5);
  const productImgs = await A.page.$$eval('img.thumb', els => els.map(e => e.getAttribute('src')));
  check('Uploaded images stored as /uploads/products/<guid>.<ext>', productImgs.length === 3 && productImgs.every(s => /^\/uploads\/products\/[a-f0-9]{32}\.(jpg|png|webp)$/.test(s)), productImgs.join(', '));
  const fileCountBefore = uploadsBefore().length;
  // invalid uploads
  for (const [label, f, expect] of [['text file named .jpg', files.fakeJpg, 'not a valid'], ['GIF', files.gif, 'Only JPG'], ['JPEG bytes named .png', files.mismatch, 'not a valid']]) {
    await A.page.goto(B + '/Dashboard/AddProduct'); await A.page.fill('#Name', 'Bad ' + label); await A.page.fill('#Price', '10');
    await A.page.$eval('#ImageFile', el => el.removeAttribute('accept'));
    // bypass client-side check to prove server-side validation
    await A.page.evaluate(() => document.querySelectorAll('.upload input[type=file]').forEach(i => i.replaceWith(i.cloneNode(true))));
    await upload(A.page, '#ImageFile', f); await A.page.click('main button[type=submit]'); await A.page.waitForLoadState();
    check(`Server rejects invalid upload: ${label}`, (await A.page.content()).includes(expect) && A.page.url().includes('AddProduct'));
  }
  await A.page.goto(B + '/Dashboard/AddProduct'); await A.page.fill('#Name', 'Traversal Test'); await A.page.fill('#Price', '10');
  await upload(A.page, '#ImageFile', files.traversal); await A.page.click('main button[type=submit]'); await A.page.waitForLoadState();
  const evil = fs.existsSync(path.resolve(UPLOADS, '..', '..', '..', 'evil.jpg')) || fs.existsSync(path.resolve(UPLOADS, '..', 'evil.jpg'));
  check('Path-traversal filename ignored (saved under random name)', !evil && uploadsBefore().length === fileCountBefore + 1);
  // edit: replace image, old file deleted
  await A.page.goto(B + '/Dashboard/Products');
  const editHref = await A.page.locator('tr:has-text("Traversal Test") a:has-text("Edit")').getAttribute('href');
  await A.page.goto(B + editHref);
  const oldSrc = await A.page.$eval('.upload-preview', e => e.style.backgroundImage.match(/\/uploads\/[^'")]+/)[0]);
  await upload(A.page, '#ImageFile', files.brownPng); await A.page.fill('#Name', 'Traversal Test Edited'); await A.page.click('main button[type=submit]'); await A.page.waitForLoadState();
  check('Replacing a product image deletes the obsolete file', !fs.existsSync(path.join(UPLOADS, oldSrc.replace('/uploads/', ''))), oldSrc);
  await A.page.locator('tr:has-text("Traversal Test Edited") button:has-text("Delete")').click(); await A.page.waitForLoadState();
  check('Deleting a product without orders removes it', (await A.page.locator('tr:has-text("Traversal Test")').count()) === 0);

  // other sellers' products
  await addProduct(Bs.page, 'Sunset Oil Painting', 15000, 'Paintings', files.art1);
  await addProduct(Bs.page, 'Crochet Bunny', 1800, 'Crochet', files.art2);
  await addProduct(Bs.page, 'Pressed Flower Frame', 3200, 'Decorations', files.art1);
  await addProduct(C.page, 'Wool Overcoat', 18500, "Men's Clothing", files.coat);
  await addProduct(C.page, 'Canvas Sneakers', 7200, 'Shoes', files.shoe);
  await addProduct(C.page, 'Linen Shirt', 4200, "Men's Clothing", files.tee);
  await addProduct(C.page, 'Basic Tee', 1900, "Men's Clothing", files.tee);
  await addProduct(D.page, 'Soy Candle', 1500, 'Featured', null);

  // unpublished shop: guest can't see it, owner can preview
  const G1 = await newPage();
  let r = await G1.page.goto(B + '/shop/sara-bakes');
  check('Unpublished shop is 404 for guests', r.status() === 404);
  r = await A.page.goto(B + '/shop/sara-bakes');
  check('Owner can preview own unpublished shop', r.status() === 200 && (await A.page.content()).includes('not published yet'));
  for (const s of [A, Bs, C, D]) await publish(s.page);

  // ---------- seller isolation ----------
  await A.page.goto(B + '/Dashboard/Products');
  const aProdId = (await A.page.locator('tr:has-text("Red Velvet Cake") a:has-text("Edit")').getAttribute('href')).split('/').pop();
  r = await Bs.page.goto(B + '/Dashboard/EditProduct/' + aProdId);
  check("Seller B cannot open seller A's product (404)", r.status() === 404);
  await Bs.page.goto(B + '/Dashboard/Products');
  const bToken = await Bs.page.locator('input[name=__RequestVerificationToken]').first().inputValue();
  const post = async (pg, url, form) => pg.request.post(B + url, { form: { __RequestVerificationToken: await pg.locator('input[name=__RequestVerificationToken]').first().inputValue(), ...form }, maxRedirects: 0 });
  r = await post(Bs.page, '/Dashboard/DeleteProduct/' + aProdId, {});
  check("Seller B cannot delete seller A's product (404)", r.status() === 404);
  await A.page.goto(B + '/Dashboard/Sections');
  const aSecId = (await A.page.locator('.section-row input[name=Name]').first().getAttribute('id')).replace('sec-', '');
  r = await post(Bs.page, '/Dashboard/DeleteSection/' + aSecId, {});
  check("Seller B cannot delete seller A's section (404)", r.status() === 404);
  r = await post(Bs.page, '/Dashboard/AddProduct', { Name: 'Sneaky', Price: '1', SectionId: aSecId, IsAvailable: 'true' });
  check("Seller B cannot assign a product to seller A's section", r.status() === 200 && (await r.text()).includes('Choose one of your own sections'));

  // ---------- guest storefronts & templates ----------
  await G1.page.goto(B + '/shop/sara-bakes');
  const bodyClass = async pg => pg.getAttribute('body', 'class');
  check('Bakery storefront uses Patisserie template', (await bodyClass(G1.page)).includes('theme-bakery') && await G1.page.locator('.bakery-hero').count() === 1);
  const pills = await G1.page.$$eval('.bakery-pills a', els => els.map(e => e.textContent.trim()));
  check('Storefront section nav in seller order; hidden & empty sections not shown', JSON.stringify(pills) === JSON.stringify(['Everything', 'Cakes', 'Cookies', 'Fudge Brownies']), JSON.stringify(pills));
  check('Products in hidden section are hidden from customers', !(await G1.page.content()).includes('Wedding Cake Consult'));
  check('Unsectioned product shown under "More treats"', (await G1.page.content()).includes('More treats') && (await G1.page.content()).includes('Gift Card'));
  check('Uploaded product images render on the public storefront', await G1.page.$$eval('.bakery-card img', els => els.filter(e => e.complete && e.naturalWidth > 0).length) === 3);
  const html = await G1.page.content();
  check('Guest storefront shows no seller/dashboard/login/register links', !/href="\/Dashboard|href="\/Account|Create your shop|Sign in/i.test(html));
  await G1.page.click('.bakery-pills a:has-text("Cookies")'); await G1.page.waitForLoadState();
  check('Section filter shows only that section', (await G1.page.locator('.bakery-card').count()) === 1 && (await G1.page.content()).includes('Choc Chip Cookies'));
  const Gb = await newPage(); await Gb.page.goto(B + '/shop/clay-canvas');
  check('Crafts storefront uses Atelier template (gallery + index)', (await bodyClass(Gb.page)).includes('theme-atelier') && await Gb.page.locator('.atelier-index').count() === 1 && await Gb.page.locator('.atelier-piece').count() === 3);
  await Gb.page.goto(B + '/shop/northline-studio');
  check('Clothing storefront uses Editorial template (tabs + lead look)', (await bodyClass(Gb.page)).includes('theme-editorial') && await Gb.page.locator('.editorial-tabs').count() === 1 && await Gb.page.locator('.lead-look').count() === 1);
  await Gb.page.goto(B + '/shop/sara-bakes-2');
  check('Other storefront uses Classic template', (await bodyClass(Gb.page)).includes('theme-classic') && (await Gb.page.content()).includes('Soy Candle'));
  check('Cache separation: same-named shops show only their own products', !(await Gb.page.content()).includes('Red Velvet') && !(await G1.page.content()).includes('Soy Candle'));
  await Gb.page.goto(B + '/');
  check('Homepage showcase lists real published shops', (await Gb.page.locator('.showcase-card').count()) === 4);

  // ---------- cart (session) ----------
  await G1.page.goto(B + '/shop/sara-bakes');
  await G1.page.click('.bakery-card:has-text("Red Velvet Cake") a.product-media'); await G1.page.waitForLoadState();
  check('Product detail page', G1.page.url().includes('/shop/sara-bakes/product/') && (await G1.page.textContent('h1')).includes('Red Velvet Cake'));
  await G1.page.fill('input[name=quantity]', '2'); await G1.page.click('button:has-text("Add to cart")'); await G1.page.waitForLoadState();
  check('Add to cart with quantity → stays on product page with confirmation', G1.page.url().includes('/product/') && (await G1.page.content()).includes('was added to your cart'));
  await G1.page.goto(B + '/shop/sara-bakes');
  await G1.page.click('.bakery-card:has-text("Choc Chip Cookies") button[aria-label^="Add"]'); await G1.page.waitForLoadState();
  await G1.page.click('.bakery-card:has-text("Gift Card") button[aria-label^="Add"]'); await G1.page.waitForLoadState();
  check('Cart count in storefront header', (await G1.page.textContent('[data-cart-count]')).trim() === '4');
  await G1.page.goto(B + '/shop/sara-bakes/cart');
  const cookieQty = G1.page.locator('.line-item:has-text("Choc Chip Cookies") input[name=quantity]');
  await cookieQty.fill('3'); await cookieQty.dispatchEvent('change'); await G1.page.waitForURL(/\/cart$/); await G1.page.waitForLoadState(); await G1.page.waitForTimeout(800);
  check('Cart quantity update', (await G1.page.locator('.line-item:has-text("Choc Chip Cookies") input[name=quantity]').inputValue()) === '3');
  await G1.page.click('.line-item:has-text("Gift Card") button:has-text("Remove")'); await G1.page.waitForLoadState();
  check('Cart remove item', (await G1.page.locator('.line-item').count()) === 2);
  check('Cart total = 2×2400 + 3×650 = 6,750', (await G1.page.textContent('.summary-total')).includes('6,750'));
  const otherCart = await newPage(); await otherCart.page.goto(B + '/shop/clay-canvas/cart');
  // separate cart per storefront in the same session
  await G1.page.goto(B + '/shop/clay-canvas');
  check('Carts are per storefront (other shop cart is empty)', (await G1.page.textContent('[data-cart-count]')).trim() === '0');

  // ---------- checkout ----------
  await A.page.goto(B + '/Dashboard'); await Bs.page.goto(B + '/Dashboard');
  await A.page.waitForTimeout(1500);
  const bellBefore = (await A.page.textContent('[data-new-order-count]')).trim();
  await G1.page.goto(B + '/shop/sara-bakes/checkout');
  await G1.page.click('button:has-text("Place order")');
  await G1.page.waitForTimeout(300);
  check('Checkout validates required fields in the browser (no POST)', (await G1.page.locator('.field-validation-error').count()) >= 3 && G1.page.url().endsWith('/checkout'));
  await G1.page.fill('#CustomerName', 'Ayesha Malik'); await G1.page.fill('#CustomerEmail', 'ayesha@example.com');
  await G1.page.fill('#CustomerPhone', '+92 300 1234567'); await G1.page.fill('#DeliveryAddress', 'House 12, Street 4, F-7, Islamabad');
  await G1.page.fill('#Notes', 'Please write "Happy Birthday"');
  await G1.page.click('button:has-text("Place order")'); await G1.page.waitForLoadState();
  const confUrl = G1.page.url();
  check('Guest checkout without an account → confirmation inside the storefront', /\/shop\/sara-bakes\/orders\/[0-9A-F]{8}\?placed=True/i.test(confUrl), confUrl);
  const conf = await G1.page.content();
  check('Confirmation shows message, reference, summary, store, delivery details, status', conf.includes('Thank you, Ayesha') && conf.includes('Sara Bakes') && conf.includes('House 12, Street 4') && conf.includes('6,750') && conf.includes('status-received'));
  check('Confirmation has Track / My order history / Continue shopping links', ['Track your order', 'My order history', 'Continue shopping'].every(t => conf.includes(t)));
  const trackingUrl = await G1.page.inputValue('#tracking-url');
  check('Private tracking link contains a 43-char random token', /\/shop\/sara-bakes\/track\/[A-Za-z0-9_-]{43}$/.test(trackingUrl));
  const orderNum1 = confUrl.match(/orders\/([0-9A-F]{8})/i)[1];
  check('Cart emptied after checkout', (await G1.page.textContent('[data-cart-count]')).trim() === '0');
  await A.page.waitForTimeout(2000);
  const aToast = await A.page.locator('#toast-area .toast-body').first().textContent().catch(() => null);
  check('SignalR: seller A gets a live toast for the new order', aToast && aToast.includes('Ayesha Malik'), aToast);
  check('SignalR: seller A bell count increments live', parseInt((await A.page.textContent('[data-new-order-count]')).trim()) === parseInt(bellBefore) + 1);
  check('SignalR: seller B does NOT receive seller A’s order', (await Bs.page.locator('#toast-area .toast').count()) === 0);

  // cookies
  const cookies = await G1.ctx.cookies();
  const orderCookie = cookies.find(c => c.name.startsWith('.Ordella.Orders.'));
  check('Guest access cookie is persistent, HttpOnly, SameSite=Lax, Path=/shop', orderCookie && orderCookie.httpOnly && orderCookie.sameSite === 'Lax' && orderCookie.path === '/shop' && orderCookie.expires > Date.now() / 1000 + 170 * 86400, orderCookie && JSON.stringify({ httpOnly: orderCookie.httpOnly, sameSite: orderCookie.sameSite, path: orderCookie.path, days: Math.round((orderCookie.expires - Date.now() / 1000) / 86400) }));

  // refresh + back
  await G1.page.reload(); check('Refresh keeps the confirmation', (await G1.page.content()).includes(orderNum1));
  const backErr = await G1.page.goBack().then(() => null, e => e.message.split('\n')[0]); await G1.page.waitForLoadState();
  if (backErr) console.log('   back error: ' + backErr);
  check('Back after checkout returns to the storefront (empty cart), not an unrelated page', G1.page.url().includes('/shop/sara-bakes') && !G1.page.url().includes('/checkout'), G1.page.url());

  // second order
  await G1.page.goto(B + '/shop/sara-bakes');
  await G1.page.click('.bakery-card:has-text("Fudge Brownie Box") button[aria-label^="Add"]'); await G1.page.waitForLoadState();
  await G1.page.goto(B + '/shop/sara-bakes/checkout');
  await G1.page.fill('#CustomerName', 'Ayesha Malik'); await G1.page.fill('#CustomerEmail', 'ayesha@example.com');
  await G1.page.fill('#CustomerPhone', '03001234567'); await G1.page.fill('#DeliveryAddress', 'House 12, Street 4, F-7, Islamabad');
  await G1.page.click('button:has-text("Place order")'); await G1.page.waitForLoadState();
  const orderNum2 = G1.page.url().match(/orders\/([0-9A-F]{8})/i)[1];
  await G1.page.goto(B + '/shop/sara-bakes/orders');
  check('Order history lists all previous orders (2), newest first', (await G1.page.locator('[data-order-card]').count()) === 2 && (await G1.page.locator('[data-order-card]').first().textContent()).includes(orderNum2));

  // close & reopen browser: keep only persistent cookies
  const state = await G1.ctx.storageState();
  state.cookies = state.cookies.filter(c => c.expires !== -1);
  const G1b = await newPage({ storageState: state });
  await G1b.page.goto(B + '/shop/sara-bakes/orders');
  check('History survives closing and reopening the browser (session cookie gone)', (await G1b.page.locator('[data-order-card]').count()) === 2 && !state.cookies.some(c => c.name === '.Ordella.Session'));

  // ---------- guest isolation ----------
  const G2 = await newPage();
  await G2.page.goto(B + '/shop/sara-bakes/orders');
  check('Another guest sees no orders', (await G2.page.locator('[data-order-card]').count()) === 0);
  r = await G2.page.goto(B + `/shop/sara-bakes/orders/${orderNum1}`);
  check("Another guest cannot open an order by its number (404)", r.status() === 404);
  r = await G2.page.goto(B + '/shop/sara-bakes/track/' + 'A'.repeat(43));
  check('Guessed tracking token rejected (404)', r.status() === 404);
  r = await G2.page.goto(B + '/shop/clay-canvas/track/' + trackingUrl.split('/').pop());
  check("Token for shop A doesn't work under shop B's URL", r.status() === 404);
  await G2.page.goto(B + '/shop/clay-canvas/orders');
  check("Guest order cookie is scoped per storefront", (await G1.page.goto(B + '/shop/clay-canvas/orders'), await G1.page.locator('[data-order-card]').count()) === 0);
  r = await G2.page.goto(trackingUrl);
  check('Private tracking link opens the order on another device', G2.page.url().endsWith(`/orders/${orderNum1}`) && r.status() === 200);
  const hubAbuse = await G2.page.evaluate(async () => {
    const c = new signalR.HubConnectionBuilder().withUrl('/hubs/notifications').build(); await c.start();
    try { await c.invoke('TrackOrder', 'B'.repeat(43)); return 'joined'; } catch (e) { return 'rejected'; }
  });
  check('SignalR hub rejects subscribing with a fake token', hubAbuse === 'rejected');

  // ---------- seller status updates + live tracking ----------
  await G1.page.goto(B + `/shop/sara-bakes/orders/${orderNum1}`); await G1.page.waitForTimeout(1500);
  await A.page.goto(B + '/Dashboard/Orders');
  check('Seller navigation has no customer cart', !(await A.page.content()).includes('/cart') && (await A.page.locator('[data-cart-count]').count()) === 0);
  const navTexts = await A.page.$$eval('.side-nav a', els => els.map(e => e.textContent.trim()));
  check('Seller nav: Dashboard, My Shop, Products, Orders, Order Calendar, Notifications, Shop Settings', ['Dashboard', 'My Shop', 'Products', 'Orders', 'Order Calendar', 'Notifications', 'Shop Settings'].every(t => navTexts.some(n => n.endsWith(t))), navTexts.join('|'));
  const orderHref = await A.page.locator(`a:has-text("Order #${orderNum1}")`).getAttribute('href');
  const orderId = orderHref.split('/').pop();
  r = await Bs.page.goto(B + orderHref);
  check("Seller B cannot view seller A's order (404)", r.status() === 404);
  r = await post(Bs.page, '/Dashboard/UpdateStatus', { id: orderId, status: 'Cancelled' });
  check("Seller B cannot change seller A's order status (404)", r.status() === 404);
  await A.page.goto(B + orderHref);
  await A.page.selectOption(`#status-${orderId}`, 'In Progress'); await A.page.click('.status-form button'); await A.page.waitForLoadState();
  await G1.page.waitForTimeout(1500);
  check('Live tracking: customer page shows "In Progress" without reload', (await G1.page.textContent('#order-status')).includes('In Progress'));
  await A.page.selectOption(`#status-${orderId}`, 'Delivered'); await A.page.click('.status-form button'); await A.page.waitForLoadState();
  await G1.page.waitForTimeout(1500);
  check('Delivered status saved and pushed live to the customer', (await A.page.content()).includes('marked as Delivered') && (await G1.page.textContent('#order-status')).includes('Delivered'));
  check('Customer timeline marks Delivered as current step', (await G1.page.getAttribute('li[data-step="Delivered"]', 'class')).includes('current'));
  await A.page.selectOption(`#status-${orderId}`, 'Completed'); await A.page.click('.status-form button'); await A.page.waitForLoadState();
  r = await post(A.page, '/Dashboard/UpdateStatus', { id: orderId, status: 'Received', returnUrl: orderHref });
  await A.page.goto(B + orderHref);
  check('Completed orders are final (status cannot change afterwards)', (await A.page.content()).includes('Status is final') && (await A.page.locator('[data-status-badge]').first().textContent()).includes('Completed'));
  r = await post(A.page, '/Dashboard/UpdateStatus', { id: orderId, status: 'Teleported' });
  check('Invalid status value rejected', r.status() === 302);
  await G1.page.reload();
  check('Order record and history kept after status changes', (await G1.page.content()).includes(orderNum1) && (await G1.page.locator('li.done').count()) === 6);

  // product with orders cannot be hard-deleted
  await A.page.goto(B + '/Dashboard/Products');
  await A.page.locator('tr:has-text("Fudge Brownie Box") button:has-text("Delete")').click(); await A.page.waitForLoadState();
  check('Product with orders is hidden instead of deleted (history preserved)', (await A.page.content()).includes('hidden instead of deleted') && (await A.page.locator('tr:has-text("Fudge Brownie Box")').count()) === 1);
  await G1.page.goto(B + '/shop/sara-bakes/orders');
  check('Order history still shows historical item names', (await G1.page.content()).includes('Fudge Brownie Box'));

  // ---------- dashboard, notifications, calendar ----------
  await A.page.goto(B + '/Dashboard');
  const kpis = await A.page.$$eval('[data-kpi]', els => Object.fromEntries(els.map(e => [e.dataset.kpi, e.textContent.trim()])));
  check('Dashboard stats from real data (2 orders, 1 pending, 1 completed)', kpis.total === '2' && kpis.pending === '1' && kpis.fulfilled === '1', JSON.stringify(kpis));
  check('Dashboard revenue = 6,750 + 900 = 7,650', (await A.page.textContent('.kpi-accent .value')).includes('7,650'));
  await Bs.page.goto(B + '/Dashboard');
  const bk = await Bs.page.$$eval('[data-kpi]', els => els.map(e => e.textContent.trim()));
  check("Seller B's dashboard shows only B's data (0 orders)", bk[0] === '0');
  await A.page.goto(B + '/Dashboard/Notifications');
  check('Notifications page lists new orders and status changes', (await A.page.content()).includes(`New order #${orderNum1}`) && (await A.page.content()).includes('marked <strong>Delivered</strong>'));

  await A.page.goto(B + '/Dashboard/Calendar');
  const today = await A.page.locator('.cal-day.today [data-day-count]').textContent().catch(() => '0');
  check("Calendar shows today's 2 orders", today.trim() === '2', today);
  check('Selecting a date lists its orders with details and status controls', (await A.page.locator('#day-orders .order-card').count()) === 2 && (await A.page.locator('#day-orders .status-form, #day-orders :text("Status is final")').count()) === 2);
  fs.writeFileSync(path.join(OUT, 'order-ids.json'), JSON.stringify({ shopAOrderId: orderId }));
  await A.page.click('a[aria-label="Previous month"]'); await A.page.waitForLoadState();
  const prevTitle = await A.page.textContent('#cal-title');
  await A.page.click('a[aria-label="Next month"]'); await A.page.waitForLoadState();
  await A.page.click('a[aria-label="Next month"]'); await A.page.waitForLoadState();
  const nextTitle = await A.page.textContent('#cal-title');
  check('Calendar month navigation (prev / next)', prevTitle.includes('November') && nextTitle.includes('January 2027'), prevTitle + ' / ' + nextTitle);

  // ---------- cache invalidation ----------
  await G2.page.goto(B + '/shop/sara-bakes');
  await A.page.goto(B + '/Dashboard/EditProduct/' + aProdId);
  await A.page.fill('#Name', 'Red Velvet Cake XL'); await A.page.fill('#Price', '2600'); await A.page.click('main button[type=submit]'); await A.page.waitForLoadState();
  await G2.page.reload();
  check('Cache invalidated after product edit (new name & price shown immediately)', (await G2.page.content()).includes('Red Velvet Cake XL') && (await G2.page.content()).includes('2,600'));
  await A.page.goto(B + '/Dashboard/Products');
  await A.page.locator('tr:has-text("Choc Chip Cookies") form[action*="ToggleAvailability"] button').click(); await A.page.waitForLoadState();
  await G2.page.reload();
  check('Cache invalidated after hiding a product', !(await G2.page.content()).includes('Choc Chip Cookies'));
  // checkout recalculates from DB price, not session
  await G2.page.click('.bakery-card:has-text("Red Velvet Cake XL") button[aria-label^="Add"]'); await G2.page.waitForLoadState();
  await A.page.goto(B + '/Dashboard/EditProduct/' + aProdId); await A.page.fill('#Price', '3000'); await A.page.click('main button[type=submit]'); await A.page.waitForLoadState();
  await G2.page.goto(B + '/shop/sara-bakes/checkout');
  await G2.page.fill('#CustomerName', 'Omar'); await G2.page.fill('#CustomerEmail', 'omar@example.com'); await G2.page.fill('#CustomerPhone', '03111111111'); await G2.page.fill('#DeliveryAddress', 'Block 2, Clifton, Karachi');
  await G2.page.click('button:has-text("Place order")'); await G2.page.waitForLoadState();
  check('Order total recalculated from current database price (3,000)', (await G2.page.textContent('.summary-total')).includes('3,000'));

  // ---------- settings: theme + banner replacement ----------
  await A.page.goto(B + '/Dashboard/Settings');
  const oldBanner = await A.page.$eval('#BannerFile ~ .upload-body .upload-preview', e => e.style.backgroundImage.match(/\/uploads\/[^'")]+/)[0]).catch(() => null);
  await upload(A.page, '#BannerFile', files.banner2Jpg);
  await A.page.check('input[name=Theme][value=Classic]'); await A.page.fill('#AccentColor', '#2f6f73');
  await A.page.click('button:has-text("Save settings")'); await A.page.waitForLoadState();
  check('Settings saved', (await A.page.content()).includes('Shop settings saved'));
  check('Old banner file deleted after replacement', oldBanner && !fs.existsSync(path.join(UPLOADS, oldBanner.replace('/uploads/', ''))), oldBanner);
  await G2.page.goto(B + '/shop/sara-bakes');
  check('Seller can change template later; accent colour applied (cache invalidated)', (await bodyClass(G2.page)).includes('theme-classic') && (await G2.page.getAttribute('body', 'style')).includes('#2f6f73'));
  // switch back for screenshots
  await A.page.goto(B + '/Dashboard/Settings'); await A.page.check('input[name=Theme][value=Bakery]'); await A.page.click('button:has-text("Save settings")'); await A.page.waitForLoadState();

  // legacy route redirect
  r = await G2.page.goto(B + '/Home/Store?slug=clay-canvas');
  check('Legacy /Home/Store?slug= URL redirects to /shop/{slug}', G2.page.url().endsWith('/shop/clay-canvas'));
  r = await G2.page.goto(B + '/Dashboard');
  check('Guest is sent to login for /Dashboard', G2.page.url().includes('/Account/Login'));

  // ---------- screenshots ----------
  const shot = async (pg, url, name, opts = {}) => { await pg.goto(B + url); await pg.waitForTimeout(700); await pg.evaluate(() => document.querySelectorAll('[data-reveal]').forEach(e => e.classList.add('is-visible'))); await pg.screenshot({ path: path.join(OUT, name + '.png'), fullPage: true, ...opts }); };
  const S = await newPage({ deviceScaleFactor: 1 });
  await shot(S.page, '/', 'home');
  await shot(S.page, '/shop/sara-bakes', 'store-bakery');
  await shot(S.page, '/shop/clay-canvas', 'store-atelier');
  await shot(S.page, '/shop/northline-studio', 'store-editorial');
  await shot(S.page, '/shop/sara-bakes-2', 'store-classic');
  await shot(G1.page, `/shop/sara-bakes/orders/${orderNum1}`, 'order-tracking');
  await shot(A.page, '/Dashboard', 'seller-dashboard');
  await shot(A.page, '/Dashboard/Calendar', 'seller-calendar');
  await shot(A.page, '/Dashboard/Sections', 'seller-sections');
  const M = await newPage({ viewport: { width: 390, height: 844 }, deviceScaleFactor: 1, isMobile: true, hasTouch: true });
  await shot(M.page, '/shop/northline-studio', 'mobile-editorial');
  await shot(M.page, '/', 'mobile-home');
  const reg = await newPage(); await reg.page.goto(B + '/Account/Register'); await reg.page.fill('#FullName', 'X'); await reg.page.fill('#Email', 'x@y.test'); await reg.page.fill('#Password', PW); await reg.page.fill('#ConfirmPassword', PW); await reg.page.click('button[type=submit]'); await reg.page.waitForLoadState();
  await shot(reg.page, '/Dashboard/Onboarding', 'seller-onboarding');

  check('No browser console errors on any page', consoleErrors.length === 0, consoleErrors.slice(0, 5).join(' | '));
  const failed = results.filter(r => !r.ok);
  console.log(`\n${results.length - failed.length}/${results.length} checks passed`);
  fs.writeFileSync(path.join(OUT, 'e2e-results.json'), JSON.stringify(results, null, 2));
  await browser.close();
  process.exit(failed.length ? 1 : 0);
})().catch(e => { console.error('CRASH', e); process.exit(2); });
