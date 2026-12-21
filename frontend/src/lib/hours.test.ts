import { describe, expect, it } from "vitest";
import { groupByDay, normaliseTime, parseHours, shortTime } from "./hours";

describe("weekly hours helpers", () => {
  it("shortens times and groups by day", () => {
    expect(shortTime("09:30:00")).toBe("09:30");
    expect(
      groupByDay([
        { day: "Monday", start: "09:00:00", end: "13:00:00" },
        { day: "Monday", start: "17:00:00", end: "21:00:00" },
      ]),
    ).toEqual({ Monday: ["09:00–13:00", "17:00–21:00"] });
    expect(groupByDay(null)).toEqual({});
  });

  it("reads the editor's JSON safely", () => {
    expect(parseHours('[{"day":"Friday","start":"9:00","end":"12:00:00"}]')).toEqual([{ day: "Friday", start: "09:00", end: "12:00" }]);
    expect(parseHours("not json")).toEqual([]);
    expect(parseHours('{"day":"Friday"}')).toEqual([]);
    expect(parseHours(null)).toEqual([]);
    expect(normaliseTime("bad")).toBe("bad");
  });
});
