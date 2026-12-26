"use client";

import { useEffect, useState } from "react";
import { useSearchParams } from "next/navigation";
import { Eye, Menu } from "lucide-react";
import { useLocale, useTranslations } from "next-intl";
import { Button } from "@/components/ui/button";
import {
  Sheet,
  SheetContent,
  SheetDescription,
  SheetHeader,
  SheetTitle,
} from "@/components/ui/sheet";
import { SidebarNav } from "@/components/layout/sidebar-nav";
import { UserMenu } from "@/components/layout/user-menu";
import { LoadingScreen } from "@/components/shared/loading-screen";
import { LocaleSwitcher } from "@/components/shared/locale-switcher";
import { Logo } from "@/components/shared/logo";
import { ThemeToggle } from "@/components/shared/theme-toggle";
import { isDemoEmail } from "@/lib/demo";
import { useAuth } from "@/features/auth/hooks";
import { NotificationBell } from "@/features/notifications/components/notification-bell";
import { NotificationsLive } from "@/features/notifications/components/notifications-live";
import { useHydrated } from "@/hooks/use-hydrated";
import { usePathname, useRouter } from "@/i18n/navigation";
import { directionOf } from "@/i18n/routing";
import { AREA_HOME, areaOfPath, isSuperAdminOnlyPath, roleKey } from "@/lib/roles";

/**
 * Decides if the current user may see this page, and if not, where they should go instead.
 * Returns null when the page can be shown (or while we are still checking the session).
 * Paths here never include the language prefix: the i18n router adds "/ar" by itself.
 */
function useRedirectTarget(): string | null {
  const { status, user, area, endReason } = useAuth();
  const pathname = usePathname();
  const searchParams = useSearchParams();

  if (status === "unknown") return null;

  if (status === "anonymous" || !user || !area) {
    // Another tab changed the session: AuthSync is already loading the right page (full reload).
    if (endReason === "switched") return null;
    if (endReason === "logout") return "/login";
    // Keep the query too (e.g. /me/pay?plan=3), so login brings them back to the same choice.
    const query = searchParams.toString();
    const next = encodeURIComponent(query ? `${pathname}?${query}` : pathname);
    return endReason === "expired" ? `/login?next=${next}&expired=1` : `/login?next=${next}`;
  }

  // A member on /dashboard, an admin on /me, etc.
  const pathArea = areaOfPath(pathname);
  if (pathArea && pathArea !== area) return AREA_HOME[area];

  // Pages like /dashboard/users are for the Super admin only: a normal Admin goes to /dashboard.
  if (isSuperAdminOnlyPath(pathname) && roleKey(user.roles) !== "superAdmin")
    return AREA_HOME[area];

  // Accounts with a temporary password must choose their own before anything else.
  if (user.mustChangePassword && pathname !== "/account") return "/account";

  return null;
}

/**
 * The frame around every logged-in page: sidebar on desktop, slide-out menu on phones,
 * and a top bar with the language and theme switches and the account menu.
 *
 * It is also the real client-side guard (proxy.ts only does a quick check on a readable cookie):
 * nothing inside renders until we know who the user is and that they may open this page.
 */
export function AppShell({ children }: { children: React.ReactNode }) {
  const t = useTranslations();
  const locale = useLocale();
  const { status, user, area } = useAuth();
  const router = useRouter();
  const pathname = usePathname();
  const target = useRedirectTarget();
  const hydrated = useHydrated();
  const [menuOpen, setMenuOpen] = useState(false);

  useEffect(() => {
    if (target) router.replace(target);
  }, [target, router]);

  // Until hydration is done, render exactly what the server rendered (see useHydrated).
  if (!hydrated || status === "unknown") return <LoadingScreen />;
  if (status !== "authenticated" || !user || !area || target) {
    return <LoadingScreen label={t("Common.redirecting")} />;
  }

  // Live notifications are for staff only (never members, trainers or visitors), and not while a
  // temporary password must be changed first.
  const staffNotifications = area === "admin" && !user.mustChangePassword;

  return (
    <div
      data-testid="app-shell"
      data-area={area}
      className="min-h-svh flex-1 lg:grid lg:grid-cols-[16rem_1fr] print:block! print:min-h-0"
    >
      {/* print:hidden: printed pages (card, receipt, reports) show only their content, no app chrome. */}
      <aside className="sticky top-0 hidden h-svh flex-col gap-6 border-e bg-sidebar p-4 lg:flex print:hidden!">
        <div className="px-2 pt-1">
          <Logo />
        </div>
        <SidebarNav area={area} />
      </aside>

      <div className="flex min-w-0 flex-col">
        <header className="sticky top-0 z-30 flex h-16 items-center gap-2 border-b bg-background/80 px-4 backdrop-blur lg:px-8 print:hidden">
          <Button
            variant="ghost"
            size="icon-lg"
            className="lg:hidden"
            aria-label={t("Nav.openMenu")}
            onClick={() => setMenuOpen(true)}
          >
            <Menu />
          </Button>
          <p className="truncate text-sm font-semibold text-muted-foreground">
            {t(`Areas.${area}`)}
          </p>
          <div className="ms-auto flex items-center gap-1">
            {staffNotifications && (
              <>
                {/* key: a different user never inherits the previous one's connection. */}
                <NotificationsLive key={user.id} userId={user.id} />
                <NotificationBell key={`bell-${user.id}`} userId={user.id} />
              </>
            )}
            <LocaleSwitcher className="max-sm:px-2 max-sm:[&>svg]:hidden" />
            <ThemeToggle />
            <UserMenu user={user} />
          </div>
        </header>

        {isDemoEmail(user.email) && (
          <p
            role="note"
            className="flex items-center justify-center gap-2 border-b border-amber-500/30 bg-amber-500/10 px-4 py-2 text-center text-sm font-medium text-amber-900 dark:text-amber-200 print:hidden"
          >
            <Eye className="size-4 shrink-0" />
            {t("Demo.banner")}
          </p>
        )}

        {/* key={pathname}: each page starts fresh, with a small fade-in. */}
        <main
          key={pathname}
          className="flex-1 animate-in px-4 py-6 duration-300 fade-in-0 lg:px-8 lg:py-8 print:animate-none print:p-0!"
        >
          {children}
        </main>
      </div>

      {/* The menu slides in from the side the text starts on: left in English, right in Arabic. */}
      <Sheet open={menuOpen} onOpenChange={setMenuOpen}>
        <SheetContent
          side={directionOf(locale) === "rtl" ? "right" : "left"}
          className="flex w-72 flex-col gap-6 bg-sidebar p-4"
        >
          <SheetHeader className="p-0 pt-1">
            <SheetTitle asChild>
              <div>
                <Logo />
              </div>
            </SheetTitle>
            <SheetDescription className="sr-only">{t("Nav.main")}</SheetDescription>
          </SheetHeader>
          <SidebarNav area={area} onNavigate={() => setMenuOpen(false)} />
        </SheetContent>
      </Sheet>
    </div>
  );
}
