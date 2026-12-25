"use client";

import { useCallback } from "react";
import dynamic from "next/dynamic";
import { Eye, HandCoins, RefreshCcw, Snowflake, Sun, XCircle } from "lucide-react";
import { useTranslations } from "next-intl";
import type { RowAction } from "@/components/data-table/row-actions";
import { useDialogState } from "@/hooks/use-dialog-state";
import { Button } from "@/components/ui/button";
import type { MembershipResponse } from "@/types";

// The dialogs (forms with zod + react-hook-form) and the details panel are only seen after a click:
// they are downloaded right after the page is on screen instead of with it. They are always
// rendered (closed), so the code is there long before the first click.
const loadDialogs = () => import("@/features/memberships/components/membership-dialogs");
const RenewMembershipDialog = dynamic(() => loadDialogs().then((m) => m.RenewMembershipDialog), {
  ssr: false,
});
const FreezeMembershipDialog = dynamic(() => loadDialogs().then((m) => m.FreezeMembershipDialog), {
  ssr: false,
});
const UnfreezeMembershipDialog = dynamic(
  () => loadDialogs().then((m) => m.UnfreezeMembershipDialog),
  { ssr: false },
);
const CancelMembershipDialog = dynamic(() => loadDialogs().then((m) => m.CancelMembershipDialog), {
  ssr: false,
});
const CollectPaymentDialog = dynamic(() => loadDialogs().then((m) => m.CollectPaymentDialog), {
  ssr: false,
});
const MembershipDetailsSheet = dynamic(
  () =>
    import("@/features/memberships/components/membership-details-sheet").then(
      (m) => m.MembershipDetailsSheet,
    ),
  { ssr: false },
);

type Kind = "collect" | "renew" | "freeze" | "unfreeze" | "cancel";

/** What can be done with a membership in each state (the API enforces the same rules). */
export function allowedActions(m: MembershipResponse, canRenew = true): Kind[] {
  // Money still due is collected first, whatever the state (an ended membership can still be owed).
  const collect: Kind[] = m.amountDue > 0 && m.state !== "Cancelled" ? ["collect"] : [];
  return [...collect, ...stateActions(m, canRenew)];
}

function stateActions(m: MembershipResponse, canRenew: boolean): Kind[] {
  switch (m.state) {
    // One membership at a time: a running membership (active or frozen) can't be renewed until it ends.
    case "Active":
      return ["freeze", "cancel"];
    case "Frozen":
      return ["unfreeze", "cancel"];
    case "Upcoming":
      return ["cancel"];
    case "Expired":
      // canRenew is false when the member already has a newer running membership.
      return canRenew ? ["renew"] : [];
    default:
      return [];
  }
}

/** Icon and style per action (the label is under Memberships.actions.<kind>). */
const META: Record<Kind, { icon: typeof Eye; destructive?: boolean }> = {
  collect: { icon: HandCoins },
  renew: { icon: RefreshCcw },
  freeze: { icon: Snowflake },
  unfreeze: { icon: Sun },
  cancel: { icon: XCircle, destructive: true },
};

/**
 * All the membership dialogs in one place, so any page can offer the same actions:
 *   const actions = useMembershipActions();
 *   actions.rowActions(m)  -> items for a table row menu
 *   actions.showDetails(m) -> opens the side panel
 *   {actions.dialogs}      -> render once in the page
 * canRenew: pass false when the member is known to have a running membership (their member page),
 * so old expired rows don't offer a renewal the API would refuse.
 */
export function useMembershipActions({ canRenew = true }: { canRenew?: boolean } = {}) {
  const t = useTranslations("Memberships.actions");
  const details = useDialogState<MembershipResponse>();
  const renew = useDialogState<MembershipResponse>();
  const freeze = useDialogState<MembershipResponse>();
  const unfreeze = useDialogState<MembershipResponse>();
  const cancel = useDialogState<MembershipResponse>();
  const collect = useDialogState<MembershipResponse>();
  const { show: showDetails, setOpen: setDetailsOpen } = details;
  const { show: showRenew } = renew;
  const { show: showFreeze } = freeze;
  const { show: showUnfreeze } = unfreeze;
  const { show: showCancel } = cancel;
  const { show: showCollect } = collect;

  const run = useCallback(
    (kind: Kind, membership: MembershipResponse) => {
      // The dialogs open on top of the details panel's page, not inside it.
      setDetailsOpen(false);
      ({
        collect: showCollect,
        renew: showRenew,
        freeze: showFreeze,
        unfreeze: showUnfreeze,
        cancel: showCancel,
      })[kind](membership);
    },
    [setDetailsOpen, showCollect, showRenew, showFreeze, showUnfreeze, showCancel],
  );

  const rowActions = useCallback(
    (membership: MembershipResponse): RowAction[] => [
      { label: t("details"), icon: Eye, onSelect: () => showDetails(membership) },
      ...allowedActions(membership, canRenew).map((kind) => ({
        label: t(kind),
        icon: META[kind].icon,
        destructive: META[kind].destructive,
        onSelect: () => run(kind, membership),
      })),
    ],
    [run, showDetails, t, canRenew],
  );

  const detailsMembership = details.item;
  const dialogs = (
    <>
      <MembershipDetailsSheet
        open={details.open}
        onOpenChange={details.setOpen}
        membership={detailsMembership}
        actions={
          detailsMembership &&
          allowedActions(detailsMembership, canRenew).map((kind) => {
            const Icon = META[kind].icon;
            return (
              <Button
                key={kind}
                type="button"
                size="sm"
                variant={
                  META[kind].destructive
                    ? "outline"
                    : kind === "renew" || kind === "collect"
                      ? "default"
                      : "outline"
                }
                className={
                  META[kind].destructive ? "text-destructive hover:text-destructive" : undefined
                }
                onClick={() => run(kind, detailsMembership)}
              >
                <Icon /> {t(kind)}
              </Button>
            );
          })
        }
      />
      <RenewMembershipDialog
        open={renew.open}
        onOpenChange={renew.setOpen}
        membership={renew.item}
      />
      <FreezeMembershipDialog
        open={freeze.open}
        onOpenChange={freeze.setOpen}
        membership={freeze.item}
      />
      <UnfreezeMembershipDialog
        open={unfreeze.open}
        onOpenChange={unfreeze.setOpen}
        membership={unfreeze.item}
      />
      <CancelMembershipDialog
        open={cancel.open}
        onOpenChange={cancel.setOpen}
        membership={cancel.item}
      />
      <CollectPaymentDialog
        open={collect.open}
        onOpenChange={collect.setOpen}
        membership={collect.item}
      />
    </>
  );

  return { rowActions, showDetails, run, dialogs };
}
