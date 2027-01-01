// uses the running app in Chrome on the migrated test data: log in, register, reset and change a password, and change a profile
import assert from 'node:assert/strict';
import { chromium, type Browser, type Page } from 'playwright-core';
import { loadSeed } from '../seed/seed.ts';
import { startMailServer } from './mail.ts';

const url = process.env.APP_URL ?? 'http://127.0.0.1:5000';
const seed = loadSeed();
const mail = await startMailServer(Number(process.env.MAIL_PORT ?? 2525));
const browser = await chromium.launch({ channel: 'chrome' });
const errors: string[] = [];

async function open(from: Browser, path: string): Promise<Page> {
    const page = await (await from.newContext()).newPage();
    page.on('console', message => { if (message.type() === 'error') errors.push(`${page.url()}: ${message.text()}`); });
    page.on('pageerror', error => errors.push(`${page.url()}: ${error}`));
    await page.goto(url + path);
    return page;
}

const fill = async (page: Page, values: Record<string, string>): Promise<void> => {
    for (const [label, value] of Object.entries(values)) {
        await page.getByLabel(label, { exact: true }).fill(value);
        await page.keyboard.press('Tab');
    }
};
const press = (page: Page, name: string): Promise<void> => page.getByRole('button', { name, exact: true }).click();
const shows = (page: Page, text: string): Promise<void> => page.getByText(text, { exact: true }).first().waitFor({ timeout: 10_000 });
const isAt = (page: Page, path: string): Promise<void> => page.waitForURL(address => address.pathname === path, { timeout: 10_000 });
const interactive = (page: Page): Promise<unknown> => page.waitForSelector('#home[data-interactive="True"], #home[data-interactive=""]', { timeout: 15_000 });
const logIn = async (page: Page, name: string, password: string): Promise<void> => {
    await page.goto(`${url}/account/log-in`);
    await fill(page, { Username: name, Password: password });
    await press(page, 'Log in');
};
const linkIn = (text: string): string => /https?:\S+/.exec(text)![0];
const refused = 'Your login attempt was not successful. Please try again.';

