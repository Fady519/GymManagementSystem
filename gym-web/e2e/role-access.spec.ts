import { expect, test, type Browser, type BrowserContext, type Page } from "@playwright/test";
import { DEMO, logIn } from "./helpers";

/**
 * Role-access matrix: every kind of user only ever sees its own area.
 *
 * Being redirected in the end is not enough: a member who opens /dashboard/members/1 must never
 * see admin chrome or admin data, not even for one frame, and the browser must never even SEND a
 * request to an admin API. So each page gets a watcher (installed before any page script runs)
 * that checks every DOM change, including nodes that are added and removed again right away, and
 * every request the page sends is recorded.
 */

const SUPER_ADMIN = { email: "superadmin@qa.local", password: "QaSuper@2026" };

/** Things that only exist on admin pages. */
const ADMIN_SELECTORS = [
  '[data-area="admin"]', // the app shell, the sidebar (data-area is the area being rendered)
  'a[href*="/dashboard"]', // any link into the admin area (sidebar, quick actions, in-page links)
  '[data-testid="users-admin"]',
];
/** The staff header label ("Gym management") and admin sidebar items, in both languages. */
const ADMIN_TEXTS = ["Gym management", "إدارة النادي", "Payment requests", "طلبات الدفع"];

/** Only the Super admin's accounts page. */
const USERS_PAGE_SELECTORS = ['[data-testid="users-admin"]'];
const USERS_PAGE_TEXTS = ["Add admin", "إضافة مدير"];

/** Staff-only APIs: a member or trainer session must never call them. */
const STAFF_API =
  /\/api\/(members|settings|reports|analytics|users|payment-requests|check-ins|memberships|payments|trainers)(\/|\?|$)/;

type Watch = { seen: string[]; requests: string[] };

/**
 * Installs the DOM watcher on every document this page loads (also after full reloads and
 * redirects), and records every request. `seen` collects each forbidden marker that appeared.
 */
async function watch(page: Page, selectors: string[], texts: string[]): Promise<Watch> {
  const result: Watch = { seen: [], requests: [] };
  await page.exposeFunction("__reportForbidden", (what: string) => {
    if (!result.seen.includes(what)) result.seen.push(what);
  });
  page.on("request", (request) => result.requests.push(request.url()));
  await page.addInitScript(
    ({ selectors, texts }) => {
      const report = (what: string) =>
        (window as unknown as { __reportForbidden: (w: string) => void }).__reportForbidden(
          `${what} @ ${location.pathname}`,
        );
      const check = (root: Element) => {
        for (const selector of selectors) {
          if (root.matches(selector) || root.querySelector(selector)) report(selector);
        }
        // Visible text only in the chrome and headings (hidden <script> payloads also hold strings).
        const textNodes = [root, ...Array.from(root.querySelectorAll("header, nav, h1, h2, a, button"))];
        for (const el of textNodes) {
          if (!el.matches("header, nav, h1, h2, a, button, header *, nav *")) continue;
          const text = el.textContent ?? "";
          for (const t of texts) if (text.includes(t)) report(`text "${t}"`);
        }
      };
      new MutationObserver((records) => {
        for (const record of records) {
          // Added nodes are checked even if they were removed again in the same task.
          record.addedNodes.forEach((node) => {
            if (node instanceof Element) check(node);
          });
          if (record.type === "attributes" && record.target instanceof Element) check(record.target);
        }
      }).observe(document, {
        childList: true,
        subtree: true,
        attributes: true,
        attributeFilter: ["data-area", "href", "data-testid"],
      });
    },
    { selectors, texts },
  );
  return result;
}

function staffRequests(w: Watch) {
  return w.requests.filter((url) => STAFF_API.test(new URL(url).pathname + new URL(url).search));
}

async function loggedInPage(browser: Browser, email: string, password: string = DEMO.password) {
  const context = await browser.newContext({ viewport: { width: 1440, height: 900 } });
  const page = await context.newPage();
  await logIn(page, email, password);
  return { context, page };
}

/** Lets late renders and queries happen before we judge the page. */
async function settle(page: Page) {
  // Not "networkidle": logged-in pages keep a connection open, so it may never come.
  await page.waitForLoadState("load");
  await page.waitForTimeout(700);
}

