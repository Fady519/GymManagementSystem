import { expect, test, type BrowserContext, type Page } from "@playwright/test";
import { DEMO } from "./helpers";

/**
 * Two TABS of one browser (one context = one cookie jar, so one refresh cookie for both).
 *
 * The gym owner's report: "the admin sent me an invite; I opened it while the admin page was open in
 * ANOTHER tab, and it took me straight to the admin page." Each tab keeps its own access token and user
 * in memory, while the refresh cookie is shared. Rules checked here:
 *   - when tab 2 signs in as someone else (invite, register, login), tab 1 stops being the admin
 *     (it follows the new user or goes to /login with a notice);
 *   - nothing tab 1 does afterwards (focus, navigation, refetch, a refresh) can turn the browser's
 *     session back into the admin's, or turn tab 1 into the admin again;
 *   - a tab that missed the announcement and refreshes with its old identity gets 409
 *     Auth.SessionChanged (X-Session-User) and reloads into the current session.
 *
 * Like session.spec.ts, these tests CREATE members and log in several times: run them against a demo
 * database, with RateLimiting__AuthPermitLimit raised and Smtp__Enabled=false (invite link in a dialog).
 */

function unique() {
  const n = Date.now() % 100_000_000;
  const letters = [...n.toString()].map((d) => String.fromCharCode(97 + Number(d))).join("");
  return { id: letters, phone: `010${n.toString().padStart(8, "0")}` };
}

async function logIn(page: Page, email: string, password: string = DEMO.password) {
  await page.goto("/en/login");
  await page.locator("#email").fill(email);
  await page.locator("#password").fill(password);
  const response = page.waitForResponse((r) => r.url().endsWith("/api/auth/login"));
  await page.getByRole("button", { name: "Log in", exact: true }).click();
  const body = (await (await response).json()) as { user: { fullName: string } };
  await expect(page).not.toHaveURL(/\/login/);
  return body.user.fullName;
}

function accountButton(page: Page) {
  return page
    .locator("header")
    .filter({ visible: true })
    .getByRole("button", { name: "Open account menu" });
}

/** Tab 1: the admin on the dashboard. Returns the admin's name. */
async function adminTab(context: BrowserContext) {
  const page = await context.newPage();
  const adminName = await logIn(page, DEMO.admin);
  await expect(page).toHaveURL(/\/dashboard$/);
  await expect(accountButton(page)).toContainText(adminName);
  return { page, adminName };
}

/** Brings a tab back to the front as a user would (visible + focused), then lets it react. */
async function wakeUp(page: Page) {
  await page.bringToFront();
  await page.evaluate(() => {
    document.dispatchEvent(new Event("visibilitychange"));
    window.dispatchEvent(new Event("focus"));
  });
}

/**
 * Tab 1 after the switch: whatever it shows, it is no longer the admin. It is either on /login (with
 * the "signed out in another tab" notice) or in the new user's area.
 */
async function expectNotAdmin(page: Page, adminName: string) {
  await expect(page).not.toHaveURL(/\/dashboard/);
  await expect(page).toHaveURL(/\/(login|me|trainer)(\?|$)/);
  await expect(page.locator("body")).not.toContainText(adminName);
}

/**
 * After the switch: wake tab 1 up, wait for background activity (focus handlers, refetch intervals),
 * make it navigate inside the admin area (an authenticated call), and check it never becomes the admin
 * again. Then reload tab 2: the browser's session must still be the newer user.
 */
async function settleAndCheck(
  tab1: Page,
  tab2: Page,
  adminName: string,
  newName: string,
  newHome: RegExp,
) {
  await wakeUp(tab1);
  await expectNotAdmin(tab1, adminName);
  await tab1.waitForTimeout(5_000);
  await expectNotAdmin(tab1, adminName);

  // An authenticated page of the admin area: proxy.ts / the app shell send it to the new user's home.
  await tab1.goto("/en/dashboard/members");
  await expect(tab1).toHaveURL(newHome);
  await expect(accountButton(tab1)).toContainText(newName);
  await expect(accountButton(tab1)).not.toContainText(adminName);

  await tab2.bringToFront();
  await tab2.reload();
  await expect(tab2).toHaveURL(newHome);
  await expect(accountButton(tab2)).toContainText(newName);
  await expect(accountButton(tab2)).not.toContainText(adminName);
}

