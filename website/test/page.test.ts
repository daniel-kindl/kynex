import assert from 'node:assert/strict';
import type { Server } from 'node:http';
import { after, before, test } from 'node:test';
import { chromium, type Browser, type Page } from 'playwright';
import { serve } from './site.ts';

// Each side of the breakpoints, the narrowest phone and a wide screen.
const WIDTHS = [320, 390, 640, 800, 801, 1000, 1001, 1280, 1440, 1920, 2560];

let browser: Browser;
let server: Server;
let url: string;

before(async () => {
  ({ server, url } = await serve());
  // CI uses the Chrome of the runner image. Without CHROME, Playwright uses its own Chromium.
  const chrome = process.env['CHROME'];
  browser = await chromium.launch(chrome === undefined ? {} : { executablePath: chrome });
});

after(async () => {
  await browser.close();
  server.close();
});

async function open(width: number, reducedMotion: 'reduce' | 'no-preference'): Promise<Page> {
  const page = await browser.newPage({ viewport: { width, height: 900 }, reducedMotion });
  await page.goto(url, { waitUntil: 'load' });
  await page.evaluate(() => document.fonts.ready);
  return page;
}

void test('the page loads each file, and only from its own host', async () => {
  const page = await browser.newPage();
  const problems: string[] = [];
  page.on('request', (request) => {
    if (!request.url().startsWith(url)) problems.push(`other host: ${request.url()}`);
  });
  page.on('response', (response) => {
    if (!response.ok()) problems.push(`${String(response.status())}: ${response.url()}`);
  });
  page.on('pageerror', (error) => problems.push(error.message));
  await page.goto(url);
  for (const image of await page.locator('img').all()) {
    await image.scrollIntoViewIfNeeded();
    await image.evaluate((element: HTMLImageElement) => element.decode());
  }
  assert.deepEqual(problems, []);
  await page.close();
});

void test('no text is cut off or under the first phone at any width', async () => {
  for (const width of WIDTHS) {
    const page = await open(width, 'reduce');
    const problems = await page.evaluate(() => {
      const found: string[] = [];
      const limit = document.documentElement.clientWidth;
      if (document.documentElement.scrollWidth > limit) found.push('the page scrolls sideways');
      const texts = document.querySelectorAll('h1, h2, h3, p, li, a, [data-text]');
      const phone = document.querySelector('header [data-phone]')?.getBoundingClientRect();
      if (phone === undefined) return ['no phone'];
      for (const element of texts) {
        const range = document.createRange();
        range.selectNodeContents(element);
        for (const box of range.getClientRects()) {
          const name = element.textContent.trim().slice(0, 30);
          if (box.left < 0 || box.right > limit) found.push(`cut off: ${name}`);
          const apart =
            box.right <= phone.left ||
            box.left >= phone.right ||
            box.bottom <= phone.top ||
            box.top >= phone.bottom;
          if (!apart && element.closest('header') !== null && element.closest('nav') === null) {
            found.push(`under the phone: ${name}`);
          }
        }
      }
      return [...new Set(found)];
    });
    assert.deepEqual(problems, [], `at ${String(width)} px`);
    await page.close();
  }
});

void test('nothing moves when the visitor asks for reduced motion', async () => {
  const moving = await open(1440, 'no-preference');
  assert.ok((await moving.evaluate(() => document.getAnimations().length)) > 0);
  await moving.close();

  const still = await open(1440, 'reduce');
  assert.equal(await still.evaluate(() => document.getAnimations().length), 0);
  await still.close();
});

void test('a jump to a link or a screen does not move the content of a panel', async () => {
  const page = await open(390, 'reduce');
  for (const target of await page.locator('a:visible, img').all()) {
    await target.evaluate((element) => {
      element.scrollIntoView({ block: 'center' });
    });
  }
  const moved = await page.evaluate(() =>
    [...document.body.querySelectorAll('*')]
      .filter((element) => element.scrollTop !== 0 || element.scrollLeft !== 0)
      .map((element) => element.className),
  );
  assert.deepEqual(moved, []);
  await page.close();
});

void test('the focus ring of each link is visible on its panel', async () => {
  const page = await open(1440, 'reduce');
  const links = await page.locator('a:visible').all();
  assert.ok(links.length > 5);
  for (const link of links) {
    await page.keyboard.press('Tab');
    const ratio = await link.evaluate((element) => {
      const luminance = (color: string): number => {
        const [red = 0, green = 0, blue = 0] = (color.match(/[\d.]+/g) ?? []).map((part) => {
          const value = Number(part) / 255;
          return value <= 0.04045 ? value / 12.92 : ((value + 0.055) / 1.055) ** 2.4;
        });
        return 0.2126 * red + 0.7152 * green + 0.0722 * blue;
      };
      if (element !== document.activeElement) return 0;
      const style = getComputedStyle(element);
      if (style.outlineStyle === 'none') return 0;
      // A ring with a negative offset is inside the element, any other ring is around it.
      const behind =
        parseFloat(style.outlineOffset) < 0 ? element : element.closest('.panel, footer');
      if (behind === null) return 0;
      const ring = luminance(style.outlineColor);
      const panel = luminance(getComputedStyle(behind).backgroundColor);
      return (Math.max(ring, panel) + 0.05) / (Math.min(ring, panel) + 0.05);
    });
    assert.ok(ratio >= 3, `${String(await link.textContent())}: ${ratio.toFixed(2)}`);
  }
  await page.close();
});