/** Pretends the readable session hint says "admin", so proxy.ts lets the request through and only
 * the in-browser guard (AppShell) stands between a member/trainer and the admin page. */
async function forgeAdminHint(context: BrowserContext, baseURL: string) {
  await context.addCookies([{ name: "pf_session", value: "admin", url: baseURL }]);
}

// Many logins and page loads per test.
test.describe.configure({ timeout: 120_000 });

const ADMIN_DEEP_LINKS = [
  "/dashboard",
  "/dashboard/members",
  "/dashboard/members/1",
  "/dashboard/settings",
  "/dashboard/reports",
  "/dashboard/payment-requests",
  "/dashboard/users",
];

for (const role of ["member", "trainer"] as const) {
  const email = DEMO[role];
  const home = role === "member" ? "/me" : "/trainer";
  const otherArea = role === "member" ? ["/trainer", "/trainer/history", "/trainer/classes/1"] : ["/me", "/me/pay", "/me/profile"];

  test.describe(`${role} stays in ${home}`, () => {
    test(`opening admin pages goes to ${home} without any admin flash or admin API call`, async ({
      browser,
    }) => {
      const { context, page } = await loggedInPage(browser, email);
      const w = await watch(page, ADMIN_SELECTORS, ADMIN_TEXTS);
      for (const path of ADMIN_DEEP_LINKS) {
        await page.goto(path);
        await expect(page).toHaveURL(new RegExp(`${home}$`));
        await settle(page);
      }
      // Arabic too.
      for (const path of ["/ar/dashboard/members/1", "/ar/dashboard/settings"]) {
        await page.goto(path);
        await expect(page).toHaveURL(new RegExp(`/ar${home}$`));
        await settle(page);
      }
      expect(w.seen, "admin markers seen").toEqual([]);
      expect(staffRequests(w), "staff API requests sent").toEqual([]);
      await context.close();
    });

    test("even with a forged session hint, the in-browser guard shows no admin frame", async ({
      browser,
      baseURL,
    }) => {
      const { context, page } = await loggedInPage(browser, email);
      const w = await watch(page, ADMIN_SELECTORS, ADMIN_TEXTS);
      for (const path of ["/dashboard", "/dashboard/members/1", "/dashboard/reports", "/ar/dashboard/settings"]) {
        await forgeAdminHint(context, baseURL!);
        await page.goto(path);
        await expect(page).toHaveURL(new RegExp(`${home}$`));
        await settle(page);
      }
      expect(w.seen, "admin markers seen").toEqual([]);
      expect(staffRequests(w), "staff API requests sent").toEqual([]);
      await context.close();
    });

    test(`the other portal goes to ${home}`, async ({ browser }) => {
      const { context, page } = await loggedInPage(browser, email);
      const w = await watch(page, ADMIN_SELECTORS, ADMIN_TEXTS);
      for (const path of otherArea) {
        await page.goto(path);
        await expect(page).toHaveURL(new RegExp(`${home}$`));
      }
      await page.goto(`/ar${otherArea[1]}`);
      await expect(page).toHaveURL(new RegExp(`/ar${home}$`));
      await settle(page);
      expect(w.seen).toEqual([]);
      await context.close();
    });

    test("navigation and the avatar menu only offer this role's pages", async ({ browser }) => {
      const { context, page } = await loggedInPage(browser, email);
      for (const locale of ["", "/ar"]) {
        await page.goto(`${locale}${home}`);
        await settle(page);
        const sidebar = page.getByTestId("sidebar-nav").filter({ visible: true });
        await expect(sidebar).toHaveAttribute("data-area", role);
        const hrefs = await page.locator("a[href]").evaluateAll((links) =>
          links.map((a) => (a as HTMLAnchorElement).pathname),
        );
        const allowed = new RegExp(`^(/ar)?(${home}(/|$)|/account(/|$)|/$|/ar$)`);
        // Public pages (the logo goes to /) are fine; anything in another area is not.
        expect(hrefs.filter((h) => /^(\/ar)?\/(dashboard|me|trainer)(\/|$)/.test(h) && !allowed.test(h))).toEqual([]);

        await page.getByRole("button", { name: locale ? /قائمة الحساب/ : /account menu/i }).click();
        const menu = page.getByRole("menu");
        await expect(menu).toBeVisible();
        const menuHrefs = await menu.locator("a[href]").evaluateAll((links) =>
          links.map((a) => (a as HTMLAnchorElement).pathname),
        );
        expect(menuHrefs.every((h) => /^(\/ar)?(\/account|\/)$|^\/ar$/.test(h))).toBe(true);
        await page.keyboard.press("Escape");
        // Only staff get the notifications bell (data-testid="notifications-bell" when it lands).
        await expect(page.getByTestId("notifications-bell")).toHaveCount(0);
        await expect(
          page.getByRole("button", { name: /notification|الإشعارات|التنبيهات/i }),
        ).toHaveCount(0);
      }
      await context.close();
    });
  });
}

