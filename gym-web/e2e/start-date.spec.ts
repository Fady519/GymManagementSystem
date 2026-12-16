import { expect, test, type Browser, type Page, type TestInfo } from "@playwright/test";
import { DEMO, logIn } from "./helpers";

/**
 * Choosing the start date of a new membership:
 *   (a) a new member asks (InstaPay) for a membership that starts in 5 days, an admin approves it
 *       in the inbox, and the member's home page shows it as Upcoming with "starts on <date>";
 *   (b) an admin sells a membership starting in a week (the "+1 week" quick pick) to a member who
 *       has none, and the member's profile shows Upcoming / "Starts on <date>".
 *
 * Both tests CREATE members (unique email/phone per run): run them against a demo database with
 * InstaPay switched on and the default MaxStartDelayDays (30) or more, and an API started with a
 * higher auth rate limit and SMTP off (see e2e/payments.spec.ts).
 */

const GYM_TIME_ZONE = "Africa/Cairo";

/** Today in the gym's time zone, "YYYY-MM-DD" (what the date box uses). */
function gymToday(): string {
  return new Intl.DateTimeFormat("en-CA", {
    timeZone: GYM_TIME_ZONE,
    year: "numeric",
    month: "2-digit",
    day: "2-digit",
  }).format(new Date());
}

function addDays(date: string, days: number): string {
  const [y, m, d] = date.split("-").map(Number);
  return new Date(Date.UTC(y, m - 1, d + days)).toISOString().slice(0, 10);
}

/** A plain date as the English pages show it, e.g. "23 Dec 2026". */
function shown(date: string): string {
  return new Intl.DateTimeFormat("en-GB", {
    timeZone: "UTC",
    day: "numeric",
    month: "short",
    year: "numeric",
  }).format(new Date(`${date}T00:00:00Z`));
}

/** A unique suffix per run (letters for the name, digits for the phone). */
function unique() {
  const n = Date.now() % 100_000_000;
  const letters = [...n.toString()].map((d) => String.fromCharCode(97 + Number(d))).join("");
  return { id: letters, phone: `011${n.toString().padStart(8, "0")}` };
}

async function registerMember(page: Page, name: string, email: string, phone: string) {
  await page.goto("/en/register");
  await page.locator("#name").fill(name);
  await page.locator("#email").fill(email);
  await page.locator("#phone").fill(phone);
  await page.locator("#dateOfBirth").fill("1996-03-14");
  await page.getByText("Male", { exact: true }).click();
  await page.locator("#password").fill("Starter@Pass2026");
  await page.locator("#confirmPassword").fill("Starter@Pass2026");
  await page.getByRole("button", { name: "Create account" }).click();
  await expect(page).toHaveURL(/\/me$/);
}

async function otherSession(browser: Browser, testInfo: TestInfo) {
  const { baseURL, ignoreHTTPSErrors } = testInfo.project.use;
  const context = await browser.newContext({ baseURL, ignoreHTTPSErrors });
  return { context, page: await context.newPage() };
}

