"use client";

import { useCallback, useState } from "react";
import { Clock, ExternalLink, Megaphone, Scale, Store, Wallet } from "lucide-react";
import { useTranslations } from "next-intl";
import { Button } from "@/components/ui/button";
import { Skeleton } from "@/components/ui/skeleton";
import { Tabs, TabsContent, TabsList, TabsTrigger } from "@/components/ui/tabs";
import { PageHeader } from "@/components/shared/page-header";
import { QueryError } from "@/components/shared/query-error";
import { BrandingImages } from "@/features/settings/components/branding-images";
import { HoursForm } from "@/features/settings/components/hours-form";
import { IdentityForm } from "@/features/settings/components/identity-form";
import { PaymentsSettingsSection } from "@/features/settings/components/payments-form";
import { RulesForm } from "@/features/settings/components/rules-form";
import {
  SETTINGS_SECTIONS,
  type SettingsSection,
} from "@/features/settings/components/settings-ui";
import { WebsiteTextsForm } from "@/features/settings/components/website-texts-form";
import { useGymSettings } from "@/features/settings/queries";
import { useFormat } from "@/hooks/use-format";
import { useListParams } from "@/hooks/use-list-params";
import { Link } from "@/i18n/navigation";

const ICONS: Record<SettingsSection, React.ReactNode> = {
  identity: <Store />,
  texts: <Megaphone />,
  hours: <Clock />,
  rules: <Scale />,
  payments: <Wallet />,
};

/**
 * Admin page: everything the public website shows, the gym's business rules and the self-service
 * payment details, in five sections (GET /api/settings/gym; the payments section loads
 * GET /api/settings/payments itself). Each section is its own form with its own Save button, so saving one never
 * touches unsaved changes in another. The open section is kept in the URL (?section=hours).
 */
export function GymSettingsAdmin() {
  const t = useTranslations("GymSettings");
  const f = useFormat();
  const settings = useGymSettings();
  const params = useListParams();
  const raw = params.string("section");
  const section: SettingsSection = (SETTINGS_SECTIONS as readonly string[]).includes(raw)
    ? (raw as SettingsSection)
    : "identity";

  const [dirty, setDirty] = useState<Record<SettingsSection, boolean>>({
    identity: false,
    texts: false,
    hours: false,
    rules: false,
    payments: false,
  });
  // One stable callback per section, so the forms' effects don't run on every render.
  const [onDirty] = useState(() => {
    const make = (key: SettingsSection) => (value: boolean) =>
      setDirty((current) => (current[key] === value ? current : { ...current, [key]: value }));
    return {
      identity: make("identity"),
      texts: make("texts"),
      hours: make("hours"),
      rules: make("rules"),
      payments: make("payments"),
    };
  });

  const onTabChange = useCallback(
    (value: string) => params.set({ section: value === "identity" ? null : value }),
    [params],
  );

  return (
    <div className="space-y-6 pb-8">
      <PageHeader
        title={t("title")}
        description={
          <>
            <p>{t("description")}</p>
            {settings.data && (
              <p className="text-xs">
                {settings.data.updatedAt
                  ? t("lastUpdated", { date: f.dateTime(settings.data.updatedAt) })
                  : t("neverUpdated")}
              </p>
            )}
          </>
        }
        actions={
          <Button variant="outline" asChild>
            <Link href="/" target="_blank" rel="noopener noreferrer">
              {t("viewWebsite")} <ExternalLink />
            </Link>
          </Button>
        }
      />

      {settings.isPending ? (
        <div className="space-y-6">
          <Skeleton className="h-8 w-96 max-w-full rounded-lg" />
          <div className="grid gap-6 lg:grid-cols-2">
            {Array.from({ length: 4 }, (_, i) => (
              <Skeleton key={i} className="h-72 rounded-xl" />
            ))}
          </div>
        </div>
      ) : settings.isError ? (
        <QueryError
          title={t("loadError")}
          error={settings.error}
          onRetry={settings.refetch}
          retrying={settings.isFetching}
        />
      ) : (
        <Tabs value={section} onValueChange={onTabChange} className="gap-6">
          <div className="-mx-1 overflow-x-auto px-1 pb-1">
            <TabsList>
              {SETTINGS_SECTIONS.map((key) => (
                <TabsTrigger key={key} value={key} className="px-3">
                  {ICONS[key]}
                  {t(`tabs.${key}`)}
                  {dirty[key] && (
                    <>
                      <span aria-hidden className="size-1.5 rounded-full bg-warning" />
                      <span className="sr-only">{t("tabs.unsaved")}</span>
                    </>
                  )}
                </TabsTrigger>
              ))}
            </TabsList>
          </div>

          {/* Every section stays mounted (only hidden), so switching tabs keeps unsaved edits. */}
          <TabsContent value="identity" forceMount className="data-[state=inactive]:hidden">
            {/* Logo and hero image upload on their own (no Save button), before the identity form. */}
            <div className="space-y-6">
              <BrandingImages settings={settings.data} />
              <IdentityForm settings={settings.data} onDirtyChange={onDirty.identity} />
            </div>
          </TabsContent>
          <TabsContent value="texts" forceMount className="data-[state=inactive]:hidden">
            <WebsiteTextsForm settings={settings.data} onDirtyChange={onDirty.texts} />
          </TabsContent>
          <TabsContent value="hours" forceMount className="data-[state=inactive]:hidden">
            <HoursForm settings={settings.data} onDirtyChange={onDirty.hours} />
          </TabsContent>
          <TabsContent value="rules" forceMount className="data-[state=inactive]:hidden">
            <RulesForm settings={settings.data} onDirtyChange={onDirty.rules} />
          </TabsContent>
          <TabsContent value="payments" forceMount className="data-[state=inactive]:hidden">
            <PaymentsSettingsSection onDirtyChange={onDirty.payments} />
          </TabsContent>
        </Tabs>
      )}
    </div>
  );
}
