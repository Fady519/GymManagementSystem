/**
 * Brand colour helpers: turn the optional "#RRGGBB" from the gym settings into theme variables
 * with readable text on top (WCAG contrast). Used on the server by BrandStyle.
 */

const HEX = /^#[0-9a-fA-F]{6}$/;

/** True for a "#RRGGBB" colour (the API validates it too; this keeps anything else out of the CSS). */
export function isHexColor(value: string | null | undefined): value is string {
  return !!value && HEX.test(value);
}

function channel(hex: string, start: number): number {
  const c = parseInt(hex.slice(start, start + 2), 16) / 255;
  return c <= 0.03928 ? c / 12.92 : ((c + 0.055) / 1.055) ** 2.4;
}

/** WCAG relative luminance of a "#RRGGBB" colour (0 = black, 1 = white). */
export function luminance(hex: string): number {
  return 0.2126 * channel(hex, 1) + 0.7152 * channel(hex, 3) + 0.0722 * channel(hex, 5);
}

/** WCAG contrast ratio between two colours (1 to 21). */
export function contrast(a: string, b: string): number {
  const [hi, lo] = [luminance(a), luminance(b)].sort((x, y) => y - x);
  return (hi + 0.05) / (lo + 0.05);
}

/**
 * The CSS for a brand colour, or null when there is none (the default theme stays).
 * - Buttons and badges use the colour itself, with white or near-black text, whichever reads better.
 * - Coloured TEXT (links, headings) needs 4.5:1 against the page: when the colour is too light for a
 *   white page (or too dark for the dark theme) it is mixed with black / white until it is readable.
 */
export function brandCss(color: string | null | undefined): string | null {
  if (!isHexColor(color)) return null;

  const white = "#ffffff";
  const ink = "#111827";
  const foreground = contrast(color, white) >= contrast(color, ink) ? "oklch(0.985 0 0)" : "oklch(0.17 0.02 269)";

  // How readable is the colour as text on the light page (white) and on the dark page (~#14141f)?
  const onLight = contrast(color, white);
  const onDark = contrast(color, "#14141f");
  const lightText = onLight >= 4.5 ? color : `color-mix(in oklch, ${color} 55%, black)`;
  const darkText = onDark >= 4.5 ? color : `color-mix(in oklch, ${color} 55%, white)`;

  return [
    `:root{--primary:${color};--primary-foreground:${foreground};--ring:${color};--sidebar-primary:${color};`,
    `--sidebar-primary-foreground:${foreground};--sidebar-ring:${color};--chart-1:${color};--primary-text:${lightText};}`,
    `.dark{--primary:${color};--primary-foreground:${foreground};--ring:${color};--sidebar-primary:${color};`,
    `--sidebar-primary-foreground:${foreground};--sidebar-ring:${color};--chart-1:${color};--primary-text:${darkText};}`,
    // Coloured text always uses the readable variant (globals.css already does this for the dark theme).
    `html[data-brand] .text-primary{color:var(--primary-text)}`,
  ].join("");
}
