/**
 * Languages the screens can be shown in.
 *
 * English ships first. Urdu is declared now so layout code is written for both
 * text directions from day one (Tailwind's logical classes such as `ms-4`/`text-start`,
 * and `dir` on <html>). Urdu screens are switched on together with the Urdu voice feature.
 */
export const locales = {
  en: { label: "English", dir: "ltr", enabled: true },
  ur: { label: "اردو", dir: "rtl", enabled: false },
} as const;

export type Locale = keyof typeof locales;
export type TextDirection = (typeof locales)[Locale]["dir"];

export const defaultLocale: Locale = "en";

/** Locales people can actually pick today. */
export const enabledLocales = (Object.keys(locales) as Locale[]).filter(
  (locale) => locales[locale].enabled,
);

export function isLocale(value: string): value is Locale {
  return Object.hasOwn(locales, value);
}

/** Text direction for a locale: "rtl" for Urdu, "ltr" otherwise. */
export function directionOf(locale: Locale): TextDirection {
  return locales[locale].dir;
}
