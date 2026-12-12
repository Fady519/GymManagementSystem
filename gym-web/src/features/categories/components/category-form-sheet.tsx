"use client";

import { useMemo } from "react";
import { useForm } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { useTranslations } from "next-intl";
import { toast } from "sonner";
import { z } from "zod";
import { Input } from "@/components/ui/input";
import { Textarea } from "@/components/ui/textarea";
import { FormError, FormField, fieldProps } from "@/components/shared/form-field";
import { FormSheet } from "@/components/shared/form-sheet";
import { useSaveCategory } from "@/features/categories/queries";
import { applyServerErrors } from "@/lib/form-errors";
import { isolate } from "@/lib/bidi";
import { useLocalized } from "@/lib/localized";
import type { CategoryResponse } from "@/types";

const FORM_ID = "category-form";
// Same limits as SaveCategoryRequestValidator.
const NAME_MIN = 2;
const NAME_MAX = 50;
const DESCRIPTION_MAX = 300;
const FIELDS = ["name", "nameAr", "description", "descriptionAr"] as const;

/** The category rules, with messages in the current language (pass the "Categories.errors" translator). */
function categorySchema(t: ReturnType<typeof useTranslations<"Categories.errors">>) {
  const description = z
    .string()
    .trim()
    .max(DESCRIPTION_MAX, t("descriptionMax", { max: DESCRIPTION_MAX }));
  return z.object({
    name: z
      .string()
      .trim()
      .min(NAME_MIN, t("nameMin", { min: NAME_MIN }))
      .max(NAME_MAX, t("nameMax", { max: NAME_MAX })),
    // Optional; 2–50 characters when given.
    nameAr: z
      .string()
      .trim()
      .refine((v) => v === "" || v.length >= NAME_MIN, t("nameMin", { min: NAME_MIN }))
      .refine((v) => v.length <= NAME_MAX, t("nameMax", { max: NAME_MAX })),
    description,
    descriptionAr: description,
  });
}
type CategoryValues = z.infer<ReturnType<typeof categorySchema>>;

type CategoryFormProps = {
  category: CategoryResponse | null;
  save: ReturnType<typeof useSaveCategory>;
  onSaved: () => void;
};

function CategoryForm({ category, save, onSaved }: CategoryFormProps) {
  const t = useTranslations("Categories.form");
  const tErrors = useTranslations("Categories.errors");
  const l = useLocalized();
  const schema = useMemo(() => categorySchema(tErrors), [tErrors]);
  const {
    register,
    handleSubmit,
    setError,
    formState: { errors },
  } = useForm<CategoryValues>({
    resolver: zodResolver(schema),
    defaultValues: {
      name: category?.name ?? "",
      nameAr: category?.nameAr ?? "",
      description: category?.description ?? "",
      descriptionAr: category?.descriptionAr ?? "",
    },
  });

  const onSubmit = async (values: CategoryValues) => {
    try {
      const saved = await save.mutateAsync({
        id: category?.id ?? null,
        body: {
          name: values.name,
          nameAr: values.nameAr || null,
          description: values.description || null,
          descriptionAr: values.descriptionAr || null,
        },
      });
      const name = isolate(l(saved.name, saved.nameAr));
      toast.success(category ? t("renamed") : t("added"), {
        description: category ? t("renamedDescription", { name }) : t("addedDescription", { name }),
      });
      onSaved();
    } catch (error) {
      applyServerErrors(error, setError, FIELDS, { codes: { "Category.NameTaken": "name" } });
    }
  };

  return (
    <form id={FORM_ID} onSubmit={handleSubmit(onSubmit)} noValidate className="grid gap-5">
      <FormError message={errors.root?.server?.message} />
      <FormField
        id="category-name"
        label={t("name")}
        error={errors.name?.message}
        description={t("nameHint")}
      >
        <Input
          {...fieldProps("category-name", errors.name?.message, true)}
          placeholder={t("namePlaceholder")}
          maxLength={NAME_MAX}
          autoFocus
          dir="ltr"
          lang="en"
          {...register("name")}
        />
      </FormField>

      <FormField
        id="category-name-ar"
        label={t("nameAr")}
        error={errors.nameAr?.message}
        description={t("nameArHint")}
      >
        <Input
          {...fieldProps("category-name-ar", errors.nameAr?.message, true)}
          placeholder={t("nameArPlaceholder")}
          maxLength={NAME_MAX}
          dir="rtl"
          lang="ar"
          {...register("nameAr")}
        />
      </FormField>

      <FormField
        id="category-description"
        label={t("description")}
        error={errors.description?.message}
        description={t("descriptionHint")}
      >
        <Textarea
          {...fieldProps("category-description", errors.description?.message, true)}
          placeholder={t("descriptionPlaceholder")}
          maxLength={DESCRIPTION_MAX}
          rows={3}
          dir="ltr"
          lang="en"
          {...register("description")}
        />
      </FormField>

      <FormField
        id="category-description-ar"
        label={t("descriptionAr")}
        error={errors.descriptionAr?.message}
      >
        <Textarea
          {...fieldProps("category-description-ar", errors.descriptionAr?.message)}
          placeholder={t("descriptionArPlaceholder")}
          maxLength={DESCRIPTION_MAX}
          rows={3}
          dir="rtl"
          lang="ar"
          {...register("descriptionAr")}
        />
      </FormField>
    </form>
  );
}

type CategoryFormSheetProps = {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  category: CategoryResponse | null;
};

/** The side panel for adding or editing a category. */
export function CategoryFormSheet({ open, onOpenChange, category }: CategoryFormSheetProps) {
  const t = useTranslations("Categories.form");
  const l = useLocalized();
  const save = useSaveCategory();

  return (
    <FormSheet
      open={open}
      onOpenChange={onOpenChange}
      title={
        category
          ? t("titleEdit", { name: isolate(l(category.name, category.nameAr)) })
          : t("titleNew")
      }
      description={category ? t("descriptionEdit") : t("descriptionNew")}
      formId={FORM_ID}
      submitLabel={category ? t("submitEdit") : t("submitNew")}
      submitting={save.isPending}
    >
      <CategoryForm category={category} save={save} onSaved={() => onOpenChange(false)} />
    </FormSheet>
  );
}
