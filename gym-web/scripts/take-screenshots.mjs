// Takes the README screenshots with Playwright (Edge), in English and Arabic.
//
// Before running: start the API (with the demo data: dotnet run --project GymManagementAPI -- --seed-demo,
// then dotnet run --project GymManagementAPI --launch-profile https) and the web app (npm run dev or
// npm run build && npm start). Then, from gym-web:
//   node scripts/take-screenshots.mjs                      (uses http://localhost:3000)
//   BASE_URL=http://localhost:3005 node scripts/take-screenshots.mjs
//   BASE_URL=https://power-fitness-gym.vercel.app node scripts/take-screenshots.mjs   (the live read-only demo)
// The images are written to ../.github/screenshots (the README uses them).
import { chromium } from "@playwright/test";
import { mkdirSync } from "node:fs";
import { fileURLToPath } from "node:url";

const BASE_URL = process.env.BASE_URL ?? "http://localhost:3000";
const PASSWORD = process.env.DEMO_PASSWORD ?? "Demo@Gym2026";
const OUT = new URL("../../.github/screenshots/", import.meta.url);
mkdirSync(OUT, { recursive: true });

const DESKTOP = { width: 1440, height: 900 };
const MOBILE = { width: 390, height: 844 };

const browser = await chromium.launch({ channel: "msedge" });

async function newPage({ viewport = DESKTOP, colorScheme = "light", mobile = false } = {}) {
  const context = await browser.newContext({
    viewport,
    colorScheme,
    deviceScaleFactor: mobile ? 2 : 1,
    isMobile: mobile,
    hasTouch: mobile,
    ignoreHTTPSErrors: true,
    locale: "en-US",
    timezoneId: "Africa/Cairo",
  });
  // The theme follows the system setting (next-themes "system"), which colorScheme emulates.
  return context.newPage();
}

async function settle(page) {
  await page.waitForLoadState("networkidle").catch(() => {});
  // Let charts, count-up numbers and fade-ins finish.
  await page.waitForTimeout(1500);
}

async function shot(page, name, { fullPage = false } = {}) {
  await settle(page);
  await page.screenshot({ path: fileURLToPath(new URL(`${name}.png`, OUT)), fullPage });
  console.log("saved", name);
}

async function logIn(page, email) {
  await page.goto(`${BASE_URL}/en/login`);
  await page.locator("#email").fill(email);
  await page.locator("#password").fill(PASSWORD);
  await page.locator("form button[type=submit]").click();
  await page.waitForURL((url) => !url.pathname.includes("/login"), { timeout: 30_000 });
}

// ---- Public website ----
{
  const page = await newPage();
  await page.goto(`${BASE_URL}/en`);
  await shot(page, "home-light");
  await page.goto(`${BASE_URL}/ar`);
  await shot(page, "home-arabic");
  await page.context().close();

  const dark = await newPage({ colorScheme: "dark" });
  await dark.goto(`${BASE_URL}/en`);
  await shot(dark, "home-dark");
  await dark.context().close();

  const mobile = await newPage({ viewport: MOBILE, mobile: true });
  await mobile.goto(`${BASE_URL}/en`);
  await shot(mobile, "mobile-home");
  await mobile.context().close();
}

// ---- Gym owner: money, expenses and who still owes ----
{
  const page = await newPage();
  await logIn(page, "owner@demo.gym");
  await page.goto(`${BASE_URL}/en/dashboard`);
  await shot(page, "owner-dashboard");
  await page.goto(`${BASE_URL}/ar/dashboard`);
  await shot(page, "owner-dashboard-arabic");
  await page.goto(`${BASE_URL}/en/dashboard/expenses`);
  await shot(page, "owner-expenses");
  await page.goto(`${BASE_URL}/en/dashboard/reports`);
  await shot(page, "owner-reports");
  await page.goto(`${BASE_URL}/en/dashboard/memberships?due=1`);
  await shot(page, "memberships-amount-due");
  // Printable payment receipt (payments are owner-only).
  await page.goto(`${BASE_URL}/en/dashboard/payments`);
  await settle(page);
  const receipt = await page.locator('a[href*="/receipt"]').first().getAttribute("href");
  if (receipt) {
    const path = receipt.replace(/^\/(en|ar)(?=\/)/, "");
    await page.goto(`${BASE_URL}/en${path}`);
    await shot(page, "payment-receipt");
    await page.goto(`${BASE_URL}/ar${path}`);
    await shot(page, "payment-receipt-arabic");
  }

  await page.context().close();
}

