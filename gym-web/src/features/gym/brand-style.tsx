import { brandCss } from "@/lib/brand-color";

/**
 * Applies the optional brand colour from the gym settings as the theme's primary colour.
 * Rendered on the server by the root layout; the colour is validated (#RRGGBB) before it reaches CSS.
 * Without a colour nothing is rendered and globals.css keeps the default royal blue.
 */
export function BrandStyle({ color }: { color: string | null | undefined }) {
  const css = brandCss(color);
  if (!css) return null;

  // eslint-disable-next-line react/no-danger -- validated hex colour only (see brandCss)
  return <style id="brand-color" dangerouslySetInnerHTML={{ __html: css }} />;
}
