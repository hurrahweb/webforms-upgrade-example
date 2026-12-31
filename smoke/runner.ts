// opens the running app in Chrome, saves one row, and checks what came back
import assert from "node:assert/strict";
import { chromium } from "playwright-core";

const url = process.env.APP_URL ?? "http://127.0.0.1:5000";
const browser = await chromium.launch({ channel: "chrome" });
try {
  const page = await browser.newPage();
  const errors: string[] = [];
  page.on("console", (m) => { if (m.type() === "error") errors.push(m.text()); });
  page.on("pageerror", (e) => errors.push(String(e)));

  await page.goto(url);
  const runtime = (await page.textContent("#runtime")) ?? "";
  const patch = /^\.NET 11\.0\.(\d+)$/.exec(runtime);
  assert.ok(patch && Number(patch[1]) >= 1, `runtime is "${runtime}", expected .NET 11.0.1 or later`);

  // the button is enabled when the page is interactive and its count is loaded
  await page.waitForSelector("#add:enabled");
  const before = Number(await page.textContent("#count"));
  await page.click("#add");
  await page.waitForSelector("#last:not(:empty)", { timeout: 15_000 });
  assert.equal(await page.textContent("#last"), "café 2027-01-04");
  const after = Number(await page.textContent("#count"));
  assert.equal(after, before + 1);

  await page.reload();
  await page.waitForSelector("#add:enabled");
  assert.equal(Number(await page.textContent("#count")), after, "the row is not there after a reload");
  assert.deepEqual(errors, []);
  console.log(`passed: ${runtime}, rows ${before} -> ${after}`);
} finally {
  await browser.close();
}