// ---- Admin ----
{
  const page = await newPage();
  await logIn(page, "admin@demo.gym");
  let demoMemberPath = "/en/dashboard/members/1";

  for (const [locale, suffix] of [
    ["en", ""],
    ["ar", "-arabic"],
  ]) {
    await page.goto(`${BASE_URL}/${locale}/dashboard`);
    await shot(page, `admin-dashboard${suffix}`);

    await page.goto(`${BASE_URL}/${locale}/dashboard/members`);
    await shot(page, `admin-members${suffix}`);

    // The demo member (Omar Hassan) has a membership, bookings and payments: open the first
    // member row whose link is a real id (not /members/new).
    await page.goto(`${BASE_URL}/${locale}/dashboard/members?search=Omar%20Hassan`);
    await settle(page);
    const hrefs = await page
      .locator('a[href*="/dashboard/members/"]')
      .evaluateAll((links) =>
        links.map((a) => a.getAttribute("href")).filter((h) => /\/members\/\d+$/.test(h ?? "")),
      );
    demoMemberPath = hrefs[0] ?? `/${locale}/dashboard/members/1`;
    await page.goto(`${BASE_URL}${demoMemberPath}`);
    await page.waitForURL(/\/dashboard\/members\/\d+/);
    await shot(page, `admin-member-detail${suffix}`);

    await page.goto(`${BASE_URL}/${locale}/dashboard/settings`);
    await shot(page, `admin-settings${suffix}`);

    await page.goto(`${BASE_URL}/${locale}/dashboard/reports`);
    await shot(page, `admin-reports${suffix}`);
  }

  // Settings: branding (logo, hero image, colour; in the identity section) and the opening hours editor.
  // A taller window instead of fullPage: the sidebar and the sticky save bar stay in place.
  await page.setViewportSize({ width: 1440, height: 1320 });
  await page.goto(`${BASE_URL}/en/dashboard/settings`);
  await shot(page, "admin-settings-branding");
  await page.goto(`${BASE_URL}/en/dashboard/settings?section=hours`);
  await shot(page, "admin-settings-hours");
  await page.goto(`${BASE_URL}/en/dashboard/settings?section=payments`);
  await shot(page, "admin-settings-payments");
  await page.setViewportSize(DESKTOP);

  // Self-service payment requests waiting for review.
  await page.goto(`${BASE_URL}/en/dashboard/payment-requests`);
  await shot(page, "admin-payment-requests");
  await page.goto(`${BASE_URL}/ar/dashboard/payment-requests`);
  await shot(page, "admin-payment-requests-arabic");

  // Printable membership card of the demo member (the payment receipt is in the owner part: payments are owner-only).
  await page.goto(`${BASE_URL}${demoMemberPath.replace(/^\/(en|ar)(?=\/)/, "/en")}/card`);
  await shot(page, "membership-card");
  await page.goto(`${BASE_URL}/en/dashboard/sessions`);
  await shot(page, "admin-sessions");
  await page.goto(`${BASE_URL}/en/dashboard/check-in`);
  await shot(page, "admin-check-in");
  await page.context().close();
}

// ---- Member ----
{
  const page = await newPage();
  await logIn(page, "member@demo.gym");
  await page.goto(`${BASE_URL}/en/me`);
  await shot(page, "member-portal");
  await page.goto(`${BASE_URL}/ar/me`);
  await shot(page, "member-portal-arabic");
  await page.goto(`${BASE_URL}/en/me/classes`);
  await shot(page, "member-classes");
  // Pick the first plan so the payment methods and the gym's transfer details show.
  for (const [locale, suffix] of [["en", ""], ["ar", "-arabic"]]) {
    await page.goto(`${BASE_URL}/${locale}/me/pay`);
    await settle(page);
    await page.locator('[role="radio"]').first().click().catch(() => {});
    await shot(page, `member-pay${suffix}`, { fullPage: true });
  }
  await page.context().close();

  const mobile = await newPage({ viewport: MOBILE, mobile: true });
  await logIn(mobile, "member@demo.gym");
  await mobile.goto(`${BASE_URL}/en/me/qr`);
  await shot(mobile, "mobile-member-qr");
  await mobile.goto(`${BASE_URL}/ar/me/qr`);
  await shot(mobile, "mobile-member-qr-arabic");
  await mobile.context().close();
}

// ---- Trainer ----
{
  const page = await newPage();
  await logIn(page, "trainer@demo.gym");
  await page.goto(`${BASE_URL}/en/trainer`);
  await shot(page, "trainer-portal");
  await page.goto(`${BASE_URL}/ar/trainer`);
  await shot(page, "trainer-portal-arabic");
  await page.context().close();
}

await browser.close();
