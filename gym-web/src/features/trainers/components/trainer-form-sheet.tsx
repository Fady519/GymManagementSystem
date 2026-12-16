"use client";

import { useMemo, useState } from "react";
import { Controller, FormProvider, useForm } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { useTranslations } from "next-intl";
import { toast } from "sonner";
import { Input } from "@/components/ui/input";
import { Separator } from "@/components/ui/separator";
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from "@/components/ui/select";
import { Textarea } from "@/components/ui/textarea";
import { FormError, FormField, fieldProps } from "@/components/shared/form-field";
import { FormSheet } from "@/components/shared/form-sheet";
import { AddressFieldset, GenderField } from "@/components/shared/person-fields";
import {
  AccountSetupFieldset,
  DEFAULT_ACCOUNT_SETUP,
  temporaryPasswordOf,
} from "@/components/shared/temporary-password";
import { useCategories } from "@/features/categories/queries";
import { PhotoPicker, type PickedPhoto } from "@/features/members/components/photo-picker";
import {
  useCreateTrainer,
  useDeleteTrainerPhoto,
  useInvalidateTrainers,
  useUpdateTrainer,
  useUploadTrainerPhoto,
} from "@/features/trainers/queries";
import { BIO_MAX, trainerSchema, type TrainerValues } from "@/features/trainers/schemas";
import { applyServerErrors } from "@/lib/form-errors";
import { toastError } from "@/lib/notify";
import { EMPTY_ADDRESS, addressToFields, toAddressDto } from "@/lib/validation";
import { isolate } from "@/lib/bidi";
import { useLocalized } from "@/lib/localized";
import type { SaveTrainerRequest, TrainerResponse, TrainerWithAccountResponse } from "@/types";

const FORM_ID = "trainer-form";
const FIELDS = [
  "name",
  "email",
  "phone",
  "dateOfBirth",
  "gender",
  "categoryId",
  "address.buildingNumber",
  "address.street",
  "address.city",
  "bioEn",
  "bioAr",
] as const;

const CODE_TO_FIELD = {
  "Trainer.EmailTaken": "email",
  "Trainer.PhoneTaken": "phone",
  "Trainer.CategoryNotFound": "categoryId",
} as const;

/** A new trainer always gets a login: an invite email (default) or a temporary password. */
const TRAINER_ACCOUNT_MODES = ["invite", "password"] as const;

/** What the form hands over besides the request body: the photo change. */
type PhotoChange = { photo: PickedPhoto | null; removePhoto: boolean };

type TrainerFormProps = {
  trainer: TrainerResponse | null;
  onSave: (body: SaveTrainerRequest, photo: PhotoChange) => Promise<void>;
};

