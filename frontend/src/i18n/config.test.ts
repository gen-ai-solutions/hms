import { describe, expect, it } from "vitest";
import { defaultLocale, directionOf, enabledLocales, getMessages, isLocale } from "@/i18n";

describe("locale configuration", () => {
  it("defaults to English, left to right", () => {
    expect(defaultLocale).toBe("en");
    expect(directionOf("en")).toBe("ltr");
  });

  it("declares Urdu as right to left, not yet enabled", () => {
    expect(directionOf("ur")).toBe("rtl");
    expect(enabledLocales).toEqual(["en"]);
  });

  it("recognises only declared locales", () => {
    expect(isLocale("ur")).toBe(true);
    expect(isLocale("fr")).toBe(false);
  });

  it("falls back to English text for a locale without a catalog", () => {
    expect(getMessages("ur")).toEqual(getMessages("en"));
  });
});
