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

  const before = Number(await page.textContent("#count"));
  // the first clicks can land before the page is interactive
  for (let i = 0; i < 20 && (await page.textContent("#last")) === ""; i++) {
    await page.click("#add");
    await page.waitForTimeout(500);
  }
  assert.equal(await page.textContent("#last"), "café 2027-01-04");
  const after = Number(await page.textContent("#count"));
  assert.ok(after > before, `count went from ${before} to ${after}`);

  await page.reload();
  assert.equal(Number(await page.textContent("#count")), after, "the row is not there after a reload");
  assert.deepEqual(errors, []);
  console.log(`passed: ${runtime}, rows ${before} -> ${after}`);
} finally {
  await browser.close();
}
