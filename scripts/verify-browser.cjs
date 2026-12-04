// npm install --prefix .temp/browser playwright --ignore-scripts
// ECMA_TEST_TOKEN=<token> node scripts/verify-browser.cjs
const { chromium } = require(process.env.ECMA_PLAYWRIGHT_MODULE || '../.temp/browser/node_modules/playwright');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const baseURL = process.env.ECMA_HTTP_URL || 'http://127.0.0.1:5028';
const token = process.env.ECMA_TEST_TOKEN;
assert(token, 'Set ECMA_TEST_TOKEN for a disposable test server.');

(async () => {
  for (const channel of (process.env.ECMA_BROWSERS || 'chrome,msedge').split(',').map(s => s.trim()).filter(Boolean)) {
    const reset = await fetch(baseURL + '/__test/reset', { method: 'POST', headers: { 'X-Test-Token': token } });
    assert.equal(reset.status, 200);
    const browser = await chromium.launch({ channel, headless: true });
    const errors = [];
    const context = await browser.newContext({ baseURL, viewport: { width: 1024, height: 900 } });
    const page = await context.newPage();
    page.on('pageerror', e => errors.push(e.message));
    page.on('dialog', d => d.accept());
    async function checkLayout() {
      assert(await page.evaluate(() => getComputedStyle(document.body).fontFamily.includes('Segoe UI')), 'Compiled CSS did not load: ' + page.url());
      assert.equal(await page.evaluate(() => document.documentElement.scrollWidth > innerWidth), false, 'Page overflows 1024px: ' + page.url());
    }
    async function login(p, username) {
      await p.goto('/account/login');
      await p.locator('#Username').fill(username);
      await p.locator('#Password').fill('EcmaTest123');
      await Promise.all([p.waitForURL(username.startsWith('attendee') ? baseURL + '/' : '**/events/manage'), p.getByRole('button', { name: 'Đăng nhập', exact: true }).click()]);
    }
    await page.goto('/'); await checkLayout();
    await login(page, 'organizer_one'); await checkLayout();
    await page.goto('/events/manage/create');
    await page.locator('#Type').selectOption('Event');
    const title = 'Kiểm thử trình duyệt ' + channel;
    await page.locator('#Title').fill(title);
    await page.locator('#Description').fill('Chương trình kiểm thử giao diện');
    await page.locator('#StreetAddress').fill('Hội trường A');
    const start = new Date(Date.now() + 3 * 86400000 + 7 * 3600000).toISOString().slice(0, 16);
    const end = new Date(Date.now() + 3 * 86400000 + 9 * 3600000).toISOString().slice(0, 16);
    await page.locator('#StartAt').fill(start); await page.locator('#EndAt').fill(end);
    await page.locator('#Capacity').fill('5');
    await checkLayout();
    await Promise.all([page.waitForURL(/\/events\/manage\/[0-9a-f-]{36}$/), page.getByRole('button', { name: 'Tạo bản nháp', exact: true }).click()]);
    const id = page.url().split('/').pop();
    await Promise.all([page.waitForResponse(r => r.url().endsWith('/publish') && r.status() === 302), page.getByRole('button', { name: 'Công bố', exact: true }).click()]);
    await page.waitForLoadState(); await checkLayout();
    const attendeeContext = await browser.newContext({ baseURL, viewport: { width: 1024, height: 900 } });
    const attendee = await attendeeContext.newPage(); attendee.on('pageerror', e => errors.push(e.message)); attendee.on('dialog', d => d.accept());
    await login(attendee, 'attendee_two');
    await attendee.goto('/events/' + id);
    await Promise.all([attendee.waitForResponse(r => r.url().endsWith('/register') && r.status() === 302), attendee.getByRole('button', { name: 'Xác nhận đăng ký' }).click()]);
    await attendee.waitForLoadState();
    await attendee.goto('/my-registrations');
    const row = attendee.getByRole('row').filter({ hasText: title });
    await Promise.all([attendee.waitForResponse(r => r.url().endsWith('/cancel') && r.status() === 302), row.getByRole('button', { name: 'Hủy đăng ký' }).click()]);
    await attendee.waitForLoadState();
    assert(await attendee.getByRole('row').filter({ hasText: title }).getByText('Đã hủy', { exact: true }).isVisible());
    await page.goto('/events/manage/' + id + '/cancel');
    await page.locator('#Reason').fill('Hủy từ trình duyệt');
    await Promise.all([page.waitForURL(baseURL + '/events/manage/' + id), page.getByRole('button', { name: 'Xác nhận hủy' }).click()]);
    await page.goto('/events/manage?keyword=' + encodeURIComponent('Sự kiện đang diễn ra'));
    await page.getByRole('link', { name: 'Sự kiện đang diễn ra', exact: true }).click();
    const ongoing = page.url().split('/').pop();
    await page.goto('/events/manage/' + ongoing + '/check-in');
    await page.locator('#Code').fill('reg-000000000006');
    await Promise.all([page.waitForResponse(r => r.request().method() === 'POST' && r.url().endsWith('/check-in') && r.status() === 302), page.getByRole('button', { name: 'Xác nhận điểm danh' }).click()]);
    await page.waitForLoadState(); await checkLayout();
    await page.goto('/events/manage/' + ongoing + '/participants'); await checkLayout();
    fs.mkdirSync('.temp/browser-results', { recursive: true });
    await page.screenshot({ path: '.temp/browser-results/' + channel + '.png', fullPage: true });
    const adminContext = await browser.newContext({ baseURL, viewport: { width: 1024, height: 900 } });
    const adminPage = await adminContext.newPage(); await login(adminPage, 'admin_test'); await adminPage.goto('/admin/users');
    assert(await adminPage.getByRole('heading', { name: 'Quản lý người dùng', exact: true }).isVisible());
    assert.equal(await adminPage.evaluate(() => document.documentElement.scrollWidth > innerWidth), false);
    assert.deepEqual(errors, []);
    console.log(JSON.stringify({ channel, version: browser.version(), viewport: '1024x900', flows: ['search', 'login', 'create', 'publish', 'register', 'self-cancel', 'event-cancel', 'check-in', 'participants', 'users'], pageErrors: errors.length }));
    await browser.close();
  }
})().catch(error => { console.error(error); process.exit(1); });
