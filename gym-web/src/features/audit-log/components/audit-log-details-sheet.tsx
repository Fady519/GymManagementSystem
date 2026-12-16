"use client";

import { ArrowRight, History, Lock } from "lucide-react";
import { useLocale, useTranslations } from "next-intl";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import {
  Sheet,
  SheetContent,
  SheetDescription,
  SheetHeader,
  SheetTitle,
} from "@/components/ui/sheet";
import { useAuditLabels } from "@/features/audit-log/labels";
import { useFormat } from "@/hooks/use-format";
import { directionOf } from "@/i18n/routing";
import type { AuditLogResponse } from "@/types";

/** Shown by the API instead of a secret value (passwords, tokens, keys...). */
const MASKED = "***";

type Props = {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  log: AuditLogResponse | null;
  /** Filters the page to every change of this record. */
  onShowRecordHistory: (entityType: string, entityId: string) => void;
};

/** One audit entry: who, when, from where, what it was about, and every changed field (old → new). */
export function AuditLogDetailsSheet({ open, onOpenChange, log, onShowRecordHistory }: Props) {
  const t = useTranslations("AuditLog");
  const labels = useAuditLabels();
  const f = useFormat();
  const rtl = directionOf(useLocale()) === "rtl";

  return (
    <Sheet open={open} onOpenChange={onOpenChange}>
      <SheetContent
        side={rtl ? "left" : "right"}
        className="w-full gap-0 sm:max-w-lg"
        data-testid="audit-log-details"
      >
        <SheetHeader className="border-b">
          <SheetTitle className="text-lg">{log ? labels.action(log.action) : t("details.title")}</SheetTitle>
          <SheetDescription>{log ? f.dateTime(log.createdAt) : ""}</SheetDescription>
        </SheetHeader>
        {log && (
          <div className="flex-1 space-y-6 overflow-y-auto p-4">
            <p className="rounded-lg bg-muted/50 p-3 text-sm" dir="auto">
              <bdi>{log.summary}</bdi>
            </p>

            <dl className="grid grid-cols-2 gap-x-4 gap-y-3 text-sm">
              <Item label={t("details.actor")}>
                <bdi>{log.actorUserId ? log.actorName : t("system")}</bdi>
              </Item>
              <Item label={t("details.email")}>
                {log.actorEmail ? <bdi dir="ltr">{log.actorEmail}</bdi> : "—"}
              </Item>
              <Item label={t("details.ip")}>
                {log.actorIp ? (
                  <bdi dir="ltr" className="font-mono">
                    {log.actorIp}
                  </bdi>
                ) : (
                  "—"
                )}
              </Item>
              <Item label={t("details.record")}>
                {labels.entity(log.entityType)}
                {log.entityId && (
                  <bdi dir="ltr" className="ms-1 text-muted-foreground">
                    #{log.entityId}
                  </bdi>
                )}
              </Item>
            </dl>

            <div className="space-y-2">
              <h3 className="text-sm font-semibold">{t("details.changes")}</h3>
              {log.changes.length === 0 ? (
                <p className="text-sm text-muted-foreground">{t("details.noChanges")}</p>
              ) : (
                <ul className="divide-y rounded-lg border" data-testid="audit-log-changes">
                  {log.changes.map((change) => (
                    <li key={change.field} className="space-y-1.5 p-3 text-sm">
                      <p className="font-medium">
                        <bdi dir="ltr" className="font-mono text-xs">
                          {change.field}
                        </bdi>
                      </p>
                      <div className="flex flex-wrap items-center gap-2">
                        <Value value={change.old} tone="old" />
                        <ArrowRight
                          className="size-4 shrink-0 text-muted-foreground rtl:rotate-180"
                          aria-label={t("details.becomes")}
                        />
                        <Value value={change.new} tone="new" />
                      </div>
                    </li>
                  ))}
                </ul>
              )}
            </div>

            {log.entityId && (
              <Button
                variant="outline"
                className="w-full"
                onClick={() => onShowRecordHistory(log.entityType, log.entityId!)}
              >
                <History /> {t("details.recordHistory")}
              </Button>
            )}
          </div>
        )}
      </SheetContent>
    </Sheet>
  );
}

function Item({ label, children }: { label: string; children: React.ReactNode }) {
  return (
    <div className="min-w-0 space-y-0.5">
      <dt className="text-muted-foreground">{label}</dt>
      <dd className="truncate font-medium">{children}</dd>
    </div>
  );
}

function Value({ value, tone }: { value: string | null | undefined; tone: "old" | "new" }) {
  const t = useTranslations("AuditLog.details");
  if (value === MASKED)
    return (
      <Badge variant="outline" className="gap-1 text-muted-foreground">
        <Lock className="size-3" aria-hidden /> {t("hidden")}
      </Badge>
    );
  if (value === null || value === undefined || value === "")
    return <span className="text-muted-foreground italic">{t("empty")}</span>;
  return (
    <span
      dir="auto"
      className={
        tone === "old"
          ? "rounded bg-destructive/10 px-1.5 py-0.5 break-all text-destructive line-through decoration-destructive/40"
          : "rounded bg-success/10 px-1.5 py-0.5 break-all text-success"
      }
    >
      {value}
    </span>
  );
}
