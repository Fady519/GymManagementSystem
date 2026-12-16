import { expect, request as playwrightRequest, test } from "@playwright/test";
import { DEMO, logIn } from "./helpers";

/**
 * Audit log (/dashboard/audit-log, Super admin only):
 *   1. an Admin changes a business rule through the API (then it is put back);
 *   2. the Admin can't open the audit log (sent back to /dashboard, no sidebar link, API 403);
 *   3. the Super admin sees the entry (who, action), opens the old → new values, filters by action;
 *   4. at 390px the rows are stacked cards with no sideways scrolling; the Arabic page is translated.
 *
 * Needs the API with the AuditLogs migration (re-publish + restart) and the web app rebuilt, e.g.
 *   E2E_API_URL=https://localhost:7080 npx playwright test e2e/audit-log.spec.ts
 * Screenshots go to E2E_SHOTS (default: e2e/.results).
 */

const API = process.env.E2E_API_URL ?? "https://localhost:7080";
const SHOTS = process.env.E2E_SHOTS ?? "e2e/.results";
const SUPER_ADMIN = { email: "superadmin@qa.local", password: "QaSuper@2026" };

type Rules = {
  maxSessionCapacity: number;
  minSessionMinutes: number;
  maxSessionMinutes: number;
  cancellationDeadlineHours: number;
  minFreezeDays: number;
  maxFreezeDays: number;
  maxTotalFreezeDays: number;
  expiryReminderDays: number;
};

async function apiAs(email: string, password: string) {
  const api = await playwrightRequest.newContext({ baseURL: API, ignoreHTTPSErrors: true });
  const login = await api.post("/api/auth/login", { data: { email, password } });
  expect(login.ok()).toBeTruthy();
  const { accessToken } = (await login.json()) as { accessToken: string };
  const headers = { Authorization: `Bearer ${accessToken}` };
  return { api, headers };
}

test("only the Super admin sees the audit log, with old → new values", async ({ page, browser }, testInfo) => {
  // 1. The Admin changes a rule (and puts it back at the end).
  const admin = await apiAs(DEMO.admin, DEMO.password);
  const settings = await admin.api.get("/api/settings/gym", { headers: admin.headers });
  expect(settings.ok()).toBeTruthy();
  const rules = ((await settings.json()) as { rules: Rules }).rules;
  const changed = { ...rules, expiryReminderDays: rules.expiryReminderDays === 5 ? 6 : 5 };
  expect((await admin.api.put("/api/settings/rules", { data: changed, headers: admin.headers })).ok()).toBeTruthy();

  try {
    // 2. The Admin: API 403, page redirected, no sidebar link.
    expect((await admin.api.get("/api/audit-logs", { headers: admin.headers })).status()).toBe(403);
    await logIn(page, DEMO.admin);
    await page.goto("/en/dashboard/audit-log");
    // English is the default locale, so its home has no /en prefix after the redirect.
    await expect(page).toHaveURL(/\/dashboard$/);
    await expect(page.getByRole("link", { name: "Audit log" })).toHaveCount(0);

    // 3. The Super admin (fresh context).
    const { baseURL, ignoreHTTPSErrors } = testInfo.project.use;
    const context = await browser.newContext({ baseURL, ignoreHTTPSErrors });
    const owner = await context.newPage();
    await logIn(owner, SUPER_ADMIN.email, SUPER_ADMIN.password);
    await owner.getByRole("link", { name: "Audit log" }).first().click();
    await expect(owner).toHaveURL(/\/(en\/)?dashboard\/audit-log/);
    await expect(owner.getByTestId("audit-log")).toBeVisible();

    const row = owner.getByRole("row").filter({ hasText: "Business rules changed" }).first();
    await expect(row).toBeVisible();
    await expect(row).toContainText(DEMO.admin);
    await row.getByRole("button", { name: /Details of/ }).click();

    const details = owner.getByTestId("audit-log-details");
    await expect(details).toBeVisible();
    const change = details.getByTestId("audit-log-changes").locator("li").filter({ hasText: "ExpiryReminderDays" });
    await expect(change).toContainText(String(rules.expiryReminderDays));
    await expect(change).toContainText(String(changed.expiryReminderDays));
    await owner.screenshot({ path: `${SHOTS}/audit-log-details-1280.png` });
    await owner.keyboard.press("Escape");

    // Filter by action: only that action stays.
    await owner.getByRole("combobox", { name: "Action" }).click();
    await owner.getByRole("option", { name: "Business rules changed" }).click();
    await expect(owner).toHaveURL(/action=Settings\.RulesUpdated/);
    await expect(owner.getByRole("row").filter({ hasText: "Membership refunded" })).toHaveCount(0);

    // 4. Phone width: stacked cards, no sideways scroll.
    await owner.setViewportSize({ width: 390, height: 844 });
    await expect(owner.locator('[data-slot="data-card"]').first()).toBeVisible();
    const overflow = await owner.evaluate(() => document.documentElement.scrollWidth - window.innerWidth);
    expect(overflow).toBeLessThanOrEqual(1);
    await owner.screenshot({ path: `${SHOTS}/audit-log-390.png`, fullPage: true });

    // Arabic.
    await owner.goto("/ar/dashboard/audit-log");
    await expect(owner.getByRole("heading", { name: "سجل التدقيق" })).toBeVisible();
    await expect(owner.locator("html")).toHaveAttribute("dir", "rtl");
    await owner.screenshot({ path: `${SHOTS}/audit-log-ar-390.png`, fullPage: true });
    await context.close();
  } finally {
    await admin.api.put("/api/settings/rules", { data: rules, headers: admin.headers });
    await admin.api.dispose();
  }
});