const checks: Record<string, () => Promise<void>> = {
    async 'a visitor sees no projects, and a protected page asks for a login and then opens'() {
        const page = await open(browser, '/');
        await interactive(page);
        assert.equal(await page.textContent('h1'), 'BugNET Issue Tracker');
        await shows(page, 'You must login to view projects on this site.');
        await page.goto(`${url}/account/profile`);
        await isAt(page, '/account/log-in');
        await fill(page, { Username: 'dan.wood', Password: seed.password });
        await press(page, 'Log in');
        await isAt(page, '/account/profile');
        await page.goto(url);
        await interactive(page);
        const open_ = seed.projects.filter(project => project['access type'] === 'Public').map(project => project.name).sort();
        assert.deepEqual(await page.locator('#projects li').allTextContents(), open_);
        assert.equal(await page.textContent('#signed-in-name'), 'dan.wood');

        const [cookie] = await page.context().cookies();
        assert.deepEqual([cookie!.name, cookie!.httpOnly, cookie!.secure, cookie!.sameSite], ['__Host-session', true, true, 'Lax']);
        await press(page, 'Log out');
        await shows(page, 'You must login to view projects on this site.');
        await page.goto(`${url}/account/profile`);
        await isAt(page, '/account/log-in');
    },
    async 'a login never sends the visitor to another site'() {
        const page = await open(browser, '/account/log-in?returnUrl=https%3A%2F%2Fexample.com%2F');
        await fill(page, { Username: 'rosa.king', Password: seed.password });
        await press(page, 'Log in');
        await isAt(page, '/');
        assert.equal(new URL(page.url()).origin, new URL(url).origin);
    },
    async 'bad input shows the messages of the old app, and no password comes back'() {
        const page = await open(browser, '/account/log-in');
        await press(page, 'Log in');
        await shows(page, 'Username is required');
        await shows(page, 'Password is required.');
        await logIn(page, '<script>window.scriptRan=true</script>', 'password');
        await shows(page, refused);
        assert.equal(await page.evaluate(() => 'scriptRan' in window), false);
        assert.equal(await page.getByLabel('Password', { exact: true }).getAttribute('value') ?? '', '');
        for (const name of ['paul.marsh', 'lena.ford']) {
            await logIn(page, name, seed.password);
            await shows(page, refused);
        }
        await page.goto(`${url}/account/register`);
        await fill(page, { Email: 'not-an-address', Password: 'password1', 'Confirm password': 'password2' });
        await shows(page, 'Email format is invalid.');
        await shows(page, 'The password and confirmation password must match.');

        // the message of the field that the person leaves must not move the button away from the click
        await page.goto(`${url}/account/register`);
        await page.getByLabel('Email', { exact: true }).fill('not-an-address');
        await press(page, 'Register');
        for (const message of ['Username is required', 'Email format is invalid.', 'Password is required.', 'Confirm password is required.']) await shows(page, message);
    },
    async 'registration needs the link in the email'() {
        const page = await open(browser, '/account/register');
        await fill(page, { Username: 'ivy.moss', Email: 'ivy.moss@example.com', 'First name': 'Ivy', 'Last name': 'Moss', 'Display name': 'Ivy Moss',
            Password: 'password1', 'Confirm password': 'password1' });
        await press(page, 'Register');
        await shows(page, 'Please check your email to confirm your account.');
        await logIn(page, 'ivy.moss', 'password1');
        await shows(page, refused);
        assert.equal((await mail.take('ivy.moss@example.com')).subject, 'New User Registration');
        const message = await mail.take('ivy.moss@example.com');
        assert.equal(message.subject, 'Steps to activate your new account...');
        await page.goto(linkIn(message.text));
        await isAt(page, '/');
        await logIn(page, 'ivy.moss', 'password1');
        await isAt(page, '/');
        await page.goto(linkIn(message.text));
        await page.getByText('This link was used before').waitFor();
    },
    async 'a reset link works once and ends an open session'() {
        const session = await open(browser, '/account/log-in');
        await logIn(session, 'eva.stone', seed.password);
        await isAt(session, '/');
        const page = await open(browser, '/account/forgot-password');
        await fill(page, { Username: 'eva.stone' });
        await press(page, 'Submit');
        await shows(page, 'An email with instructions on how to reset your password is on its way to you.');
        const link = linkIn((await mail.take('eva.stone@example.com')).text);
        for (const [password, expected] of [['abc', 'Password length minimum: 7. Non-alphanumeric characters required: 0.'],
            ['new-password-1', 'Your password was reset successfully.'], ['new-password-2', 'The password reset token is invalid.']] as const) {
            await page.goto(link);
            await fill(page, { Password: password, 'Confirm password': password });
            await press(page, 'Submit');
            await shows(page, expected);
        }
        await session.goto(`${url}/account/profile`);
        await isAt(session, '/account/log-in');
    },
    async 'a password change keeps this session and ends the other one'() {
        const [page, other] = [await open(browser, '/account/log-in'), await open(browser, '/account/log-in')];
        for (const one of [page, other]) { await logIn(one, 'quinn.fox', seed.password); await isAt(one, '/'); }
        await page.goto(`${url}/account/manage`);
        await fill(page, { 'Current password': 'wrong', 'New password': 'new-password-1', 'Confirm new password': 'new-password-1' });
        await press(page, 'Change password');
        await shows(page, 'The current password is not correct.');
        await fill(page, { 'Current password': seed.password, 'New password': 'new-password-1', 'Confirm new password': 'new-password-1' });
        await press(page, 'Change password');
        await shows(page, 'Your password has been changed.');
        await page.goto(`${url}/account/profile`);
        await isAt(page, '/account/profile');
        await other.goto(`${url}/account/profile`);
        await isAt(other, '/account/log-in');
    },
    async 'a profile saves details, page size, and projects'() {
        const page = await open(browser, '/account/log-in');
        await logIn(page, 'peter.lane', seed.password);
        await isAt(page, '/');
        await page.goto(`${url}/account/profile`);
        await fill(page, { Email: 'peter at example' });
        await shows(page, 'Invalid Email Format');
        await fill(page, { Email: 'peter@example.org', 'Display name': 'Pete Lane' });
        await press(page, 'Save details');
        await shows(page, 'Your profile was updated successfully');
        assert.equal((await mail.take('peter.lane@example.com')).subject, 'Your email address was changed');
        await page.getByLabel('Issue page size').selectOption('5');
        await press(page, 'Save preferences');
        await shows(page, 'Your custom settings have been updated successfully.');
        await page.getByLabel('Receive email notifications').uncheck();
        await press(page, 'Save notifications');
        await page.getByLabel('All projects').selectOption('Staff Handbook');
        await press(page, 'Add project');
        await page.getByLabel('Notified projects').selectOption('Online Store');
        await press(page, 'Remove project');
        await shows(page, 'Your project notifications were updated.');
        await page.goto(`${url}/account/profile`);
        assert.deepEqual(await page.getByLabel('Notified projects').locator('option').allTextContents(), ['Staff Handbook']);
        assert.equal(await page.getByLabel('Issue page size').inputValue(), '5');
        assert.equal(await page.getByLabel('Receive email notifications').isChecked(), false);
        assert.equal(await page.getByLabel('Display name').inputValue(), 'Pete Lane');
    },
    async 'the pages fit a phone'() {
        const page = await (await browser.newContext({ viewport: { width: 390, height: 844 } })).newPage();
        const fits = async (path: string): Promise<void> => {
            await page.goto(url + path);
            assert.deepEqual(await page.evaluate(() => [innerWidth, document.documentElement.scrollWidth]), [390, 390], path);
        };
        for (const path of ['/', '/account/log-in', '/account/register', '/account/forgot-password', '/account/reset-password', '/account/verify']) await fits(path);
        await logIn(page, 'wes.young', seed.password);
        await isAt(page, '/');
        for (const path of ['/', '/account/profile', '/account/manage']) await fits(path);
        const button = page.getByRole('button', { name: 'Change password' });
        const before = await button.boundingBox();
        await fill(page, { 'New password': 'new-password-1', 'Confirm new password': 'new-password-2' });
        await shows(page, 'The new password and confirmation password do not match.');
        assert.deepEqual(await button.boundingBox(), before);
    },
    async 'another site cannot send a form'() {
        for (const path of ['/account/log-in', '/account/log-out']) {
            const response = await fetch(url + path, { method: 'POST', body: new URLSearchParams({ _handler: 'log-in' }), headers: { 'Sec-Fetch-Site': 'cross-site', Origin: 'https://example.com' } });
            assert.equal(response.status, 400, path);
        }
    },
};

let failed = 0;
try {
    await Promise.all(Object.entries(checks).map(async ([name, check]) => {
        try {
            await check();
            console.log(`passed: ${name}`);
        } catch (error) {
            failed++;
            console.log(`FAILED: ${name}\n${String(error instanceof Error ? error.stack : error)}`);
        }
    }));
    if (errors.length > 0) { failed++; console.log(`FAILED: errors in the browser\n${errors.join('\n')}`); }
} finally {
    await browser.close();
    mail.server.close();
}
process.exit(failed === 0 ? 0 : 1);
