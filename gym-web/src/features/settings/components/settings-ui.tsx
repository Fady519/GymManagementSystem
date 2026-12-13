"use client";

import { useEffect } from "react";
import { useTranslations } from "next-intl";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { Input } from "@/components/ui/input";
import { FormField, fieldProps } from "@/components/shared/form-field";
import { cn } from "@/lib/utils";

/** The parts of the settings page; each one is its own form with its own Save button. */
export const SETTINGS_SECTIONS = ["identity", "texts", "hours", "rules", "payments"] as const;
export type SettingsSection = (typeof SETTINGS_SECTIONS)[number];

/** What every section form gets from the page. */
export type SectionFormProps = {
  /** Tells the page whether this form has unsaved changes (shown as a dot on its tab). */
  onDirtyChange: (dirty: boolean) => void;
};

/** Reports the form's "unsaved changes" state up to the page whenever it changes. */
export function useReportDirty(dirty: boolean, onDirtyChange: (dirty: boolean) => void) {
  useEffect(() => {
    onDirtyChange(dirty);
  }, [dirty, onDirtyChange]);
}

export function SettingsCard({
  icon,
  title,
  description,
  action,
  className,
  children,
}: {
  icon: React.ReactNode;
  title: string;
  description: React.ReactNode;
  /** Something at the end of the header, e.g. an "Add" button. */
  action?: React.ReactNode;
  className?: string;
  children: React.ReactNode;
}) {
  return (
    <Card className={className}>
      <CardHeader className="flex flex-wrap items-start justify-between gap-3 space-y-0">
        <div className="space-y-1.5">
          <CardTitle className="flex items-center gap-2 [&_svg]:size-5 [&_svg]:text-primary">
            {icon}
            {title}
          </CardTitle>
          <CardDescription>{description}</CardDescription>
        </div>
        {action}
      </CardHeader>
      <CardContent className="grid gap-5">{children}</CardContent>
    </Card>
  );
}

/**
 * The sticky save bar at the bottom of each section: always reachable on long forms, and it says
 * when something is unsaved. Discard puts back the saved values.
 */
export function SaveBar({
  dirty,
  pending,
  onDiscard,
}: {
  dirty: boolean;
  pending: boolean;
  onDiscard: () => void;
}) {
  const t = useTranslations("GymSettings");
  const tCommon = useTranslations("Common");
  return (
    <div className="sticky bottom-4 z-10 flex flex-wrap items-center justify-end gap-3 rounded-xl border bg-background/90 p-3 shadow-lg backdrop-blur">
      {dirty && <p className="me-auto text-sm text-muted-foreground">{t("unsaved")}</p>}
      <Button type="button" variant="ghost" disabled={!dirty || pending} onClick={onDiscard}>
        {t("discard")}
      </Button>
      <Button type="submit" disabled={!dirty || pending}>
        {pending ? tCommon("saving") : tCommon("save")}
      </Button>
    </div>
  );
}

/** A 24-hour time picker ("HH:mm") with its label and error. */
export function TimeField({
  id,
  label,
  error,
  className,
  hideLabel = false,
  ...input
}: {
  id: string;
  label: string;
  error?: string;
  /** Keeps the label for screen readers only (used in the compact weekly table). */
  hideLabel?: boolean;
} & React.ComponentProps<"input">) {
  return (
    <FormField
      id={id}
      label={label}
      error={error}
      className={cn(hideLabel && "[&_label]:sr-only", className)}
    >
      <Input {...fieldProps(id, error)} type="time" step={60} dir="ltr" {...input} />
    </FormField>
  );
}
