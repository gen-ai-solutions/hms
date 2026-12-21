import { describe, expect, it } from "vitest";
import { formatDate, formatDateTime, formatMoney, formatPhone, formatTime, offsetOn, startOfDay, startOfNextDay } from "./format";
import { fill } from "@/i18n";
import { formatPercent, localToday, minutesSince } from "./format";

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

describe("day boundaries in a hospital's zone", () => {
  it("uses the zone's offset", () => {
    expect(offsetOn("2026-12-21", "Asia/Karachi")).toBe("+05:00");
    expect(offsetOn("2026-07-01", "Europe/London")).toBe("+01:00");
    expect(offsetOn("2026-01-01", "Europe/London")).toBe("+00:00");
  });

  it("gives the start of the day and of the next day", () => {
    expect(startOfDay("2026-12-21", "Asia/Karachi")).toBe("2026-12-21T00:00:00+05:00");
    expect(startOfNextDay("2026-12-31", "Asia/Karachi")).toBe("2027-01-01T00:00:00+05:00");
    expect(startOfNextDay("2028-02-28", "Asia/Karachi")).toBe("2028-02-29T00:00:00+05:00");
  });

  it("gives today in the hospital's zone, not the device's", () => {
    // 20:30 UTC on 4 January is already 5 January in Karachi (UTC+5).
    const late = new Date("2027-01-04T20:30:00Z");
    expect(localToday("Asia/Karachi", late)).toBe("2027-01-05");
    expect(localToday("Europe/London", late)).toBe("2027-01-04");
  });

  it("counts whole minutes waited, never below zero", () => {
    const now = Date.parse("2027-01-04T10:00:00Z");
    expect(minutesSince("2027-01-04T09:47:30Z", now)).toBe(12);
    expect(minutesSince("2027-01-04T10:05:00Z", now)).toBe(0);
  });

  it("shows rates as whole percentages and nothing as a dash", () => {
    expect(formatPercent(0.25)).toBe("25%");
    expect(formatPercent(0.333)).toBe("33%");
    expect(formatPercent(0)).toBe("0%");
    expect(formatPercent(null)).toBe("—");
  });
});
