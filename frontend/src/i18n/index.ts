import { defaultLocale, type Locale } from "./config";
import { en, type Messages } from "./messages/en";

const catalogs: Partial<Record<Locale, Messages>> = { en };

/**
 * Text for a locale, falling back to English for any locale without a catalog yet.
 */
export function getMessages(locale: Locale = defaultLocale): Messages {
  return catalogs[locale] ?? en;
}

export * from "./config";
export type { Messages } from "./messages/en";
export { fill } from "./messages/en";
