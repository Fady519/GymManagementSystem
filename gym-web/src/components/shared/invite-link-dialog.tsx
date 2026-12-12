"use client";

import { useCallback, useRef } from "react";
import { Copy, MailWarning, MessageCircle } from "lucide-react";
import { useTranslations } from "next-intl";
import { toast } from "sonner";
import { Alert, AlertDescription } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { useGymName } from "@/features/gym/gym-context";
import { useDialogState } from "@/hooks/use-dialog-state";
import { isolate } from "@/lib/bidi";
import { toastInvite } from "@/lib/notify";

/** Who the link is for. phone is optional (admins have none): WhatsApp then lets you pick the chat. */
export type InviteLinkInfo = { name: string; link: string; phone: string | null };

/** What every invite endpoint answers: inviteLink is only set when the email could NOT be sent. */
export type InviteResult = { inviteSent: boolean; inviteLink: string | null };

/**
 * A phone number as WhatsApp wants it: international digits only, no "+".
 * Egyptian mobiles are stored like 01012345678, so a leading 0 becomes the country code 20
 * (201012345678). "+20 10 1234 5678" and "0020…" work too. Null when there is nothing usable.
 */
export function toWhatsAppNumber(phone: string | null | undefined): string | null {
  if (!phone) return null;
  let digits = phone.trim().replace(/[\s\-().]/g, "");
  if (digits.startsWith("+")) digits = digits.slice(1);
  else if (digits.startsWith("00")) digits = digits.slice(2);
  else if (digits.startsWith("0")) digits = `20${digits.slice(1)}`;
  digits = digits.replace(/\D/g, "");
  return digits.length >= 8 ? digits : null;
}

/** https://wa.me/<number>?text=… or, without a number, https://wa.me/?text=… (WhatsApp asks for the chat). */
export function whatsAppUrl(phone: string | null | undefined, text: string): string {
  const number = toWhatsAppNumber(phone) ?? "";
  return `https://wa.me/${number}?text=${encodeURIComponent(text)}`;
}

type InviteLinkDialogProps = {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  invite: InviteLinkInfo | null;
};

/**
 * Shown when an invite email could not be sent: the account exists, and the API gave us the
 * one-time "choose your password" link instead. Staff copy it or send it on WhatsApp.
 */
export function InviteLinkDialog({ open, onOpenChange, invite }: InviteLinkDialogProps) {
  const t = useTranslations("Shared.inviteLink");
  const gym = useGymName();
  const inputRef = useRef<HTMLInputElement>(null);
  const name = invite?.name ?? "";
  const link = invite?.link ?? "";

  const copy = async () => {
    try {
      await navigator.clipboard.writeText(link);
      toast.success(t("copied"));
    } catch {
      // No clipboard access (old browser or not HTTPS): select the text so Ctrl+C works.
      inputRef.current?.focus();
      inputRef.current?.select();
      toast.info(t("copyManual"));
    }
  };

  // The message follows the UI language. Plain text (no bidi marks): it's pasted into WhatsApp.
  const message = t("whatsAppMessage", { name, gym, link });

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className="sm:max-w-lg">
        <DialogHeader>
          <DialogTitle className="flex items-center gap-2">
            <MailWarning className="size-5 text-warning" />
            {t("title", { name: isolate(name) })}
          </DialogTitle>
          <DialogDescription>{t("description", { name: isolate(name) })}</DialogDescription>
        </DialogHeader>

        <div className="grid gap-2">
          <Label htmlFor="invite-link">{t("linkLabel")}</Label>
          <Input
            id="invite-link"
            ref={inputRef}
            value={link}
            readOnly
            dir="ltr"
            className="font-mono text-xs"
            onFocus={(event) => event.currentTarget.select()}
          />
        </div>

        <Alert>
          <AlertDescription>{t("expiry")}</AlertDescription>
        </Alert>

        <DialogFooter>
          <Button type="button" variant="outline" onClick={() => void copy()}>
            <Copy /> {t("copy")}
          </Button>
          <Button asChild>
            <a href={whatsAppUrl(invite?.phone, message)} target="_blank" rel="noopener noreferrer">
              <MessageCircle /> {t("whatsApp")}
            </a>
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}

type Person = { name: string; email: string; phone: string | null };

/**
 * State for the dialog plus `report`, which handles any invite answer: a success toast when the
 * email went out, the dialog with the link when it didn't, or the usual warning toast if the API
 * gave no link. Render <InviteLinkDialog {...dialogProps} /> once in the page.
 */
export function useInviteLinkDialog() {
  const { open, item, show, setOpen } = useDialogState<InviteLinkInfo>();

  const report = useCallback(
    /** Returns true when the dialog was opened (the email didn't go out but we have the link). */
    (result: InviteResult, person: Person): boolean => {
      if (!result.inviteSent && result.inviteLink) {
        show({ name: person.name, link: result.inviteLink, phone: person.phone });
        return true;
      }
      toastInvite(person.name, person.email, result.inviteSent);
      return false;
    },
    [show],
  );

  return { report, dialogProps: { open, onOpenChange: setOpen, invite: item } };
}
