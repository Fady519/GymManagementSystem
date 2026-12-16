import { expect, test, type Browser, type Page, type TestInfo } from "@playwright/test";
import { DEMO, logIn } from "./helpers";

/**
 * Live staff notifications (SignalR hub /hubs/notifications on the API host):
 *   an admin has /dashboard open in one browser context; a new member (another context, like a phone)
 *   registers and then sends an InstaPay payment request. Without any reload, the admin page
 *   shows a toast for each, the bell badge goes up, the sidebar "Payment requests" badge follows,
 *   clicking the notification opens the payment requests inbox, and "Mark all as read" clears the badge.
 *
 * Needs the API with the notifications hub (CORS allowing this site's origin), SMTP off, a raised
 * auth rate limit and InstaPay switched on in the payment settings (the demo data does that), e.g.
 *   $env:RateLimiting__AuthPermitLimit="1000"; $env:Smtp__Enabled="false"; dotnet run --project GymManagementAPI
 * The test CREATES a member and a payment request (unique per run).
 */

function unique() {
  const n = Date.now() % 100_000_000;
  const letters = [...n.toString()].map((d) => String.fromCharCode(97 + Number(d))).join("");
  return { id: letters, phone: `010${n.toString().padStart(8, "0")}` };
}

async function otherSession(browser: Browser, testInfo: TestInfo) {
  const { baseURL, ignoreHTTPSErrors } = testInfo.project.use;
  const context = await browser.newContext({ baseURL, ignoreHTTPSErrors });
  return { context, page: await context.newPage() };
}

async function registerMember(page: Page, name: string, email: string, phone: string) {
  await page.goto("/en/register");
  await page.locator("#name").fill(name);
  await page.locator("#email").fill(email);
  await page.locator("#phone").fill(phone);
  await page.locator("#dateOfBirth").fill("1997-07-21");
  await page.getByText("Male", { exact: true }).click();
  await page.locator("#password").fill("Notify@Pass2026");
  await page.locator("#confirmPassword").fill("Notify@Pass2026");
  await page.getByRole("button", { name: "Create account" }).click();
  await expect(page).toHaveURL(/\/me$/);
}

/** The number on the bell (0 when there is no badge). */
async function badgeCount(page: Page): Promise<number> {
  const badge = page.getByTestId("notifications-badge");
  if ((await badge.count()) === 0) return 0;
  return Number((await badge.innerText()).replace(/\D/g, "")) || 0;
}

test("staff get live notifications: toast, bell badge, open, mark all read", async ({
  page,
  browser,
}, testInfo) => {
  const { id, phone } = unique();
  const name = `Notify Member ${id}`;
  const reference = `IP-NOTIFY-${id}`;

  // 1. The admin opens the dashboard and waits for the live connection.
  await logIn(page, DEMO.admin);
  await page.goto("/en/dashboard");
  const bell = page.getByTestId("notifications-bell");
  await expect(bell).toBeVisible();
  await expect(bell).toHaveAttribute("data-live", "connected", { timeout: 20_000 });

  // Start from zero: other runs may have left unread notifications.
  if ((await badgeCount(page)) > 0) {
    await bell.click();
    await page.getByRole("button", { name: "Mark all as read" }).click();
    await expect(page.getByTestId("notifications-badge")).toHaveCount(0);
    await page.keyboard.press("Escape");
  }

  // A full page load would reset this marker: everything below must arrive live.
  await page.evaluate(() => {
    (window as unknown as { __noReload: boolean }).__noReload = true;
  });
  const pendingBefore = await page
    .getByTestId("sidebar-nav")
    .getByRole("link", { name: /Payment requests/ })
    .innerText();

  const member = await otherSession(browser, testInfo);
  try {
    // 2. A new member signs up: the admin sees it at once.
    await registerMember(member.page, name, `notify.${id}@e2e.gym`, phone);
    const signUpToast = page.locator("[data-sonner-toast]").filter({ hasText: name });
    await expect(signUpToast).toContainText("New member");
    await expect(page.getByTestId("notifications-badge")).toHaveText("1");

    // 3. The member sends an InstaPay transfer for the first plan.
    await member.page.goto("/en/me/pay");
    await member.page
      .getByRole("radiogroup", { name: "1. Choose a plan" })
      .getByRole("radio")
      .first()
      .click();
    await member.page
      .getByRole("radiogroup", { name: "2. Choose how to pay" })
      .getByRole("radio", { name: "InstaPay" })
      .click();
    await member.page.locator("#pay-reference").fill(reference);
    // Watched from before the click: a toast only shows for a while (dev builds compile slowly).
    const paymentToastSeen = page
      .locator("[data-sonner-toast]")
      .filter({ hasText: "New payment request" })
      .filter({ hasText: name })
      .filter({ hasText: "InstaPay" })
      .waitFor({ timeout: 20_000 });
    await member.page.getByRole("button", { name: /^I've transferred/ }).click();
    await paymentToastSeen;
    await expect(member.page).toHaveURL(/\/me\/payment-requests$/);
  } finally {
    await member.context.close();
  }

  await expect(page.getByTestId("notifications-badge")).toHaveText("2");
  // The sidebar badge (pending transfers) followed without waiting for its poll.
  await expect(
    page.getByTestId("sidebar-nav").getByRole("link", { name: /Payment requests/ }),
  ).not.toHaveText(pendingBefore);
  expect(await page.evaluate(() => (window as unknown as { __noReload?: boolean }).__noReload)).toBe(
    true,
  );

  // 4. The bell lists both, newest first; clicking the payment one opens the inbox and marks it read.
  await bell.click();
  const items = page.getByTestId("notifications-menu").getByTestId("notification-item");
  await expect(items.first()).toContainText("New payment request");
  await expect(items.first()).toContainText(name);
  await expect(items.first()).toHaveAttribute("data-read", "false");
  await items.first().click();
  // English has no language prefix (/dashboard/...); Arabic would be /ar/dashboard/...
  await expect(page).toHaveURL(/\/dashboard\/payment-requests/);
  await expect(page.getByTestId("notifications-badge")).toHaveText("1");

  // 5. Mark all as read clears the badge.
  await bell.click();
  await page.getByRole("button", { name: "Mark all as read" }).click();
  await expect(page.getByTestId("notifications-badge")).toHaveCount(0);
  await expect(
    page.getByTestId("notifications-menu").getByTestId("notification-item").first(),
  ).toHaveAttribute("data-read", "true");
});

test("members never get the bell or a hub connection", async ({ page }) => {
  const hubRequests: string[] = [];
  page.on("request", (request) => {
    if (request.url().includes("/hubs/notifications")) hubRequests.push(request.url());
  });
  await logIn(page, DEMO.member);
  await page.goto("/en/me");
  await expect(page.getByTestId("app-shell")).toBeVisible();
  await expect(page.getByTestId("notifications-bell")).toHaveCount(0);
  await page.waitForTimeout(1_500);
  expect(hubRequests).toEqual([]);
});
