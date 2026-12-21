import { describe, expect, it } from "vitest";
import { formatDate, formatDateTime, formatMoney, formatPhone, formatTime } from "./format";
import { fill } from "@/i18n";

describe("formatting", () => {
  it("shows times in the hospital's time zone, not the device's", () => {
    // 19:30 UTC is 00:30 the next day in Karachi (UTC+5).
    expect(formatDate("2026-12-21T19:30:00Z")).toBe("22 Dec 2026");
    expect(formatTime("2026-12-21T19:30:00Z")).toMatch(/12:30\s?am/i);
    expect(formatDateTime("2026-12-21T19:30:00Z", "UTC")).toMatch(/21 Dec 2026.*7:30\s?pm/i);
  });

  it("shows a dash for missing values", () => {
    expect(formatDate(null)).toBe("—");
    expect(formatMoney(undefined)).toBe("—");
    expect(formatPhone(null)).toBe("—");
  });

  it("writes Pakistani mobiles the local way and leaves others alone", () => {
    expect(formatPhone("+923001234567")).toBe("0300 1234567");
    expect(formatPhone("+442079460958")).toBe("+442079460958");
  });

  it("formats rupees without decimals", () => {
    expect(formatMoney(1500)).toMatch(/1,500/);
  });

  it("fills message placeholders", () => {
    expect(fill("Page {page} of {total}", { page: 2, total: 5 })).toBe("Page 2 of 5");
    expect(fill("Hello {missing}", {})).toBe("Hello {missing}");
  });
});
