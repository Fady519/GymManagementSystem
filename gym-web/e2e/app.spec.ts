import { expect, test, type Page } from "@playwright/test";
import { DEMO, logIn } from "./helpers";

// The API allows 10 logins per minute per IP, so each role logs in once and its tests share the tab.
test.describe("admin", () => {
  test.describe.configure({ mode: "serial" });
  let page: Page;

  test.beforeAll(async ({ browser }) => {
    page = await browser.newPage();
    await logIn(page, DEMO.admin);
  });

  test.afterAll(async () => {
    await page.close();
  });

  test("members list loads real rows from the API", async () => {
    await page.goto("/en/dashboard/members");
    await expect(page.getByRole("heading", { name: "Members", level: 1 })).toBeVisible();
    await expect(page.locator("tbody tr").first()).toBeVisible();
  });

  test("add-member wizard blocks an empty form with field errors", async () => {
    await page.goto("/en/dashboard/members/new");
    await expect(page.getByRole("heading", { name: "Add a member" })).toBeVisible();
    await page.getByRole("button", { name: "Continue" }).click();
    // Nothing is sent to the API: the required fields are flagged instead.
    await expect(page.locator('[aria-invalid="true"]').first()).toBeVisible();
    await expect(page).toHaveURL(/\/members\/new$/);
  });

  test("reports page shows this month's figures with an Excel export", async () => {
    await page.goto("/en/dashboard/reports");
    await expect(page.getByRole("heading", { name: "Reports", level: 1 })).toBeVisible();
    await expect(page.getByText("Net revenue").first()).toBeVisible();
    await expect(page.getByRole("button", { name: /Export to Excel/ })).toBeVisible();
  });

  test("a payment receipt opens from the payments list", async () => {
    await page.goto("/en/dashboard/payments");
    // Each row's actions exist twice (table on wide screens, card on phones): take the visible one.
    const receipt = page.locator('a[href*="/receipt"]').filter({ visible: true }).first();
    await expect(receipt).toBeVisible();
    await receipt.click();
    await expect(page).toHaveURL(/\/dashboard\/payments\/\d+\/receipt$/);
    await expect(page.getByRole("button", { name: "Print receipt" })).toBeVisible();
  });

  test("payment requests inbox lists the requests waiting for review", async () => {
    await page.goto("/en/dashboard/payment-requests");
    await expect(page.getByRole("heading", { name: "Payment requests", level: 1 })).toBeVisible();
    await expect(page.getByRole("tab", { name: /Pending review/ })).toBeVisible();
    await expect(page.locator("tbody tr").first()).toBeVisible();
  });

  test("payment settings section loads", async () => {
    await page.goto("/en/dashboard/settings?section=payments");
    await expect(page.getByRole("tab", { name: /Payments/ })).toHaveAttribute("aria-selected", "true");
  });
});

test.describe("member", () => {
  test("can open the class booking page and a printable membership card", async ({ page }) => {
    await logIn(page, DEMO.member);
    await page.goto("/en/me/classes");
    await expect(page).toHaveTitle(/Book a class/);
    await expect(page.getByRole("heading", { level: 1 })).toBeVisible();

    await page.goto("/en/me/qr/card");
    await expect(page.getByRole("button", { name: "Print card" })).toBeVisible();

    // Self-service payment: the plans and the gym's payment details come from the API.
    await page.goto("/en/me/pay");
    await expect(page.getByRole("heading", { name: "Pay for a plan", level: 1 })).toBeVisible();
    await page.goto("/en/me/payment-requests");
    await expect(page.getByRole("heading", { level: 1 })).toBeVisible();
  });
});
