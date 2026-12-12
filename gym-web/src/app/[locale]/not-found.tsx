import { Home, SearchX } from "lucide-react";
import { getTranslations } from "next-intl/server";
import { getGymSettings } from "@/features/public-site/api";
import { Button } from "@/components/ui/button";
import { StatusPage } from "@/components/shared/status-page";
import { BackButton } from "@/components/shared/back-button";
import { Link } from "@/i18n/navigation";

/**
 * Shown for any unknown address (see [...rest]/page.tsx) and whenever a page calls notFound(),
 * in the visitor's language and inside the normal site layout.
 */
export default async function NotFound() {
  const t = await getTranslations("NotFound");
  const tCommon = await getTranslations("Common");
  const gym = (await getGymSettings())?.gymName ?? tCommon("brand");

  return (
    <>
      {/* not-found pages can't export metadata, so the tab title is set here (React 19 hoists it).
          The layout's "%s | <gym name>" template doesn't apply to a raw <title>, so we add it. */}
      <title>{`${t("metaTitle")} | ${gym}`}</title>
      <meta name="robots" content="noindex" />
      <StatusPage
        icon={SearchX}
        code={t("code")}
        title={t("title")}
        description={t("description")}
        actions={
          <>
            <Button asChild>
              <Link href="/">
                <Home aria-hidden /> {t("home")}
              </Link>
            </Button>
            <BackButton label={t("back")} />
          </>
        }
      />
    </>
  );
}