test.describe("admins", () => {
  test("an Admin opening /dashboard/users goes to /dashboard without a flash of the users page", async ({
    browser,
  }) => {
    const { context, page } = await loggedInPage(browser, DEMO.admin);
    const w = await watch(page, USERS_PAGE_SELECTORS, USERS_PAGE_TEXTS);
    await page.goto("/dashboard/users");
    await expect(page).toHaveURL(/\/dashboard$/);
    await settle(page);
    await page.goto("/ar/dashboard/users?role=Admin");
    await expect(page).toHaveURL(/\/ar\/dashboard$/);
    await settle(page);
    expect(w.seen).toEqual([]);
    expect(w.requests.filter((u) => /\/api\/users(\/|\?|$)/.test(new URL(u).pathname))).toEqual([]);
    // The sidebar doesn't offer the page either.
    await expect(page.locator('a[href$="/dashboard/users"]')).toHaveCount(0);
    await context.close();
  });

  test("an Admin opening member or trainer pages goes to /dashboard", async ({ browser }) => {
    const { context, page } = await loggedInPage(browser, DEMO.admin);
    for (const path of ["/me", "/me/pay", "/trainer", "/trainer/history"]) {
      await page.goto(path);
      await expect(page).toHaveURL(/\/dashboard$/);
    }
    await context.close();
  });

  test("the Super admin can open /dashboard/users", async ({ browser }) => {
    const { context, page } = await loggedInPage(browser, SUPER_ADMIN.email, SUPER_ADMIN.password);
    await page.goto("/dashboard/users");
    await expect(page).toHaveURL(/\/dashboard\/users$/);
    await expect(page.getByRole("heading", { name: "Accounts", level: 1 })).toBeVisible();
    await expect(page.locator('a[href$="/dashboard/users"]').filter({ visible: true })).toHaveCount(1);
    await page.goto("/ar/dashboard/users");
    await expect(page.getByRole("heading", { name: "الحسابات", level: 1 })).toBeVisible();
    await context.close();
  });
});

test.describe("visitors who are not logged in", () => {
  const cases: Array<[string, string]> = [
    ["/dashboard", "/login?next=%2Fdashboard"],
    ["/dashboard/members/1", "/login?next=%2Fdashboard%2Fmembers%2F1"],
    ["/dashboard/users", "/login?next=%2Fdashboard%2Fusers"],
    ["/me", "/login?next=%2Fme"],
    ["/me/pay?plan=3", "/login?next=%2Fme%2Fpay%3Fplan%3D3"],
    ["/trainer", "/login?next=%2Ftrainer"],
    ["/trainer/classes/1", "/login?next=%2Ftrainer%2Fclasses%2F1"],
    ["/account", "/login?next=%2Faccount"],
    ["/ar/dashboard/settings", "/ar/login?next=%2Fdashboard%2Fsettings"],
    ["/ar/me", "/ar/login?next=%2Fme"],
  ];

  test("every app page goes to the login page and keeps where they wanted to go", async ({ page }) => {
    const w = await watch(page, [...ADMIN_SELECTORS, '[data-testid="app-shell"]'], ADMIN_TEXTS);
    for (const [from, to] of cases) {
      await page.goto(from);
      await expect(page).toHaveURL((url) => url.pathname + url.search === to);
    }
    expect(w.seen).toEqual([]);
    expect(staffRequests(w)).toEqual([]);
  });
});