function TrainerForm({ trainer, onSave }: TrainerFormProps) {
  const t = useTranslations("Trainers.form");
  const tCommon = useTranslations("Common");
  const tErrors = useTranslations("Trainers.errors");
  const tValidation = useTranslations("Validation");
  // The rules with messages in the current language.
  const schema = useMemo(() => trainerSchema(tErrors, tValidation), [tErrors, tValidation]);
  const categories = useCategories();
  const l = useLocalized();
  const [photo, setPhoto] = useState<PickedPhoto | null>(null);
  const [removePhoto, setRemovePhoto] = useState(false);
  const form = useForm<TrainerValues>({
    resolver: zodResolver(schema),
    defaultValues: trainer
      ? {
          name: trainer.name,
          email: trainer.email,
          phone: trainer.phone,
          dateOfBirth: trainer.dateOfBirth,
          gender: trainer.gender,
          categoryId: String(trainer.categoryId),
          address: addressToFields(trainer.address),
          bioEn: trainer.bioEn ?? "",
          bioAr: trainer.bioAr ?? "",
          account: DEFAULT_ACCOUNT_SETUP,
        }
      : {
          name: "",
          email: "",
          phone: "",
          dateOfBirth: "",
          categoryId: "",
          address: EMPTY_ADDRESS,
          bioEn: "",
          bioAr: "",
          account: DEFAULT_ACCOUNT_SETUP,
        },
  });
  const {
    register,
    handleSubmit,
    setError,
    control,
    formState: { errors },
  } = form;

  const onSubmit = async (values: TrainerValues) => {
    try {
      await onSave(
        {
          name: values.name,
          email: values.email,
          phone: values.phone,
          dateOfBirth: values.dateOfBirth,
          gender: values.gender,
          categoryId: Number(values.categoryId),
          address: toAddressDto(values.address),
          bioEn: values.bioEn || null,
          bioAr: values.bioAr || null,
          // Only used when the trainer is created; editing never changes the password.
          temporaryPassword: trainer ? null : temporaryPasswordOf(values.account),
        },
        { photo, removePhoto },
      );
    } catch (error) {
      applyServerErrors(error, setError, FIELDS, { codes: CODE_TO_FIELD });
    }
  };

  const currentPhoto = removePhoto ? null : (trainer?.photoUrl ?? null);

  return (
    // FormProvider lets GenderField, AddressFieldset and AccountSetupFieldset read this form.
    <FormProvider {...form}>
      <form id={FORM_ID} onSubmit={handleSubmit(onSubmit)} noValidate className="grid gap-5">
        <FormError message={errors.root?.server?.message} />

        <FormField id="trainer-name" label={t("name")} error={errors.name?.message}>
          <Input
            {...fieldProps("trainer-name", errors.name?.message)}
            placeholder={t("namePlaceholder")}
            maxLength={50}
            autoFocus
            // Text side follows what is typed (Arabic or English); an empty box keeps the page side.
            className="[unicode-bidi:plaintext]"
            {...register("name")}
          />
        </FormField>

        <FormField
          id="trainer-email"
          label={t("email")}
          error={errors.email?.message}
          description={trainer?.hasAccount ? t("emailHint") : undefined}
        >
          <Input
            {...fieldProps("trainer-email", errors.email?.message, Boolean(trainer?.hasAccount))}
            type="email"
            dir="ltr"
            placeholder="coach@example.com"
            maxLength={100}
            {...register("email")}
          />
        </FormField>

        <div className="grid gap-5 sm:grid-cols-2">
          <FormField id="trainer-phone" label={t("phone")} error={errors.phone?.message}>
            <Input
              {...fieldProps("trainer-phone", errors.phone?.message)}
              type="tel"
              dir="ltr"
              inputMode="numeric"
              placeholder="01012345678"
              maxLength={11}
              {...register("phone")}
            />
          </FormField>
          <FormField id="trainer-dob" label={t("dateOfBirth")} error={errors.dateOfBirth?.message}>
            <Input
              {...fieldProps("trainer-dob", errors.dateOfBirth?.message)}
              type="date"
              dir="ltr"
              {...register("dateOfBirth")}
            />
          </FormField>
        </div>

        <GenderField />

        <FormField id="trainer-category" label={t("category")} error={errors.categoryId?.message}>
          <Controller
            control={control}
            name="categoryId"
            render={({ field }) => (
              <Select value={field.value} onValueChange={field.onChange}>
                <SelectTrigger
                  {...fieldProps("trainer-category", errors.categoryId?.message)}
                  className="w-full"
                  onBlur={field.onBlur}
                  disabled={categories.isPending}
                >
                  <SelectValue
                    placeholder={
                      categories.isPending ? t("categoryLoading") : t("categoryPlaceholder")
                    }
                  />
                </SelectTrigger>
                <SelectContent>
                  {categories.data?.map((category) => (
                    <SelectItem key={category.id} value={String(category.id)}>
                      <bdi>{l(category.name, category.nameAr)}</bdi>
                    </SelectItem>
                  ))}
                </SelectContent>
              </Select>
            )}
          />
        </FormField>

        <Separator />

        <fieldset className="grid gap-3">
          <legend className="mb-2 text-sm font-semibold">{t("photo")}</legend>
          <PhotoPicker
            value={photo}
            onChange={setPhoto}
            currentUrl={currentPhoto}
            onRemoveCurrent={() => setRemovePhoto(true)}
            texts={{
              title: t("photoTitle"),
              rules: t("photoRules"),
              previewAlt: t("photoAlt"),
            }}
          />
        </fieldset>

        <fieldset className="grid gap-4">
          <legend className="mb-1">
            <span className="text-sm font-semibold">{t("bio")}</span>
            <span className="ms-2 text-xs text-muted-foreground">{tCommon("optional")}</span>
          </legend>
          <FormField
            id="trainer-bio-en"
            label={t("bioEn")}
            error={errors.bioEn?.message}
            description={t("bioHint", { max: BIO_MAX })}
          >
            <Textarea
              {...fieldProps("trainer-bio-en", errors.bioEn?.message, true)}
              dir="ltr"
              lang="en"
              rows={3}
              maxLength={BIO_MAX}
              placeholder={t("bioEnPlaceholder")}
              {...register("bioEn")}
            />
          </FormField>
          <FormField
            id="trainer-bio-ar"
            label={t("bioAr")}
            error={errors.bioAr?.message}
            description={t("bioHint", { max: BIO_MAX })}
          >
            <Textarea
              {...fieldProps("trainer-bio-ar", errors.bioAr?.message, true)}
              dir="rtl"
              lang="ar"
              rows={3}
              maxLength={BIO_MAX}
              placeholder={t("bioArPlaceholder")}
              {...register("bioAr")}
            />
          </FormField>
        </fieldset>

        <Separator />
        <AddressFieldset />

        {!trainer && (
          <>
            <Separator />
            <AccountSetupFieldset modes={TRAINER_ACCOUNT_MODES} idPrefix="trainer" />
          </>
        )}
      </form>
    </FormProvider>
  );
}