test.describe("membership start date", () => {
  test("a member asks to start in 5 days; after approval the home page shows it as upcoming", async ({
    page,
    browser,
  }, testInfo) => {
    const { id, phone } = unique();
    const name = `Starter Member ${id}`;
    const reference = `SD-E2E-${id}`;
    const start = addDays(gymToday(), 5);
    await registerMember(page, name, `starter.${id}@e2e.gym`, phone);

    // 1. Plan, start date (5 days ahead), InstaPay, transfer number.
    await page.goto("/en/me/pay");
    await page
      .getByRole("radiogroup", { name: "1. Choose a plan" })
      .getByRole("radio")
      .first()
      .click();
    const picker = page.getByTestId("start-date-picker");
    await expect(page.locator("#pay-start")).toHaveValue(gymToday());
    await expect(picker.getByTestId("start-date-summary")).toContainText("Starts today");
    await page.locator("#pay-start").fill(start);
    await expect(picker.getByTestId("start-date-summary")).toContainText(
      `Starts in 5 days, on ${shown(start)}`,
    );
    await page
      .getByRole("radiogroup", { name: "2. Choose how to pay" })
      .getByRole("radio", { name: "InstaPay" })
      .click();
    await page.locator("#pay-reference").fill(reference);
    await page.getByRole("button", { name: /^I've transferred/ }).click();

    await expect(page).toHaveURL(/\/me\/payment-requests$/);
    const request = page.getByRole("row").filter({ hasText: reference });
    await expect(request).toContainText(`Starts on ${shown(start)}`);

    // 2. The admin sees the requested start in the inbox and approves.
    const admin = await otherSession(browser, testInfo);
    try {
      await logIn(admin.page, DEMO.admin);
      await admin.page.goto("/en/dashboard/payment-requests");
      await admin.page
        .getByPlaceholder("Search by member name, phone or reference")
        .fill(reference);
      const row = admin.page.getByRole("row").filter({ hasText: name });
      await expect(row).toHaveCount(1);
      await expect(row).toContainText(`Starts on ${shown(start)}`);
      await row.getByRole("button", { name: "Review" }).click();

      const sheet = admin.page.getByRole("dialog");
      await expect(sheet).toContainText(`Starts on ${shown(start)}`);
      await sheet.getByRole("button", { name: /^Approve and activate/ }).click();
      await expect(admin.page.getByText(`membership starts on ${shown(start)}`)).toBeVisible();
    } finally {
      await admin.context.close();
    }

    // 3. The member's home page: Upcoming, starts on that day.
    await page.goto("/en/me");
    const note = page.getByTestId("membership-upcoming-note");
    await expect(note).toContainText(`Your membership starts on ${shown(start)}`);
    await expect(page.getByText("Upcoming", { exact: true }).first()).toBeVisible();

    // ...and /me/pay explains the upcoming membership instead of offering another plan.
    await page.goto("/en/me/pay");
    const oneMembership = page.getByTestId("one-membership-note");
    await expect(oneMembership).toContainText("Your membership starts soon");
    await expect(oneMembership).toContainText(`starts on ${shown(start)}`);
  });

  test("an admin sells a membership that starts in a week; the profile shows it as upcoming", async ({
    page,
    browser,
  }, testInfo) => {
    const { id, phone } = unique();
    const name = `Weekly Starter ${id}`;
    const start = addDays(gymToday(), 7);

    // A fresh member without a membership (registered in its own session).
    const member = await otherSession(browser, testInfo);
    try {
      await registerMember(member.page, name, `weekly.${id}@e2e.gym`, phone);
    } finally {
      await member.context.close();
    }

    await logIn(page, DEMO.admin);
    await page.goto("/en/dashboard/members");
    await page.getByPlaceholder("Search by name, email or phone").fill(phone);
    await page.getByRole("link", { name }).first().click();
    await expect(page).toHaveURL(/\/dashboard\/members\/\d+/);
    await page.goto(`${page.url().split("?")[0]}?tab=memberships`);

    await page
      .getByRole("button", { name: /New membership|Sell a membership/ })
      .first()
      .click();
    const sheet = page.getByRole("dialog");
    await sheet.locator("#sell-plan").getByRole("radio").first().click();
    await sheet.getByRole("button", { name: "+1 week" }).click();
    await expect(sheet.locator("#sell-start")).toHaveValue(start);
    await expect(sheet.getByTestId("start-date-summary")).toContainText(
      `Starts in 7 days, on ${shown(start)}`,
    );
    await sheet.locator("#sell-method").getByRole("radio", { name: "Cash" }).click();
    await sheet.getByRole("button", { name: "Confirm payment" }).click();
    await expect(page.getByText(new RegExp(`Membership sold to.*?${name}`))).toBeVisible();

    // The profile header and the memberships tab: Upcoming / Starts on <date>.
    await expect(page.getByRole("heading", { name })).toBeVisible();
    await expect(page.getByTestId("starts-on").first()).toContainText(`Starts on ${shown(start)}`);
    const row = page.getByRole("row").filter({ hasText: "Upcoming" });
    await expect(row).toContainText(`Starts on ${shown(start)}`);
  });
});
