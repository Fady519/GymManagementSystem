/**
 * The app has three areas, one per kind of user. Each area lives under its own URL prefix,
 * so one look at the path tells us who the page is for.
 *   admin   -> /dashboard/...  (SuperAdmin and Admin)
 *   trainer -> /trainer/...
 *   member  -> /me/...
 * /account is shared by everyone.
 *
 * This file has no browser or React code, so proxy.ts can import it too.
 */
export type Area = "admin" | "trainer" | "member";

/** The first page each area opens on after login. */
export const AREA_HOME: Record<Area, string> = {
  admin: "/dashboard",
  trainer: "/trainer",
  member: "/me",
};

const AREA_PREFIX: Record<Area, string> = AREA_HOME;

export function isArea(value: unknown): value is Area {
  return value === "admin" || value === "trainer" || value === "member";
}

/** Picks the area from the roles in the token. Admin wins if a user somehow has several roles. */
export function areaOf(roles: readonly string[]): Area {
  if (roles.includes("SuperAdmin") || roles.includes("Admin")) return "admin";
  if (roles.includes("Trainer")) return "trainer";
  return "member";
}

/** The "Roles" message key for a user, e.g. ["SuperAdmin"] -> "superAdmin" (shown as "Super admin"). */
export function roleKey(roles: readonly string[]): "superAdmin" | "admin" | "trainer" | "member" {
  if (roles.includes("SuperAdmin")) return "superAdmin";
  if (roles.includes("Admin")) return "admin";
  if (roles.includes("Trainer")) return "trainer";
  return "member";
}

/**
 * The gym owner is the Super admin account. Only the owner sees the gym's money as a whole
 * (revenue, expenses, profit, the payments log, reports); staff see only the payment or expense
 * they handle themselves.
 */
export function isOwner(roles: readonly string[]): boolean {
  return roles.includes("SuperAdmin");
}

/** Admin pages only the owner (Super admin) may open, with everything under them. */
const SUPER_ADMIN_ONLY_PATHS = ["/dashboard/users", "/dashboard/audit-log", "/dashboard/reports"];

/**
 * Owner-only pages whose sub-pages stay open to staff: /dashboard/payments (the cash book) is the
 * owner's, but /dashboard/payments/5/receipt is the receipt staff print for a member.
 */
const SUPER_ADMIN_ONLY_EXACT_PATHS = ["/dashboard/payments"];

export function isSuperAdminOnlyPath(pathname: string): boolean {
  return (
    SUPER_ADMIN_ONLY_EXACT_PATHS.includes(pathname) ||
    SUPER_ADMIN_ONLY_PATHS.some((p) => pathname === p || pathname.startsWith(`${p}/`))
  );
}

/** Which area a path belongs to, or null for shared/public paths like /account or /. */
export function areaOfPath(pathname: string): Area | null {
  for (const area of Object.keys(AREA_PREFIX) as Area[]) {
    const prefix = AREA_PREFIX[area];
    if (pathname === prefix || pathname.startsWith(`${prefix}/`)) return area;
  }
  return null;
}

/**
 * Where to send a user after login. We only follow `next` if it is a path inside our own site
 * (starts with one "/") that the user is allowed to open. Anything else goes to their home page.
 * This stops "open redirect" tricks like /login?next=https://evil.com.
 */
export function landingPath(area: Area, next: string | null): string {
  if (next && next.startsWith("/") && !next.startsWith("//")) {
    const nextArea = areaOfPath(next.split("?")[0]);
    if (nextArea === area || (nextArea === null && next.startsWith("/account"))) return next;
  }
  return AREA_HOME[area];
}
