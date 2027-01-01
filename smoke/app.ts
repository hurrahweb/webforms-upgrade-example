// opens the running app in Chrome on the migrated test data, and checks that the page shows it and becomes interactive
import assert from 'node:assert/strict';
import { chromium } from 'playwright-core';
import { loadSeed } from '../seed/seed.ts';

const url = process.env.APP_URL ?? 'http://127.0.0.1:5000';
const browser = await chromium.launch({ channel: 'chrome' });
try {
    const page = await browser.newPage();
    const errors: string[] = [];
    page.on('console', message => { if (message.type() === 'error') errors.push(message.text()); });
    page.on('pageerror', error => errors.push(String(error)));

    const response = await page.goto(url);
    assert.equal(response?.status(), 200);
    await page.waitForSelector('#projects[data-interactive="True"], #projects[data-interactive=""]', { timeout: 15_000 });
    const expected = loadSeed().projects.filter(project => project['access type'] === 'Public').map(project => project.name).sort();
    assert.deepEqual(await page.locator('#projects li').allTextContents(), expected);
    assert.equal(await page.textContent('h1'), 'BugNET Issue Tracker');
    assert.deepEqual(errors, []);
    console.log(`passed: ${expected.join(', ')}`);
} finally {
    await browser.close();
}