type TrainerFormSheetProps = {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  trainer: TrainerResponse | null;
  /** Called with the answer when a trainer is added with an invite email (shows the link if it failed). */
  onInvited: (result: TrainerWithAccountResponse) => void;
};

/** The side panel for adding or editing a trainer. */
export function TrainerFormSheet({ open, onOpenChange, trainer, onInvited }: TrainerFormSheetProps) {
  const t = useTranslations("Trainers.form");
  const tCommon = useTranslations("Common");
  const create = useCreateTrainer();
  const update = useUpdateTrainer();
  const upload = useUploadTrainerPhoto();
  const removePhoto = useDeleteTrainerPhoto();
  const invalidate = useInvalidateTrainers();
  const [saving, setSaving] = useState(false);

  /** The details are saved first; a photo problem is reported but doesn't undo them. */
  const savePhoto = async (id: number, change: PhotoChange) => {
    if (!change.photo && !change.removePhoto) return;
    try {
      if (change.photo) await upload.mutateAsync({ id, file: change.photo.file });
      else await removePhoto.mutateAsync(id);
    } catch (error) {
      toastError(change.photo ? t("photoFailed") : t("photoRemoveFailed"), error);
    } finally {
      await invalidate();
    }
  };

  const save = async (body: SaveTrainerRequest, change: PhotoChange) => {
    setSaving(true);
    try {
      if (trainer) {
        const saved = await update.mutateAsync({ id: trainer.id, body });
        await savePhoto(saved.id, change);
        toast.success(t("updated"), {
          description: t("updatedDescription", { name: isolate(saved.name) }),
        });
      } else {
        const result = await create.mutateAsync(body);
        await savePhoto(result.trainer.id, change);
        const name = isolate(result.trainer.name);
        if (body.temporaryPassword) {
          toast.success(t("joined", { name }), { description: t("joinedWithPassword", { name }) });
        } else {
          toast.success(t("joined", { name }));
          onInvited(result);
        }
      }
      onOpenChange(false);
    } finally {
      setSaving(false);
    }
  };

  return (
    <FormSheet
      open={open}
      onOpenChange={onOpenChange}
      title={trainer ? t("titleEdit", { name: isolate(trainer.name) }) : t("titleNew")}
      description={trainer ? t("descriptionEdit") : t("descriptionNew")}
      formId={FORM_ID}
      submitLabel={trainer ? tCommon("save") : t("submitNew")}
      submitting={saving}
    >
      <TrainerForm trainer={trainer} onSave={save} />
    </FormSheet>
  );
}
