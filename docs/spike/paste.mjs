import { chromium } from 'playwright-core';
import { execFileSync } from 'node:child_process';

const scenarios = ['text', 'image', 'images', 'files', 'text+image', 'text+files', 'text+image+files', 'text+files+privacy'];
const browser = await chromium.launch({ channel: 'msedge', headless: false });
const page = await browser.newPage();
await page.setContent(`<textarea id=t autofocus style="width:400px;height:200px"></textarea>
<script>
window.results = [];
document.addEventListener('paste', async e => {
  const d = e.clipboardData;
  const files = [...d.files].map(f => ({ name: f.name, type: f.type, size: f.size }));
  window.results.push({ types: [...d.types], text: d.getData('text/plain'), files });
  e.preventDefault();
});
</script>`);
const out = {};
for (const s of scenarios) {
  execFileSync('powershell', ['-NoProfile', '-STA', '-File', new URL('./set-clip.ps1', import.meta.url).pathname.slice(1), s]);
  await page.bringToFront();
  await page.focus('#t');
  await page.keyboard.press('Control+V');
  await page.waitForTimeout(400);
  out[s] = await page.evaluate(() => window.results.pop() ?? null);
}
console.log(JSON.stringify(out, null, 1));
await browser.close();
