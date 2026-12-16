"use client";

import { Loader2 } from "lucide-react";
import { useTranslations } from "next-intl";
import {
  AlertDialog,
  AlertDialogCancel,
  AlertDialogContent,
  AlertDialogDescription,
  AlertDialogFooter,
  AlertDialogHeader,
  AlertDialogTitle,
} from "@/components/ui/alert-dialog";
import { Button } from "@/components/ui/button";

type ConfirmDialogProps = {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  /** May contain elements, e.g. a name wrapped in <bdi>. */
  title: React.ReactNode;
  description: React.ReactNode;
  confirmLabel: string;
  /** Text of the button that closes the dialog (default: "Cancel" in the site language). */
  cancelLabel?: string;
  /** Red confirm button, for actions that remove something. */
  destructive?: boolean;
  /** True while the request runs: the buttons are disabled and the dialog can't be closed. */
  pending: boolean;
  onConfirm: () => void;
  /**
   * The action can't be done now (the description says why): only a "Close" button is shown,
   * instead of letting the user confirm something the server will refuse.
   */
  blocked?: boolean;
};

/**
 * "Are you sure?" before an action that can't be undone from the screen (delete, deactivate...).
 * The parent runs the request in onConfirm. While it runs, the dialog can't be closed. When it
 * finishes, the parent closes the dialog: on success, and also on failure after showing the
 * error toast, because errors here (e.g. "the plan still has active memberships") are not
 * fixed by clicking the same button again.
 */
export function ConfirmDialog({
  open,
  onOpenChange,
  title,
  description,
  confirmLabel,
  cancelLabel,
  destructive = false,
  pending,
  onConfirm,
  blocked = false,
}: ConfirmDialogProps) {
  const t = useTranslations("Common");
  return (
    <AlertDialog open={open} onOpenChange={(next) => !pending && onOpenChange(next)}>
      <AlertDialogContent>
        <AlertDialogHeader>
          <AlertDialogTitle>{title}</AlertDialogTitle>
          <AlertDialogDescription>{description}</AlertDialogDescription>
        </AlertDialogHeader>
        <AlertDialogFooter>
          <AlertDialogCancel disabled={pending}>
            {blocked ? t("close") : (cancelLabel ?? t("cancel"))}
          </AlertDialogCancel>
          {/* A plain Button (not AlertDialogAction) so the dialog doesn't close before the request finishes. */}
          {!blocked && (
            <Button
              variant={destructive ? "destructive" : "default"}
              onClick={onConfirm}
              disabled={pending}
            >
              {pending && <Loader2 className="animate-spin" />}
              {confirmLabel}
            </Button>
          )}
        </AlertDialogFooter>
      </AlertDialogContent>
    </AlertDialog>
  );
}
