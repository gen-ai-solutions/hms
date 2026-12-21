import { describe, expect, it } from "vitest";
import { cookieNameFor, cookiePathFor, parseSetCookie } from "./cookies";

describe("session cookies", () => {
  it("names and scopes each area's cookie separately", () => {
    expect(cookieNameFor({ kind: "platform" })).toBe("hms_s_platform");
    expect(cookiePathFor({ kind: "platform" })).toBe("/platform");
    expect(cookieNameFor({ kind: "hospital", slug: "city-hospital" })).toBe("hms_s_city-hospital");
    expect(cookiePathFor({ kind: "hospital", slug: "city-hospital" })).toBe("/city-hospital");
  });

  it("parses the API's Set-Cookie header", () => {
    const parsed = parseSetCookie(
      "hms_session=CfDJ8abc==; expires=Mon, 28 Dec 2026 10:00:00 GMT; path=/; samesite=strict; httponly",
    );
    expect(parsed?.name).toBe("hms_session");
    expect(parsed?.value).toBe("CfDJ8abc==");
    expect(parsed?.expires?.toISOString()).toBe("2026-12-28T10:00:00.000Z");
  });

  it("ignores malformed headers", () => {
    expect(parseSetCookie("garbage")).toBeNull();
    expect(parseSetCookie("a=b; expires=not a date")?.expires).toBeUndefined();
  });
});
