import { expect, test, type APIRequestContext } from "@playwright/test";
import { DEMO } from "./helpers";

/**
 * The real protection is the API, not the pages: a member or trainer who copies their access token
 * and calls admin endpoints by hand must get 403, and a call without a token 401.
 * Calls go through the web app's /api proxy (http://localhost:3000/api/...), like the browser's.
 */

const today = new Date();
const monthAgo = new Date(today.getTime() - 30 * 24 * 60 * 60 * 1000);
const day = (d: Date) => d.toISOString().slice(0, 10);

const ADMIN_CALLS: Array<{ method: "GET" | "POST"; path: string; body?: unknown }> = [
  { method: "GET", path: "/api/members" },
  { method: "GET", path: "/api/members/1" },
  { method: "GET", path: "/api/settings/gym" },
  { method: "GET", path: `/api/reports?from=${day(monthAgo)}&to=${day(today)}` },
  { method: "POST", path: "/api/plans", body: { name: "Hacked plan", durationDays: 30, price: 1 } },
  { method: "GET", path: "/api/payment-requests" },
  { method: "GET", path: "/api/users" },
];

async function tokenFor(request: APIRequestContext, email: string) {
  const response = await request.post("/api/auth/login", {
    data: { email, password: DEMO.password },
  });
  expect(response.status(), `login ${email}`).toBe(200);
  const body = (await response.json()) as { accessToken?: string };
  expect(body.accessToken, "access token in the login response").toBeTruthy();
  return body.accessToken!;
}

async function call(
  request: APIRequestContext,
  { method, path, body }: (typeof ADMIN_CALLS)[number],
  token?: string,
) {
  const headers = token ? { Authorization: `Bearer ${token}` } : undefined;
  return method === "GET"
    ? request.get(path, { headers })
    : request.post(path, { headers, data: body ?? {} });
}

test.describe("admin APIs called directly", () => {
  for (const role of ["member", "trainer"] as const) {
    test(`a ${role} token gets 403 from every admin endpoint`, async ({ page }) => {
      const token = await tokenFor(page.request, DEMO[role]);
      // Sanity: the token itself works on the role's own API.
      const own = await page.request.get(role === "member" ? "/api/me/memberships" : "/api/trainer/me", {
        headers: { Authorization: `Bearer ${token}` },
      });
      expect(own.status(), "own area API").toBeLessThan(400);

      for (const c of ADMIN_CALLS) {
        const response = await call(page.request, c, token);
        expect(response.status(), `${c.method} ${c.path} as ${role}`).toBe(403);
      }
    });
  }

  test("without a token every admin endpoint answers 401", async ({ page }) => {
    for (const c of ADMIN_CALLS) {
      const response = await call(page.request, c);
      expect(response.status(), `${c.method} ${c.path} anonymous`).toBe(401);
    }
  });

  test("a member token taken from the app's own login works the same way", async ({ page }) => {
    await page.goto("/en/login");
    await page.locator("#email").fill(DEMO.member);
    await page.locator("#password").fill(DEMO.password);
    const loginResponse = page.waitForResponse(
      (r) => r.url().includes("/api/auth/login") && r.request().method() === "POST",
    );
    await page.getByRole("button", { name: "Log in", exact: true }).click();
    const { accessToken } = (await (await loginResponse).json()) as { accessToken: string };
    await expect(page).toHaveURL(/\/me$/);

    for (const c of ADMIN_CALLS) {
      const response = await call(page.request, c, accessToken);
      expect(response.status(), `${c.method} ${c.path} with the app's member token`).toBe(403);
    }
  });
});