test.describe("switching users across two tabs of one browser", () => {
  test("invite link opened in tab 2 while the admin dashboard is open in tab 1", async ({
    context,
  }) => {
    const { page: tab1, adminName } = await adminTab(context);
    const { id, phone } = unique();
    const name = `Tab Invite ${id}`;
    const email = `tabinvite.${id}@e2e.gym`;

    // Tab 1: the admin adds a member with an online account (SMTP off: the link is in a dialog).
    await tab1.goto("/en/dashboard/members/new");
    await tab1.locator("#member-name").fill(name);
    await tab1.locator("#member-email").fill(email);
    await tab1.locator("#member-phone").fill(phone);
    await tab1.locator("#member-dob").fill("1995-05-20");
    await tab1.getByText("Male", { exact: true }).click();
    const next = tab1.locator("form button[type=submit]");
    for (let step = 0; step < 4; step++) await next.click();
    await tab1.getByText("Email an invite link").click();
    await tab1.getByRole("button", { name: "Add member" }).click();
    const linkInput = tab1.locator("#invite-link");
    await expect(linkInput).toBeVisible();
    const link = new URL(await linkInput.inputValue());
    // The admin works in English (X-UI-Language: en): an explicit English link, so the browser's language can't switch it.
    expect(link.pathname).toBe("/en/set-password");
    expect(link.searchParams.get("email")).toBe(email);

    // Tab 2: the link exactly as received.
    const tab2 = await context.newPage();
    await tab2.goto(`${link.pathname}${link.search}`);
    await expect(
      tab2.getByRole("status").filter({ hasText: "You were signed out of" }),
    ).toContainText(adminName);
    await tab2.locator("#password").fill("Member@Pass2026");
    await tab2.locator("#confirmPassword").fill("Member@Pass2026");
    await tab2.getByRole("button", { name: "Activate account" }).click();
    await expect(tab2).toHaveURL(/\/me$/);
    await expect(accountButton(tab2)).toContainText(name);

    await settleAndCheck(tab1, tab2, adminName, name, /\/me$/);
  });

  test("register in tab 2 while the admin dashboard is open in tab 1", async ({ context }) => {
    const { page: tab1, adminName } = await adminTab(context);
    const { id, phone } = unique();
    const name = `Tab Register ${id}`;

    const tab2 = await context.newPage();
    await tab2.goto("/en/register");
    const step = tab2.getByTestId("signed-in-step");
    await expect(step).toContainText(adminName);
    await step.getByRole("button", { name: "Sign out and continue" }).click();

    // Tab 1 hears the sign-out right away: /login with a notice.
    await expect(tab1).toHaveURL(/\/login\?elsewhere=1$/);
    await expect(tab1.getByText("You were signed out in another tab.")).toBeVisible();

    await tab2.locator("#name").fill(name);
    await tab2.locator("#email").fill(`tabregister.${id}@e2e.gym`);
    await tab2.locator("#phone").fill(phone);
    await tab2.locator("#dateOfBirth").fill("1998-03-14");
    await tab2.getByText("Female", { exact: true }).click();
    await tab2.locator("#password").fill("Register@Pass2026");
    await tab2.locator("#confirmPassword").fill("Register@Pass2026");
    await tab2.getByRole("button", { name: "Create account" }).click();
    await expect(tab2).toHaveURL(/\/me$/);
    await expect(accountButton(tab2)).toContainText(name);

    await settleAndCheck(tab1, tab2, adminName, name, /\/me$/);
  });

  test("trainer logs in in tab 2 while the admin dashboard is open in tab 1", async ({
    context,
  }) => {
    const { page: tab1, adminName } = await adminTab(context);

    const tab2 = await context.newPage();
    await tab2.goto("/en/login");
    await tab2
      .getByTestId("signed-in-step")
      .getByRole("button", { name: "Sign out and continue" })
      .click();
    await tab2.locator("#email").fill(DEMO.trainer);
    await tab2.locator("#password").fill(DEMO.password);
    const response = tab2.waitForResponse((r) => r.url().endsWith("/api/auth/login"));
    await tab2.getByRole("button", { name: "Log in", exact: true }).click();
    const trainerName = ((await (await response).json()) as { user: { fullName: string } }).user
      .fullName;
    await expect(tab2).toHaveURL(/\/trainer$/);
    await expect(accountButton(tab2)).toContainText(trainerName);

    await settleAndCheck(tab1, tab2, adminName, trainerName, /\/trainer$/);
  });

  test("a tab that missed the switch and refreshes as the admin gets 409 and reloads as the new user", async ({
    context,
  }) => {
    const { page: tab1, adminName } = await adminTab(context);

    // Tab 2 signs in as the member WITHOUT the app (a raw API call): no broadcast, no stored record,
    // no hint cookie update. Only the refresh cookie changes, exactly what a missed message looks like.
    const tab2 = await context.newPage();
    // A same-origin file without the app (the app would restore the admin session on load, and that
    // refresh could land after the login below).
    await tab2.goto("/robots.txt");
    const member = await tab2.evaluate(async (credentials) => {
      const response = await fetch("/api/auth/login", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify(credentials),
      });
      return { status: response.status, body: await response.json() };
    }, { email: DEMO.member, password: DEMO.password });
    expect(member.status).toBe(200);
    const memberName = (member.body as { user: { fullName: string } }).user.fullName;

    // Tab 1 still holds the admin's access token. Make its next API call look expired (401), as it
    // would after 15 minutes: the client refreshes with X-Session-User = the admin's id.
    await tab1.bringToFront();
    await tab1.route(
      (url) => url.pathname.startsWith("/api/") && !url.pathname.startsWith("/api/auth/"),
      (route) => route.fulfill({ status: 401, body: "" }),
      { times: 1 },
    );
    const refresh = tab1.waitForResponse((r) => r.url().endsWith("/api/auth/refresh"));
    await tab1.getByRole("link", { name: "Members" }).first().click();
    const refreshed = await refresh;
    expect(refreshed.status()).toBe(409);
    // Sent with the admin's id (the body can't be read: the tab reloads right away).
    expect(await refreshed.request().headerValue("x-session-user")).toMatch(/^\d+$/);

    // Tab 1 reloads into the browser's current session (the member) and says why.
    await expect(tab1).toHaveURL(/\/me$/);
    await expect(accountButton(tab1)).toContainText(memberName);
    await expect(accountButton(tab1)).not.toContainText(adminName);
    await expect(
      tab1.getByText("You were signed out because another account signed in in this browser."),
    ).toBeVisible();

    // The 409 left the cookie alone: it is still the member's.
    await tab2.goto("/en/me");
    await expect(tab2).toHaveURL(/\/me$/);
    await expect(accountButton(tab2)).toContainText(memberName);

    // And waking tab 1 up again changes nothing.
    await wakeUp(tab1);
    await tab1.waitForTimeout(2_000);
    await expect(tab1).toHaveURL(/\/me$/);
    await expect(accountButton(tab1)).toContainText(memberName);
  });
});
